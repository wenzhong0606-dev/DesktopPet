import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import test from "node:test";
import { FreeCamera, NullEngine, Scene, SceneLoader, TransformNode, Vector3 } from "@babylonjs/core";
import "@babylonjs/loaders/glTF/index.js";
import {
  applyModelTransformToRoot,
  attachModelTransformRoot,
  disposeModelTransformRoot,
} from "../src/model-transform-node.js";
import { createBehaviorAnimationController } from "../src/behavior-animation-controller.js";

function createScene() {
  const engine = new NullEngine();
  const scene = new Scene(engine);
  return {
    engine,
    scene,
    dispose() {
      scene.dispose();
      engine.dispose();
    },
  };
}

function approximatelyEqual(actual, expected, epsilon = 1e-5) {
  assert.ok(Math.abs(actual - expected) <= epsilon, `Expected ${actual} to be within ${epsilon} of ${expected}`);
}

test("centered root and pivot preserve authored GLTF node-local transforms", () => {
  const runtime = createScene();
  try {
    const node = new TransformNode("authored-root", runtime.scene);
    node.position.set(1.25, -2.5, 3.75);
    node.rotation.set(0.2, -0.4, 0.6);
    node.scaling.set(1.25, 0.75, 1.5);
    const originalPosition = node.position.asArray();
    const originalRotation = node.rotation.asArray();
    const originalScaling = node.scaling.asArray();
    const bounds = { center: new Vector3(4, 5, -6), largestExtent: 10 };

    const { root, pivot } = attachModelTransformRoot({ rootNodes: [node] }, runtime.scene, bounds);

    assert.equal(node.parent, pivot);
    assert.equal(pivot.parent, root);
    assert.deepEqual(node.position.asArray(), originalPosition);
    assert.deepEqual(node.rotation.asArray(), originalRotation);
    assert.deepEqual(node.scaling.asArray(), originalScaling);

    node.computeWorldMatrix(true);
    const worldPosition = node.getAbsolutePosition();
    approximatelyEqual(worldPosition.x, originalPosition[0]);
    approximatelyEqual(worldPosition.y, originalPosition[1]);
    approximatelyEqual(worldPosition.z, originalPosition[2]);
  } finally {
    runtime.dispose();
  }
});

test("applies uniform scale, normalized position and Y rotation on the shared model root", () => {
  const runtime = createScene();
  try {
    const root = new TransformNode("model-root", runtime.scene);
    const bounds = { center: new Vector3(4, 5, 6), largestExtent: 10 };
    const transform = {
      scale: 2,
      offsetX: 0.5,
      offsetY: -0.25,
      offsetZ: 1,
      rotationYDegrees: 90,
    };

    const applied = applyModelTransformToRoot(root, bounds, transform);

    assert.deepEqual(applied, transform);
    assert.deepEqual(root.scaling.asArray(), [2, 2, 2]);
    assert.deepEqual(root.position.asArray(), [9, 2.5, 16]);
    approximatelyEqual(root.rotation.y, Math.PI / 2);
  } finally {
    runtime.dispose();
  }
});

test("disposing the transform hierarchy detaches model nodes without disposing them", () => {
  const runtime = createScene();
  try {
    const node = new TransformNode("authored-root", runtime.scene);
    const { root, pivot } = attachModelTransformRoot(
      { rootNodes: [node] },
      runtime.scene,
      { center: new Vector3(1, 2, 3), largestExtent: 3 },
    );

    disposeModelTransformRoot(root, pivot, { rootNodes: [node] });

    assert.equal(node.parent, null);
    assert.equal(runtime.scene.getTransformNodeByName("authored-root"), node);
  } finally {
    runtime.dispose();
  }
});

test("invalid bounds fail before a model transform can be applied", () => {
  const runtime = createScene();
  try {
    const root = new TransformNode("model-root", runtime.scene);
    assert.throws(
      () => applyModelTransformToRoot(root, { center: new Vector3(0, 0, 0), largestExtent: 0 }, {
        scale: 1,
        offsetX: 1,
        offsetY: 0,
        offsetZ: 0,
        rotationYDegrees: 0,
      }),
      /包围盒无效/,
    );
  } finally {
    runtime.dispose();
  }
});

test("bundled Bichon GLB animation tracks remain attached under the shared transform hierarchy", async () => {
  const runtime = createScene();
  let container = null;
  let hierarchy = null;
  let behaviorController = null;
  try {
    const glb = await readFile(new URL("../../../assets/3d/bichon-companion.glb", import.meta.url));
    const dataUrl = `data:application/octet-stream;base64,${glb.toString("base64")}`;
    container = await SceneLoader.LoadAssetContainerAsync(
      "",
      dataUrl,
      runtime.scene,
      undefined,
      ".glb",
    );
    container.addAllToScene();
    const camera = new FreeCamera("glb-smoke-camera", new Vector3(0, 1, -5), runtime.scene);
    camera.setTarget(Vector3.Zero());
    runtime.scene.activeCamera = camera;

    assert.equal(container.animationGroups.length, 1);
    const animationGroup = container.animationGroups[0];
    assert.equal(animationGroup.name, "Gentle idle and tail wag");
    assert.equal(animationGroup.targetedAnimations.length, 2);

    const rootNode = container.rootNodes[0];
    assert.ok(rootNode);
    const animatedRoot = animationGroup.targetedAnimations
      .map(({ target }) => target)
      .find((target) => target.name === "Bichon Companion");
    assert.ok(animatedRoot);
    const authoredPosition = animatedRoot.position.asArray();
    const authoredRotation = animatedRoot.rotation.asArray();
    const authoredScaling = animatedRoot.scaling.asArray();
    const bounds = { center: new Vector3(0, 1, 0), largestExtent: 2 };

    hierarchy = attachModelTransformRoot(container, runtime.scene, bounds);
    assert.equal(rootNode.parent, hierarchy.pivot);
    assert.deepEqual(animatedRoot.position.asArray(), authoredPosition);
    assert.deepEqual(animatedRoot.rotation.asArray(), authoredRotation);
    assert.deepEqual(animatedRoot.scaling.asArray(), authoredScaling);
    assert.ok(animationGroup.targetedAnimations.every(({ target }) => {
      for (let node = target; node; node = node.parent) {
        if (node === hierarchy.pivot) return true;
      }
      return false;
    }));

    applyModelTransformToRoot(hierarchy.root, bounds, {
      scale: 1.25,
      offsetX: 0.1,
      offsetY: 0,
      offsetZ: -0.1,
      rotationYDegrees: 20,
    });
    behaviorController = createBehaviorAnimationController({
      getAnimationGroups: () => container?.animationGroups ?? [],
    });
    behaviorController.setBehaviorState(
      "Idle",
      { idleAnimationGroup: animationGroup.name },
      1,
    );
    runtime.scene.render();

    assert.equal(animationGroup.isStarted, true);
    assert.deepEqual(animatedRoot.position.asArray(), authoredPosition);
    assert.equal(rootNode.parent, hierarchy.pivot);
  } finally {
    behaviorController?.dispose();
    if (container && hierarchy) {
      disposeModelTransformRoot(hierarchy.root, hierarchy.pivot, container);
    }
    container?.dispose();
    runtime.dispose();
  }
});
function createSkinMorphAnimationGlb() {
  const binary = Buffer.alloc(172);
  const writeFloats = (offset, values) => {
    values.forEach((value, index) => binary.writeFloatLE(value, offset + index * 4));
  };

  writeFloats(0, [
    -0.5, 0, 0,
    0.5, 0, 0,
    0, 1, 0,
  ]);
  [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0].forEach(
    (value, index) => binary.writeUInt8(value, 36 + index),
  );
  writeFloats(48, [
    1, 0, 0, 0,
    1, 0, 0, 0,
    1, 0, 0, 0,
  ]);
  writeFloats(96, [
    0, 0, 0.1,
    0, 0, 0.1,
    0, 0, 0.1,
  ]);
  writeFloats(132, [0, 1]);
  writeFloats(140, [
    0, 0, 0, 1,
    0, 0, 0.70710678, 0.70710678,
  ]);

  const gltf = {
    asset: { version: "2.0", generator: "DesktopPet skin-morph-animation regression fixture" },
    scene: 0,
    scenes: [{ nodes: [0] }],
    nodes: [
      { name: "FixtureRoot", children: [1, 2] },
      { name: "SkinnedMesh", mesh: 0, skin: 0 },
      { name: "JointRoot", children: [3] },
      { name: "JointTip", translation: [0, 1, 0] },
    ],
    skins: [{ name: "FixtureSkin", skeleton: 2, joints: [2, 3] }],
    meshes: [{
      name: "FixtureMesh",
      weights: [0],
      primitives: [{
        attributes: { POSITION: 0, JOINTS_0: 1, WEIGHTS_0: 2 },
        targets: [{ POSITION: 3 }],
        mode: 4,
      }],
    }],
    animations: [{
      name: "JointSwing",
      samplers: [{ input: 4, output: 5, interpolation: "LINEAR" }],
      channels: [{ sampler: 0, target: { node: 3, path: "rotation" } }],
    }],
    buffers: [{ byteLength: binary.length }],
    bufferViews: [
      { buffer: 0, byteOffset: 0, byteLength: 36, target: 34962 },
      { buffer: 0, byteOffset: 36, byteLength: 12, target: 34962 },
      { buffer: 0, byteOffset: 48, byteLength: 48, target: 34962 },
      { buffer: 0, byteOffset: 96, byteLength: 36, target: 34962 },
      { buffer: 0, byteOffset: 132, byteLength: 8 },
      { buffer: 0, byteOffset: 140, byteLength: 32 },
    ],
    accessors: [
      { bufferView: 0, componentType: 5126, count: 3, type: "VEC3", min: [-0.5, 0, 0], max: [0.5, 1, 0] },
      { bufferView: 1, componentType: 5121, count: 3, type: "VEC4" },
      { bufferView: 2, componentType: 5126, count: 3, type: "VEC4" },
      { bufferView: 3, componentType: 5126, count: 3, type: "VEC3" },
      { bufferView: 4, componentType: 5126, count: 2, type: "SCALAR", min: [0], max: [1] },
      { bufferView: 5, componentType: 5126, count: 2, type: "VEC4" },
    ],
  };

  const json = Buffer.from(JSON.stringify(gltf), "utf8");
  const jsonPadding = (4 - (json.length % 4)) % 4;
  const binaryPadding = (4 - (binary.length % 4)) % 4;
  const jsonChunk = Buffer.concat([json, Buffer.alloc(jsonPadding, 0x20)]);
  const binaryChunk = Buffer.concat([binary, Buffer.alloc(binaryPadding)]);
  const totalLength = 12 + 8 + jsonChunk.length + 8 + binaryChunk.length;
  const glb = Buffer.alloc(totalLength);

  glb.writeUInt32LE(0x46546c67, 0);
  glb.writeUInt32LE(2, 4);
  glb.writeUInt32LE(totalLength, 8);
  glb.writeUInt32LE(jsonChunk.length, 12);
  glb.writeUInt32LE(0x4e4f534a, 16);
  jsonChunk.copy(glb, 20);
  const binaryHeaderOffset = 20 + jsonChunk.length;
  glb.writeUInt32LE(binaryChunk.length, binaryHeaderOffset);
  glb.writeUInt32LE(0x004e4942, binaryHeaderOffset + 4);
  binaryChunk.copy(glb, binaryHeaderOffset + 8);
  return glb;
}

test("GLB skin, joint animation and Morph targets survive the shared transform hierarchy", async () => {
  const runtime = createScene();
  let container = null;
  let hierarchy = null;
  let behaviorController = null;
  try {
    const glb = createSkinMorphAnimationGlb();
    const dataUrl = `data:application/octet-stream;base64,${glb.toString("base64")}`;
    container = await SceneLoader.LoadAssetContainerAsync("", dataUrl, runtime.scene, undefined, ".glb");
    container.addAllToScene();
    const camera = new FreeCamera("skin-morph-smoke-camera", new Vector3(0, 1, -5), runtime.scene);
    camera.setTarget(Vector3.Zero());
    runtime.scene.activeCamera = camera;

    assert.equal(container.skeletons.length, 1);
    assert.equal(container.skeletons[0].bones.length, 2);
    assert.equal(container.animationGroups.length, 1);
    assert.equal(container.animationGroups[0].name, "JointSwing");

    const skinnedMesh = container.meshes.find((mesh) => mesh.skeleton);
    assert.ok(skinnedMesh);
    assert.ok(skinnedMesh.morphTargetManager);
    assert.equal(skinnedMesh.morphTargetManager.numTargets, 1);

    const rootNode = container.rootNodes[0];
    const jointTargets = container.animationGroups[0].targetedAnimations.map(({ target }) => target);
    assert.ok(jointTargets.some((target) => target.name === "JointTip"));

    hierarchy = attachModelTransformRoot(
      container,
      runtime.scene,
      { center: new Vector3(0, 0.5, 0), largestExtent: 1 },
    );
    assert.equal(rootNode.parent, hierarchy.pivot);
    for (const target of jointTargets) {
      let ancestor = target;
      while (ancestor && ancestor !== hierarchy.pivot) ancestor = ancestor.parent;
      assert.equal(ancestor, hierarchy.pivot);
    }

    applyModelTransformToRoot(hierarchy.root, {
      center: new Vector3(0, 0.5, 0),
      largestExtent: 1,
    }, {
      scale: 1.1,
      offsetX: 0.1,
      offsetY: 0,
      offsetZ: 0,
      rotationYDegrees: 15,
    });
    behaviorController = createBehaviorAnimationController({
      getAnimationGroups: () => container?.animationGroups ?? [],
    });
    behaviorController.setBehaviorState(
      "Idle",
      { idleAnimationGroup: "JointSwing" },
      1,
    );
    runtime.scene.render();

    assert.equal(container.animationGroups[0].isStarted, true);
    assert.equal(skinnedMesh.skeleton, container.skeletons[0]);
    assert.equal(skinnedMesh.morphTargetManager.numTargets, 1);
  } finally {
    behaviorController?.dispose();
    if (container && hierarchy) {
      disposeModelTransformRoot(hierarchy.root, hierarchy.pivot, container);
    }
    container?.dispose();
    runtime.dispose();
  }
});
