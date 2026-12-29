import { createCabinAudio } from "./cabinAudio.js";
import { createCabinEffects } from "./audioEffects.js";
import { DOOR_CONFIGURATION } from "@trainex/simulation-engine";

// TRAINEX independent media effects v1. The simulation store remains authoritative.
let enabled = false,
  gestureListeners = false;
let lastTrain = null,
  lastStatus = "IDLE",
  vigilanceActive = false;
let lastDetent = null;
let lastDoorSnapshot = null;
const movingDoorKeys = { left: null, right: null };
// Dedicated 2.5-second, non-vocal mechanical effects.
const doorClipSeconds = { OPENING: 2.5, CLOSING: 2.5 };
function stopDoorMotion() {
  for (const side of ["left", "right"]) {
    if (movingDoorKeys[side]) effects.stopKey(movingDoorKeys[side]);
    movingDoorKeys[side] = null;
  }
}
function syncDoorMotion(state, status, sessionId) {
  if (lastDoorSnapshot?.sessionId !== sessionId) stopDoorMotion();
  lastDoorSnapshot = { state, status, sessionId };
  if (!enabled || status !== "RUNNING") {
    stopDoorMotion();
    return;
  }
  for (const side of ["left", "right"]) {
    const motion = state?.[side + "DoorState"];
    const key = motion === "OPENING" || motion === "CLOSING"
      ? "door-" + side + "-" + motion.toLowerCase() : null;
    if (movingDoorKeys[side] === key) continue;
    if (movingDoorKeys[side]) effects.stopKey(movingDoorKeys[side]);
    movingDoorKeys[side] = key;
    if (!key) continue;
    const clip = doorClipSeconds[motion];
    const seconds = motion === "OPENING"
      ? DOOR_CONFIGURATION.openingSeconds : DOOR_CONFIGURATION.closingSeconds;
    const value = state?.[side + "DoorProgress"];
    const progress = Number.isFinite(value) ? Math.max(0, Math.min(1, value)) :
      motion === "OPENING" ? 0 : 1;
    const elapsed = motion === "OPENING" ? progress : 1 - progress;
    // Match the mechanical effect to the engine's door travel duration.
    // On pause/resume or unmute, start from the current travel position.
    if (elapsed < 1) effects.oneShot(key, 0.52, null, null, {
      rate: clip / seconds,
      offset: clip * elapsed,
    });
  }
}
let welcomeEnabled = true;
const detents = new Set([
  "EB",
  "B7",
  "B6",
  "B5",
  "B4",
  "B3",
  "B2",
  "B1",
  "N",
  "P1",
  "P2",
  "P3",
  "P4",
]);
const effects = createCabinEffects();
const cabinAudio = createCabinAudio({
  getContext: () => null,
  isEnabled: () => enabled,
  getReady: () => Promise.resolve(),
  playVoiceClip: (key, done) =>
    effects.oneShot("voice-" + key, 0.7, done),
});
function unlockOnGesture() {
  if (enabled && globalThis.navigator?.userActivation?.isActive !== false)
    effects.unlock();
}
function installGestureListeners() {
  if (gestureListeners) return;
  gestureListeners = true;
  // Capture before the Unity canvas consumes the pointer event.
  for (const type of ["pointerdown", "pointerup", "keydown", "touchend"])
    window.addEventListener(type, unlockOnGesture, {
      capture: true,
      passive: true,
    });
}
function syncRailAudio(state, status) {
  lastTrain = state;
  lastStatus = status;
  const running = enabled && status === "RUNNING";
  const speed = Math.max(0, Number(state?.speed) || 0);
  // Smooth low-speed onset, no playback-rate warping of the recorded train.
  const t = Math.min(1, Math.max(0, speed / 5));
  const motion = t * t * (3 - 2 * t);
  const ratio = Math.sqrt(Math.min(1, speed / 100));
  if (running)
    effects.setRunning(speed <= 0.05 ? 0 : motion * (0.18 + 0.32 * ratio));
  else effects.stopRunning();
  effects.setLoop("horn", running && state?.hornActive === true ? 0.72 : 0);
}
function setVigilanceAlert(active) {
  vigilanceActive = !!active;
  effects.setLoop("vigilance", enabled && vigilanceActive ? 1 : 0);
}
function syncDoorAnnouncements(state, status, sessionId) {
  syncDoorMotion(state, status, sessionId);
  const handle = state?.masterHandle;
  const previous = lastDetent;
  lastDetent = { handle, status, sessionId };
  if (
    status === "RUNNING" &&
    enabled &&
    previous?.status === "RUNNING" &&
    previous.sessionId === sessionId &&
    detents.has(previous.handle) &&
    detents.has(handle) &&
    previous.handle !== handle
  ) {
    effects.masterClick();
  }
  if (status !== "RUNNING" || previous?.sessionId !== sessionId)
    effects.stopMaster();
  try {
    cabinAudio.sync(state, status, sessionId, { welcomeEnabled });
  } catch (error) {
    console.warn("TRAINEX PA:", error);
  }
  // Stop warning output on pause/end even if a view has already unmounted.
  if (status !== "RUNNING") setVigilanceAlert(false);
}
export const audioService = {
  setCabinWelcomeEnabled: (value) => {
    welcomeEnabled = Boolean(value);
  },
  armCabinIntroV3: () => cabinAudio.armIntro(),
  cancelCabinIntroV3: () => cabinAudio.cancelIntro(),
  cancelCabinAudioV3: () => {
    cabinAudio.cancel();
    stopDoorMotion();
    effects.stopKey("click");
    effects.stopMaster();
  },
  playCabinButtonClick: (type) => {
    if (enabled && type !== "HORN_SET") effects.oneShot("click", 1);
  },
  async playCabinWelcomeVoice() {
    const ready = audioService.enable();
    if (enabled) cabinAudio.welcome();
    await ready;
  },
  async playCabinWelcome() {
    return audioService.playCabinWelcomeVoice();
  },
  syncRailAudio,
  syncDoorAnnouncements,
  isEnabled: () => enabled,
  async enable() {
    enabled = true;
    installGestureListeners();
    unlockOnGesture();
    try {
      cabinAudio.preload();
    } catch (error) {
      console.warn("TRAINEX PA preload:", error);
    }
    syncRailAudio(lastTrain, lastStatus);
    if (lastDoorSnapshot) syncDoorMotion(lastDoorSnapshot.state, lastDoorSnapshot.status, lastDoorSnapshot.sessionId);
    setVigilanceAlert(vigilanceActive);
  },
  mute() {
    enabled = false;
    cabinAudio.cancel();
    stopDoorMotion();
    effects.stopAll();
  },
  setVigilanceAlert,
  async playTestTone() {
    if (enabled) effects.oneShot("test", 0.8);
  },
  getDiagnostics: () => ({
    enabled,
    status: lastStatus,
    effects: effects.diagnostics(),
  }),
};
