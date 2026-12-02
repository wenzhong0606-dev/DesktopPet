# M6-1C glTF loader comparison and runtime integration

## Decision

Keep the existing lightweight WebGL2 preview as a diagnostic baseline. Use Babylon.js as the isolated full glTF loader proof of concept. Do not replace the production PNG desktop-pet window until the proof of concept passes the model, offline, lifecycle and performance gates.

## Uploaded runtime assets

The user uploaded both binary assets directly to the existing main branch:

| Repository path | GitHub-reported bytes | Target triangles |
|---|---:|---:|
| assets/3d/runtime/desktop_pet_runtime_lod0.glb | 17,185,288 | 120,000–150,000 |
| assets/3d/runtime/desktop_pet_runtime_lod1.glb | 11,833,056 | 40,000–60,000 |

The names intentionally match the runtime loader configuration. The repository-reported sizes are each 120 bytes larger than the conversation attachment copies previously inspected. Therefore the CI validator must validate the exact repository copies; the earlier attachment inspection is not substituted for repository-byte validation.

## Current compatibility gap

The previous preview renderer supports only indexed triangles, basic node transforms and simple base-colour lighting. It rejects images, skins and morph targets. Its GLB inspector also capped accessors and bufferViews at 256, while the runtime assets contain 267 accessors and 286 bufferViews. Morph target accessors use standard glTF sparse accessors.

The new proof of concept uses Babylon.js GLTF loading, which is expected to cover the required embedded PNG textures, metallic-roughness PBR, skinning, sparse morph accessors, morph targets and animation groups. Actual support is not considered verified until the Windows CI and local WebView2 preview succeed.

## Dependency and offline policy

Pinned build dependencies:
- @babylonjs/core 9.38.1
- @babylonjs/loaders 9.38.1
- esbuild 0.25.5

The first CI build resolves packages through https://registry.npmmirror.com, generates and commits package-lock.json with integrity hashes, and commits the bundled JavaScript plus available package license files. Subsequent builds use npm ci. End-user runtime loads only the committed local bundle and local GLB files. No CDN, remote model URL, remote font or runtime package download is permitted.

The app project already copies assets recursively into its output directory, so the local bundle and both GLBs are included without adding a runtime download step.

## M6-1C-B isolated preview

The isolated Babylon preview is hosted by the existing WebView2 preview window. It loads LOD0 by default and exposes LOD switching, animation-group selection and named Morph Target sliders. The page exports a small window.desktopPet3D bridge for later host integration.

This remains a technical preview. MainWindow continues to use its existing image/vector presentation and is not changed in this slice.

## Acceptance gates

1. CI validates both repository GLBs, including their embedded image bufferViews, sparse accessors, 28-joint skin, eight morph targets, eight named animation clips and target triangle counts.
2. The local Babylon bundle builds reproducibly from the pinned package lock.
3. The bundle and preview page contain no external runtime resource URLs.
4. The C# GLB gate accepts embedded PNG/JPEG images while rejecting external image and buffer URIs.
5. Release build and all existing tests pass.
6. On the user's Windows machine, the preview window displays the actual model, switches both LODs, plays all eight animations and changes named morph influences without an empty or closing window.
7. Window close releases the WebView2 and Babylon rendering resources.

## Deferred work

Production transparent-window integration, automatic LOD policy, desktop interaction-to-animation mapping and modular clothing remain outside M6-1C-B. Do not remove the existing PNG/vector fallback until the integrated renderer has passed on the user's machine.
