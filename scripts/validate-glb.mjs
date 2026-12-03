import { readFileSync, statSync } from "node:fs";
import { resolve, basename } from "node:path";

const args = process.argv.slice(2);
const runtime = args.includes("--runtime");
const file = resolve(args.find((arg) => !arg.startsWith("--")) ?? "assets/3d/bichon-companion.glb");
const bytes = readFileSync(file);
const fail = (message) => { console.error("GLB validation failed (" + basename(file) + "): " + message); process.exit(1); };
const u32 = (offset) => {
  if (offset < 0 || offset + 4 > bytes.length) fail("truncated GLB header");
  return bytes.readUInt32LE(offset);
};

if (bytes.length < 28 || bytes.length > 100 * 1024 * 1024) fail("file size outside 28 B..100 MiB");
if (u32(0) !== 0x46546c67 || u32(4) !== 2 || u32(8) !== bytes.length) fail("invalid GLB header");
const jsonLength = u32(12);
if (u32(16) !== 0x4e4f534a || jsonLength < 2 || jsonLength > 8 * 1024 * 1024 || jsonLength % 4 !== 0) fail("invalid JSON chunk");
const jsonStart = 20;
const binHeader = jsonStart + jsonLength;
if (binHeader + 8 > bytes.length || u32(binHeader + 4) !== 0x004e4942) fail("missing BIN chunk");
const doc = JSON.parse(bytes.subarray(jsonStart, binHeader).toString("utf8").trim());
const binLength = u32(binHeader);
const binStart = binHeader + 8;
if (binStart + binLength !== bytes.length || doc.buffers?.length !== 1 || doc.buffers[0].uri) fail("external or malformed buffer");
if (doc.asset?.version !== "2.0") fail("not glTF 2.0");
if (!doc.nodes?.length || !doc.meshes?.length || !doc.scenes?.length) fail("missing nodes, meshes or scenes");
if ((doc.nodes.length ?? 0) > 512 || (doc.meshes.length ?? 0) > 128 || (doc.accessors?.length ?? 0) > 2048 || (doc.bufferViews?.length ?? 0) > 2048 || (doc.materials?.length ?? 0) > 64 || (doc.animations?.length ?? 0) > 32 || (doc.skins?.length ?? 0) > 8) fail("model structure exceeds bounded limits");
if (doc.buffers[0].byteLength <= 0 || doc.buffers[0].byteLength > binLength) fail("buffer declaration exceeds BIN chunk");
if ((doc.extensionsRequired?.length ?? 0) !== 0) fail("unexpected required extension");
const specularMetadata = (doc.materials ?? []).map((material, index) => ({
  index,
  extension: material.extensions?.KHR_materials_specular ?? null,
}));
if ((doc.extensionsUsed ?? []).includes("KHR_materials_specular")) {
  console.log("KHR_materials_specular material metadata: " + JSON.stringify(specularMetadata));
}

for (const [index, view] of (doc.bufferViews ?? []).entries()) {
  const offset = view.byteOffset ?? 0;
  if (view.buffer !== 0 || !Number.isInteger(offset) || !Number.isInteger(view.byteLength) || offset < 0 || view.byteLength <= 0 || offset + view.byteLength > doc.buffers[0].byteLength) fail("bufferView " + index + " is out of bounds");
  if (view.byteStride !== undefined && (!Number.isInteger(view.byteStride) || view.byteStride < 4 || view.byteStride > 252 || view.byteStride % 4 !== 0)) fail("bufferView " + index + " has invalid byteStride");
}

const componentBytes = {5120:1,5121:1,5122:2,5123:2,5125:4,5126:4};
const componentCounts = {SCALAR:1,VEC2:2,VEC3:3,VEC4:4,MAT2:4,MAT3:9,MAT4:16};
function validateViewRange(viewIndex, offset, count, elementBytes, label, stride = elementBytes) {
  const view = doc.bufferViews?.[viewIndex];
  if (!view || !Number.isInteger(offset) || offset < 0 || !Number.isInteger(count) || count < 1 || stride < elementBytes) fail(label + " has invalid buffer metadata");
  const end = offset + (count - 1) * stride + elementBytes;
  if (end > view.byteLength) fail(label + " exceeds its bufferView");
  return {view, absoluteStart: binStart + (view.byteOffset ?? 0) + offset};
}
for (const [index, accessor] of (doc.accessors ?? []).entries()) {
  const size = componentBytes[accessor.componentType];
  const components = componentCounts[accessor.type];
  if (!size || !components || !Number.isInteger(accessor.count) || accessor.count < 1 || accessor.count > 1_000_000) fail("accessor " + index + " has unsupported metadata");
  const elementBytes = size * components;
  if (accessor.bufferView !== undefined) {
    const view = doc.bufferViews?.[accessor.bufferView];
    if (!view) fail("accessor " + index + " references a missing bufferView");
    const offset = accessor.byteOffset ?? 0;
    const stride = view.byteStride ?? elementBytes;
    validateViewRange(accessor.bufferView, offset, accessor.count, elementBytes, "accessor " + index, stride);
    if (offset % size !== 0) fail("accessor " + index + " is misaligned");
  }
  if (accessor.sparse) {
    const sparse = accessor.sparse;
    if (!Number.isInteger(sparse.count) || sparse.count < 1 || sparse.count > accessor.count) fail("accessor " + index + " has invalid sparse count");
    const indexSize = componentBytes[sparse.indices?.componentType];
    if (![1,2,4].includes(indexSize) || ![5121,5123,5125].includes(sparse.indices.componentType)) fail("accessor " + index + " has invalid sparse index type");
    const indexRange = validateViewRange(sparse.indices.bufferView, sparse.indices.byteOffset ?? 0, sparse.count, indexSize, "accessor " + index + " sparse indices");
    const valueRange = validateViewRange(sparse.values.bufferView, sparse.values.byteOffset ?? 0, sparse.count, elementBytes, "accessor " + index + " sparse values");
    const indexStride = indexRange.view.byteStride ?? indexSize;
    let previous = -1;
    for (let i = 0; i < sparse.count; i++) {
      const offset = indexRange.absoluteStart + i * indexStride;
      const value = indexSize === 1 ? bytes.readUInt8(offset) : indexSize === 2 ? bytes.readUInt16LE(offset) : bytes.readUInt32LE(offset);
      if (value >= accessor.count || value <= previous) fail("accessor " + index + " sparse indices are not strictly increasing or exceed count");
      previous = value;
    }
    if (valueRange.absoluteStart % size !== 0) fail("accessor " + index + " sparse values are misaligned");
  } else if (accessor.bufferView === undefined) {
    fail("accessor " + index + " has neither a base bufferView nor sparse values");
  }
}

for (const [index, image] of (doc.images ?? []).entries()) {
  if (image.uri || !Number.isInteger(image.bufferView) || !doc.bufferViews?.[image.bufferView] || !["image/png","image/jpeg"].includes(image.mimeType)) fail("image " + index + " is not an embedded PNG/JPEG");
}
for (const [index, texture] of (doc.textures ?? []).entries()) {
  if (!Number.isInteger(texture.source) || !doc.images?.[texture.source]) fail("texture " + index + " has an invalid image source");
}
for (const [index, node] of (doc.nodes ?? []).entries()) {
  if (node.mesh !== undefined && !doc.meshes[node.mesh]) fail("node " + index + " has an invalid mesh index");
  if (node.skin !== undefined && !doc.skins?.[node.skin]) fail("node " + index + " has an invalid skin index");
  for (const child of node.children ?? []) if (!doc.nodes[child]) fail("node " + index + " has an invalid child");
}
for (const [index, skin] of (doc.skins ?? []).entries()) {
  if (!Array.isArray(skin.joints) || skin.joints.length < 1 || skin.joints.length > 256) fail("skin " + index + " has invalid joints");
  for (const joint of skin.joints) if (!doc.nodes[joint]) fail("skin " + index + " references an invalid joint");
  if (skin.inverseBindMatrices !== undefined) {
    const accessor = doc.accessors[skin.inverseBindMatrices];
    if (!accessor || accessor.type !== "MAT4" || accessor.count !== skin.joints.length) fail("skin " + index + " inverse bind matrices do not match its joints");
  }
}

let triangles = 0;
for (const [meshIndex, mesh] of doc.meshes.entries()) {
  if (!Array.isArray(mesh.primitives) || mesh.primitives.length < 1) fail("mesh " + meshIndex + " has no primitives");
  for (const [primitiveIndex, primitive] of mesh.primitives.entries()) {
    if ((primitive.mode ?? 4) !== 4 || primitive.attributes?.POSITION === undefined || primitive.attributes?.NORMAL === undefined || primitive.indices === undefined) fail("mesh " + meshIndex + " primitive " + primitiveIndex + " is unsupported");
    const position = doc.accessors[primitive.attributes.POSITION];
    const normal = doc.accessors[primitive.attributes.NORMAL];
    const indices = doc.accessors[primitive.indices];
    if (!position || position.type !== "VEC3" || !normal || normal.count !== position.count || !indices || indices.type !== "SCALAR") fail("mesh " + meshIndex + " primitive " + primitiveIndex + " has invalid geometry accessors");
    triangles += Math.floor(indices.count / 3);
    if (runtime) {
      for (const required of ["TEXCOORD_0","JOINTS_0","WEIGHTS_0"]) if (primitive.attributes[required] === undefined) fail("runtime primitive missing " + required);
      const joints = doc.accessors[primitive.attributes.JOINTS_0];
      const weights = doc.accessors[primitive.attributes.WEIGHTS_0];
      if (!joints || joints.count !== position.count || ![5121,5123].includes(joints.componentType) || joints.type !== "VEC4") fail("invalid JOINTS_0 accessor");
      if (!weights || weights.count !== position.count || weights.type !== "VEC4" || ![5121,5123,5126].includes(weights.componentType)) fail("invalid WEIGHTS_0 accessor");
      if (!Array.isArray(primitive.targets) || primitive.targets.length !== 8) fail("runtime primitive must contain eight morph targets");
      for (const target of primitive.targets) for (const [semantic, accessorIndex] of Object.entries(target)) {
        const targetAccessor = doc.accessors[accessorIndex];
        if (!targetAccessor || targetAccessor.count !== position.count || !["POSITION","NORMAL","TANGENT"].includes(semantic)) fail("invalid morph target " + semantic);
      }
    }
  }
}
for (const material of doc.materials ?? []) {
  const pbr = material.pbrMetallicRoughness;
  for (const textureInfo of [pbr?.baseColorTexture, pbr?.metallicRoughnessTexture, material.normalTexture, material.occlusionTexture, material.emissiveTexture]) {
    if (textureInfo && !doc.textures?.[textureInfo.index]) fail("material references an invalid texture");
  }
  const specular = material.extensions?.KHR_materials_specular;
  if (specular) {
    if (specular.specularFactor !== undefined &&
        (!Number.isFinite(specular.specularFactor) || specular.specularFactor < 0 || specular.specularFactor > 1)) fail("material specularFactor is outside 0..1");
    if (specular.specularColorFactor !== undefined &&
        (!Array.isArray(specular.specularColorFactor) || specular.specularColorFactor.length !== 3 ||
         specular.specularColorFactor.some((value) => !Number.isFinite(value) || value < 0 || value > 1))) fail("material specularColorFactor is outside 0..1");
  }
}
for (const [index, animation] of (doc.animations ?? []).entries()) {
  if (!Array.isArray(animation.samplers) || !Array.isArray(animation.channels) || animation.channels.length < 1) fail("animation " + index + " has no channels");
  for (const sampler of animation.samplers) {
    const input = doc.accessors[sampler.input];
    const output = doc.accessors[sampler.output];
    if (!input || input.type !== "SCALAR" || !output) fail("animation " + index + " has invalid sampler accessors");
  }
  for (const channel of animation.channels) if (!animation.samplers[channel.sampler] || !doc.nodes[channel.target?.node]) fail("animation " + index + " has an invalid channel");
}

if (runtime) {
  if ((doc.images?.length ?? 0) !== 3) fail("runtime GLB must embed three PBR images");
  if ((doc.skins?.length ?? 0) !== 1 || doc.skins[0].joints.length !== 28) fail("runtime GLB must contain one 28-joint skin");
  const requiredAnimations = ["Idle","Walk","Tail_Wag","Ear_Twitch","Blink","Mouth_Open","Sit","Sleep"];
  const actualAnimations = new Set(doc.animations.map((animation) => animation.name));
  for (const name of requiredAnimations) if (!actualAnimations.has(name)) fail("runtime animation missing: " + name);
  const expected = basename(file).includes("lod0") ? [120000,150000] : basename(file).includes("lod1") ? [40000,60000] : null;
  if (expected && (triangles < expected[0] || triangles > expected[1])) fail("triangle count " + triangles + " outside " + expected[0] + ".." + expected[1]);
}

const viewer = readFileSync(resolve("assets/3d/viewer.js"), "utf8");
const html = readFileSync(resolve("assets/3d/index.html"), "utf8");
const babylonSource = readFileSync(resolve("tools/babylon-viewer/src/viewer.js"), "utf8");
const babylonHtml = readFileSync(resolve("assets/3d/babylon-preview.html"), "utf8");
const containsNonLocalUrl = (source) =>
  [...source.matchAll(/https?:\/\/([^"'\x60\s/?:#)]+)/gi)]
    .some((match) => match[1].toLowerCase() !== "desktop-pet-avatars.local");
const runtimeSource = readFileSync(resolve("tools/babylon-viewer/src/desktop-pet-runtime.js"), "utf8");
const runtimeHtml = readFileSync(resolve("assets/3d/desktop-pet-runtime.html"), "utf8");
if ([viewer, html, babylonSource, babylonHtml, runtimeSource, runtimeHtml].some(containsNonLocalUrl))
  fail("a local preview references a non-local URL");
for (const marker of ["MAX_TEXTURE_SIZE","MAX_VERTEX_ATTRIBS","drawCalls","triangleCount","webglcontextlost"]) if (!viewer.includes(marker)) fail("missing legacy WebGL diagnostics marker: " + marker);
if (!html.includes('id="diagnostics"')) fail("missing legacy diagnostics overlay");
if (!babylonHtml.includes('src="./babylon-viewer.bundle.js"') || !babylonHtml.includes('id="viewport"')) fail("Babylon preview is missing its local bundle or canvas");
if (!babylonSource.includes("LoadAssetContainerAsync") || !babylonSource.includes("morphTargetManager") || !babylonSource.includes("animationGroups")) fail("Babylon proof of concept is missing GLB, morph or animation handling");
const bundlePath = resolve("assets/3d/babylon-viewer.bundle.js");
const bundleBytes = statSync(bundlePath).size;
if (bundleBytes < 100000 || bundleBytes > 12 * 1024 * 1024) fail("Babylon local bundle size is outside 100 KB..12 MiB");
console.log("GLB OK: " + bytes.length + " bytes, " + triangles.toLocaleString() + " triangles, " + doc.nodes.length + " nodes, " + doc.meshes.length + " meshes, " + (doc.skins?.length ?? 0) + " skins, " + (doc.images?.length ?? 0) + " images, " + doc.animations.length + " animations.");
