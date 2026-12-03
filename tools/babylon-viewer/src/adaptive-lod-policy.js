export const ADAPTIVE_LOD_POLICY = Object.freeze({
  lowFpsThreshold: 24,
  highFpsThreshold: 50,
  lowSamplesToDowngrade: 3,
  highSamplesToUpgrade: 8,
  sampleIntervalMs: 5000,
  cooldownMs: 30000,
});

export function createAdaptiveLodState() {
  return {
    lowFpsSamples: 0,
    highFpsSamples: 0,
    lastSwitchAtMs: Number.NEGATIVE_INFINITY,
  };
}

function resetSamples(state) {
  state.lowFpsSamples = 0;
  state.highFpsSamples = 0;
}

export function evaluateAdaptiveLod(state, currentLod, fps, nowMs, enabled = true) {
  if (!state || typeof state !== "object") return null;

  if (
    !enabled ||
    (currentLod !== "lod0" && currentLod !== "lod1") ||
    !Number.isFinite(fps) ||
    fps <= 0 ||
    !Number.isFinite(nowMs)
  ) {
    resetSamples(state);
    return null;
  }

  if (nowMs - state.lastSwitchAtMs < ADAPTIVE_LOD_POLICY.cooldownMs) {
    resetSamples(state);
    return null;
  }

  if (currentLod === "lod0" && fps < ADAPTIVE_LOD_POLICY.lowFpsThreshold) {
    state.lowFpsSamples += 1;
    state.highFpsSamples = 0;
  } else if (currentLod === "lod1" && fps >= ADAPTIVE_LOD_POLICY.highFpsThreshold) {
    state.highFpsSamples += 1;
    state.lowFpsSamples = 0;
  } else {
    resetSamples(state);
  }

  if (currentLod === "lod0" && state.lowFpsSamples >= ADAPTIVE_LOD_POLICY.lowSamplesToDowngrade) {
    resetSamples(state);
    state.lastSwitchAtMs = nowMs;
    return "lod1";
  }

  if (currentLod === "lod1" && state.highFpsSamples >= ADAPTIVE_LOD_POLICY.highSamplesToUpgrade) {
    resetSamples(state);
    state.lastSwitchAtMs = nowMs;
    return "lod0";
  }

  return null;
}
