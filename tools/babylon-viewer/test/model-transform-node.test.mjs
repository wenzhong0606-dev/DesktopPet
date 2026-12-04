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
    animationGroup.start(true);
    runtime.scene.render();

    assert.equal(animationGroup.isStarted, true);
    assert.deepEqual(animatedRoot.position.asArray(), authoredPosition);
    assert.equal(rootNode.parent, hierarchy.pivot);
  } finally {
    if (container && hierarchy) {
      disposeModelTransformRoot(hierarchy.root, hierarchy.pivot, container);
    }
    container?.dispose();
    runtime.dispose();
  }
});
