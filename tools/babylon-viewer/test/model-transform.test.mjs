import assert from "node:assert/strict";
import test from "node:test";
import {
  DEFAULT_MODEL_TRANSFORM,
  normalizeModelTransform,
  parseModelTransformJson,
  resolveModelTransformPivot,
  shouldApplyModelTransformRevision,
  resolveModelTransformPosition,
} from "../src/model-transform.js";

test("identity transform leaves the model center unchanged", () => {
  assert.deepEqual(
    resolveModelTransformPosition({ x: 2, y: 3, z: 4 }, 5, DEFAULT_MODEL_TRANSFORM),
    { x: 2, y: 3, z: 4 },
  );
});

test("offsets are normalized by the largest model bounding-box dimension", () => {
  const transform = normalizeModelTransform({
    scale: 1.5,
    offsetX: 0.5,
    offsetY: -0.25,
    offsetZ: 1,
    rotationYDegrees: 90,
  });
  assert.deepEqual(
    resolveModelTransformPosition({ x: 1, y: 2, z: 3 }, 4, transform),
    { x: 3, y: 1, z: 7 },
  );
  assert.equal(transform.scale, 1.5);
  assert.equal(transform.rotationYDegrees, 90);
});

test("rejects non-finite and out-of-range transform values", () => {
  assert.throws(() => normalizeModelTransform({ ...DEFAULT_MODEL_TRANSFORM, scale: Number.NaN }));
  assert.throws(() => normalizeModelTransform({ ...DEFAULT_MODEL_TRANSFORM, scale: 0 }));
  assert.throws(() => normalizeModelTransform({ ...DEFAULT_MODEL_TRANSFORM, offsetZ: 2.01 }));
  assert.throws(() => normalizeModelTransform({ ...DEFAULT_MODEL_TRANSFORM, rotationYDegrees: 181 }));
});

test("rejects invalid model bounds before applying normalized offsets", () => {
  assert.throws(() => resolveModelTransformPosition({ x: 0, y: 0, z: 0 }, 0, DEFAULT_MODEL_TRANSFORM));
  assert.throws(() => resolveModelTransformPosition({ x: Number.NaN, y: 0, z: 0 }, 1, DEFAULT_MODEL_TRANSFORM));
});

test("centered pivot cancels the model bounds center before user transforms", () => {
  const center = { x: 1.25, y: -2, z: 3.5 };
  const pivot = resolveModelTransformPivot(center);
  assert.deepEqual(
    { x: center.x + pivot.x, y: center.y + pivot.y, z: center.z + pivot.z },
    { x: 0, y: 0, z: 0 },
  );
});

test("invalid or missing persisted transform JSON safely falls back to identity", () => {
  assert.deepEqual(parseModelTransformJson(null), DEFAULT_MODEL_TRANSFORM);
  assert.deepEqual(parseModelTransformJson("{not-json"), DEFAULT_MODEL_TRANSFORM);
  assert.deepEqual(
    parseModelTransformJson(JSON.stringify({ ...DEFAULT_MODEL_TRANSFORM, scale: 1.5 })),
    { ...DEFAULT_MODEL_TRANSFORM, scale: 1.5 },
  );
});

test("older transform revisions are ignored while current and newer revisions are accepted", () => {
  assert.equal(shouldApplyModelTransformRevision(4, 3), false);
  assert.equal(shouldApplyModelTransformRevision(4, 4), true);
  assert.equal(shouldApplyModelTransformRevision(4, 5), true);
  assert.equal(shouldApplyModelTransformRevision(4, undefined), true);
});
