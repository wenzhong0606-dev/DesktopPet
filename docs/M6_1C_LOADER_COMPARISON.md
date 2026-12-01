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