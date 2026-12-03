export function shouldRunRenderLoop({
  disposed = false,
  hostActive = false,
  pageVisible = false,
  webglContextLost = false,
} = {}) {
  return !disposed && Boolean(hostActive) && Boolean(pageVisible) && !webglContextLost;
}
