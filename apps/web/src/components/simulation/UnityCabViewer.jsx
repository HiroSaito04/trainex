import SimulatorOverlay from "./SimulatorOverlay.jsx";
import { useEffect, useMemo, useRef, useState } from "react";
import { serializeUnityState } from "./unityState.js";
import {
  getTrainexSnapshot,
  subscribeTrainex,
} from "../../integrations/trainexClient.js";
import { audioService } from "../../services/audioService.js";

/** Embedded TRAINEX Unity Web build. Browser simulation-engine is authoritative. */
import "../../assets/styles/components/UnityCabViewer.css";
import MobileCameraLookPad from "./MobileCameraLookPad.jsx";

function MobileCameraControls({ loaded, unityRef }) {
  const held = useRef(new Map());
  const [active, setActive] = useState([]);
  const send = () => {
    const sum = { x: 0, y: 0, z: 0 };
    for (const { vector } of held.current.values()) {
      sum.x += vector[0];
      sum.z += vector[1];
    }
    const magnitude = Math.max(1, Math.hypot(sum.x, sum.z));
    sum.x = (sum.x / magnitude) * 0.35;
    sum.z = (sum.z / magnitude) * 0.35;
    if (loaded && unityRef.current) {
      try {
        unityRef.current.SendMessage(
          "TRAINEX_Bridge",
          "SetCameraMotion",
          JSON.stringify(sum),
        );
      } catch (error) {
        console.warn("TRAINEX camera input:", error);
      }
    }
  };
  const clear = () => {
    held.current.clear();
    setActive([]);
    send();
  };
  useEffect(() => {
    if (!loaded) return;
    const timer = window.setInterval(() => {
      if (held.current.size) send();
    }, 100);
    const visibility = () => {
      if (document.hidden) clear();
    };
    window.addEventListener("blur", clear);
    document.addEventListener("visibilitychange", visibility);
    document.addEventListener("fullscreenchange", clear);
    window.screen.orientation?.addEventListener?.("change", clear);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener("blur", clear);
      document.removeEventListener("visibilitychange", visibility);
      document.removeEventListener("fullscreenchange", clear);
      window.screen.orientation?.removeEventListener?.("change", clear);
      held.current.clear();
      send();
    };
  }, [loaded, unityRef]);
  const directions = [
    ["forward", "↑", "Move forward", [0, 1]],
    ["left", "←", "Move left", [-1, 0]],
    ["back", "↓", "Move backward", [0, -1]],
    ["right", "→", "Move right", [1, 0]],
  ];
  const end = (e) => {
    if (held.current.delete(e.pointerId)) {
      setActive([...held.current.values()].map((v) => v.id));
      send();
    }
  };
  if (!loaded) return null;
  return (
    <div className="t3d-mobile-pad" role="group" aria-label="Camera movement">
      {directions.map(([id, icon, label, vector]) => (
        <button
          key={id}
          type="button"
          className={`t3d-pad-arm t3d-pad-${id}`}
          aria-label={label}
          data-held={active.includes(id)}
          onPointerDown={(e) => {
            if (e.button !== 0) return;
            e.preventDefault();
            e.stopPropagation();
            e.currentTarget.setPointerCapture(e.pointerId);
            held.current.set(e.pointerId, { id, vector });
            setActive([...held.current.values()].map((v) => v.id));
            send();
          }}
          onPointerUp={end}
          onPointerCancel={end}
          onLostPointerCapture={end}
          onClick={(e) => e.stopPropagation()}
        >
          <span aria-hidden="true">{icon}</span>
        </button>
      ))}
    </div>
  );
}

// The canvas stage itself enters fullscreen; outside controls never consume its height.
function useSimulationFullscreen() {
  const stageRef = useRef(null);
  const [native, setNative] = useState(false);
  const [fallback, setFallback] = useState(false);
  useEffect(() => {
    const changed = () =>
      setNative(document.fullscreenElement === stageRef.current);
    const escape = (e) => {
      if (e.key === "Escape") setFallback(false);
    };
    document.addEventListener("fullscreenchange", changed);
    document.addEventListener("keydown", escape);
    return () => {
      document.removeEventListener("fullscreenchange", changed);
      document.removeEventListener("keydown", escape);
    };
  }, []);
  useEffect(() => {
    if (!fallback) return;
    const before = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.body.style.overflow = before;
    };
  }, [fallback]);
  const toggleExpanded = async () => {
    const stage = stageRef.current;
    if (fallback) {
      setFallback(false);
      return;
    }
    if (!stage) return;
    if (document.fullscreenElement === stage) {
      try {
        await document.exitFullscreen();
      } catch (err) {
        console.warn("Fullscreen exit", err);
      }
      return;
    }
    if (stage.requestFullscreen) {
      try {
        await stage.requestFullscreen();
        return;
      } catch {
        /* Browser denied fullscreen: use viewport-sized fallback. */
      }
    }
    setFallback(true);
  };
  return { stageRef, expanded: native || fallback, fallback, toggleExpanded };
}

// TRAINEX direct canvas input. Preserve down/up even between Unity frames.
function bindCabPointer(canvas, unityRef, readyRef, releaseHorn) {
  let active = null,
    moveFrame = 0,
    latestMove = null;
  const send = (method, payload) => {
    try {
      const unity = unityRef.current;
      if (!unity) return;
      if (payload === undefined) unity.SendMessage("TRAINEX_Bridge", method);
      else unity.SendMessage("TRAINEX_Bridge", method, JSON.stringify(payload));
    } catch (error) {
      console.warn("TRAINEX pointer:", error);
    }
  };
  // Match the media query used to show the movement and look pads.
  const padMedia = window.matchMedia(
    "(pointer: coarse), (any-pointer: coarse) and (max-width: 900px)",
  );
  let sentCameraMode = null;
  const setCameraMode = (padsOnly) => {
    const mode = padsOnly ? "pads" : "desktop";
    if (sentCameraMode === mode || !unityRef.current) return;
    try {
      unityRef.current.SendMessage(
        "TRAINEX_Bridge",
        "SetCameraInputMode",
        mode,
      );
      sentCameraMode = mode;
    } catch (error) {
      console.warn("TRAINEX camera mode:", error);
    }
  };
  const syncCameraMode = () => setCameraMode(padMedia.matches);
  syncCameraMode();
  padMedia.addEventListener?.("change", syncCameraMode);
  const packet = (e, phase) => {
    const rect = canvas.getBoundingClientRect();
    if (!rect.width || !rect.height) return null;
    return {
      phase,
      x: (e.clientX - rect.left) / rect.width,
      y: 1 - (e.clientY - rect.top) / rect.height,
      cssY: rect.bottom - e.clientY,
      cssWidth: rect.width,
      cssHeight: rect.height,
      touch: e.pointerType !== "mouse",
    };
  };
  const down = (e) => {
    if (!readyRef.current) return;
    // Touch/pen must never drive native mouse-look. A genuine desktop
    // mouse can restore desktop input. Do not switch modes mid-drag.
    if (active === null)
      setCameraMode(padMedia.matches || e.pointerType !== "mouse");
    if (active !== null || e.button !== 0) return;
    const data = packet(e, "down");
    if (!data) return;
    e.preventDefault();
    active = e.pointerId;
    try {
      canvas.setPointerCapture(active);
    } catch {}
    if (e.pointerType === "mouse") canvas.focus({ preventScroll: true });
    send("QueueCabPointer", data);
  };
  const flushMove = () => {
    if (moveFrame) cancelAnimationFrame(moveFrame);
    moveFrame = 0;
    if (latestMove) send("QueueCabPointer", latestMove);
    latestMove = null;
  };
  const move = (e) => {
    if (e.pointerId !== active) return;
    latestMove = packet(e, "move");
    if (!moveFrame) moveFrame = requestAnimationFrame(flushMove);
  };
  const up = (e) => {
    if (e.pointerId !== active) return;
    flushMove();
    const data = packet(e, "up");
    active = null;
    if (data) send("QueueCabPointer", data);
    else send("CancelInput");
    try {
      if (canvas.hasPointerCapture(e.pointerId))
        canvas.releasePointerCapture(e.pointerId);
    } catch {}
  };
  const cancel = () => {
    const id = active;
    active = null;
    if (moveFrame) cancelAnimationFrame(moveFrame);
    moveFrame = 0;
    latestMove = null;
    const released = releaseHorn();
    send("CancelInput");
    try {
      if (id !== null && canvas.hasPointerCapture(id))
        canvas.releasePointerCapture(id);
    } catch {}
    return released;
  };
  const lost = (e) => {
    if (e.pointerId === active) cancel();
  };
  const visibility = () => {
    if (document.hidden) cancel();
  };
  const listeners = [
    ["pointerdown", down],
    ["pointermove", move],
    ["pointerup", up],
    ["pointercancel", lost],
    ["lostpointercapture", lost],
  ];
  for (const [name, fn] of listeners)
    canvas.addEventListener(name, fn, { passive: false });
  window.addEventListener("pointerup", up);
  window.addEventListener("pointercancel", lost);
  window.addEventListener("blur", cancel);
  document.addEventListener("visibilitychange", visibility);
  document.addEventListener("fullscreenchange", cancel);
  window.screen.orientation?.addEventListener?.("change", cancel);
  return {
    cancel,
    dispose() {
      padMedia.removeEventListener?.("change", syncCameraMode);
      for (const [name, fn] of listeners) canvas.removeEventListener(name, fn);
      window.removeEventListener("pointerup", up);
      window.removeEventListener("pointercancel", lost);
      window.removeEventListener("blur", cancel);
      document.removeEventListener("visibilitychange", visibility);
      document.removeEventListener("fullscreenchange", cancel);
      window.screen.orientation?.removeEventListener?.("change", cancel);
      cancel();
    },
  };
}
// TRAINEX extended state bridge
function serializeCabState(trainState, sessionStatus) {
  const raw = trainState ?? {},
    display = raw.display ?? {};
  const authorized = raw.departureAuthorized ?? display.departureAuthorized;
  return {
    ...serializeUnityState(trainState, sessionStatus),
    emergencyBrakeReleasing: Boolean(
      raw.emergencyBrakeReleasing ?? display.emergencyBrakeReleasing,
    ),
    hasDepartureAuthorization: typeof authorized === "boolean",
    departureAuthorized: Boolean(authorized),
  };
}

// TRAINEX browser local clock (24-hour, local date)
function localCabClock() {
  const now = new Date(),
    pad = (n) => String(n).padStart(2, "0");
  return {
    clock:
      pad(now.getHours()) +
      ":" +
      pad(now.getMinutes()) +
      ":" +
      pad(now.getSeconds()),
    date:
      pad(now.getMonth() + 1) +
      "/" +
      pad(now.getDate()) +
      "/" +
      now.getFullYear(),
  };
}

// TRAINEX_SIM_DOWNLOAD_V1: one versioned download cache, separate from playback.
const downloadCachePrefix = "trainex-unity-download-v1-";
const startupKeys = ["loaderUrl", "frameworkUrl", "dataUrl", "codeUrl"];
const startupTypes = ["text/javascript", "text/javascript", "application/octet-stream", "application/wasm"];
const mb = (bytes) => (bytes / 1000000).toFixed(1);
const cabLog = (event, details = {}) => console.info(`[TRAINEX 3D] ${event}`, details);
let unityShutdown = Promise.resolve();
let unityReloadRequired = false;

function abortCheck(signal) {
  if (signal.aborted) throw new DOMException("Download canceled", "AbortError");
}
function deadline(promise, milliseconds, message) {
  let timer;
  return Promise.race([promise, new Promise((_, reject) => {
    timer = setTimeout(() => reject(new Error(message)), milliseconds);
  })]).finally(() => clearTimeout(timer));
}
async function planCabDownload(manifest, signal) {
  if (!/^[a-f0-9]{64}$/.test(manifest.buildId ?? ""))
    throw new Error("Simulator size metadata is missing. Rebuild using TRAINEX > Control Panel > Build website.");
  const files = startupKeys.map((key, i) => {
    const url = new URL(manifest[key], window.location.href);
    const size = manifest.assetBytes?.[key];
    if (url.origin !== window.location.origin || !url.pathname.startsWith("/unity/trainex/Build/") || !Number.isSafeInteger(size) || size <= 0)
      throw new Error("Simulator download manifest is invalid. Rebuild WebGL.");
    url.searchParams.set("trainexBuild", manifest.buildId);
    return { key, url: url.href, size, type: startupTypes[i], cached: false };
  });
  let cache = null;
  const cacheName = downloadCachePrefix + manifest.buildId;
  try { if (window.caches) cache = await caches.open(cacheName); }
  catch (error) { console.warn("[TRAINEX 3D] Download cache unavailable", error); }
  if (cache) {
    try {
      for (const file of files) {
        abortCheck(signal);
        const hit = await cache.match(file.url);
        file.cached = hit?.headers.get("X-Trainex-Bytes") === String(file.size);
        // No body read during consent check.
        if (hit?.body) void hit.body.cancel().catch(() => {});
      }
    } catch (error) {
      abortCheck(signal);
      console.warn("[TRAINEX 3D] Cache inspection failed; ask before downloading", error);
      cache = null;
      files.forEach((file) => { file.cached = false; });
    }
  }
  abortCheck(signal);
  const total = files.reduce((sum, file) => sum + file.size, 0);
  const missing = files.filter((file) => !file.cached).reduce((sum, file) => sum + file.size, 0);
  cabLog("Download plan", { build: manifest.buildId.slice(0, 12), totalMB: mb(total), missingMB: mb(missing), savedMB: mb(total - missing) });
  return { files, cache, cacheName, total, missing };
}
async function readCabBlob(response, file, signal, onBytes) {
  if (!response.ok || response.headers.get("Content-Type")?.includes("text/html"))
    throw new Error(`Could not download ${file.key} (${response.status}).`);
  let bytes = 0;
  let blob;
  if (response.body && typeof TransformStream === "function") {
    const stream = response.body.pipeThrough(new TransformStream({
      transform(chunk, controller) {
        abortCheck(signal);
        bytes += chunk.byteLength;
        if (bytes > file.size) throw new Error(`Unexpected size for ${file.key}. Rebuild or redeploy the simulator.`);
        onBytes(bytes);
        controller.enqueue(chunk);
      },
    }));
    blob = await new Response(stream, { headers: { "Content-Type": file.type } }).blob();
  } else {
    blob = await response.blob();
    bytes = blob.size;
    onBytes(bytes);
  }
  abortCheck(signal);
  if (blob.size !== file.size)
    throw new Error(`Unexpected size for ${file.key}: ${blob.size} vs ${file.size}. Rebuild or redeploy the simulator.`);
  return blob.type === file.type ? blob : blob.slice(0, blob.size, file.type);
}
async function prepareCabAssets(plan, signal, onProgress, objectUrls) {
  const assets = {};
  let completed = 0;
  let lastPaint = 0;
  let allSaved = Boolean(plan.cache);
  const paint = (bytes, force = false) => {
    const now = performance.now();
    if (force || now - lastPaint >= 100) {
      lastPaint = now;
      onProgress(bytes);
    }
  };
  paint(0, true);
  // Sequential streaming: no parallel full-size ArrayBuffer copies in our code.
  for (const file of plan.files) {
    abortCheck(signal);
    let blob;
    if (file.cached) {
      const hit = await plan.cache.match(file.url);
      if (!hit) throw new Error("Saved simulator files were evicted. Press Start to check the new download size.");
      blob = await hit.blob();
      if (blob.size !== file.size) {
        await plan.cache.delete(file.url);
        throw new Error("Saved simulator file is incomplete. Press Start to authorize a fresh download.");
      }
      if (blob.type !== file.type) blob = blob.slice(0, blob.size, file.type);
      cabLog("Cache hit", { file: file.key, MB: mb(file.size) });
    } else {
      cabLog("Downloading", { file: file.key, MB: mb(file.size) });
      const response = await fetch(file.url, { cache: "no-store", signal });
      blob = await readCabBlob(response, file, signal, (bytes) => paint(completed + bytes));
      completed += file.size;
      paint(completed, true);
      if (plan.cache) {
        try {
          await plan.cache.put(file.url, new Response(blob, { headers: {
            "Content-Type": file.type, "Content-Length": String(file.size), "X-Trainex-Bytes": String(file.size),
          } }));
          cabLog("Download saved", { file: file.key, MB: mb(file.size) });
        } catch (error) {
          allSaved = false;
          console.warn("[TRAINEX 3D] Could not save simulator download; next visit may require permission again", error);
        }
      }
    }
    abortCheck(signal);
    const objectUrl = URL.createObjectURL(blob);
    objectUrls.push(objectUrl);
    assets[file.key] = objectUrl;
  }
  // Only retire obsolete versions from OUR cache namespace after all new files are saved.
  // Never clear UnityCache, website caches, user data, or the active download on End.
  if (allSaved) {
    try {
      for (const key of await caches.keys())
        if (key.startsWith(downloadCachePrefix) && key !== plan.cacheName) await caches.delete(key);
    } catch (error) { console.warn("[TRAINEX 3D] Old version cache housekeeping", error); }
  }
  paint(completed, true);
  return { assets, allSaved };
}

export default function UnityCabViewer({
  trainState,
  ready,
  sessionStatus,
  sendInput,
  sessionActions,
}) {
  const viewport = useSimulationFullscreen();
  const canvasRef = useRef(null);
  const unityRef = useRef(null);
  // TRAINEX explicit launch gate: no manifest, loader, or WebGL until Start.
  const [bootAttempt, setBootAttempt] = useState(0);
  const [booting, setBooting] = useState(false);
  const bootLock = useRef(false);
  const fatalRef = useRef(false);
  const consentResolver = useRef(null);
  const resetInProgress = useRef(false);
  const actionLock = useRef(false);
  const assetsReady = useRef(false);
  const previousSessionStatus = useRef(sessionStatus);
  const [consent, setConsent] = useState(null);
  const [download, setDownload] = useState(null);
  const [cacheWarning, setCacheWarning] = useState(false);
  const resolveConsent = (approved) => {
    const resolve = consentResolver.current;
    consentResolver.current = null;
    setConsent(null);
    resolve?.(approved);
  };
  function stopViewer(reason) {
    cabLog("Stop requested", { reason });
    resolveConsent(false);
    pointerRef.current?.cancel();
    pendingStart.current = false;
    assetsReady.current = false;
    bootLock.current = false;
    setBooting(false);
    setLoaded(false);
    setSceneReady(false);
    setBootAttempt(0);
  }
  const pendingStart = useRef(false);
  const [phase, setPhase] = useState("Ready to launch");
  const [progress, setProgress] = useState(0);
  const [error, setError] = useState("");
  const [loaded, setLoaded] = useState(false);
  // TRAINEX cabin PA v3: Unity emits ready only after its splash and first frame.
  const [sceneReady, setSceneReady] = useState(false);
  const [busy, setBusy] = useState(false);
  const state = useMemo(
    () => serializeCabState(trainState, sessionStatus),
    [trainState, sessionStatus],
  );
  const stateRef = useRef(state);
  stateRef.current = state;
  const sendRef = useRef(sendInput);
  sendRef.current = sendInput;
  const readyRef = useRef(ready);
  readyRef.current = ready;
  const previousPayload = useRef("");
  // TRAINEX responsive input priority
  const pointerRef = useRef(null);
  const hornHeld = useRef(false);
  const releaseHorn = () => {
    if (!hornHeld.current) return Promise.resolve();
    hornHeld.current = false;
    if (!readyRef.current) return Promise.resolve();
    return Promise.resolve(
      sendRef.current?.({
        type: "HORN_SET",
        value: false,
        source: "3d",
        sessionId: getTrainexSnapshot().sessionId,
      }),
    ).catch(() => {});
  };
  const releaseRef = useRef(releaseHorn);
  releaseRef.current = releaseHorn;
  useEffect(() => {
    audioService.setVigilanceAlert(ready && state.vigilanceBuzzer);
    return () => audioService.setVigilanceAlert(false);
  }, [ready, state.vigilanceBuzzer]);
  useEffect(() => {
    if (!ready) hornHeld.current = false;
  }, [ready]);

  useEffect(() => {
    if (!bootAttempt) return;
    let canceled = false,
      instance = null,
      script = null;
    let readyTimer = null, sceneSignaled = false, createStarted = false, createSettled = false;
    let loadedFactory = null;
    const objectUrls = [];
    const priorShutdown = unityShutdown;
    previousPayload.current = "";
    cabLog("Launch requested");
    const controller = new AbortController();
    const release = () => {
      void releaseRef.current();
    };
    const visibility = () => {
      if (document.hidden) release();
    };
    window.addEventListener("blur", release);
    document.addEventListener("visibilitychange", visibility);
    let failed = false;
    const fatal = (message) => {
      if (canceled || failed) return true;
      failed = true;
      fatalRef.current = true;
      console.error("TRAINEX Unity runtime:", message);
      unityRef.current = null;
      pendingStart.current = false;
      bootLock.current = false;
      setBooting(false);
      setLoaded(false);
      setSceneReady(false);
      setError("The 3D runtime stopped unexpectedly. Try Start again; reload the page if cleanup cannot finish.");
      setBootAttempt(0);
      return true;
    };
    const canvas = canvasRef.current;
    const contextLost = (event) => {
      event.preventDefault();
      fatal("WebGL context lost");
    };
    canvas?.addEventListener("webglcontextlost", contextLost);
    const onCommand = (event) => {
      if (canceled || failed || !readyRef.current || !sendRef.current) return;
      const detail = event.detail ?? {};
      if (typeof detail.type !== "string" || !detail.type) return;
      const value =
        detail.value === ""
          ? null
          : detail.value === "true"
            ? true
            : detail.value === "false"
              ? false
              : detail.value;
      // Ignore the legacy red reset control in older Unity builds.
      if (
        ["EMERGENCY_BRAKE_RELEASE", "EMERGENCY_BRAKE_RESET"].includes(
          detail.type,
        )
      )
        return;
      const type = detail.type;
      if (
        [
          "DOOR_ENABLE_SET",
          "DOOR_OPEN_REQUEST",
          "DOOR_CLOSE_REQUEST",
          "VIGILANCE_ACKNOWLEDGE",
        ].includes(type)
      )
        void audioService.playCabinButtonClick(type);
      if (type === "HORN_SET") hornHeld.current = value === true;
      Promise.resolve()
        .then(() => {
          if (canceled || failed) return;
          return sendRef.current({
            type,
            value,
            source: "3d",
            sessionId: getTrainexSnapshot().sessionId,
          });
        })
        .then((result) => {
          if (result?.accepted === false)
            setError(result.reason ?? "TRAINEX rejected the command.");
        })
        .catch((err) => setError(String(err?.message ?? err)));
    };
    const onUnityReady = () => {
      if (!canceled && !failed) {
        sceneSignaled = true;
        clearTimeout(readyTimer);
        cabLog("Cabin first frame ready");
        setSceneReady(true);
      }
    };
    window.addEventListener("trainex-unity-command", onCommand);
    window.addEventListener("trainex-unity-ready", onUnityReady);
    async function initialize() {
      try {
        setPhase("Waiting for previous 3D runtime to release…");
        await deadline(priorShutdown, 30000, "Previous runtime is still releasing. Wait a moment and press Start again.");
        if (canceled) return;
        if (unityReloadRequired) throw new Error("The previous Unity runtime did not finish shutting down. Reload this page before starting again.");
        const result = await fetch("/unity/trainex-manifest.json", {
          cache: "no-cache",
          signal: controller.signal,
        });
        if (!result.ok)
          throw new Error(
            "Unity Web build missing. In Unity use TRAINEX > Control Panel > Build website.",
          );
        const manifest = await result.json();
        if (canceled) return;
        if (
          !manifest?.loaderUrl ||
          !manifest?.dataUrl ||
          !manifest?.codeUrl ||
          !manifest?.frameworkUrl
        )
          throw new Error("Unity manifest is incomplete. Rebuild Unity Web.");
        const plan = await planCabDownload(manifest, controller.signal);
        if (canceled) return;
        setDownload({ total: plan.total, missing: plan.missing, received: 0, complete: false });
        if (plan.missing > 0) {
          setPhase("Download permission required");
          const approved = await new Promise((resolve) => {
            consentResolver.current = resolve;
            setConsent({ total: plan.total, missing: plan.missing, saved: plan.total - plan.missing });
          });
          cabLog(approved ? "Download approved" : "Download declined", { MB: mb(plan.missing) });
          if (!approved || canceled) {
            if (!canceled) stopViewer("download declined");
            return;
          }
        } else {
          cabLog("All startup files cached; no download permission needed");
        }
        setPhase(plan.missing ? "Downloading simulator files…" : "Reading saved simulator files…");
        const prepared = await prepareCabAssets(plan, controller.signal, (received) => {
          if (!canceled) setDownload({ total: plan.total, missing: plan.missing, received, complete: false });
        }, objectUrls);
        if (canceled) return;
        if (!startupKeys.every((key) => prepared.assets[key])) throw new Error("Simulator download incomplete.");
        assetsReady.current = true;
        cabLog("All startup assets validated; initialization allowed");
        setDownload({ total: plan.total, missing: plan.missing, received: plan.missing, complete: true });
        setCacheWarning(!prepared.allSaved);
        setPhase("Initializing 3D runtime…");
        const assets = prepared.assets;
        await new Promise((resolve, reject) => {
          script = document.createElement("script");
          script.src = assets.loaderUrl;
          const abort = () => { script.remove(); reject(new DOMException("Launch canceled", "AbortError")); };
          const done = (fn) => { controller.signal.removeEventListener("abort", abort); fn(); };
          script.onload = () => done(resolve);
          script.onerror = () => done(() => reject(new Error("Could not load Unity Web runtime.")));
          controller.signal.addEventListener("abort", abort, { once: true });
          document.body.appendChild(script);
        });
        if (canceled || !canvas) return;
        loadedFactory = window.createUnityInstance;
        if (typeof loadedFactory !== "function")
          throw new Error("Unity loader did not define createUnityInstance.");
        const settings = {
          dataUrl: assets.dataUrl,
          frameworkUrl: assets.frameworkUrl,
          codeUrl: assets.codeUrl,
          streamingAssetsUrl:
            manifest.streamingAssetsUrl ?? "/unity/trainex/StreamingAssets",
          companyName: "TRAINEX",
          productName: "TRAINEX Unity Driver Cabin",
          productVersion: "0.1",
          // Unity's IndexedDB data cache can reuse unchanged data after validation.
          // Build names may be stable, so do not mark them immutable.
          // TRAINEX_SIM_DOWNLOAD_V1: object URLs are backed by our versioned download cache.
          // Unity must not persist another copy of these same startup files.
          cacheControl: () => "no-store",
          errorHandler: fatal,
          showBanner: (message, type) => {
            if (type === "error") fatal(message);
            else console.warn(message);
          },
          // Unity manages the backing buffer at the browser’s native device pixel ratio.
          // Do not set devicePixelRatio=1 or manually resize the drawing buffer.
          // TRAINEX_CABIN_MOBILE_GPU_BUDGET_V1
          // Limit backing-buffer cost on high-DPR touch phones/tablets only.
          ...((/Android|iPhone|iPad|iPod/i.test(navigator.userAgent) ||
              (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1))
              ? { devicePixelRatio: Math.min(window.devicePixelRatio || 1, 2) }
              : {}),
          matchWebGLToCanvasSize: true,
        };
        cabLog("Creating Unity instance");
        createStarted = true;
        const launchTimer = setTimeout(() => fatal("Unity initialization timed out"), 120000);
        try {
          instance = await loadedFactory(canvas, settings, (p) => {
            if (canceled || failed) return;
            setProgress(Math.round(100 * p));
            setPhase("Initializing interactive driver cabin…");
          });
        } finally { clearTimeout(launchTimer); createSettled = true; }
        if (canceled || failed) return; // The single teardown path owns Quit().
        unityRef.current = instance;
        setLoaded(true);
        setProgress(100);
        setPhase("Preparing cabin instruments…");
        cabLog("Unity instance initialized");
        if (!sceneSignaled) readyTimer = setTimeout(() => fatal("Cabin ready event timed out"), 30000);
      } catch (err) {
        if (!canceled && !failed) {
          console.error("[TRAINEX 3D] Launch failed", err);
          setError(String(err?.message ?? err));
          setPhase("Unity unavailable");
          if (createStarted && !instance) unityReloadRequired = true;
          stopViewer("launch failed");
        }
      }
    }
    const initTask = initialize();
    return () => {
      canceled = true;
      controller.abort();
      clearTimeout(readyTimer);
      const resolve = consentResolver.current;
      consentResolver.current = null;
      resolve?.(false);
      release();
      pointerRef.current?.cancel();
      canvas?.removeEventListener("webglcontextlost", contextLost);
      script?.remove();
      window.removeEventListener("blur", release);
      document.removeEventListener("visibilitychange", visibility);
      window.removeEventListener("trainex-unity-command", onCommand);
      window.removeEventListener("trainex-unity-ready", onUnityReady);
      audioService.cancelCabinAudioV3();
      unityRef.current = null;
      previousPayload.current = "";
      // Wait for an in-flight initializer before quitting. This prevents two
      // WASM heaps/contexts overlapping on a route change or rapid restart.
      const cleanup = (async () => {
        await initTask;
        await priorShutdown;
        if (instance) {
          cabLog("Quitting Unity playback runtime");
          await instance.Quit();
          instance = null;
        } else if (createStarted && createSettled) {
          // A rejected createUnityInstance may have allocated a partial runtime.
          unityReloadRequired = true;
        }
        if (canvas) { canvas.width = 1; canvas.height = 1; }
        objectUrls.splice(0).forEach((url) => URL.revokeObjectURL(url));
        if (loadedFactory && window.createUnityInstance === loadedFactory) delete window.createUnityInstance;
        loadedFactory = null;
        cabLog("Playback resources released; simulator download cache retained", { reloadRequired: unityReloadRequired });
      })();
      unityShutdown = cleanup.catch((error) => {
        unityReloadRequired = true;
        console.warn("[TRAINEX 3D] Runtime cleanup failed", error);
      });
    };
  }, [bootAttempt]);
  // Read accepted state directly from the authoritative store, before React rendering.
  useEffect(() => {
    if (!loaded || !sceneReady) return;
    let frame = 0;
    let previousControls = "";
    const read = () => {
      const snap = getTrainexSnapshot();
      return serializeCabState(snap.trainState, snap.sessionStatus);
    };
    const flush = (current = read()) => {
      if (!unityRef.current) return;
      const payload = JSON.stringify({ ...current, ...localCabClock() });
      if (payload === previousPayload.current) return;
      try {
        unityRef.current.SendMessage(
          "TRAINEX_Bridge",
          "ApplyTrainStateJson",
          payload,
        );
        previousPayload.current = payload;
      } catch (error) {
        console.warn("TRAINEX state bridge:", error);
      }
    };
    const controls = () => {
      const current = read();
      const {
        speed,
        distanceMeters,
        acceleration,
        accelerationMps2,
        ...discrete
      } = current;
      const signature = JSON.stringify(discrete);
      if (signature !== previousControls) {
        previousControls = signature;
        if (!frame)
          frame = requestAnimationFrame(() => {
            frame = 0;
            flush();
          });
      }
    };
    const unsubscribe = subscribeTrainex(controls);
    controls();
    const interval = window.setInterval(() => flush(), 100);
    return () => {
      unsubscribe();
      cancelAnimationFrame(frame);
      window.clearInterval(interval);
    };
  }, [loaded, sceneReady]);
  useEffect(() => {
    if (!loaded || !sceneReady || !canvasRef.current) return;
    const binding = bindCabPointer(canvasRef.current, unityRef, readyRef, () =>
      releaseRef.current(),
    );
    pointerRef.current = binding;
    return () => {
      binding.dispose();
      pointerRef.current = null;
    };
  }, [loaded, sceneReady]);
  useEffect(() => {
    if (!ready) pointerRef.current?.cancel();
  }, [ready]);
  useEffect(() => {
    if (!assetsReady.current || !loaded || !sceneReady || !pendingStart.current) return;
    pendingStart.current = false;
    bootLock.current = false;
    setBooting(false);
    if (!["RUNNING", "PAUSED"].includes(sessionStatus)) {
      void invoke("start");
    }
  }, [loaded, sceneReady]);
  useEffect(() => {
    const wasActive = ["RUNNING", "PAUSED"].includes(previousSessionStatus.current);
    previousSessionStatus.current = sessionStatus;
    if (wasActive && ["ENDED", "IDLE"].includes(sessionStatus) && !resetInProgress.current && bootAttempt)
      clearSessionPlayback("shared session ended");
  }, [sessionStatus, bootAttempt]);
  function clearSessionPlayback(reason) {
    pendingStart.current = false;
    previousPayload.current = "";
    pointerRef.current?.cancel();
    void releaseRef.current();
    audioService.cancelCabinAudioV3();
    cabLog("Session cleared; initialized runtime and download cache retained", { reason });
  }
  async function invoke(action) {
    if (actionLock.current || bootLock.current) return;
    if (action === "start" && !loaded) {
      if (fatalRef.current) {
        fatalRef.current = false;
      }
      if (bootLock.current) return;
      bootLock.current = true;
      pendingStart.current = true;
      assetsReady.current = false;
      // Unlock audio on the actual user gesture, not after the download.
      void audioService.enable().catch(() => {});
      setError("");
      setProgress(0);
      setDownload(null);
      setConsent(null);
      setCacheWarning(false);
      setPhase("Checking simulator download…");
      setBooting(true);
      setSceneReady(false);
      setBootAttempt((n) => n + 1);
      return;
    }
    if (!assetsReady.current || !loaded || !sceneReady || !unityRef.current) return;
    const callback = sessionActions?.[action];
    if (typeof callback !== "function") return;
    actionLock.current = true;
    // The shared audio service announces only after Start is accepted.
    setBusy(true);
    setError("");
    if (action === "reset") resetInProgress.current = true;
    cabLog("Session action", { action });
    try {
      if (["pause", "reset", "end"].includes(action)) {
        audioService.cancelCabinAudioV3();
        await pointerRef.current?.cancel();
        await releaseHorn();
      }
      const result = await callback();
      if (result?.accepted === false) {
        if (action === "start") audioService.cancelCabinIntroV3();
        setError(result.reason ?? "Session rejected.");
        cabLog("Session rejected", { action });
      } else if (action === "end") {
        clearSessionPlayback("End accepted");
      } else if (action === "reset") {
        previousPayload.current = "";
        cabLog("Reset: session input and audio cleared; runtime retained for immediate replay");
      }
    } catch (err) {
      if (action === "start") audioService.cancelCabinIntroV3();
      setError(String(err?.message ?? err));
    } finally {
      if (action === "reset") {
        resetInProgress.current = false;
        if (["ENDED", "IDLE"].includes(getTrainexSnapshot().sessionStatus)) clearSessionPlayback("reset ended without restart");
      }
      actionLock.current = false;
      setBusy(false);
    }
  }
  return (
    <section
      className="trainex-simulator-3d"
      aria-label="TRAINEX 3D Driver Simulation"
    >
      <div
        ref={viewport.stageRef}
        className={`t3d-stage ${viewport.fallback ? "t3d-viewport-fallback" : ""}`}
      >
        <canvas
          key={bootAttempt}
          id="trainex-unity-canvas"
          ref={canvasRef}
          tabIndex={0}
          onPointerDown={(e) => {
            if (e.pointerType === "mouse")
              e.currentTarget.focus({ preventScroll: true });
          }}
          style={{
            display: "block",
            width: "100%",
            height: "100%",
            outline: "none",
          }}
        />
        {loaded && <div className="t3d-film-grain" aria-hidden="true" />}
        <SimulatorOverlay
          mode="3d"
          loaded={loaded}
          busy={busy}
          booting={booting}
          status={sessionStatus}
          onAction={invoke}
          viewport={viewport}
        />
        {error && (!loaded || viewport.expanded) && (
          <div className="t3d-stage-error" role="alert">
            {error}
          </div>
        )}

        <MobileCameraControls
          loaded={loaded && ["RUNNING", "PAUSED"].includes(sessionStatus)}
          unityRef={unityRef}
        />
        <MobileCameraLookPad
          loaded={
            loaded &&
            sceneReady &&
            ["RUNNING", "PAUSED"].includes(sessionStatus)
          }
          unityRef={unityRef}
        />
        {booting && (!loaded || !sceneReady) && (
          <div className="t3d-download-overlay" role={consent ? "dialog" : "status"}
            aria-modal={consent ? true : undefined} aria-label={consent ? "Simulator download permission" : "Simulator loading"}
            onKeyDown={(event) => {
              if (!consent) return;
              if (event.key === "Escape") { event.preventDefault(); resolveConsent(false); }
              if (event.key === "Tab") {
                const buttons = [...event.currentTarget.querySelectorAll("button")];
                const first = buttons[0], last = buttons[buttons.length - 1];
                if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus(); }
                else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus(); }
              }
            }}>
            <div className="t3d-download-card">
              {consent ? <>
                <span className="t3d-download-kicker">TRAINEX / 3D DRIVER SIMULATOR</span>
                <strong>Download simulator?</strong>
                <span className="t3d-download-size">{mb(consent.missing)} MB</span>
                <p>{mb(consent.total)} MB total startup files · {mb(consent.saved)} MB already saved.</p>
                <p>Download using your connection? Saved files can be reused on later visits, subject to browser storage.</p>
                <div className="t3d-download-actions">
                  <button type="button" onClick={() => resolveConsent(false)}>Cancel</button>
                  <button type="button" autoFocus onClick={() => { void audioService.enable().catch(() => {}); resolveConsent(true); }}>Download &amp; start</button>
                </div>
              </> : <>
                <span className="t3d-download-kicker">TRAINEX / 3D DRIVER SIMULATOR</span>
                <strong>{phase}</strong>
                <progress aria-label={download && !download.complete && download.missing > 0 ? "Download progress" : "Runtime initialization"}
                  max={100} value={download && !download.complete && download.missing > 0 ? Math.min(100, 100 * download.received / download.missing) : progress} />
                {download && <span className="t3d-download-size">
                  {download.missing > 0 ? `${mb(download.received)} / ${mb(download.missing)} MB` : `${mb(download.total)} MB saved`}
                </span>}
                <span>{download?.complete ? `Download ready · Initializing ${progress}%` : download ? (download.missing ? "Receiving simulator files" : "No new startup download required") : "Checking file sizes and saved downloads"}</span>
                {cacheWarning && <small>Browser storage was unavailable. This session can continue, but a later visit may need another download.</small>}
                <div className="t3d-download-actions"><button type="button" onClick={() => stopViewer("user canceled loading")}>Cancel</button></div>
              </>}
            </div>
          </div>
        )}
      </div>
      {error && (
        <p
          role="alert"
          style={{ color: "var(--cab-loading-error)", padding: "0 12px 12px" }}
        >
          {error}
        </p>
      )}
    </section>
  );
}
