// TRAINEX media effects: independent of Unity's and Web Audio's AudioContexts.
const base = import.meta.env?.BASE_URL ?? "/";
const specs = {
  running: { file: "train-running.wav", loop: true },
  horn: { file: "train-horn.wav", loop: true },
  vigilance: { file: "cab-vigilance-buzzer.wav", loop: true },
  // Separate channels allow both sides to move while the PA is speaking.
  "door-left-opening": { file: "cab-door-mechanical-opening.wav" },
  "door-right-opening": { file: "cab-door-mechanical-opening.wav" },
  "door-left-closing": { file: "cab-door-mechanical-closing.wav" },
  "door-right-closing": { file: "cab-door-mechanical-closing.wav" },
  click: { file: "cab-button-click.wav" },
  master0: { file: "cab-master-detent.wav" },
  master1: { file: "cab-master-detent.wav" },
  master2: { file: "cab-master-detent.wav" },
  master3: { file: "cab-master-detent.wav" },
  test: { file: "cab-test-tone.wav" },
  ...Object.fromEntries(["welcome","left-opening","left-open","left-closing","left-closed",
    "right-opening","right-open","right-closing","right-closed"].map(key =>
      ["voice-" + key, { file: "cab-voice-" + key + ".wav" }])),

};
export function createCabinEffects({
  makeAudio = (src) => new Audio(src),
  warn = (...args) => console.warn(...args),
  now = () => performance.now(),
  schedule = (fn, ms) => setInterval(fn, ms),
  unschedule = (id) => clearInterval(id),
} = {}) {
  const tracks = new Map();
  const masterKeys = ["master0", "master1", "master2", "master3"];
  let nextMaster = 0;
  let runningTarget = 0,
    runningLevel = 0,
    runningTimer = null,
    runningAt = 0;
  function track(key) {
    if (tracks.has(key)) return tracks.get(key);
    const spec = specs[key],
      audio = makeAudio(base + "audio/" + spec.file);
    audio.preload = "auto";
    audio.loop = !!spec.loop;
    audio.volume = 0;
    audio.muted = true;
    if (key === "running" && "preservesPitch" in audio)
      audio.preservesPitch = true;
    const t = {
      key,
      audio,
      file: spec.file,
      job: 0,
      loop: !!spec.loop,
      wanted: false,
      primed: false,
      pending: false,
      blocked: false,
      seq: 0,
      finish: null,
      error: null,
    };
    audio.addEventListener("ended", () => {
      if (!t.loop && t.wanted) finish(t);
    });
    audio.addEventListener("error", () => {
      t.error = audio.error?.message || "Media load error";
      t.blocked = true;
      t.pending = false;
      t.seq++;
      warn("TRAINEX media:", key, t.error);
      if (!t.loop && t.wanted) finish(t, Error(t.error));
    });
    tracks.set(key, t);
    return t;
  }
  function rewind(t) {
    try {
      t.audio.currentTime = 0;
    } catch {}
  }
  function stop(t) {
    t.seq++;
    t.job++;
    t.pending = false;
    t.wanted = false;
    t.finish = null;
    t.audio.muted = true;
    t.audio.pause();
    rewind(t);
  }
  function finish(t, error = null) {
    const done = t.finish;
    stop(t);
    done?.(error);
  }
  function request(t, prime = false) {
    if (t.pending) return;
    const seq = ++t.seq;
    t.pending = true;
    // Muted is essential on mobile Safari, where element.volume can be ignored.
    // A prime is never audible, even if the browser resolves play() late.
    t.audio.muted = prime;
    const fail = (error) => {
      if (seq !== t.seq) return;
      t.pending = false;
      t.blocked = true;
      t.error = String(error?.message ?? error);
      warn("TRAINEX media playback:", t.key, t.error);
      // Keep blocked PA and door jobs pending for the next genuine user gesture.
      // Other failures are reported to the announcement queue for fallback.
      if (
        !t.loop &&
        t.wanted &&
        !(
          (t.key.startsWith("voice-") || t.key.startsWith("door-")) &&
          ["NotAllowedError", "AbortError"].includes(error?.name)
        )
      )
        finish(t, error);
    };
    try {
      // play() must be invoked synchronously inside the user gesture when unlocking.
      Promise.resolve(t.audio.play()).then(() => {
        if (seq !== t.seq) return;
        t.pending = false;
        t.primed = true;
        t.blocked = false;
        t.error = null;
        if (!t.wanted) {
          t.audio.muted = true;
          t.audio.pause();
          rewind(t);
        } else t.audio.muted = false;
      }, fail);
    } catch (error) {
      fail(error);
    }
  }
  function unlock() {
    for (const key of Object.keys(specs)) {
      const t = track(key);
      if (t.pending) continue;
      if (t.wanted && (t.audio.paused || t.blocked)) {
        t.blocked = false;
        request(t);
      } else if (!t.wanted && !t.primed) {
        t.blocked = false;
        request(t, true);
      }
    }
  }
  function setLoop(key, level, rate = 1) {
    const volume = Math.max(0, Math.min(1, Number(level) || 0));
    if (volume === 0) {
      const t = tracks.get(key);
      if (t?.wanted) stop(t);
      return;
    }
    const t = track(key);
    t.wanted = true;
    t.audio.volume = volume;
    if (!t.pending && !t.audio.paused) t.audio.muted = false;
    if (t.audio.playbackRate !== rate) t.audio.playbackRate = rate;
    if (t.audio.paused && !t.pending && !t.blocked) request(t);
  }
  // Keep the original recording at 1x speed. Smooth gain independently of
  // engine ticks, so near-zero speed cannot restart or abruptly pitch-shift it.
  function advanceRunning() {
    const time = now(),
      dt = Math.max(0, Math.min(0.15, (time - runningAt) / 1000));
    runningAt = time;
    const tau = runningTarget > runningLevel ? 0.22 : 0.28;
    runningLevel += (runningTarget - runningLevel) * (1 - Math.exp(-dt / tau));
    if (runningTarget === 0 && runningLevel < 0.001) {
      stopRunning();
      return;
    }
    if (runningLevel > 0) setLoop("running", runningLevel, 1);
  }
  function setRunning(level) {
    runningTarget = Math.max(0, Math.min(1, Number(level) || 0));
    if (runningTimer === null && runningTarget > 0) {
      runningAt = now();
      runningTimer = schedule(advanceRunning, 25);
    }
  }
  function stopRunning() {
    if (runningTimer !== null) {
      unschedule(runningTimer);
      runningTimer = null;
    }
    runningTarget = 0;
    runningLevel = 0;
    if (tracks.get("running")?.wanted) stopKey("running");
  }
  function oneShot(key, volume, done = null, file = null, timing = null) {
    const t = track(key);
    // A fresh press replaces an unfinished click. No delayed click queue.
    stop(t);
    t.blocked = false;
    t.error = null;
    if (file && t.file !== file) {
      t.audio.src = base + "audio/" + file;
      t.file = file;
    }
    t.wanted = true;
    t.finish = done;
    t.audio.volume = volume;
    rewind(t);
    if (timing) {
      t.audio.playbackRate = timing.rate;
      if ("preservesPitch" in t.audio) t.audio.preservesPitch = true;
      // Setting currentTime before metadata is available sets the initial seek.
      try { t.audio.currentTime = timing.offset; } catch {}
    }
    request(t);
    const job = t.job;
    return () => {
      if (t.job === job) stop(t);
    };
  }
  // A small pool lets fast detents ring out without queuing stale clicks.
  function masterClick() {
    const key =
      masterKeys.find((k) => !tracks.get(k)?.wanted) ??
      masterKeys[nextMaster++ % masterKeys.length];
    return oneShot(key, 0.95);
  }
  function stopMaster() {
    for (const key of masterKeys) stopKey(key);
  }
  function stopKey(key) {
    const t = tracks.get(key);
    if (t) stop(t);
  }
  function stopAll() {
    stopRunning();
    for (const t of tracks.values()) stop(t);
  }
  function diagnostics() {
    return Object.fromEntries(
      [...tracks].map(([key, t]) => [
        key,
        {
          wanted: t.wanted,
          paused: t.audio.paused,
          primed: t.primed,
          blocked: t.blocked,
          pending: t.pending,
          muted: t.audio.muted,
          volume: t.audio.volume,
          readyState: t.audio.readyState,
          error: t.error,
        },
      ]),
    );
  }
  return {
    unlock,
    setLoop,
    setRunning,
    stopRunning,
    oneShot,
    masterClick,
    stopMaster,
    stopKey,
    stopAll,
    diagnostics,
  };
}
