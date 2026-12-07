const BEHAVIOR_STATES = Object.freeze([
  "Idle",
  "Greeting",
  "Happy",
  "Excited",
  "Sleepy",
]);

const PROFILE_KEYS = Object.freeze({
  Idle: "idleAnimationGroup",
  Greeting: "greetingAnimationGroup",
  Happy: "happyAnimationGroup",
  Excited: "excitedAnimationGroup",
  Sleepy: "sleepyAnimationGroup",
});

export function resolveBehaviorAnimation(state, rigProfile, animationGroups) {
  const normalizedState = BEHAVIOR_STATES.includes(state) ? state : "Idle";
  const names = Array.isArray(animationGroups)
    ? animationGroups
        .map((group) => (typeof group === "string" ? group : group?.name))
        .filter((name) => typeof name === "string" && name.length > 0)
    : [];

  const findExact = (name) =>
    typeof name === "string" && name.length > 0 && names.includes(name)
      ? name
      : null;

  const selectedName =
    findExact(rigProfile?.[PROFILE_KEYS[normalizedState]]) ??
    findExact(rigProfile?.idleAnimationGroup) ??
    names.find((name) => name.toLowerCase() === "idle") ??
    names[0] ??
    null;

  if (selectedName === null) return null;

  return {
    name: selectedName,
    state: normalizedState,
    loop: normalizedState === "Idle" || normalizedState === "Sleepy",
  };
}

export function createBehaviorAnimationController({ getAnimationGroups }) {
  if (typeof getAnimationGroups !== "function") {
    throw new TypeError("getAnimationGroups must be a function.");
  }

  let currentState = "Idle";
  let currentRigProfile = {};
  let latestRevision = -1;
  let activeGroup = null;
  let suspended = false;
  let disposed = false;

  function stopActiveGroup() {
    const previous = activeGroup;
    activeGroup = null;
    if (!previous) return;

    try {
      previous.stop();
    } catch {
      // A model may already have been disposed while a load was being replaced.
    }
  }

  function applyCurrentState() {
    if (disposed || suspended) return null;

    const groups = getAnimationGroups() ?? [];
    const selection = resolveBehaviorAnimation(
      currentState,
      currentRigProfile,
      groups,
    );
    const selectedGroup = selection
      ? groups.find((group) => group?.name === selection.name)
      : null;

    stopActiveGroup();
    if (!selectedGroup) return null;

    try {
      selectedGroup.start(selection.loop);
      activeGroup = selectedGroup;
      return selection;
    } catch {
      // Unsupported or malformed clips must not prevent the model from rendering.
      return null;
    }
  }

  return {
    setBehaviorState(state, rigProfile, revision) {
      if (disposed) return false;
      if (Number.isSafeInteger(revision)) {
        if (revision <= latestRevision) return false;
        latestRevision = revision;
      }

      currentState = BEHAVIOR_STATES.includes(state) ? state : "Idle";
      currentRigProfile =
        rigProfile && typeof rigProfile === "object" ? { ...rigProfile } : {};
      applyCurrentState();
      return true;
    },

    onModelLoading() {
      if (disposed) return;
      suspended = true;
      stopActiveGroup();
    },

    onModelLoaded() {
      if (disposed) return null;
      suspended = false;
      return applyCurrentState();
    },

    onModelLoadFailed() {
      if (disposed) return null;
      suspended = false;
      return applyCurrentState();
    },

    dispose() {
      if (disposed) return;
      suspended = true;
      stopActiveGroup();
      disposed = true;
    },
  };
}
