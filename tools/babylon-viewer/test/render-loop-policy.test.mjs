import assert from "node:assert/strict";
import test from "node:test";
import { shouldRunRenderLoop } from "../src/render-loop-policy.js";

test("render loop runs only when host and document are active", () => {
  assert.equal(shouldRunRenderLoop({
    disposed: false,
    hostActive: true,
    pageVisible: true,
    webglContextLost: false,
  }), true);
});

test("hidden host stops rendering even when the page is visible", () => {
  assert.equal(shouldRunRenderLoop({
    hostActive: false,
    pageVisible: true,
  }), false);
});

test("hidden document stops rendering even when the host is active", () => {
  assert.equal(shouldRunRenderLoop({
    hostActive: true,
    pageVisible: false,
  }), false);
});

test("lost WebGL context stops rendering", () => {
  assert.equal(shouldRunRenderLoop({
    hostActive: true,
    pageVisible: true,
    webglContextLost: true,
  }), false);
});

test("disposed runtime never restarts rendering", () => {
  assert.equal(shouldRunRenderLoop({
    disposed: true,
    hostActive: true,
    pageVisible: true,
  }), false);
});

test("missing activity signals default to stopped", () => {
  assert.equal(shouldRunRenderLoop(), false);
});
