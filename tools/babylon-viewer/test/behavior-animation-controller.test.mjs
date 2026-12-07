import test from "node:test";
import assert from "node:assert/strict";
import {
  createBehaviorAnimationController,
  resolveBehaviorAnimation,
} from "../src/behavior-animation-controller.js";

test("uses the exact clip mapped to the current semantic state", () => {
  assert.deepEqual(
    resolveBehaviorAnimation(
      "Greeting",
      {
        greetingAnimationGroup: "Wave",
        idleAnimationGroup: "Stand",
      },
      ["Stand", "Wave", "Run"],
    ),
    { name: "Wave", state: "Greeting", loop: false },
  );
});

test("falls back from an unmapped state to the mapped idle clip", () => {
  assert.deepEqual(
    resolveBehaviorAnimation(
      "Happy",
      { idleAnimationGroup: "Relaxed" },
      ["Relaxed", "Smile"],
    ),
    { name: "Relaxed", state: "Happy", loop: false },
  );
});

test("falls back from stale mappings to a named Idle group then the first group", () => {
  assert.deepEqual(
    resolveBehaviorAnimation(
      "Excited",
      {
        excitedAnimationGroup: "RemovedClip",
        idleAnimationGroup: "AlsoRemoved",
      },
      ["Greeting", "idle", "Happy"],
    ),
    { name: "idle", state: "Excited", loop: false },
  );
  assert.deepEqual(
    resolveBehaviorAnimation("Sleepy", {}, ["Wave", "Rest"]),
    { name: "Wave", state: "Sleepy", loop: true },
  );
});

test("keeps a model without animation groups static", () => {
  assert.equal(resolveBehaviorAnimation("Idle", {}, []), null);
});

test("loops only Idle and Sleepy states", () => {
  for (const state of ["Idle", "Sleepy"]) {
    assert.equal(resolveBehaviorAnimation(state, {}, ["Idle"]).loop, true);
  }
  for (const state of ["Greeting", "Happy", "Excited"]) {
    assert.equal(resolveBehaviorAnimation(state, {}, ["Idle"]).loop, false);
  }
});

test("stores the latest state while a model is loading and applies it to the replacement model", () => {
  const events = [];
  let groups = [
    {
      name: "OldIdle",
      start: (loop) => events.push(["start-old", loop]),
      stop: () => events.push(["stop-old"]),
    },
  ];
  const controller = createBehaviorAnimationController({
    getAnimationGroups: () => groups,
  });

  controller.setBehaviorState(
    "Idle",
    { idleAnimationGroup: "OldIdle" },
    1,
  );
  controller.onModelLoading();
  controller.setBehaviorState(
    "Greeting",
    { greetingAnimationGroup: "Wave" },
    2,
  );

  groups = [
    {
      name: "Wave",
      start: (loop) => events.push(["start-new-wave", loop]),
      stop: () => events.push(["stop-new-wave"]),
    },
    {
      name: "Rest",
      start: (loop) => events.push(["start-new-rest", loop]),
      stop: () => events.push(["stop-new-rest"]),
    },
  ];
  controller.onModelLoaded();

  assert.deepEqual(events, [
    ["start-old", true],
    ["stop-old"],
    ["start-new-wave", false],
  ]);
});

test("ignores stale revisions and restarts repeated transient interactions", () => {
  const events = [];
  const wave = {
    name: "Wave",
    start: (loop) => events.push(["start", loop]),
    stop: () => events.push(["stop"]),
  };
  const controller = createBehaviorAnimationController({
    getAnimationGroups: () => [wave],
  });

  assert.equal(
    controller.setBehaviorState("Greeting", { greetingAnimationGroup: "Wave" }, 4),
    true,
  );
  assert.equal(
    controller.setBehaviorState("Idle", { idleAnimationGroup: "Wave" }, 3),
    false,
  );
  assert.equal(
    controller.setBehaviorState("Greeting", { greetingAnimationGroup: "Wave" }, 5),
    true,
  );

  assert.deepEqual(events, [
    ["start", false],
    ["stop"],
    ["start", false],
  ]);
});

test("updates the live clip when the active avatar's Rig Profile is saved", () => {
  const events = [];
  const stand = {
    name: "Stand",
    start: (loop) => events.push(["start-stand", loop]),
    stop: () => events.push(["stop-stand"]),
  };
  const relaxed = {
    name: "Relaxed",
    start: (loop) => events.push(["start-relaxed", loop]),
    stop: () => events.push(["stop-relaxed"]),
  };
  const controller = createBehaviorAnimationController({
    getAnimationGroups: () => [stand, relaxed],
  });

  controller.setBehaviorState("Idle", { idleAnimationGroup: "Stand" }, 1);
  controller.setBehaviorState("Idle", { idleAnimationGroup: "Relaxed" }, 2);

  assert.deepEqual(events, [
    ["start-stand", true],
    ["stop-stand"],
    ["start-relaxed", true],
  ]);
});

test("restores the previous model's current state when replacement loading fails", () => {
  const events = [];
  const idle = {
    name: "Idle",
    start: (loop) => events.push(["start", loop]),
    stop: () => events.push(["stop"]),
  };
  const controller = createBehaviorAnimationController({
    getAnimationGroups: () => [idle],
  });

  controller.setBehaviorState("Sleepy", {}, 1);
  controller.onModelLoading();
  controller.onModelLoadFailed();

  assert.deepEqual(events, [
    ["start", true],
    ["stop"],
    ["start", true],
  ]);
});

test("disposal stops the active clip and rejects late behavior updates", () => {
  const events = [];
  const idle = {
    name: "Idle",
    start: (loop) => events.push(["start", loop]),
    stop: () => events.push(["stop"]),
  };
  const controller = createBehaviorAnimationController({
    getAnimationGroups: () => [idle],
  });

  controller.setBehaviorState("Idle", {}, 1);
  controller.dispose();

  assert.equal(controller.setBehaviorState("Happy", {}, 2), false);
  assert.deepEqual(events, [["start", true], ["stop"]]);
});
