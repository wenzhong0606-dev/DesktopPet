import {
  ArcRotateCamera,
  Color3,
  Color4,
  DirectionalLight,
  Engine,
  HemisphericLight,
  Scene,
  SceneLoader,
  TransformNode,
  Vector3,
} from "@babylonjs/core";
import "@babylonjs/loaders/glTF";
import { resolveImportedModelRequest } from "./imported-model-routing.js";
import { collectRuntimeDiagnostics } from "./runtime-diagnostics.js";
import {
  DEFAULT_MODEL_TRANSFORM,
  normalizeModelTransform,
  resolveModelTransformPivot,
  resolveModelTransformPosition,
  shouldApplyModelTransformRevision,
} from "./model-transform.js";

const canvas = document.getElementById("viewport");
const statusElement = document.getElementById("status");
const diagnosticsElement = document.getElementById("diagnostics");
const animationButtons = document.getElementById("animationButtons");
const morphControls = document.getElementById("morphControls");
const pauseButton = document.getElementById("pauseAnimation");
const resetButton = document.getElementById("resetView");
const lod0Button = document.getElementById("lod0");
const lod1Button = document.getElementById("lod1");

const modelFiles = {
  lod0: "desktop_pet_runtime_lod0.glb",
  lod1: "desktop_pet_runtime_lod1.glb",
};

let engine;
let scene;
let camera;
let currentContainer = null;
let currentModelRoot = null;
let currentModelPivot = null;
let modelTransformCenter = null;
let modelTransformExtent = 1;
let lastTransformRevision = -1;
let currentLod = "lod0";
let importedModelMode = false;
let activeAnimation = null;
let paused = false;
let disposed = false;
let resizeObserver = null;
let lastDiagnosticsAt = 0;

function setStatus(message, isError = false) {
  statusElement.textContent = message;
  statusElement.classList.toggle("error", isError);
}

function setLoading(loading, message = "") {
  const overlay = document.getElementById("loading");
  overlay.classList.toggle("hidden", !loading);
  if (message) overlay.textContent = message;
}

function createButton(label, onClick, className = "") {
  const button = document.createElement("button");
  button.type = "button";
  button.textContent = label;
  if (className) button.className = className;
  button.addEventListener("click", onClick);
  return button;
}

function inspectModelBounds(meshes) {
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

  if (!found) throw new Error("GLB 已加载，但没有可渲染的网格。");
  const size = maximum.subtract(minimum);
  const center = minimum.add(maximum).scale(0.5);
  const largestExtent = Math.max(size.x, size.y, size.z);
  if (!Number.isFinite(largestExtent) || largestExtent <= 0)
    throw new Error("GLB 模型包围盒无效。");
  return { center, largestExtent };
}

function fitCamera(meshes) {
  const bounds = inspectModelBounds(meshes);
  camera.setTarget(bounds.center);
  camera.radius = Math.max(1.8, bounds.largestExtent * 2.15);
  camera.lowerRadiusLimit = Math.max(0.8, bounds.largestExtent * 0.9);
  camera.upperRadiusLimit = Math.max(5, bounds.largestExtent * 5);
  camera.alpha = -Math.PI / 2;
  camera.beta = Math.PI / 2.25;
}

function attachModelTransformRoot(container) {
  const bounds = inspectModelBounds(container.meshes);
  let root = null;
  let pivot = null;
  try {
    root = new TransformNode("desktop-pet-model-transform", scene);
    pivot = new TransformNode("desktop-pet-model-pivot", scene);
    root.position.copyFrom(bounds.center);
    const pivotPosition = resolveModelTransformPivot(bounds.center);
    pivot.position.copyFromFloats(pivotPosition.x, pivotPosition.y, pivotPosition.z);
    pivot.parent = root;

    // Keep every GLTF node's authored local transform intact. The extra pivot
    // parent preserves animation, skin and Morph tracks while rotating around
    // the model bounds center.
    for (const node of container.rootNodes) node.parent = pivot;

    return {
      root,
      pivot,
      center: bounds.center.clone(),
      largestExtent: bounds.largestExtent,
    };
  } catch (error) {
    for (const node of container.rootNodes) {
      if (node.parent === pivot) node.parent = null;
    }
    pivot?.dispose();
    root?.dispose();
    throw error;
  }
}

function disposeModelTransformRoot(root, pivot, container) {
  for (const node of container?.rootNodes ?? []) {
    if (node.parent === pivot) node.parent = null;
  }
  pivot?.dispose();
  root?.dispose();
}

function setModelTransform(value, revision = undefined) {
  if (disposed || !currentModelRoot || !modelTransformCenter) return false;
  if (!shouldApplyModelTransformRevision(lastTransformRevision, revision)) return false;
  if (Number.isSafeInteger(revision)) lastTransformRevision = revision;

  const transform = normalizeModelTransform(value);
  const position = resolveModelTransformPosition(
    modelTransformCenter,
    modelTransformExtent,
    transform,
  );
  currentModelRoot.scaling.setAll(transform.scale);
  currentModelRoot.position.copyFromFloats(position.x, position.y, position.z);
  currentModelRoot.rotation.copyFromFloats(0, transform.rotationYDegrees * Math.PI / 180, 0);
  scene?.render();
  return true;
}

function resetModelTransform(revision = undefined) {
  const reset = setModelTransform(DEFAULT_MODEL_TRANSFORM, revision);
  if (reset && currentContainer) fitCamera(currentContainer.meshes);
  return reset;
}

function notify(type, payload = {}) {
  try {
    window.chrome?.webview?.postMessage({ protocolVersion: 1, type, ...payload });
  } catch {
    // The preview can also be opened directly in a browser for local diagnostics.
  }
}

function stopAnimations() {
  if (!currentContainer) return;
  for (const group of currentContainer.animationGroups) group.stop();
  activeAnimation = null;
  paused = false;
  pauseButton.textContent = "暂停动作";
}

function selectAnimation(name) {
  if (!currentContainer) return false;
  const group = currentContainer.animationGroups.find((item) => item.name === name);
  if (!group) return false;
  stopAnimations();
  group.start(true);
  activeAnimation = group;
  for (const button of animationButtons.querySelectorAll("button")) {
    button.classList.toggle("active", button.dataset.animation === name);
  }
  setStatus("正在播放：" + name + " · " + currentLod.toUpperCase());
  return true;
}

function renderAnimationControls(groups) {
  animationButtons.replaceChildren();
  for (const group of groups) {
    const button = createButton(group.name, () => selectAnimation(group.name));
    button.dataset.animation = group.name;
    animationButtons.append(button);
  }
}

function collectMorphTargets(meshes) {
  const targets = new Map();
  for (const mesh of meshes) {
    const manager = mesh.morphTargetManager;
    if (!manager) continue;
    for (let index = 0; index < manager.numTargets; index += 1) {
      const target = manager.getTarget(index);
      if (!target) continue;
      const entries = targets.get(target.name) ?? [];
      entries.push(target);
      targets.set(target.name, entries);
    }
  }
  return targets;
}

function renderMorphControls(meshes) {
  morphControls.replaceChildren();
  const targets = collectMorphTargets(meshes);
  if (targets.size === 0) {
    morphControls.textContent = "当前模型没有可调节的 Morph Targets。";
    return;
  }

  for (const [name, entries] of targets) {
    const label = document.createElement("label");
    label.className = "morph-control";
    const title = document.createElement("span");
    title.textContent = name;
    const value = document.createElement("output");
    value.textContent = Number(entries[0].influence).toFixed(2);
    const slider = document.createElement("input");
    slider.type = "range";
    slider.min = "0";
    slider.max = "1";
    slider.step = "0.01";
    slider.value = String(entries[0].influence);
    slider.addEventListener("input", () => {
      const influence = Math.max(0, Math.min(1, Number(slider.value)));
      for (const target of entries) target.influence = influence;
      value.textContent = influence.toFixed(2);
    });
    label.append(title, slider, value);
    morphControls.append(label);
  }
}

async function loadModel(lod) {
  if (disposed || !modelFiles[lod]) return false;
  return loadModelFromSource("./", "runtime/" + modelFiles[lod], lod);
}

async function loadModelFromSource(rootUrl, fileName, label) {
  setLoading(true, "正在加载 " + label.toUpperCase() + " 模型、PBR 纹理、骨骼和动画…");
  setStatus("正在加载 " + label.toUpperCase() + "…");
  lod0Button.disabled = true;
  lod1Button.disabled = true;

  let nextContainer = null;
  let nextModelRoot = null;
  try {
    nextContainer = await SceneLoader.LoadAssetContainerAsync(
      rootUrl,
      fileName,
      scene,
      undefined,
      ".glb",
    );
    if (disposed) {
      nextContainer.dispose();
      return false;
    }

    nextContainer.addAllToScene();
    nextModelRoot = attachModelTransformRoot(nextContainer);
    fitCamera(nextContainer.meshes);

    const previousContainer = currentContainer;
    const previousModelRoot = currentModelRoot;
    const previousModelPivot = currentModelPivot;
    currentContainer = nextContainer;
    currentModelRoot = nextModelRoot.root;
    currentModelPivot = nextModelRoot.pivot;
    modelTransformCenter = nextModelRoot.center;
    modelTransformExtent = nextModelRoot.largestExtent;
    lastTransformRevision = -1;
    currentLod = label;
    activeAnimation = null;
    paused = false;
    pauseButton.textContent = "暂停动作";
    renderAnimationControls(currentContainer.animationGroups);
    renderMorphControls(currentContainer.meshes);

    const idle = currentContainer.animationGroups.find((group) => group.name.toLowerCase() === "idle");
    const first = idle ?? currentContainer.animationGroups[0];
    if (first) selectAnimation(first.name);
    else setStatus("模型已加载 · " + label.toUpperCase() + " · 未发现动画片段");

    if (previousContainer) {
      disposeModelTransformRoot(previousModelRoot, previousModelPivot, previousContainer);
      previousContainer.removeAllFromScene();
      previousContainer.dispose();
    }

    const capabilities = collectRuntimeDiagnostics({
      engine,
      scene,
      container: currentContainer,
      currentLod: label,
      cameraAlpha: camera.alpha,
    });
    notify("modelLoaded", { lod: label, capabilities });
    lod0Button.classList.toggle("active", label === "lod0");
    lod1Button.classList.toggle("active", label === "lod1");
    setLoading(false);
    return true;
  } catch (error) {
    if (nextContainer && nextContainer !== currentContainer) {
      disposeModelTransformRoot(nextModelRoot?.root, nextModelRoot?.pivot, nextContainer);
      nextContainer.removeAllFromScene();
      nextContainer.dispose();
    }
    notify("modelLoadFailed", { message: error instanceof Error ? error.message : String(error) });
    setLoading(true, error instanceof Error ? error.message : String(error));
    setStatus("模型加载失败，请查看错误信息。", true);
    return false;
  } finally {
    lod0Button.disabled = false;
    lod1Button.disabled = false;
  }
}

async function loadImportedModel(request) {
  importedModelMode = true;
  lod0Button.hidden = true;
  lod1Button.hidden = true;

  const loaded = await loadModelFromSource(
    request.rootUrl,
    request.fileName,
    "imported",
  );
  if (!loaded) throw new Error("Babylon.js 无法加载该 GLB 模型。");
}

function updateDiagnostics() {
  if (!scene || !engine || !currentContainer) return;
  const activeMeshes = scene.getActiveMeshes().length;
  let triangles = 0;
  for (const mesh of currentContainer.meshes) {
    if (mesh.isEnabled() && mesh.isVisible) triangles += Math.floor(mesh.getTotalIndices() / 3);
  }
  diagnosticsElement.textContent =
    "Babylon.js · " + engine.getFps().toFixed(0) + " FPS · " + currentLod.toUpperCase() + "\n" +
    activeMeshes + " active meshes · " + triangles.toLocaleString() + " triangles\n" +
    currentContainer.animationGroups.length + " animations · " + collectMorphTargets(currentContainer.meshes).size + " morph targets";
}

function dispose() {
  if (disposed) return;
  disposed = true;
  resizeObserver?.disconnect();
  if (engine) engine.stopRenderLoop();
  if (currentContainer) {
    disposeModelTransformRoot(currentModelRoot, currentModelPivot, currentContainer);
    currentModelRoot = null;
    currentModelPivot = null;
    currentContainer.removeAllFromScene();
    currentContainer.dispose();
    currentContainer = null;
  }
  modelTransformCenter = null;
  scene?.dispose();
  engine?.dispose();
}

async function start() {
  try {
    engine = new Engine(canvas, true, {
      alpha: false,
      antialias: true,
      preserveDrawingBuffer: false,
      stencil: true,
      powerPreference: "high-performance",
    }, true);
    engine.setHardwareScalingLevel(Math.max(1, (window.devicePixelRatio || 1) / 1.5));

    scene = new Scene(engine);
    scene.useRightHandedSystem = true;
    scene.clearColor = new Color4(0.035, 0.055, 0.085, 1);
    scene.environmentIntensity = 0.8;
    scene.imageProcessingConfiguration.toneMappingEnabled = true;
    scene.imageProcessingConfiguration.exposure = 1;
    scene.imageProcessingConfiguration.contrast = 1.08;

    camera = new ArcRotateCamera("pet-camera", -Math.PI / 2, Math.PI / 2.25, 4, new Vector3(0, 1, 0), scene);
    camera.lowerBetaLimit = 0.45;
    camera.upperBetaLimit = Math.PI - 0.45;
    camera.wheelPrecision = 65;
    camera.panningSensibility = 0;
    camera.attachControl(canvas, true);

    const ambient = new HemisphericLight("pet-ambient", new Vector3(0, 1, 0), scene);
    ambient.intensity = 1.15;
    ambient.diffuse = new Color3(1, 0.96, 0.9);
    ambient.groundColor = new Color3(0.38, 0.42, 0.5);
    const key = new DirectionalLight("pet-key", new Vector3(-0.45, -1, 0.55), scene);
    key.position = new Vector3(3, 5, -4);
    key.intensity = 1.0;

    engine.runRenderLoop(() => {
      if (disposed) return;
      scene.render();
      const now = performance.now();
      if (now - lastDiagnosticsAt >= 500) {
        lastDiagnosticsAt = now;
        updateDiagnostics();
      }
    });

    resizeObserver = new ResizeObserver(() => engine.resize());
    resizeObserver.observe(canvas);
    lod0Button.addEventListener("click", () => loadModel("lod0"));
    lod1Button.addEventListener("click", () => loadModel("lod1"));
    pauseButton.addEventListener("click", () => {
      if (!activeAnimation) return;
      if (paused) {
        activeAnimation.play(true);
        pauseButton.textContent = "暂停动作";
      } else {
        activeAnimation.pause();
        pauseButton.textContent = "继续动作";
      }
      paused = !paused;
    });
    resetButton.addEventListener("click", () => {
      if (currentContainer) fitCamera(currentContainer.meshes);
    });
    window.addEventListener("pagehide", dispose, { once: true });
    window.desktopPet3D = {
      selectAnimation,
      setModelTransform,
      resetModelTransform,
      setMorph(name, influence) {
        if (!currentContainer) return 0;
        const value = Math.max(0, Math.min(1, Number(influence) || 0));
        const targets = collectMorphTargets(currentContainer.meshes);
        let changed = 0;
        for (const target of targets.get(name) ?? []) {
          target.influence = value;
          changed += 1;
        }
        return changed;
      },
      async setLod(lod) {
        if (importedModelMode || !modelFiles[lod]) return false;
        await loadModel(lod);
        return currentLod === lod;
      },
      getDiagnostics() {
        const targets = currentContainer ? collectMorphTargets(currentContainer.meshes) : new Map();
        return {
          fps: engine?.getFps() ?? 0,
          lod: currentLod,
          triangles: currentContainer?.meshes.reduce((sum, mesh) => sum + Math.floor(mesh.getTotalIndices() / 3), 0) ?? 0,
          animations: currentContainer?.animationGroups.map((group) => group.name) ?? [],
          morphTargets: [...targets.keys()],
        };
      },
      dispose,
    };

    const importedModelRequest = resolveImportedModelRequest(window.location.search);
    if (importedModelRequest) await loadImportedModel(importedModelRequest);
    else await loadModel("lod0");
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);
    notify("modelLoadFailed", { message });
    setLoading(true, message);
    setStatus("WebGL2 / Babylon.js 初始化失败。", true);
  }
}

start();
