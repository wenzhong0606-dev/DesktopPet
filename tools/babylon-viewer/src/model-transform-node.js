import { TransformNode } from "@babylonjs/core";
import {
  normalizeModelTransform,
  resolveModelTransformPivot,
  resolveModelTransformPosition,
} from "./model-transform.js";

export function attachModelTransformRoot(container, scene, bounds) {
  if (!container || !Array.isArray(container.rootNodes)) {
    throw new TypeError("模型容器缺少有效的 rootNodes。");
  }
  if (!scene || !bounds?.center) {
    throw new TypeError("模型场景或包围盒无效。");
  }

  let root = null;
  let pivot = null;
  try {
    root = new TransformNode("desktop-pet-model-transform", scene);
    pivot = new TransformNode("desktop-pet-model-pivot", scene);
    root.position.copyFrom(bounds.center);
    const pivotPosition = resolveModelTransformPivot(bounds.center);
    pivot.position.copyFromFloats(pivotPosition.x, pivotPosition.y, pivotPosition.z);
    pivot.parent = root;

    // Preserve authored GLTF node-local transforms. All animation, skin and
    // Morph tracks remain attached to the original nodes under this pivot.
    for (const node of container.rootNodes) node.parent = pivot;
    return { root, pivot };
  } catch (error) {
    for (const node of container.rootNodes) {
      if (node.parent === pivot) node.parent = null;
    }
    pivot?.dispose();
    root?.dispose();
    throw error;
  }
}

export function applyModelTransformToRoot(root, bounds, value) {
  if (!root || !bounds) {
    throw new TypeError("模型变换 root 或包围盒无效。");
  }

  const transform = normalizeModelTransform(value);
  const position = resolveModelTransformPosition(bounds.center, bounds.largestExtent, transform);
  root.scaling.setAll(transform.scale);
  root.position.copyFromFloats(position.x, position.y, position.z);
  root.rotation.copyFromFloats(0, transform.rotationYDegrees * Math.PI / 180, 0);
  return transform;
}

export function disposeModelTransformRoot(root, pivot, container) {
  for (const node of container?.rootNodes ?? []) {
    if (node.parent === pivot) node.parent = null;
  }
  pivot?.dispose();
  root?.dispose();
}
