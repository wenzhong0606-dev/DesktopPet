export function collectRuntimeDiagnostics({
  engine,
  scene,
  container,
  currentLod,
  cameraAlpha,
  modelLoadMs,
  runtimeStartedAt,
  now,
  hostActive,
  pageVisible,
  renderActive,
  webglContextLost,
  autoLodEnabled,
  adaptiveLodSwitchPending,
  memory,
}) {
  const meshes = container?.meshes ?? [];
  const skeletons = (container?.skeletons ?? []).filter((skeleton) => Array.isArray(skeleton?.bones));
  const asCount = (value) => Number.isSafeInteger(value) && value >= 0 ? value : 0;
  const morphTargetManagers = new Set(
    meshes.map((mesh) => mesh?.morphTargetManager).filter(Boolean),
  );
  const morphTargetCount = [...morphTargetManagers].reduce(
    (total, manager) => total + asCount(manager?.numTargets),
    0,
  );
  const animationNames = (container?.animationGroups ?? [])
    .map((group) => group?.name)
    .filter((name) => typeof name === "string" && name.length > 0);
  const skinCount = skeletons.length;
  const jointCount = skeletons.reduce((total, skeleton) => total + asCount(skeleton?.bones?.length), 0);
  const hasAnimations = animationNames.length > 0;
  const hasSkin = skinCount > 0;
  const hasMorphTargets = morphTargetCount > 0;
  const capabilities = engine?.getCaps?.() ?? {};
  const activeMeshes = scene?.getActiveMeshes?.();
  const finiteOrNull = (value) => Number.isFinite(value) ? value : null;

  return {
    lod: currentLod,
    cameraAlpha,
    fps: finiteOrNull(engine?.getFps?.()) ?? 0,
    hardwareScalingLevel: finiteOrNull(engine?.getHardwareScalingLevel?.()),
    webglVersion: finiteOrNull(engine?.webGLVersion),
    modelLoadMs: finiteOrNull(modelLoadMs),
    runtimeUptimeMs: Number.isFinite(now) && Number.isFinite(runtimeStartedAt)
      ? Math.max(0, Math.round(now - runtimeStartedAt))
      : null,
    hostActive,
    pageVisible,
    renderActive,
    webglContextLost,
    autoLodEnabled,
    adaptiveLodSwitchPending,
    jsHeapUsedBytes: finiteOrNull(memory?.usedJSHeapSize),
    meshCount: meshes.length,
    activeMeshCount: Number.isFinite(activeMeshes?.length) ? activeMeshes.length : null,
    skinCount,
    jointCount,
    morphTargetCount,
    hasAnimations,
    hasSkin,
    hasMorphTargets,
    isStaticModel: !hasAnimations && !hasSkin && !hasMorphTargets,
    materialCount: container?.materials?.length ?? 0,
    textureCount: container?.textures?.length ?? 0,
    totalVertices: meshes.reduce((total, mesh) => total + mesh.getTotalVertices(), 0),
    triangleCount: meshes.reduce((total, mesh) => total + Math.floor(mesh.getTotalIndices() / 3), 0),
    maxTextureSize: finiteOrNull(capabilities.maxTextureSize),
    maxCubemapTextureSize: finiteOrNull(capabilities.maxCubemapTextureSize),
    maxRenderTextureSize: finiteOrNull(capabilities.maxRenderTextureSize),
    maxVertexAttribs: finiteOrNull(capabilities.maxVertexAttribs),
    maxVaryingVectors: finiteOrNull(capabilities.maxVaryingVectors),
    maxTexturesImageUnits: finiteOrNull(capabilities.maxTexturesImageUnits),
    maxCombinedTexturesImageUnits: finiteOrNull(capabilities.maxCombinedTexturesImageUnits),
    maxSamples: finiteOrNull(capabilities.maxSamples),
    animations: animationNames,
  };
}
