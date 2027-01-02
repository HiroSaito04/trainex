import SimulatorOverlay from "./SimulatorOverlay.jsx";
import TechPopupPanel from "../common/TechPopupPanel.jsx";
import { useEffect, useMemo, useRef, useState } from "react";
import { serializeUnityState } from "./unityState.js";
import {
  getTrainexSnapshot,
  subscribeTrainex,
  subscribePlaybackEnd,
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
// Unity's generated loader forwards window error/unhandledrejection events to
// errorHandler as well as actual engine aborts. Ignore only positively identified
// website/extension exceptions, never an unknown error or a Unity/WASM failure.
function isUnrelatedBrowserError(message, source, runtimeUrls = []) {
  const detail = String(message ?? "");
  const location = String(source ?? "");
  const text = `${location}\n${detail}`;
  if (runtimeUrls.some(url => url && text.includes(url)) ||
      /(?:blob:|\/unity\/trainex(?:-mobile)?\/|wasm-function\[|WebAssembly|\bwasm\b|\bUnity\b|\bIL2CPP\b|\bEmscripten\b|\bWebGL\b|\bRuntimeError\b|\babort(?:ed|ing)?\b|out of memory|memory access out of bounds)/i.test(text)) return false;
  // A concrete source URL is stronger than an arbitrary message string.
  const websiteSource = /(?:https?:\/\/[^\s)]+\/(?:src\/|@vite\/|@react-refresh|node_modules\/(?:\.vite\/|react|react-dom)|@fs\/[^\s)]*\/(?:apps\/web\/src|packages\/[^/]+\/src)\/)|(?:chrome|moz|safari-web)-extension:\/\/)/i;
  if (location) return websiteSource.test(location);
  // Rejections often have no filename; require an actual stack frame.
  return detail.split(/\r?\n/).slice(1).some(line =>
    /^\s*(?:at\s|[^\s@]*@)/.test(line) && websiteSource.test(line));
}
let unityShutdown = Promise.resolve();
let unityReloadRequired = false;
// Recovery is only performed on an explicit START gesture, never in a loop.
function recoverUnityPage() {
  cabLog("Recovering isolated browser runtime; persistent downloads retained");
  window.location.reload();
}
const mobileRuntime = () => /Android|iPhone|iPad|iPod/i.test(navigator.userAgent) ||
  (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);


// TRAINEX_MOBILE_HIGH_CABIN_R2: budget in backing-buffer pixels, not geometry.
function mobileCabinPixelRatio(nativeRatio, cssArea) {
  const native = Number.isFinite(nativeRatio) && nativeRatio > 0 ? nativeRatio : 1;
  const area = Number.isFinite(cssArea) && cssArea > 0 ? cssArea : 1;
  return Math.min(native, 1.75, Math.sqrt(1400000 / area));
}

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
  const variantRoot = mobileRuntime() ? "/unity/trainex-mobile" : "/unity/trainex";
  if (manifest.root !== variantRoot || manifest.streamingAssetsUrl !== `${variantRoot}/StreamingAssets`)
    throw new Error("Simulator manifest belongs to the wrong device build. Rebuild and redeploy.");
  const files = startupKeys.map((key, i) => {
    const url = new URL(manifest[key], window.location.href);
    const size = manifest.assetBytes?.[key];
    if (url.origin !== window.location.origin || !url.pathname.startsWith(mobileRuntime() ? "/unity/trainex-mobile/Build/" : "/unity/trainex/Build/") || !Number.isSafeInteger(size) || size <= 0)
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
  // TRAINEX_DOWNLOAD_RESPONSE_V3: never cache the SPA HTML as a Unity asset.
  const contentType = response.headers.get("Content-Type") || "";
  if (!response.ok || /(?:text\/html|application\/xhtml\+xml)/i.test(contentType)) {
    console.error("[TRAINEX 3D] Invalid asset response", {
      file: file.key, requested: file.url, received: response.url,
      status: response.status, contentType, redirected: response.redirected,
    });
    const assetPath = new URL(file.url).pathname;
    if (response.ok) throw new Error(`Server returned a webpage instead of ${file.key}: ${assetPath}. Restart the web server and verify the Unity build files.`);
    throw new Error(`Simulator file unavailable (${response.status}): ${assetPath}. Verify the Unity build files and restart the web server.`);
  }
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
async function savedRouteAvailable(signal) {
  const worker = navigator.serviceWorker?.controller;
  if (!worker || typeof MessageChannel !== "function") return false;
  const channel = new MessageChannel();
  try {
    return await new Promise(resolve => {
      const finish = value => { clearTimeout(timer); channel.port1.close(); resolve(value); };
      const timer = setTimeout(() => finish(false), 350);
      channel.port1.onmessage = event => finish(event.data === (mobileRuntime() ? "TRAINEX_SAVED_ROUTE_V2" : "TRAINEX_SAVED_ROUTE_V1"));
      try { worker.postMessage(mobileRuntime() ? "TRAINEX_SAVED_ROUTE_CHECK_V2" : "TRAINEX_SAVED_ROUTE_CHECK", [channel.port2]); }
      catch { finish(false); }
    });
  } finally { abortCheck(signal); }
}
async function prepareCabAssets(plan, signal, onProgress, objectUrls) {
  if (!plan.cache || plan.missing) throw new Error("Download all simulator files before START.");
  const assets = {};
  if (await savedRouteAvailable(signal)) {
    for (const file of plan.files) {
      const hit = await plan.cache.match(file.url);
      const valid = hit?.headers.get("X-Trainex-Bytes") === String(file.size);
      if (hit?.body) void hit.body.cancel().catch(() => {});
      if (!valid) throw new Error("Saved simulator files were evicted. Download again before starting.");
      const url = new URL(file.url);
      url.searchParams.set("trainexSaved","1");
      assets[file.key] = url.href;
    }
    cabLog("Opening directly from persistent offline route");
    return {assets, allSaved:true};
  }
  for (const file of plan.files) {
    abortCheck(signal);
    const hit = await plan.cache.match(file.url);
    if (!hit) throw new Error("Saved simulator files were evicted. Download again before starting.");
    let blob = await hit.blob();
    if (blob.size !== file.size) {
      await plan.cache.delete(file.url);
      throw new Error("Saved simulator file is incomplete. Download again before starting.");
    }
    abortCheck(signal);
    if (blob.type !== file.type) blob = blob.slice(0,blob.size,file.type);
    const url = URL.createObjectURL(blob);
    objectUrls.push(url);
    assets[file.key] = url;
  }
  return { assets, allSaved: true };
}

// TRAINEX_DOWNLOAD_FIRST_V2: inspect storage before enabling either action.
async function saveCompletedCabManifest(manifest, plan) {
  if (!plan.cache || plan.missing) throw new Error("Cannot mark an incomplete simulator as saved.");
  const manifestUrl = new URL(mobileRuntime() ? "/unity/trainex-mobile-manifest.json" : "/unity/trainex-manifest.json", location.href).href;
  const meta = await caches.open("trainex-unity-manifest-v1");
  // Commit the manifest for the exact validated build, never an unfinished update.
  await meta.put(manifestUrl, new Response(JSON.stringify(manifest), {
    headers: {"Content-Type":"application/json", "X-Trainex-Build":manifest.buildId}
  }));
}
async function inspectCabStorage(signal) {
  if (!globalThis.caches) throw new Error("Website storage is unavailable. Use HTTPS and enable browser storage.");
  const manifestUrl = new URL(mobileRuntime() ? "/unity/trainex-mobile-manifest.json" : "/unity/trainex-manifest.json", location.href).href;
  const meta = await caches.open("trainex-unity-manifest-v1");
  let saved = null;
  try {
    const hit = await meta.match(manifestUrl);
    if (hit) saved = await hit.json();
  } catch (error) { console.warn("[TRAINEX 3D] Saved manifest unreadable", error); }
  async function savedPlan() {
    if (!saved) return null;
    try {
      const plan = await planCabDownload(saved, signal);
      if (plan.cache && !plan.missing) return {manifest:saved, plan};
    } catch (error) { abortCheck(signal); }
    return null;
  }
  if (navigator.onLine === false) {
    const complete = await savedPlan();
    if (complete) return complete;
    throw new Error("No complete 3D download is saved on this device. Reconnect and download it first. The 2D simulator is available offline.");
  }
  const network = new AbortController();
  const cancel = () => network.abort();
  signal.addEventListener("abort", cancel, {once:true});
  const timer = setTimeout(cancel, saved ? 1600 : 10000);
  try {
    abortCheck(signal);
    const result = await fetch(manifestUrl, {cache:"no-cache", signal:network.signal});
    if (!result.ok || /text\/html/i.test(result.headers.get("Content-Type") || ""))
      throw new Error("Simulator manifest unavailable");
    const manifest = await result.json();
    const plan = await planCabDownload(manifest, signal);
    if (!plan.cache) throw new Error("Browser storage is unavailable. Enable website storage before downloading the simulator.");
    if (!plan.missing) {
      try { await saveCompletedCabManifest(manifest, plan); }
      catch (error) { console.warn("[TRAINEX 3D] Offline manifest save failed", error); }
    }
    abortCheck(signal);
    return {manifest, plan};
  } catch (error) {
    abortCheck(signal);
    const complete = await savedPlan();
    if (complete) return complete;
    throw new Error("No complete saved 3D build is available. Reconnect and download the correct device build. " + String(error?.message ?? error));
  } finally {
    clearTimeout(timer);
    signal.removeEventListener("abort", cancel);
  }
}
async function downloadCabFiles(plan, signal, onProgress) {
  let received = 0, lastPaint = 0;
  if (!plan.cache) throw new Error("Browser storage is unavailable.");
  for (const file of plan.files) {
    abortCheck(signal);
    if (file.cached) continue;
    const response = await fetch(file.url, { cache: "no-store", signal, headers: { Accept: file.type } });
    const blob = await readCabBlob(response, file, signal, bytes => {
      const now = performance.now();
      if (now - lastPaint >= 100) { lastPaint = now; onProgress(received + bytes); }
    });
    abortCheck(signal);
    // Persist each file before reporting completion. No object URLs, loader or WASM here.
    await plan.cache.put(file.url, new Response(blob, { headers: {
      "Content-Type": file.type, "Content-Length": String(file.size), "X-Trainex-Bytes": String(file.size),
    } }));
    received += file.size;
    onProgress(received);
  }
  abortCheck(signal);
  for (const file of plan.files) {
    const hit = await plan.cache.match(file.url);
    const valid = hit?.headers.get("X-Trainex-Bytes") === String(file.size);
    if (hit?.body) void hit.body.cancel().catch(() => {});
    if (!valid) throw new Error("Download could not be saved. Free browser storage and retry.");
  }
  cabLog("Download saved; waiting for separate START gesture", { MB: mb(plan.total) });
}

export default function UnityCabViewer({
  trainState,
  ready,
  sessionStatus,
  sendInput,
  sessionActions,
  visible = true,
}) {
  const viewport = useSimulationFullscreen();
  const canvasRef = useRef(null);
  const unityRef = useRef(null);
  // Only metadata is inspected before DOWNLOAD; Unity waits for a separate START.
  const [bootAttempt, setBootAttempt] = useState(0);
  const [booting, setBooting] = useState(false);
  const bootLock = useRef(false);
  const autoOpenAttempted = useRef(false);
  const fatalRef = useRef(false);
  const consentResolver = useRef(null);
  const actionLock = useRef(false);
  const assetsReady = useRef(false);
  const [consent, setConsent] = useState(null);
  const [download, setDownload] = useState(null);
  const [storageStatus, setStorageStatus] = useState("checking");
  const [storageSize, setStorageSize] = useState(0);
  const [downloadOnly, setDownloadOnly] = useState(false);
  const storageJob = useRef(null);
  const savedPlan = useRef(null);
  const warmOnce = useRef(false);
  const warmInFlight = useRef(false);
  const downloadJob = useRef(null);
  const mounted = useRef(false);
  async function refreshStorage() {
    if (downloadJob.current || bootLock.current || actionLock.current || unityRef.current) return;
    storageJob.current?.abort();
    const controller = new AbortController();
    storageJob.current = controller;
    setStorageStatus("checking");
    try {
      const inspected = await inspectCabStorage(controller.signal);
      const { plan } = inspected;
      if (!mounted.current || controller.signal.aborted) return;
      savedPlan.current = inspected;
      setStorageSize(plan.missing);
      setStorageStatus(plan.missing ? "missing" : "ready");
    } catch (err) {
      if (!mounted.current || controller.signal.aborted) return;
      savedPlan.current = null;
      setStorageStatus("error");
      setError(String(err?.message ?? err));
    } finally {
      if (storageJob.current === controller) storageJob.current = null;
    }
  }
  useEffect(() => {
    mounted.current = true;
    void refreshStorage();
    const check = () => { if (!document.hidden) void refreshStorage(); };
    window.addEventListener("focus", check);
    document.addEventListener("visibilitychange", check);
    return () => {
      mounted.current = false;
      storageJob.current?.abort();
      downloadJob.current?.abort();
      consentResolver.current?.(false);
      consentResolver.current = null;
      window.removeEventListener("focus", check);
      document.removeEventListener("visibilitychange", check);
    };
  }, []);
  async function downloadSimulator() {
    if (downloadJob.current || bootLock.current || actionLock.current) return;
    storageJob.current?.abort();
    const controller = new AbortController();
    downloadJob.current = controller;
    setDownloadOnly(true);
    setError("");
    setDownload(null);
    setPhase("Checking saved simulator files…");
    let success = false;
    try {
      const { manifest, plan } = await inspectCabStorage(controller.signal);
      abortCheck(controller.signal);
      setStorageSize(plan.missing);
      if (plan.missing) {
        const approved = await new Promise(resolve => {
          consentResolver.current = resolve;
          setConsent({ total: plan.total, missing: plan.missing, saved: plan.total - plan.missing });
        });
        if (!approved) return;
        abortCheck(controller.signal);
        try {
          if (navigator.storage?.persist) await navigator.storage.persist();
        } catch (error) { console.warn("[TRAINEX 3D] Persistent storage request unavailable", error); }
        abortCheck(controller.signal);
        setPhase("Downloading simulator files…");
        setDownload({ total: plan.total, missing: plan.missing, received: 0, complete: false });
        await downloadCabFiles(plan, controller.signal, received => {
          if (!controller.signal.aborted && mounted.current) setDownload({ total: plan.total, missing: plan.missing, received, complete: false });
        });
      }
      abortCheck(controller.signal);
      // A deployment or network loss mid-download must not invalidate the exact build just saved.
      const completePlan = await planCabDownload(manifest, controller.signal);
      if (!completePlan.cache || completePlan.missing) throw new Error("Simulator files were evicted during download. Please retry.");
      await saveCompletedCabManifest(manifest, completePlan);
      const verified = {manifest, plan:completePlan};
      abortCheck(controller.signal);
      success = true;
      savedPlan.current = verified;
      if (mounted.current) {
        setStorageSize(0);
        setStorageStatus("ready");
      }
      // Keep other device builds and older downloads used by open tabs intact.
      // Browser quota/eviction remains authoritative; never erase another build here.
    } catch (err) {
      if (mounted.current && !controller.signal.aborted) setError(String(err?.message ?? err));
    } finally {
      if (downloadJob.current === controller) downloadJob.current = null;
      if (mounted.current) {
        setConsent(null);
        setDownloadOnly(false);
        setDownload(null);
        if (!success) void refreshStorage();
      }
    }
  }
  function cancelDownload() {
    downloadJob.current?.abort();
    resolveConsent(false);
  }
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
    warmInFlight.current = false;
    setBooting(false);
    setLoaded(false);
    setSceneReady(false);
    setBootAttempt(0);
  }
  const pendingStart = useRef(false);
  const [phase, setPhase] = useState("Ready to launch");
  const [progress, setProgress] = useState(0);
  // A new notice object even for repeated identical messages; one timer per notice.
  const [simNotice, setSimNotice] = useState(null);
  const error = simNotice?.message || "";
  const setError = useMemo(() => message => setSimNotice(message ? {message} : null), []);
  useEffect(() => {
    if (!simNotice) return;
    const timer = setTimeout(() => setSimNotice(current => current === simNotice ? null : current), 5000);
    return () => clearTimeout(timer);
  }, [simNotice]);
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
  readyRef.current = ready && visible;
  const visibleRef = useRef(visible);
  visibleRef.current = visible;
  const previousPayload = useRef("");
  // TRAINEX responsive input priority
  const pointerRef = useRef(null);
  const hornHeld = useRef(false);
  const releaseHorn = () => {
    if (!hornHeld.current) return Promise.resolve();
    hornHeld.current = false;
    if (getTrainexSnapshot().sessionStatus !== "RUNNING") return Promise.resolve();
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
  // Vigilance audio follows the shared store, not the mounted view.
  useEffect(() => {
    if (visible) return;
    pointerRef.current?.cancel();
    void releaseRef.current();
    if (viewport.expanded) void viewport.toggleExpanded();
  }, [visible]);
  useEffect(() => {
    if (!ready) hornHeld.current = false;
  }, [ready]);

  // Desktop-only warm start on the 3D page. Never auto-download or start a session.
  // On phones the heap is only allocated on START to avoid memory pressure.
  useEffect(() => {
    if (!visible || storageStatus !== "ready" || warmOnce.current || bootAttempt || mobileRuntime() ||
        document.hidden || unityReloadRequired || ["RUNNING","PAUSED"].includes(sessionStatus)) return;
    const timer = setTimeout(() => {
      if (!mounted.current || !visibleRef.current || bootLock.current || document.hidden || !savedPlan.current) return;
      warmOnce.current = true;
      warmInFlight.current = true;
      bootLock.current = true;
      setBootAttempt(n => n + 1);
    }, 150);
    return () => clearTimeout(timer);
  }, [visible, storageStatus, bootAttempt, sessionStatus]);
  // Only warm idle instances may expire. Active playback survives view switches.
  const playedRef = useRef(false);
  useEffect(() => {
    if (["RUNNING", "PAUSED"].includes(sessionStatus)) playedRef.current = true;
  }, [sessionStatus]);
  useEffect(() => {
    if (playedRef.current || !loaded || !sceneReady || !["IDLE","ENDED"].includes(sessionStatus) || booting || busy) return;
    const release = () => {
      if (!playedRef.current && !actionLock.current && !pendingStart.current) stopViewer("unused warm runtime released");
    };
    const timer = setTimeout(release, mobileRuntime() ? 15000 : 45000);
    return () => clearTimeout(timer);
  }, [loaded, sceneReady, sessionStatus, booting, busy]);

  // When 2D already owns the session, open the cached 3D view without Start.
  useEffect(() => {
    if (!visible || !["RUNNING", "PAUSED"].includes(sessionStatus)) {
      if (!visible || !playedRef.current) autoOpenAttempted.current = false;
      return;
    }
    if (autoOpenAttempted.current || storageStatus !== "ready" || bootAttempt ||
        bootLock.current || unityReloadRequired || fatalRef.current || downloadOnly) return;
    autoOpenAttempted.current = true;
    void invoke("start");
  }, [visible, sessionStatus, storageStatus, bootAttempt, downloadOnly]);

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
      warmInFlight.current = false;
      const detail = String(message?.message ?? message ?? "Unknown Unity error");
      console.error("TRAINEX Unity runtime:", detail);
      // Release momentary inputs before discarding the renderer reference.
      pointerRef.current?.cancel();
      void releaseRef.current();
      assetsReady.current = false;
      unityRef.current = null;
      pendingStart.current = false;
      bootLock.current = false;
      setBooting(false);
      setLoaded(false);
      setSceneReady(false);
      const reason = detail.split(/\r?\n/).find(line => line.trim())?.trim().slice(0, 240) || "Unknown Unity error";
      setError(`3D runtime stopped: ${reason}. Try Start again. Full details are in the browser console.`);
      setPhase("3D runtime stopped");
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
          if (canceled || failed || !visibleRef.current) return;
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
        try { await deadline(priorShutdown, 18000, "Previous runtime is still releasing."); }
        catch (error) { unityReloadRequired = true; console.warn("[TRAINEX 3D]", error); }
        if (canceled) return;
        if (unityReloadRequired) {
          if (pendingStart.current && !["RUNNING", "PAUSED"].includes(getTrainexSnapshot().sessionStatus)) {
            recoverUnityPage(); return;
          }
          if (["RUNNING", "PAUSED"].includes(getTrainexSnapshot().sessionStatus)) {
            setError("3D recovery requires a page reload. Continue in 2D or end the session first.");
          }
          stopViewer("warm start deferred after incomplete shutdown");
          return;
        }
        // Reuse the already validated manifest and cache plan; no network round trip on START.
        const { manifest, plan } = savedPlan.current ?? await inspectCabStorage(controller.signal);
        if (canceled) return;
        if (plan.missing) {
          setStorageSize(plan.missing);
          setStorageStatus("missing");
          stopViewer("saved simulator files missing");
          return;
        }
        setPhase("Opening saved simulator…");
        const prepared = await prepareCabAssets(plan, controller.signal, () => {}, objectUrls);
        if (canceled) return;
        if (!startupKeys.every(key => prepared.assets[key])) throw new Error("Saved simulator files are incomplete.");
        assetsReady.current = true;
        cabLog("Cached assets validated; START allowed");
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
            manifest.streamingAssetsUrl ?? (mobileRuntime() ? "/unity/trainex-mobile/StreamingAssets" : "/unity/trainex/StreamingAssets"),
          companyName: "TRAINEX",
          productName: "TRAINEX Unity Driver Cabin",
          productVersion: "0.1",
          // Unity's IndexedDB data cache can reuse unchanged data after validation.
          // Build names may be stable, so do not mark them immutable.
          // TRAINEX_SIM_DOWNLOAD_V1: object URLs are backed by our versioned download cache.
          // Unity must not persist another copy of these same startup files.
          cacheControl: () => "no-store",
          errorHandler: (message, source, line) => {
            if (canceled || failed) return true;
            if (isUnrelatedBrowserError(message, source, Object.values(assets))) {
              console.warn("[TRAINEX 3D] Non-Unity browser error forwarded by loader; runtime retained", { message, source, line });
              return true;
            }
            return fatal(message);
          },
          showBanner: (message, type) => {
            if (type === "error") fatal(message);
            else console.warn(message);
          },
          // Unity manages the backing buffer at the browser’s native device pixel ratio.
          // Do not set devicePixelRatio=1 or manually resize the drawing buffer.
          // TRAINEX_MOBILE_HIGH_CABIN_R2: sharper cabin without native Retina cost.
          // Use the larger of screen/viewport/canvas areas to leave room for rotation.
          ...(mobileRuntime() ? {
            devicePixelRatio: mobileCabinPixelRatio(
              window.devicePixelRatio,
              Math.max(
                (window.screen?.width || 0) * (window.screen?.height || 0),
                window.innerWidth * window.innerHeight,
                canvas.clientWidth * canvas.clientHeight
              )
            )
          } : {}),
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
          savedPlan.current = null;
          stopViewer("launch failed");
          if (!unityReloadRequired) void refreshStorage();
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
      if (!["RUNNING", "PAUSED"].includes(getTrainexSnapshot().sessionStatus)) audioService.cancelCabinAudioV3();
      unityRef.current = null;
      previousPayload.current = "";
      // Wait for an in-flight initializer before quitting. This prevents two
      // WASM heaps/contexts overlapping on a route change or rapid restart.
      const cleanup = (async () => {
        try {
          await deadline(priorShutdown, 12000, "Prior cleanup timeout");
          await deadline(initTask, 12000, "Initialization did not settle during exit");
          if (instance) {
            cabLog("Quitting Unity playback runtime");
            await deadline(instance.Quit(), 10000, "Unity Quit did not acknowledge");
            instance = null;
          } else if (createStarted && createSettled) {
            unityReloadRequired = true;
          }
        } catch (error) {
          unityReloadRequired = true;
          console.warn("[TRAINEX 3D] Isolated runtime recovery needed", error);
          // A late initializer can still release its own runtime; never overlap heaps.
          if (!createSettled) void initTask.then(() => instance?.Quit()).catch(() => {});
        } finally {
          if (canvas) { canvas.width = 1; canvas.height = 1; }
          objectUrls.splice(0).forEach((url) => URL.revokeObjectURL(url));
          if (loadedFactory && window.createUnityInstance === loadedFactory) delete window.createUnityInstance;
          loadedFactory = null;
          cabLog("Playback teardown completed; persistent download cache retained", { reloadRequired: unityReloadRequired });
        }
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
    if (!assetsReady.current || !loaded || !sceneReady) return;
    const requested = pendingStart.current;
    pendingStart.current = false;
    warmInFlight.current = false;
    bootLock.current = false;
    setBooting(false);
    if (requested && !["RUNNING", "PAUSED"].includes(getTrainexSnapshot().sessionStatus)) {
      if (visibleRef.current) void invoke("start");
    }
  }, [loaded, sceneReady]);
  // Explicit End (from either view) is distinct from reset's end/start transition.
  const playbackEndRef = useRef(null);
  playbackEndRef.current = () => {
    playedRef.current = false;
    autoOpenAttempted.current = false;
    warmOnce.current = true; // do not allocate another heap immediately after End.
    downloadJob.current?.abort();
    previousPayload.current = "";
    void releaseRef.current();
    audioService.cancelCabinAudioV3();
    stopViewer("shared session ended");
  };
  useEffect(() => subscribePlaybackEnd(() => playbackEndRef.current?.()), []);
  async function invoke(action) {
    if (actionLock.current || downloadJob.current) return;
    if (action === "start" && unityReloadRequired) {
      if (["RUNNING", "PAUSED"].includes(getTrainexSnapshot().sessionStatus)) {
        setError("3D recovery requires a page reload. Continue in 2D or end the session first.");
      } else recoverUnityPage();
      return;
    }
    // A loaded 3D view must never start a second engine session.
    if (action === "start" && loaded &&
        ["RUNNING", "PAUSED"].includes(getTrainexSnapshot().sessionStatus)) return;
    if (action === "start" && warmInFlight.current) {
      pendingStart.current = true;
      void audioService.enable().catch(() => {});
      setBooting(true);
      return;
    }
    if (bootLock.current) return;
    if (action === "download") { await downloadSimulator(); return; }
    if (action === "start" && storageStatus !== "ready") { await refreshStorage(); return; }
    if (action === "start" && !loaded) {
      if (fatalRef.current) {
        fatalRef.current = false;
      }
      if (bootLock.current) return;
      warmOnce.current = true;
      bootLock.current = true;
      pendingStart.current = !["RUNNING", "PAUSED"].includes(getTrainexSnapshot().sessionStatus);
      assetsReady.current = false;
      // Unlock audio on the actual user gesture, not after the download.
      void audioService.enable().catch(() => {});
      setError("");
      setProgress(0);
      setDownload(null);
      setConsent(null);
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
        cabLog("End accepted; shared playback release requested");
      } else if (action === "reset") {
        previousPayload.current = "";
        cabLog("Reset: session input and audio cleared; runtime retained for immediate replay");
      }
    } catch (err) {
      if (action === "start") audioService.cancelCabinIntroV3();
      setError(String(err?.message ?? err));
    } finally {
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
          booting={booting || downloadOnly}
          launchLabel={storageStatus === "checking" ? "CHECKING…" : storageStatus === "error" ? "RETRY" : storageStatus === "missing" ? "DOWNLOAD" : ["RUNNING", "PAUSED"].includes(sessionStatus) ? "OPEN 3D" : "START"}
          launchAction={storageStatus === "missing" ? "download" : "start"}
          launchDisabled={storageStatus === "checking"}
          launchHint={storageStatus === "missing" ? `${mb(storageSize)} MB required` : storageStatus === "ready" ? "Simulator saved on this device" : ""}
          status={sessionStatus}
          onAction={invoke}
          viewport={viewport}
        />
        {error && (
          <section className="t3d-stage-error tx-sim-notice" role="alert" aria-atomic="true">
            <div className="tx-sim-notice-copy">
              <small>SIMULATOR NOTICE</small>
              <p>{error}</p>
            </div>
            <button type="button" className="tx-sim-notice-close" aria-label="Dismiss simulator notice"
              onPointerDown={event => event.stopPropagation()}
              onClick={event => { event.stopPropagation(); setError(""); }}>×</button>
          </section>
        )}

        <MobileCameraControls
          loaded={visible && loaded && ["RUNNING", "PAUSED"].includes(sessionStatus)}
          unityRef={unityRef}
        />
        <MobileCameraLookPad
          loaded={
            visible && loaded &&
            sceneReady &&
            ["RUNNING", "PAUSED"].includes(sessionStatus)
          }
          unityRef={unityRef}
        />
        {booting && !downloadOnly && (!loaded || !sceneReady) && (
          <div className="t3d-start-overlay" role="status" aria-live="polite">
            <div className="t3d-launch-panel"><span className="t3d-launch-hint">{phase} {progress > 0 && progress < 100 ? `${progress}%` : ""}</span><button type="button" onClick={() => stopViewer("user canceled launch")}>Cancel</button></div>
          </div>
        )}
        {downloadOnly && (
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
                  <button type="button" autoFocus onClick={() => { void navigator.storage?.persist?.()?.catch(() => {}); resolveConsent(true); }}>Download</button>
                </div>
              </> : <>
                <span className="t3d-download-kicker">TRAINEX / 3D DRIVER SIMULATOR</span>
                <strong>{phase}</strong>
                <progress aria-label="Download progress"
                  max={100} value={download && !download.complete && download.missing > 0 ? Math.min(100, 100 * download.received / download.missing) : 0} />
                {download && <span className="t3d-download-size">
                  {download.missing > 0 ? `${mb(download.received)} / ${mb(download.missing)} MB` : `${mb(download.total)} MB saved`}
                </span>}
                <span>{download ? "Saving simulator files on this device" : "Checking file sizes and saved downloads"}</span>
                <div className="t3d-download-actions"><button type="button" onClick={cancelDownload}>Cancel</button></div>
              </>}
            </div>
          </div>
        )}
      </div>
      {/* R7: simulator notices render only inside the stage. */}
    </section>
  );
}
