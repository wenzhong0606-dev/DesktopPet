import { build } from "esbuild";
import { copyFileSync, existsSync, mkdirSync } from "node:fs";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const root = dirname(fileURLToPath(import.meta.url));
const output = resolve(root, "../../assets/3d/babylon-viewer.bundle.js");
mkdirSync(dirname(output), { recursive: true });

await build({
  entryPoints: [resolve(root, "src/viewer.js")],
  outfile: output,
  bundle: true,
  minify: true,
  format: "iife",
  platform: "browser",
  target: ["es2020"],
  legalComments: "inline",
  sourcemap: false,
  treeShaking: true,
});

const licenses = [
  ["@babylonjs/core", "BabylonJS-core"],
  ["@babylonjs/loaders", "BabylonJS-loaders"],
  ["esbuild", "esbuild"],
];
const licenseDirectory = resolve(root, "../../assets/3d/licenses");
mkdirSync(licenseDirectory, { recursive: true });
for (const [packageName, label] of licenses) {
  const packageDirectory = resolve(root, "node_modules", packageName);
  const candidates = ["LICENSE", "LICENSE.md", "LICENSE.txt", "NOTICE"];
  const license = candidates.map((name) => resolve(packageDirectory, name)).find(existsSync);
  if (license) copyFileSync(license, resolve(licenseDirectory, label + "-" + license.split(/[\\/]/).pop()));
}

console.log("Babylon viewer bundle created: " + output);
