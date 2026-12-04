import assert from "node:assert/strict";
import test from "node:test";
import { collectRuntimeDiagnostics } from "../src/runtime-diagnostics.js";

test("runtime diagnostics report model workload and WebGL capability limits", () => {
  const result = collectRuntimeDiagnostics({
    engine: {
      getFps: () => 59.5,
      getHardwareScalingLevel: () => 1,
      webGLVersion: 2,
      getCaps: () => ({
        maxTextureSize: 8192,
        maxCubemapTextureSize: 4096,
        maxRenderTextureSize: 4096,
        maxVertexAttribs: 16,
        maxVaryingVectors: 30,
        maxTexturesImageUnits: 16,
        maxCombinedTexturesImageUnits: 32,
        maxSamples: 4,
      }),
    },
    scene: { getActiveMeshes: () => ({ length: 2 }) },
    container: {
      meshes: [
        { getTotalVertices: () => 3, getTotalIndices: () => 3, morphTargetManager: { numTargets: 2 } },
        { getTotalVertices: () => 4, getTotalIndices: () => 6, morphTargetManager: { numTargets: 1 } },
      ],
      materials: [{}, {}],
      textures: [{}],
      skeletons: [{ bones: [{}, {}] }, { bones: [{}] }],
      animationGroups: [{ name: "Idle" }],
    },
    currentLod: "imported",
    cameraAlpha: 1.2,
    modelLoadMs: 240,
    runtimeStartedAt: 100,
    now: 1_100,
    hostActive: true,
    pageVisible: true,
    renderActive: true,
    webglContextLost: false,
    autoLodEnabled: false,
    adaptiveLodSwitchPending: false,
    memory: { usedJSHeapSize: 12_345 },
  });

  assert.equal(result.fps, 59.5);
  assert.equal(result.webglVersion, 2);
  assert.equal(result.runtimeUptimeMs, 1_000);
  assert.equal(result.meshCount, 2);
  assert.equal(result.activeMeshCount, 2);
  assert.equal(result.materialCount, 2);
  assert.equal(result.textureCount, 1);
  assert.equal(result.skinCount, 2);
  assert.equal(result.jointCount, 3);
  assert.equal(result.morphTargetCount, 3);
  assert.equal(result.hasAnimations, true);
  assert.equal(result.hasSkin, true);
  assert.equal(result.hasMorphTargets, true);
  assert.equal(result.isStaticModel, false);
  assert.deepEqual(result.animations, ["Idle"]);
  assert.equal(result.totalVertices, 7);
  assert.equal(result.triangleCount, 3);
  assert.equal(result.maxTextureSize, 8192);
  assert.equal(result.maxSamples, 4);
  assert.equal(result.jsHeapUsedBytes, 12_345);
});

test("runtime diagnostics represent unavailable browser metrics as null", () => {
  const result = collectRuntimeDiagnostics({
    engine: { getCaps: () => ({}) },
    container: {},
    now: 100,
    runtimeStartedAt: 200,
  });

  assert.equal(result.fps, 0);
  assert.equal(result.runtimeUptimeMs, 0);
  assert.equal(result.webglVersion, null);
  assert.equal(result.maxTextureSize, null);
  assert.equal(result.jsHeapUsedBytes, null);
  assert.equal(result.activeMeshCount, null);
  assert.equal(result.meshCount, 0);
  assert.equal(result.skinCount, 0);
  assert.equal(result.jointCount, 0);
  assert.equal(result.morphTargetCount, 0);
  assert.equal(result.hasAnimations, false);
  assert.equal(result.hasSkin, false);
  assert.equal(result.hasMorphTargets, false);
  assert.equal(result.isStaticModel, true);
  assert.equal(result.triangleCount, 0);
});

test("runtime diagnostics count a shared MorphTargetManager only once", () => {
  const sharedMorphManager = { numTargets: 4 };
  const result = collectRuntimeDiagnostics({
    container: {
      meshes: [
        { morphTargetManager: sharedMorphManager, getTotalVertices: () => 0, getTotalIndices: () => 0 },
        { morphTargetManager: sharedMorphManager, getTotalVertices: () => 0, getTotalIndices: () => 0 },
      ],
      skeletons: [{ bones: [{}, {}] }],
      animationGroups: [{ name: "Idle" }, { name: "" }, { name: 7 }],
    },
  });

  assert.equal(result.morphTargetCount, 4);
  assert.equal(result.hasMorphTargets, true);
  assert.equal(result.jointCount, 2);
  assert.deepEqual(result.animations, ["Idle"]);
});

test("runtime diagnostics normalize invalid capability counts", () => {
  const result = collectRuntimeDiagnostics({
    container: {
      meshes: [
        { morphTargetManager: { numTargets: Number.NaN }, getTotalVertices: () => 0, getTotalIndices: () => 0 },
        { morphTargetManager: { numTargets: -2 }, getTotalVertices: () => 0, getTotalIndices: () => 0 },
      ],
      skeletons: [{ bones: { length: Number.POSITIVE_INFINITY } }],
      animationGroups: [{ name: null }],
    },
  });

  assert.equal(result.morphTargetCount, 0);
  assert.equal(result.hasMorphTargets, false);
  assert.equal(result.jointCount, 0);
  assert.equal(result.hasAnimations, false);
  assert.equal(result.isStaticModel, true);
});
