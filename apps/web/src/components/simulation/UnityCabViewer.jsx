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
    if (!readyRef.current || active !== null || e.button !== 0) return;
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
// Explicit render target sizing. CSS dimensions and pointer coordinates stay independent.
// Explicit render target sizing; quality recovers after sustained high frame rates.
function createCabRenderBudget(canvas) {
  const mobile = window.matchMedia("(pointer: coarse)").matches;
  // TRAINEX realistic render budget
  const maxPixels = mobile ? 2400000 : 6500000;
  let scale = 1,
    raf = 0,
    frames = 0,
    start = 0,
    low = 0,
    high = 0,
    disposed = false;
  const resize = () => {
    const r = canvas.getBoundingClientRect();
    if (!r.width || !r.height) return;
    const dpr =
      Math.min(
        Math.max(window.devicePixelRatio || 1, mobile ? 1.35 : 1.6),
        mobile ? 2 : 3,
        Math.sqrt(maxPixels / (r.width * r.height)),
      ) * scale;
    const width = Math.max(1, Math.round(r.width * dpr)),
      height = Math.max(1, Math.round(r.height * dpr));
    if (canvas.width !== width) canvas.width = width;
    if (canvas.height !== height) canvas.height = height;
  };
  const tick = (now) => {
    if (disposed) return;
    if (document.hidden) {
      start = 0;
      frames = 0;
      low = 0;
      high = 0;
    } else if (!start) {
      start = now;
      frames = 0;
    } else if (now - start >= 3000) {
      const fps = (frames * 1000) / (now - start);
      start = now;
      frames = 0;
      low = fps < 30 ? low + 1 : 0;
      high = fps > 50 ? high + 1 : 0;
      if (low >= 2 && scale > 0.75) {
        scale = Math.max(0.75, scale - 0.1);
        low = 0;
        resize();
      } else if (high >= 3 && scale < 1) {
        scale = Math.min(1, scale + 0.1);
        high = 0;
        resize();
      }
    } else frames++;
    raf = requestAnimationFrame(tick);
  };
  resize();
  const observer =
    typeof ResizeObserver === "function" ? new ResizeObserver(resize) : null;
  observer?.observe(canvas);
  window.addEventListener("resize", resize);
  return {
    start() {
      resize();
      if (!raf) raf = requestAnimationFrame(tick);
    },
    dispose() {
      disposed = true;
      cancelAnimationFrame(raf);
      observer?.disconnect();
      window.removeEventListener("resize", resize);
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
  const quitRef = useRef(Promise.resolve());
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
      script = null,
      renderBudget = null;
    previousPayload.current = "";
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
      renderBudget?.dispose();
      pendingStart.current = false;
      bootLock.current = false;
      setBooting(false);
      setLoaded(false);
      setSceneReady(false);
      setError(
        "The 3D runtime stopped unexpectedly. Use Start to restart the 3D view without refreshing the website. If using Messenger, open the site in Chrome or Safari.",
      );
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
      if (!canceled && !failed) setSceneReady(true);
    };
    window.addEventListener("trainex-unity-command", onCommand);
    window.addEventListener("trainex-unity-ready", onUnityReady);
    async function initialize() {
      try {
        await quitRef.current;
        if (canceled) return;
        const result = await fetch("/unity/trainex-manifest.json", {
          cache: "no-cache",
          signal: controller.signal,
        });
        if (!result.ok)
          throw new Error(
            "Unity Web build missing. In Unity Editor choose TRAINEX â†’ 2 - Build Unity Web into TRAINEX Website.",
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
        setPhase("Downloading TRAINEX Unity runtimeâ€¦");
        await new Promise((resolve, reject) => {
          script = document.createElement("script");
          script.src = manifest.loaderUrl;
          script.onload = () => resolve();
          script.onerror = () =>
            reject(new Error("Could not load Unity Web runtime."));
          document.body.appendChild(script);
        });
        if (canceled || !canvasRef.current) return;
        if (typeof window.createUnityInstance !== "function")
          throw new Error("Unity loader did not define createUnityInstance.");
        const settings = {
          dataUrl: manifest.dataUrl,
          frameworkUrl: manifest.frameworkUrl,
          codeUrl: manifest.codeUrl,
          streamingAssetsUrl:
            manifest.streamingAssetsUrl ?? "/unity/trainex/StreamingAssets",
          companyName: "TRAINEX",
          productName: "TRAINEX Unity Driver Cabin",
          productVersion: "0.1",
          errorHandler: fatal,
          showBanner: (message, type) => {
            if (type === "error") fatal(message);
            else console.warn(message);
          },
          // The browser owns canvas backing dimensions, not the CSS layout.
          devicePixelRatio: 1,
          matchWebGLToCanvasSize: false,
        };
        renderBudget = createCabRenderBudget(canvasRef.current);
        instance = await window.createUnityInstance(
          canvasRef.current,
          settings,
          (p) => {
            if (canceled) return;
            setProgress(Math.round(100 * p));
            setPhase("Loading Interactive 3D Driver Cabin");
          },
        );
        if (canceled || failed) {
          void Promise.resolve()
            .then(() => instance.Quit?.())
            .catch(console.warn);
          return;
        }
        unityRef.current = instance;
        renderBudget.start();
        setLoaded(true);
        setPhase("Unity Driver Cabin ready");
      } catch (err) {
        if (!canceled && !failed) {
          console.error(err);
          setError(
            "Unable to start the 3D runtime. Reload the page or open it in Chrome or Safari.",
          );
          setPhase("Unity unavailable");
          setBooting(false);
          setLoaded(false);
          bootLock.current = false;
          pendingStart.current = false;
          renderBudget?.dispose();
        }
      }
    }
    void initialize();
    return () => {
      release();
      canceled = true;
      controller.abort();
      canvas?.removeEventListener("webglcontextlost", contextLost);
      script?.remove();
      renderBudget?.dispose();
      window.removeEventListener("blur", release);
      document.removeEventListener("visibilitychange", visibility);
      window.removeEventListener("trainex-unity-command", onCommand);
      window.removeEventListener("trainex-unity-ready", onUnityReady);
      audioService.cancelCabinAudioV3();
      unityRef.current = null;
      quitRef.current = Promise.resolve()
        .then(() => instance?.Quit?.())
        .catch(console.warn);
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
    if (!loaded || !canvasRef.current) return;
    const binding = bindCabPointer(canvasRef.current, unityRef, readyRef, () =>
      releaseRef.current(),
    );
    pointerRef.current = binding;
    return () => {
      binding.dispose();
      pointerRef.current = null;
    };
  }, [loaded]);
  useEffect(() => {
    if (!ready) pointerRef.current?.cancel();
  }, [ready]);
  useEffect(() => {
    if (!loaded || !sceneReady || !pendingStart.current) return;
    pendingStart.current = false;
    bootLock.current = false;
    setBooting(false);
    if (!["RUNNING", "PAUSED"].includes(sessionStatus)) {
      void invoke("start");
    }
  }, [loaded, sceneReady]);
  async function invoke(action) {
    if (action === "start" && !loaded) {
      if (fatalRef.current) {
        fatalRef.current = false;
      }
      if (bootLock.current) return;
      bootLock.current = true;
      pendingStart.current = true;
      // Unlock audio on the actual user gesture, not after the download.
      void audioService.enable().catch(() => {});
      setError("");
      setProgress(0);
      setPhase("Preparing driver cabin…");
      setBooting(true);
      setSceneReady(false);
      setBootAttempt((n) => n + 1);
      return;
    }
    const callback = sessionActions?.[action];
    if (typeof callback !== "function") return;
    // The shared audio service announces only after Start is accepted.
    setBusy(true);
    setError("");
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
      }
    } catch (err) {
      if (action === "start") audioService.cancelCabinIntroV3();
      setError(String(err?.message ?? err));
    } finally {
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
        {booting && !loaded && (
          <div
            role="status"
            style={{
              position: "absolute",
              inset: 0,
              display: "flex",
              flexDirection: "column",
              alignItems: "center",
              justifyContent: "center",
              background: "var(--cab-loading-overlay)",
              padding: 20,
              textAlign: "center",
            }}
          >
            <strong>{phase}</strong>
            <div
              style={{
                width: "min(380px,90%)",
                height: 9,
                background: "var(--cab-loading-track)",
                marginTop: 14,
                borderRadius: 12,
                overflow: "hidden",
              }}
            >
              <div
                style={{
                  width: `${progress}%`,
                  height: "100%",
                  background: "var(--cab-loading-progress)",
                }}
              />
            </div>
            <span
              style={{
                marginTop: 9,
                fontSize: 12,
                color: "var(--cab-loading-muted)",
              }}
            >
              {progress}% · First load downloads resources
            </span>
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
