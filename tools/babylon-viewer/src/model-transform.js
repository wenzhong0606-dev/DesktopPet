export const DEFAULT_MODEL_TRANSFORM = Object.freeze({
  scale: 1,
  offsetX: 0,
  offsetY: 0,
  offsetZ: 0,
  rotationYDegrees: 0,
});

const LIMITS = Object.freeze({
  scale: [0.1, 10],
  offsetX: [-2, 2],
  offsetY: [-2, 2],
  offsetZ: [-2, 2],
  rotationYDegrees: [-180, 180],
});

export function normalizeModelTransform(value) {
  if (!value || typeof value !== "object") {
    throw new TypeError("模型变换必须是对象。");
  }

  const normalized = {};
  for (const [key, [minimum, maximum]] of Object.entries(LIMITS)) {
    const number = Number(value[key]);
    if (!Number.isFinite(number) || number < minimum || number > maximum) {
      throw new RangeError("模型变换字段超出允许范围：" + key);
    }
    normalized[key] = number;
  }

  return normalized;
}

export function resolveModelTransformPosition(center, largestExtent, transform) {
  const normalized = normalizeModelTransform(transform);
  if (
    !center ||
    ![center.x, center.y, center.z, largestExtent].every(Number.isFinite) ||
    largestExtent <= 0
  ) {
    throw new RangeError("模型包围盒无效，无法应用位置偏移。");
  }

  return {
    x: center.x + normalized.offsetX * largestExtent,
    y: center.y + normalized.offsetY * largestExtent,
    z: center.z + normalized.offsetZ * largestExtent,
  };
}

export function resolveModelTransformPivot(center) {
  if (!center || ![center.x, center.y, center.z].every(Number.isFinite)) {
    throw new RangeError("模型中心点无效，无法建立变换 pivot。");
  }
  return { x: -center.x, y: -center.y, z: -center.z };
}

export function parseModelTransformJson(serialized) {
  if (typeof serialized !== "string" || serialized.length === 0) {
    return { ...DEFAULT_MODEL_TRANSFORM };
  }
  try {
    return normalizeModelTransform(JSON.parse(serialized));
  } catch {
    return { ...DEFAULT_MODEL_TRANSFORM };
  }
}

export function shouldApplyModelTransformRevision(currentRevision, incomingRevision) {
  if (!Number.isSafeInteger(incomingRevision) || !Number.isSafeInteger(currentRevision)) return true;
  return incomingRevision >= currentRevision;
}
