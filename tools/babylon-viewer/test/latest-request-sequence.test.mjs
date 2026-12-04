import assert from "node:assert/strict";
import test from "node:test";
import { createLatestRequestSequence } from "../src/latest-request-sequence.js";

test("a newer model request invalidates an older in-flight request", () => {
  const requests = createLatestRequestSequence();
  const first = requests.begin();
  const second = requests.begin();

  assert.equal(requests.isCurrent(first), false);
  assert.equal(requests.isCurrent(second), true);
});

test("same-model selection can invalidate an in-flight LOD request", () => {
  const requests = createLatestRequestSequence();
  const pendingLod = requests.begin();

  requests.invalidate();

  assert.equal(requests.isCurrent(pendingLod), false);
});

test("renderer disposal invalidates every pending model request", () => {
  const requests = createLatestRequestSequence();
  const pending = requests.begin();

  requests.invalidate();

  assert.equal(requests.isCurrent(pending), false);
});

test("only safe integer request tokens can be current", () => {
  const requests = createLatestRequestSequence();
  const current = requests.begin();

  assert.equal(requests.isCurrent(current), true);
  assert.equal(requests.isCurrent(Number.NaN), false);
  assert.equal(requests.isCurrent(current + 0.5), false);
});
