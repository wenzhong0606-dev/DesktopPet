import assert from "node:assert/strict";
import test from "node:test";
import {
  ADAPTIVE_LOD_POLICY,
  createAdaptiveLodState,
  evaluateAdaptiveLod,
} from "../src/adaptive-lod-policy.js";

test("downgrades LOD0 only after three consecutive low-FPS samples", () => {
  const state = createAdaptiveLodState();
  assert.equal(evaluateAdaptiveLod(state, "lod0", 23, 0), null);
  assert.equal(evaluateAdaptiveLod(state, "lod0", 22, 5000), null);
  assert.equal(evaluateAdaptiveLod(state, "lod0", 21, 10000), "lod1");
  assert.equal(state.lowFpsSamples, 0);
});

test("a middle-band sample resets the low-FPS streak", () => {
  const state = createAdaptiveLodState();
  assert.equal(evaluateAdaptiveLod(state, "lod0", 20, 0), null);
  assert.equal(evaluateAdaptiveLod(state, "lod0", 35, 5000), null);
  assert.equal(evaluateAdaptiveLod(state, "lod0", 20, 10000), null);
  assert.equal(evaluateAdaptiveLod(state, "lod0", 20, 15000), null);
});

test("upgrades LOD1 only after eight consecutive high-FPS samples", () => {
  const state = createAdaptiveLodState();
  for (let sample = 0; sample < ADAPTIVE_LOD_POLICY.highSamplesToUpgrade - 1; sample += 1) {
    assert.equal(evaluateAdaptiveLod(state, "lod1", 55, sample * 5000), null);
  }
  assert.equal(evaluateAdaptiveLod(state, "lod1", 60, 35000), "lod0");
});

test("cooldown prevents immediate quality oscillation", () => {
  const state = createAdaptiveLodState();
  state.lastSwitchAtMs = 0;
  assert.equal(evaluateAdaptiveLod(state, "lod1", 60, ADAPTIVE_LOD_POLICY.cooldownMs - 1), null);
  assert.equal(state.highFpsSamples, 0);
  for (let sample = 0; sample < ADAPTIVE_LOD_POLICY.highSamplesToUpgrade; sample += 1) {
    const now = ADAPTIVE_LOD_POLICY.cooldownMs + sample * 5000;
    const result = evaluateAdaptiveLod(state, "lod1", 60, now);
    assert.equal(result, sample === ADAPTIVE_LOD_POLICY.highSamplesToUpgrade - 1 ? "lod0" : null);
  }
});

test("manual quality selection disables automatic changes", () => {
  const state = createAdaptiveLodState();
  for (let sample = 0; sample < 5; sample += 1) {
    assert.equal(evaluateAdaptiveLod(state, "lod0", 10, sample * 5000, false), null);
  }
  assert.equal(state.lowFpsSamples, 0);
});

test("invalid or unavailable FPS samples never trigger a switch", () => {
  const state = createAdaptiveLodState();
  assert.equal(evaluateAdaptiveLod(state, "lod0", 0, 0), null);
  assert.equal(evaluateAdaptiveLod(state, "lod0", Number.NaN, 5000), null);
  assert.equal(evaluateAdaptiveLod(state, "unknown", 60, 10000), null);
});
