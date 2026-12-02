# M6-1C-B Babylon.js local GLB proof of concept

## Scope

This slice upgrades only the experimental M6 3D preview window. It does not replace the production transparent desktop-pet image window.

## Runtime page

- Page: assets/3d/babylon-preview.html
- Bundle output: assets/3d/babylon-viewer.bundle.js
- Source: tools/babylon-viewer/src/viewer.js
- Build: tools/babylon-viewer/build.mjs
- Models: assets/3d/runtime/desktop_pet_runtime_lod0.glb and desktop_pet_runtime_lod1.glb

The WebView2 virtual host maps the assets/3d directory to desktop-pet.local. The preview page fetches the model through a same-origin relative path. The page Content Security Policy blocks remote scripts and connections. Before validation, CI performs an idempotent glTF-safe material normalization: out-of-range KHR_materials_specular scalar/color factors are clamped to the extension's 0..1 range. For the uploaded runtime assets this corrects specularColorFactor [2,2,2] to [1,1,1]; only the GLB JSON chunk is rewritten and the BIN chunk containing geometry, skinning, morph data and animation data is copied byte-for-byte.

## Controls

- LOD0 and LOD1 buttons load the two separately exported files.
- Animation buttons are generated from the animation groups found in the GLB; no array indices are hard-coded.
- Morph sliders are generated from each mesh's MorphTargetManager and target names.
- window.desktopPet3D exposes selectAnimation(name), setMorph(name, influence), setLod(lod), getDiagnostics() and dispose() for later host integration.
- The page disposes its asset container, scene, render loop, resize observer and engine on pagehide.

## Build and licensing

The exact package versions are pinned in tools/babylon-viewer/package.json. CI resolves them through the npmmirror registry, creates package-lock.json with integrity hashes on the first main-branch build, bundles with esbuild, and commits the generated local bundle and available license files. Runtime does not access npm or a CDN.

## Current limitations

- This is an isolated renderer proof, not the final transparent WPF desktop pet.
- The preview lighting is a neutral directional/hemispheric setup; final visual tuning requires viewing the actual model on the user's Windows device.
- FPS and triangle diagnostics are comparative indicators, not GPU timer measurements.
- Automatic distance-based LOD switching and clothing attachment are deferred.
