import {
  ArcRotateCamera,
  Camera,
  Color3,
  Color4,
  DirectionalLight,
  Engine,
  HemisphericLight,
  Scene,
  SceneLoader,
  Vector3,
} from "@babylonjs/core";
import "@babylonjs/loaders/glTF";
import { ADAPTIVE_LOD_POLICY, createAdaptiveLodState, evaluateAdaptiveLod as chooseAdaptiveLod } from "./adaptive-lod-policy.js";
import { shouldRunRenderLoop } from "./render-loop-policy.js";

const canvas = document.getElementById("viewport");
const modelFiles = {
  lod0: "desktop_pet_runtime_lod0.glb",
  lod1: "desktop_pet_runtime_lod1.glb",
};

let engine = null;
let scene = null;
let camera = null;
let cameraAlpha = Math.PI / 2;
let currentContainer = null;
let currentLod = null;
let activeAnimation = null;
let resizeObserver = null;
let disposed = false;
let hostActive = true;
let pageVisible = document.visibilityState !== "hidden";
let renderActive = false;
let webglContextLost = false;
let firstFrameSent = false;
let modelLoadRequestId = 0;
let modelLoadMs = null;
const runtimeQuery = new URLSearchParams(window.location.search);
const importedModelMode = runtimeQuery.get("model") === "imported";
const modelSession = runtimeQuery.get("session") ?? "";
let autoLodEnabled = !importedModelMode;
let adaptiveLodSwitchPending = false;
let adaptiveLodTimer = null;
const adaptiveLodState = createAdaptiveLodState();
const runtimeStartedAt = performance.now();

function notify(type, payload = {}) {
  try {
    window.chrome?.webview?.postMessage({ protocolVersion: 1, type, ...payload });
  } catch {
    // The page can also be opened in a regular browser for local diagnostics.
  }
}

function fail(error) {
  const message = error instanceof Error ? error.message : String(error);
  notify("rendererError", { message });
}

function fitCamera(meshes) {
  let minimum = new Vector3(Number.POSITIVE_INFINITY, Number.POSITIVE_INFINITY, Number.POSITIVE_INFINITY);
  let maximum = new Vector3(Number.NEGATIVE_INFINITY, Number.NEGATIVE_INFINITY, Number.NEGATIVE_INFINITY);
  let found = false;

  for (const mesh of meshes) {
    if (mesh.getTotalVertices() < 1 || !mesh.getBoundingInfo()) continue;
    mesh.computeWorldMatrix(true);
    const bounds = mesh.getBoundingInfo().boundingBox;
    minimum = Vector3.Minimize(minimum, bounds.minimumWorld);
    maximum = Vector3.Maximize(maximum, bounds.maximumWorld);
    found = true;
  }

  if (!found || ![minimum.x, minimum.y, minimum.z, maximum.x, maximum.y, maximum.z].every(Number.isFinite))
    throw new Error("GLB 没有有效的可渲染网格或模型边界。");

  const size = maximum.subtract(minimum);
  const aspect = Math.max(0.5, canvas.clientWidth / Math.max(1, canvas.clientHeight));
  const verticalExtent = Math.max(size.y * 1.16, (size.x / aspect) * 1.16, size.z * 1.16);
  const halfHeight = Math.max(0.25, verticalExtent / 2);

  camera.setTarget(minimum.add(maximum).scale(0.5));
  camera.radius = Math.max(2, size.length() * 2.4);
  camera.alpha = cameraAlpha;
  camera.beta = Math.PI / 2.25;
  camera.mode = Camera.ORTHOGRAPHIC_CAMERA;
  camera.orthoTop = halfHeight;
  camera.orthoBottom = -halfHeight;
  camera.orthoLeft = -halfHeight * aspect;
  camera.orthoRight = halfHeight * aspect;
}

function stopCurrentAnimation() {
  if (activeAnimation) {
    activeAnimation.stop();
    activeAnimation = null;
  }
}

function syncRenderLoop() {
  if (disposed || !engine || !scene) return;

  const shouldRender = shouldRunRenderLoop({
    disposed,
    hostActive,
    pageVisible,
    webglContextLost,
  });
  if (shouldRender === renderActive) return;

  renderActive = shouldRender;
  if (renderActive) {
    engine.runRenderLoop(renderFrame);
    scene.render();
  } else {
    engine.stopRenderLoop(renderFrame);
  }
}

function renderFrame() {
  if (disposed || !renderActive || !scene) return;
  scene.render();
}

async function loadModel(lod) {
  if (disposed || (importedModelMode ? lod !== "imported" || !/^[0-9a-f]{32}$/.test(modelSession) : !modelFiles[lod]))
    throw new Error("请求了未知的角色模型。");
  const loadStartedAt = performance.now();
  const requestId = ++modelLoadRequestId;
  let nextContainer = null;
  let addedToScene = false;
  let previousContainer = null;
  const previousAnimation = activeAnimation;
  let previousAnimationStopped = false;
  try {
    nextContainer = await SceneLoader.LoadAssetContainerAsync(
      importedModelMode ? "https://desktop-pet-avatars.local/" : "./",
      importedModelMode ? "model.glb?session=" + modelSession : "runtime/" + modelFiles[lod],
      scene,
      undefined,
      ".glb",
    );
    if (disposed || requestId !== modelLoadRequestId) {
      nextContainer.dispose();
      return false;
    }

    nextContainer.addAllToScene();
    addedToScene = true;
    fitCamera(nextContainer.meshes);

    previousContainer = currentContainer;
    stopCurrentAnimation();
    previousAnimationStopped = true;
    const idle = nextContainer.animationGroups.find((group) => group.name.toLowerCase() === "idle");
    const first = idle ?? nextContainer.animationGroups[0];
    if (first) {
      first.start(true);
      activeAnimation = first;
    }

    currentContainer = nextContainer;
    currentLod = lod;

    if (previousContainer) {
      previousContainer.removeAllFromScene();
      previousContainer.dispose();
    }

    modelLoadMs = Math.round(performance.now() - loadStartedAt);
    notify("modelLoaded", {
      lod: currentLod,
      animationNames: currentContainer.animationGroups.map((group) => group.name),
      meshCount: currentContainer.meshes.length,
      loadMs: modelLoadMs,
    });

    scene.render();
    if (!firstFrameSent) {
      firstFrameSent = true;
      requestAnimationFrame(() => {
        if (disposed) return;
        scene.render();
        notify("firstFrameRendered", {
          lod: currentLod,
          firstFrameMs: Math.round(performance.now() - runtimeStartedAt),
        });
      });
    } else {
      notify("lodChanged", { lod: currentLod });
    }
    return true;
  } catch (error) {
    if (nextContainer && nextContainer !== currentContainer) {
      if (addedToScene) nextContainer.removeAllFromScene();
      nextContainer.dispose();
    }
    if (previousAnimationStopped && previousAnimation && currentContainer === previousContainer) {
      try {
        previousAnimation.start(true);
        activeAnimation = previousAnimation;
      } catch {
        activeAnimation = null;
      }
    }
    throw error;
  }
}

async function evaluateAdaptiveLod() {
  if (disposed || !renderActive || !currentContainer || !autoLodEnabled || adaptiveLodSwitchPending) return;

  const targetLod = chooseAdaptiveLod(
    adaptiveLodState,
    currentLod,
    engine?.getFps() ?? 0,
    performance.now(),
    autoLodEnabled,
  );
  if (!targetLod) return;

  adaptiveLodSwitchPending = true;
  try {
    await loadModel(targetLod);
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);
    notify("lodSwitchFailed", { lod: targetLod, message: "自适应 LOD 切换失败：" + message });
  } finally {
    adaptiveLodSwitchPending = false;
  }
}

async function setLod(lod) {
  if (importedModelMode || !modelFiles[lod]) return false;

  // A user-selected LOD takes precedence over automatic quality adaptation for this runtime session.
  autoLodEnabled = false;
  if (adaptiveLodTimer !== null) {
    clearInterval(adaptiveLodTimer);
    adaptiveLodTimer = null;
  }

  if (lod === currentLod && currentContainer) {
    // A same-LOD request also cancels any newer pending switch.
    modelLoadRequestId++;
    notify("lodChanged", { lod: currentLod });
    return true;
  }
  try {
    return await loadModel(lod);
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);
    notify("lodSwitchFailed", { lod, message });
    return false;
  }
}

function setCameraAlpha(value) {
  if (!Number.isFinite(value)) return false;
  cameraAlpha = Math.atan2(Math.sin(value), Math.cos(value));
  if (camera) {
    camera.alpha = cameraAlpha;
    scene?.render();
  }
  return true;
}

function setActive(value) {
  hostActive = Boolean(value);
  syncRenderLoop();
}

function dispose() {
  if (disposed) return;
  disposed = true;
  resizeObserver?.disconnect();
  resizeObserver = null;
  if (adaptiveLodTimer !== null) {
    clearInterval(adaptiveLodTimer);
    adaptiveLodTimer = null;
  }
  if (engine) engine.stopRenderLoop(renderFrame);
  renderActive = false;
  stopCurrentAnimation();
  if (currentContainer) {
    currentContainer.removeAllFromScene();
    currentContainer.dispose();
    currentContainer = null;
  }
  scene?.dispose();
  engine?.dispose();
  scene = null;
  engine = null;
}

window.desktopPetRuntime = {
  setActive,
  setLod,
  setCameraAlpha,
  dispose,
  getDiagnostics() {
    const meshes = currentContainer?.meshes ?? [];
    const memory = performance.memory;
    return {
      lod: currentLod,
      cameraAlpha,
      fps: engine?.getFps() ?? 0,
      hardwareScalingLevel: engine?.getHardwareScalingLevel() ?? null,
      modelLoadMs,
      runtimeUptimeMs: Math.round(performance.now() - runtimeStartedAt),
      hostActive,
      pageVisible,
      renderActive,
      webglContextLost,
      autoLodEnabled,
      adaptiveLodSwitchPending,
      jsHeapUsedBytes: Number.isFinite(memory?.usedJSHeapSize) ? memory.usedJSHeapSize : null,
      meshCount: meshes.length,
      totalVertices: meshes.reduce((total, mesh) => total + mesh.getTotalVertices(), 0),
      triangleCount: meshes.reduce((total, mesh) => total + Math.floor(mesh.getTotalIndices() / 3), 0),
      animations: currentContainer?.animationGroups.map((group) => group.name) ?? [],
    };
  },
};

window.addEventListener("pagehide", dispose, { once: true });
document.addEventListener("visibilitychange", () => {
  pageVisible = document.visibilityState !== "hidden";
  syncRenderLoop();
});

async function start() {
  try {
    engine = new Engine(canvas, true, {
      alpha: true,
      antialias: true,
      premultipliedAlpha: true,
      preserveDrawingBuffer: false,
      stencil: true,
      powerPreference: "high-performance",
    }, true);
    engine.setHardwareScalingLevel(1);
    canvas.addEventListener("webglcontextlost", (event) => {
      event.preventDefault();
      webglContextLost = true;
      syncRenderLoop();
      notify("webglContextLost");
    });
    canvas.addEventListener("webglcontextrestored", () => {
      webglContextLost = false;
      requestAnimationFrame(() => {
        if (disposed) return;
        engine?.resize();
        scene?.render();
        syncRenderLoop();
        notify("webglContextRestored");
      });
    });

    scene = new Scene(engine);
    scene.useRightHandedSystem = true;
    scene.clearColor = new Color4(0, 0, 0, 0);
    scene.autoClear = true;
    scene.autoClearDepthAndStencil = true;
    scene.environmentIntensity = 1.0;
    scene.imageProcessingConfiguration.toneMappingEnabled = true;
    scene.imageProcessingConfiguration.exposure = 1.16;
    scene.imageProcessingConfiguration.contrast = 1.08;

    camera = new ArcRotateCamera(
      "desktop-pet-camera",
      cameraAlpha,
      Math.PI / 2.25,
      4,
      new Vector3(0, 1, 0),
      scene,
    );
    camera.inertia = 0;
    camera.panningSensibility = 0;
    camera.lowerRadiusLimit = 1;
    camera.upperRadiusLimit = 10;

    const ambient = new HemisphericLight("desktop-pet-ambient", new Vector3(0, 1, 0), scene);
    ambient.intensity = 1.25;
    ambient.diffuse = new Color3(1, 0.99, 0.97);
    ambient.groundColor = new Color3(0.64, 0.60, 0.59);

    // The camera looks from +Z. Key and fill lights illuminate the muzzle from that side;
    // the previous key vector pointed through the model from behind.
    const key = new DirectionalLight("desktop-pet-key", new Vector3(-0.35, -1, -0.85), scene);
    key.position = new Vector3(3, 5, 5);
    key.intensity = 1.55;
    key.diffuse = new Color3(1, 0.97, 0.92);

    const fill = new DirectionalLight("desktop-pet-fill", new Vector3(0.65, -0.4, -0.75), scene);
    fill.position = new Vector3(-4, 2, 4);
    fill.intensity = 0.7;
    fill.diffuse = new Color3(0.86, 0.91, 1);

    const rim = new DirectionalLight("desktop-pet-rim", new Vector3(0.2, -0.6, 0.8), scene);
    rim.position = new Vector3(-3, 4, -5);
    rim.intensity = 0.45;
    rim.diffuse = new Color3(1, 0.9, 0.8);

    resizeObserver = new ResizeObserver(() => {
      engine?.resize();
      if (currentContainer) fitCamera(currentContainer.meshes);
    });
    resizeObserver.observe(canvas);

    notify("rendererReady", {
      engine: "Babylon.js",
      alpha: true,
      hardwareScalingLevel: engine.getHardwareScalingLevel(),
    });
    syncRenderLoop();
    const requestedLod = new URLSearchParams(window.location.search).get("lod");
    const initialLod = importedModelMode ? "imported" : requestedLod === "lod1" ? "lod1" : "lod0";
    const loaded = await loadModel(initialLod);
    if (loaded && autoLodEnabled) {
      adaptiveLodTimer = window.setInterval(() => {
        void evaluateAdaptiveLod();
      }, ADAPTIVE_LOD_POLICY.sampleIntervalMs);
    }
  } catch (error) {
    fail(error);
  }
}

window.addEventListener("error", (event) => {
  fail(event.error ?? event.message ?? "未知 JavaScript 错误");
});
window.addEventListener("unhandledrejection", (event) => {
  fail(event.reason ?? "未处理的异步异常");
});

start();
