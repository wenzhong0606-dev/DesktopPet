import { readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

const files = process.argv.slice(2);
if (files.length === 0) {
  console.error("Usage: node scripts/normalize-glb-specular.mjs <runtime.glb> [runtime.glb...]");
  process.exit(2);
}

for (const input of files) {
  const path = resolve(input);
  const bytes = readFileSync(path);
  const fail = (message) => { throw new Error(path + ": " + message); };
  if (bytes.length < 28 || bytes.readUInt32LE(0) !== 0x46546c67 ||
      bytes.readUInt32LE(4) !== 2 || bytes.readUInt32LE(8) !== bytes.length) fail("invalid GLB 2.0 header");

  const jsonLength = bytes.readUInt32LE(12);
  if (bytes.readUInt32LE(16) !== 0x4e4f534a || jsonLength < 2 ||
      20 + jsonLength + 8 > bytes.length) fail("invalid JSON chunk");
  const jsonStart = 20;
  const binHeader = jsonStart + jsonLength;
  if (bytes.readUInt32LE(binHeader + 4) !== 0x004e4942) fail("missing GLB BIN chunk");
  const binLength = bytes.readUInt32LE(binHeader);
  const binStart = binHeader + 8;
  if (binStart + binLength !== bytes.length) fail("invalid GLB BIN length");

  const document = JSON.parse(bytes.subarray(jsonStart, binHeader).toString("utf8").trim());
  if (document.asset?.version !== "2.0" || !Array.isArray(document.materials)) fail("unexpected glTF structure");

  let changedMaterials = 0;
  for (const material of document.materials) {
    const specular = material.extensions?.KHR_materials_specular;
    if (!specular) continue;
    let changed = false;

    if (specular.specularFactor !== undefined) {
      if (!Number.isFinite(specular.specularFactor)) fail("non-finite specularFactor");
      const normalized = Math.max(0, Math.min(1, specular.specularFactor));
      if (normalized !== specular.specularFactor) {
        specular.specularFactor = normalized;
        changed = true;
      }
    }

    if (specular.specularColorFactor !== undefined) {
      if (!Array.isArray(specular.specularColorFactor) || specular.specularColorFactor.length !== 3 ||
          specular.specularColorFactor.some((value) => !Number.isFinite(value))) fail("invalid specularColorFactor");
      const normalized = specular.specularColorFactor.map((value) => Math.max(0, Math.min(1, value)));
      if (normalized.some((value, index) => value !== specular.specularColorFactor[index])) {
        specular.specularColorFactor = normalized;
        changed = true;
      }
    }

    if (changed) changedMaterials += 1;
  }

  if (changedMaterials === 0) {
    console.log(path + ": material factors already within glTF range; no rewrite.");
    continue;
  }

  const jsonBytes = Buffer.from(JSON.stringify(document), "utf8");
  const paddedJsonLength = Math.ceil(jsonBytes.length / 4) * 4;
  const paddedJson = Buffer.alloc(paddedJsonLength, 0x20);
  jsonBytes.copy(paddedJson);

  const outputLength = 12 + 8 + paddedJsonLength + 8 + binLength;
  const output = Buffer.alloc(outputLength);
  output.writeUInt32LE(0x46546c67, 0);
  output.writeUInt32LE(2, 4);
  output.writeUInt32LE(outputLength, 8);
  output.writeUInt32LE(paddedJsonLength, 12);
  output.writeUInt32LE(0x4e4f534a, 16);
  paddedJson.copy(output, 20);
  output.writeUInt32LE(binLength, 20 + paddedJsonLength);
  output.writeUInt32LE(0x004e4942, 24 + paddedJsonLength);
  bytes.copy(output, 28 + paddedJsonLength, binStart, binStart + binLength);
  writeFileSync(path, output);
  console.log(path + ": normalized out-of-range KHR_materials_specular factors in " + changedMaterials + " material(s); geometry and BIN chunk preserved.");
}
