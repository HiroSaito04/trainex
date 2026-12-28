// Dedicated cabin PA and mechanical click output. The simulation store owns door state.
const phrases = Object.freeze({
  welcome: "Welcome to the driver cabin!",
  "doors-open": "Doors open.",
  "left-opening": "Left doors opening.",
  "right-opening": "Right doors opening.",
  "left-open": "Left doors opened.",
  "right-open": "Right doors opened.",
  "left-closing": "Left door closing.",
  "left-closed": "Left doors closed.",
  "right-closing": "Right doors closing.",
  "right-closed": "Right doors closed.",
});
export function createCabinAudio({
  getContext,
  isEnabled,
  getReady,
  playVoiceClip,
  speech = () => globalThis.speechSynthesis,
  makeUtterance = (text) => new SpeechSynthesisUtterance(text),
  schedule = (fn, ms) => setTimeout(fn, ms),
  unschedule = (id) => clearTimeout(id),
}) {
  const buffers = new Map();
  let state = null,
    introTimer = null,
    epoch = 0,
    active = null;
  const queue = [],
    clickNodes = new Set();
  function load(file) {
    const context = getContext();
    if (!context)
      return Promise.reject(Error("Cabin audio context unavailable"));
    if (!buffers.has(file)) {
      const base = import.meta.env?.BASE_URL ?? "/";
      const pending = fetch(base + "audio/" + file)
        .then((r) => {
          if (!r.ok) throw Error("Cabin audio unavailable: " + file);
          return r.arrayBuffer();
        })
        .then((bytes) => context.decodeAudioData(bytes));
      buffers.set(file, pending);
      pending.catch(() => {
        if (buffers.get(file) === pending) buffers.delete(file);
      });
    }
    return buffers.get(file);
  }
  function preload() {
    if (!playVoiceClip)
      for (const file of [
        "cab-button-click.wav",
        ...Object.keys(phrases).map((k) => "cab-voice-" + k + ".wav"),
      ])
        void load(file).catch(() => {});
    speech()?.getVoices?.();
  }
  function pickVoice() {
    const list = speech()?.getVoices?.() ?? [];
    // Prefer local Philippine-English female-sounding voices, then other local English voices.
    const female = (v) =>
      /rosa|zira|jenny|aria|samantha|karen|moira|female|woman|hazel|libby|tessa|susan|google us english/i.test(
        v.name,
      );
    const english = (v) => /^en(?:[-_]|$)/i.test(v.lang);
    const ph = (v) => /^en[-_]ph$/i.test(v.lang);
    const rank = (v) =>
      (ph(v) ? 100 : english(v) ? 10 : -1000) +
      (female(v) ? 25 : 0) +
      (v.localService ? 3 : 0);
    return list.filter(english).sort((a, b) => rank(b) - rank(a))[0] ?? null;
  }
  function clearIntro() {
    if (introTimer !== null) {
      unschedule(introTimer);
      introTimer = null;
    }
  }
  function cancel() {
    clearIntro();
    epoch++;
    queue.length = 0;
    const job = active;
    active = null;
    if (job?.timer != null) unschedule(job.timer);
    if (job?.utterance) {
      try {
        speech()?.cancel();
      } catch {}
    }
    if (job?.node) {
      try {
        job.node.stop();
      } catch {}
    }
    job?.stopVoice?.();
    for (const n of clickNodes) {
      try {
        n.stop();
      } catch {}
    }
    clickNodes.clear();
  }
  function enqueue(key) {
    if (!isEnabled() || !phrases[key]) return;
    const side = /^(left|right)-/.exec(key)?.[1];
    if (side) {
      // Only the current accepted state is relevant. Never announce an old door
      // transition after its corresponding completion or reversal.
      for (let i = queue.length - 1; i >= 0; i--)
        if (queue[i].startsWith(side + "-")) queue.splice(i, 1);
      if (active && (active.key.startsWith(side + "-") || active.key === "welcome")) {
        const previous = active;
        active = null;
        if (previous.timer !== null) unschedule(previous.timer);
        if (previous.utterance) { try { speech()?.cancel(); } catch {} }
        if (previous.node) { try { previous.node.stop(); } catch {} }
        previous.stopVoice?.();
      }
    }
    queue.push(key);
    pump();
  }
  function pump() {
    if (active || !queue.length || !isEnabled()) return;
    const key = queue.shift(),
      job = { key, epoch, timer: null, stopVoice: null };
    active = job;
    const live = () => active === job && isEnabled();
    function clearWatchdog() {
      if (job.timer !== null) {
        unschedule(job.timer);
        job.timer = null;
      }
    }
    function done() {
      if (active !== job) return;
      clearWatchdog();
      active = null;
      pump();
    }
    function fallbackSpeech(error) {
      if (!live() || job.fallback) return;
      job.fallback = true;
      clearWatchdog();
      job.stopVoice?.();
      job.stopVoice = null;
      if (job.node) {
        try {
          job.node.stop();
        } catch {}
        job.node = null;
      }
      console.warn("TRAINEX PA recording:", error);
      const synth = speech();
      if (!synth) {
        done();
        return;
      }
      try {
        const u = makeUtterance(phrases[key]);
        job.utterance = u;
        const voice = pickVoice();
        if (voice) {
          u.voice = voice;
          u.lang = voice.lang;
        } else u.lang = "en-US";
        u.rate = 1.02;
        u.pitch = 1.12;
        u.volume = 0.85;
        u.onend = done;
        u.onerror = done;
        // Some mobile speech engines never emit end/error. Never stall the queue.
        job.timer = schedule(() => {
          if (!live()) return;
          u.onend = null;
          u.onerror = null;
          try {
            synth.cancel();
          } catch {}
          done();
        }, 7000);
        synth.speak(u);
      } catch {
        done();
      }
    }
    // Prefer the existing bundled recordings: no asynchronous voice discovery,
    // no network TTS and one consistent voice on desktop and mobile.
    // Allow time for a blocked media job to retry on the next user gesture.
    job.timer = schedule(
      () => fallbackSpeech(Error("PA playback timed out")),
      4000,
    );
    if (playVoiceClip) {
      try {
        const stop = playVoiceClip(key, (error) => {
          if (!live() || job.fallback) return;
          if (error) fallbackSpeech(error);
          else done();
        });
        if (live() && !job.fallback) job.stopVoice = stop;
        else stop?.();
      } catch (error) {
        fallbackSpeech(error);
      }
      return;
    }
    // Compatibility for callers using the older decoded-buffer interface.
    void (async () => {
      try {
        const [buffer] = await Promise.all([
          load("cab-voice-" + key + ".wav"),
          getReady(),
        ]);
        if (!live() || job.fallback) return;
        const context = getContext();
        if (context?.state !== "running")
          throw Error("Cabin audio context not running");
        const node = context.createBufferSource(),
          gain = context.createGain();
        node.buffer = buffer;
        gain.gain.value = 0.7;
        node.connect(gain);
        gain.connect(context.destination);
        job.node = node;
        node.onended = () => {
          node.disconnect();
          gain.disconnect();
          if (!job.fallback) done();
        };
        node.start();
      } catch (error) {
        fallbackSpeech(error);
      }
    })();
  }
  async function click() {
    if (!isEnabled() || !getContext()) return;
    const generation = epoch,
      started = Date.now();
    try {
      const [buffer] = await Promise.all([
        load("cab-button-click.wav"),
        getReady(),
      ]);
      const context = getContext();
      if (
        !isEnabled() ||
        generation !== epoch ||
        context?.state !== "running" ||
        Date.now() - started > 350
      )
        return;
      const node = context.createBufferSource(),
        gain = context.createGain();
      node.buffer = buffer;
      gain.gain.value = 0.55;
      node.connect(gain);
      gain.connect(context.destination);
      clickNodes.add(node);
      node.onended = () => {
        clickNodes.delete(node);
        node.disconnect();
        gain.disconnect();
      };
      node.start();
    } catch (error) {
      console.warn("TRAINEX click:", error);
    }
  }
  function sync(train, status, sessionId, { welcomeEnabled = true } = {}) {
    const previous = state;
    const next = {
      status,
      sessionId,
      left: train?.leftDoorState,
      right: train?.rightDoorState,
    };
    state = next;
    if (status !== "RUNNING") {
      if (previous?.status === "RUNNING" || status === "ENDED") cancel();
      return;
    }
    const newSession =
      !previous ||
      previous.sessionId !== sessionId ||
      previous.status === "IDLE" ||
      previous.status === "ENDED";
    if (newSession) {
      // The shared runtime has accepted Start. Unity reaches this point only
      // after its scene-ready event; 2D uses the same session transition.
      cancel();
      if (!isEnabled()) return;
      if (welcomeEnabled) enqueue("welcome");
      if (next.left === "OPEN" || next.right === "OPEN") {
        introTimer = schedule(() => {
          introTimer = null;
          if (state?.status !== "RUNNING" || state.sessionId !== sessionId) return;
          // Initial status follows welcome, never interrupts it.
          if (state.left === "OPEN") queue.push("left-open");
          if (state.right === "OPEN") queue.push("right-open");
          pump();
        }, 100);
      }
      return;
    }
    if (previous.status !== "RUNNING") return;
    if (previous.left !== next.left || previous.right !== next.right)
      clearIntro();
    for (const side of ["left", "right"]) {
      if (previous[side] === next[side]) continue;
      if (next[side] === "OPENING") enqueue(side + "-opening");
      else if (next[side] === "CLOSING") enqueue(side + "-closing");
      else if (previous[side] === "CLOSING" && next[side] === "CLOSED")
        enqueue(side + "-closed");
      else if (next[side] === "OPEN") enqueue(side + "-open");
    }
  }
  try {
    speech()?.getVoices?.();
  } catch {}
  return {
    preload,
    click,
    welcome: () => enqueue("welcome"),
    sync,
    cancel,
    armIntro: clearIntro,
    cancelIntro: clearIntro,
  };
}
