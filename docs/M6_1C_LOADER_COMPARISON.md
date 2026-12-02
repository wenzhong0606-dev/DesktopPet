# M6-1C glTF loader comparison

## Decision scope

M6-1B is accepted as a local Windows preview of the bundled Bichon GLB. That does not make the current renderer a general-purpose glTF viewer. M6-1C compares whether the constrained renderer remains suitable or whether a full loader should be bundled locally.

## Current renderer baseline

| Area | Current WebGL2 subset |
|---|---|
| Runtime dependencies | No third-party JavaScript runtime dependency |
| Runtime network | None; GLB and viewer are served from the local WebView2 virtual host |
| Geometry | Indexed triangle primitives with POSITION and NORMAL |
| Node transforms | Translation, rotation and scale |
| Materials | Base-color factor and simple directional lighting |
| Animation | First animation only; LINEAR translation/rotation/scale channels |
| Not supported | Images/textures, full metallic-roughness PBR, skins, morph targets, sparse accessors, non-triangle primitives, non-LINEAR interpolation and required extensions |
| Sample asset | 14,436-byte self-contained GLB; 16 nodes, 6 meshes, 1 animation |

## Candidate: Babylon.js glTF Loader

Candidate packages: pinned `@babylonjs/core` and `@babylonjs/loaders`, bundled into local static assets during development/build. This is an evaluation candidate, not an approved runtime dependency.

Required verification before adoption:

1. Record exact package versions, source registry/mirror, package integrity hashes and license notices.
2. Make the build reproducible from a mainland-accessible registry mirror or a retained package cache; do not require a foreign website during end-user runtime.
3. Bundle every required JavaScript asset into the application; prohibit CDN, remote model URLs, runtime package downloads and external fonts.
4. Load a representative GLB fixture that exercises textures, PBR materials, a skinned mesh, morph targets and more than one animation where supported.
5. Verify offline startup after disabling network access.
6. Measure bundled compressed/uncompressed bytes, cold-start time, steady-state FPS, frame submission time, draw calls, triangles and process working set on the same Windows device used for the current renderer.
7. Record unsupported extensions and fallback behavior explicitly; “full loader” must not be treated as support for every glTF extension.

## Measurement protocol

- Use the same GLB fixture, preview-window size, WebView2 Runtime, Windows power mode and display scale for both renderers.
- Warm up for 30 seconds, then record a 5-minute run.
- Capture the local diagnostics overlay at idle and during animation.
- Record average observed FPS, lowest sustained 10-second FPS, average frame submission time, draw calls, triangle count, application working set and bundle size.
- Repeat after a cold application restart.
- Verify that no network request is made by either preview path.

The current diagnostics report JavaScript-side render submission duration, not GPU execution time. It is a comparative signal only; GPU timing requires a separately validated timer-query path and must not be inferred from this number.

## Provisional decision

Keep the accepted lightweight renderer as the default while the comparison is conducted. Do not add Babylon.js to the production application until the package provenance, local bundling, offline operation, feature coverage and real integrated-GPU measurements are recorded. The production transparent PNG desktop-pet window remains unchanged.

## 2026-12-02 — User runtime asset compatibility audit

The user supplied two final runtime GLBs in the conversation. They are not yet committed to this repository; the only model currently under `assets/3d/` remains the 14,436-byte procedural M6-1B sample.

Independent inspection of the supplied files found:

| Field | LOD0 | LOD1 |
|---|---:|---:|
| File size | 17,185,168 bytes (16.39 MiB) | 11,832,936 bytes (11.28 MiB) |
| Triangles | 134,992 | 49,996 |
| Nodes | 30 | 30 |
| Meshes | 1 | 1 |
| Materials | 1 | 1 |
| Embedded PNG images | 3 | 3 |
| Skins / joints | 1 / 28 | 1 / 28 |
| Morph targets | 8 | 8 |
| Animations | 8 | 8 |
| Accessors | 267 | 267 |
| Buffer views | 286 | 286 |
| Required extensions | none | none |

The three PNG images are embedded through GLB bufferViews; there are no external image or buffer URIs. The mesh includes POSITION, NORMAL, TEXCOORD_0, JOINTS_0 and WEIGHTS_0 attributes, one MAT4 inverse-bind accessor, and eight morph targets. The eight clips are Idle, Walk, Tail_Wag, Ear_Twitch, Blink, Mouth_Open, Sit and Sleep.

### Compatibility findings

1. The 20 MiB file-size cap and 4 MiB JSON cap in the current `GlbAssetInspector` are sufficient for both files.
2. The current inspector rejects all GLB images, so it rejects both runtime files even though their PNGs are embedded.
3. The current inspector limits accessors and bufferViews to 256; both supplied files contain 267 accessors and 286 bufferViews. If these assets are admitted, the bounded limits must be raised deliberately (provisional ceiling: 512 each) and every referenced range must continue to be validated.
4. The current `viewer.js` rejects any image array and its accessor reader does not support MAT4. More importantly, the subset renderer does not implement glTF skins, JOINTS_0/WEIGHTS_0 or morph targets. Raising limits alone will not make it a valid renderer for these assets.
5. `MainWindow.xaml` still renders `PetImage`/the vector fallback. `ThreeDPreviewWindow` is isolated and loads the procedural sample. No production 3D replacement has been made.

### Loader candidate decision

Select Babylon.js as the preferred M6-1C-B proof-of-concept loader, not yet as an approved production dependency. The current npm package pages list `@babylonjs/core` and `@babylonjs/loaders` version 9.38.1 under Apache-2.0. The Babylon package documentation recommends the ES-module packages and the loaders package documents registering the glTF loader with `@babylonjs/loaders/glTF`.

Candidate pins for the isolated proof of concept:
- `@babylonjs/core@9.38.1`
- `@babylonjs/loaders@9.38.1`

Build-time package acquisition should first be tested against `https://registry.npmmirror.com` for mainland reproducibility. The runtime must serve only locally bundled JS and local GLB resources; no CDN, remote fonts, runtime package download or remote model URL is allowed.

References:
- https://www.npmjs.com/package/@babylonjs/core
- https://www.npmjs.com/package/@babylonjs/loaders
- https://doc.babylonjs.com/setup/frameworkPackages/npmSupport/
- https://github.com/cnpm/cnpmcore

### Production adoption gates

Do not replace the accepted lightweight preview or the production PNG window yet. Before approving Babylon.js for production, the isolated proof of concept must:
- pin both packages and commit a lockfile with package integrity hashes and Apache-2.0 notices;
- produce a local bundle and record its compressed/uncompressed size;
- load both supplied runtime GLBs, including embedded PBR textures, the 28-joint skin, all eight morph targets and all eight animation clips;
- expose deterministic animation selection and morph-weight control without relying on hard-coded node-array indices;
- pass offline startup with network access disabled;
- release animation loops, WebGL resources and event handlers on window close/model switch;
- record real-device FPS, frame submission time, draw calls, triangles and working set on the same Windows machine used for the current preview.

No package was installed, no runtime code was changed, and no production window was modified as part of this audit. The next implementation slice is the isolated Babylon.js loader proof of concept; production integration remains gated on its results and on adding the two binary GLBs to the repository's local assets.

