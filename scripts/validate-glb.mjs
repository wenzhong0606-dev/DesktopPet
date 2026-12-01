import { readFileSync } from "node:fs";
import { resolve } from "node:path";

const file = resolve(process.argv[2] ?? "assets/3d/bichon-companion.glb");
const bytes = readFileSync(file);
const fail = (message) => { console.error("GLB validation failed: " + message); process.exit(1); };
const u32 = (offset) => bytes.readUInt32LE(offset);

if (bytes.length < 28 || bytes.length > 20 * 1024 * 1024) fail("file size outside 28 B..20 MiB");
if (u32(0) !== 0x46546c67 || u32(4) !== 2 || u32(8) !== bytes.length) fail("invalid GLB header");
const jsonLength = u32(12);
if (u32(16) !== 0x4e4f534a || jsonLength < 2 || jsonLength > 4 * 1024 * 1024) fail("invalid JSON chunk");
const jsonStart = 20;
const doc = JSON.parse(bytes.subarray(jsonStart, jsonStart + jsonLength).toString("utf8").trim());
const binHeader = jsonStart + jsonLength;
if (u32(binHeader + 4) !== 0x004e4942) fail("missing BIN chunk");
const binLength = u32(binHeader);
const binStart = binHeader + 8;
if (binStart + binLength !== bytes.length || doc.buffers?.length !== 1 || doc.buffers[0].uri) fail("external or malformed buffer");
if (doc.asset?.version !== "2.0") fail("not glTF 2.0");
if ((doc.images?.length ?? 0) !== 0 || (doc.extensionsRequired?.length ?? 0) !== 0) fail("unexpected image or required extension");
if (!doc.nodes?.length || !doc.meshes?.length || !doc.animations?.length) fail("model must include nodes, meshes and an animation");
if (doc.nodes.length > 128 || doc.meshes.length > 64 || doc.accessors?.length > 256) fail("model structure exceeds preview limits");
if (doc.buffers[0].byteLength > binLength) fail("buffer declaration exceeds BIN chunk");

for (const view of doc.bufferViews ?? []) {
  if (view.buffer !== 0 || (view.byteOffset ?? 0) + view.byteLength > doc.buffers[0].byteLength) fail("bufferView out of bounds");
}
for (const accessor of doc.accessors ?? []) {
  const view = doc.bufferViews?.[accessor.bufferView];
  if (!view || accessor.sparse) fail("unsupported accessor");
  const componentBytes = ({5121:1,5123:2,5125:4,5126:4})[accessor.componentType];
  const components = ({SCALAR:1,VEC2:2,VEC3:3,VEC4:4})[accessor.type];
  if (!componentBytes || !components || !Number.isInteger(accessor.count) || accessor.count < 1) fail("invalid accessor metadata");
  const stride = view.byteStride ?? componentBytes * components;
  const end = (view.byteOffset ?? 0) + (accessor.byteOffset ?? 0) + (accessor.count - 1) * stride + componentBytes * components;
  if (end > doc.buffers[0].byteLength) fail("accessor out of bounds");
}
for (const mesh of doc.meshes) {
  for (const primitive of mesh.primitives ?? []) {
    if ((primitive.mode ?? 4) !== 4 || primitive.attributes?.POSITION === undefined || primitive.attributes?.NORMAL === undefined || primitive.indices === undefined) fail("unsupported mesh primitive");
  }
}
const viewer = readFileSync(resolve("assets/3d/viewer.js"), "utf8");
const html = readFileSync(resolve("assets/3d/index.html"), "utf8");
if (/https?:\/\//i.test(viewer) || /https?:\/\//i.test(html)) fail("preview references a remote URL");
for (const marker of ["MAX_TEXTURE_SIZE", "MAX_VERTEX_ATTRIBS", "drawCalls", "triangleCount", "webglcontextlost"]) {
  if (!viewer.includes(marker)) fail("missing local WebGL diagnostics marker: " + marker);
}
if (!html.includes('id="diagnostics"')) fail("missing local diagnostics overlay");
console.log("GLB OK: " + bytes.length + " bytes, " + doc.nodes.length + " nodes, " + doc.meshes.length + " meshes, " + doc.animations.length + " animation(s), no external resources.");
