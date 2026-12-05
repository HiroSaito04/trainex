let context;
let enabled = false;
let vigilanceOscillator = null;
let vigilanceGain = null;
let hornNodes = [];
function stopHorn(){
  for(const {osc,gain} of hornNodes){try{osc.stop();}catch{} osc.disconnect();gain.disconnect();}
  hornNodes=[];
}

function stopVigilance() {
  if (!vigilanceOscillator) return;
  try {
    vigilanceOscillator.stop();
  } catch {}
  vigilanceOscillator.disconnect();
  vigilanceGain?.disconnect();
  vigilanceOscillator = null;
  vigilanceGain = null;
}

// TRAINEX door announcements (pre-rendered local WAV assets).
let doorState = null;
let doorSource = null;
let doorGeneration = 0;
let audioReady = null;
const doorBuffers = new Map();
function stopDoorAnnouncement() {
  doorGeneration++;
  if (!doorSource) return;
  try { doorSource.stop(); } catch {}
  doorSource.disconnect();
  doorSource = null;
}
function loadDoorClip(name) {
  if (!doorBuffers.has(name)) {
    const base = import.meta.env?.BASE_URL ?? '/';
    const pending = fetch(base + 'audio/doors-' + name + '.wav')
      .then(response => { if (!response.ok) throw new Error('Door audio unavailable'); return response.arrayBuffer(); })
      .then(bytes => context.decodeAudioData(bytes));
    doorBuffers.set(name, pending);
    pending.catch(() => { if (doorBuffers.get(name) === pending) doorBuffers.delete(name); });
  }
  return doorBuffers.get(name);
}
async function playDoorAnnouncement(name) {
  stopDoorAnnouncement();
  const generation = doorGeneration;
  if (!enabled || !context) return;
  try {
    const [buffer] = await Promise.all([loadDoorClip(name), audioReady]);
    if (!enabled || generation !== doorGeneration || context.state !== 'running') return;
    const source = context.createBufferSource();
    source.buffer = buffer;
    source.connect(context.destination);
    doorSource = source;
    source.onended = () => { if (doorSource === source) doorSource = null; source.disconnect(); };
    source.start();
  } catch (error) { console.warn('TRAINEX door announcement:', error); }
}
function syncDoorAnnouncements(state, status, sessionId) {
  const next = {status, sessionId, left:state?.leftDoorState, right:state?.rightDoorState,
    closed:state?.allDoorsClosed === true};
  const previous = doorState;
  doorState = next;
  if (status !== 'RUNNING') { if (previous?.status === 'RUNNING') stopDoorAnnouncement(); return; }
  const newSession = !previous || previous.sessionId !== sessionId ||
    previous.status === 'IDLE' || previous.status === 'ENDED';
  if (newSession) {
    if (next.left === 'OPEN' || next.right === 'OPEN') void playDoorAnnouncement('open');
    return;
  }
  if (previous.status !== 'RUNNING') return; // Resume/reset is not a door operation.
  if (!previous.closed && next.closed) void playDoorAnnouncement('closed');
  else if ((previous.left === 'OPENING' && next.left === 'OPEN') ||
           (previous.right === 'OPENING' && next.right === 'OPEN')) void playDoorAnnouncement('open');
}

export const audioService = {
  syncDoorAnnouncements,
  isEnabled: () => enabled,

  async enable() {
    const AudioContextClass = window.AudioContext || window.webkitAudioContext;
    if (!AudioContextClass)
      throw new Error("Web Audio is unsupported in this browser.");
    context ??= new AudioContextClass();
    // Start/resume is called inside the user's click. Set intent before the synchronous engine start.
    enabled = true;
    audioReady = context.resume();
    for (const name of ['open','closed']) void loadDoorClip(name).catch(()=>{});
    try { await audioReady; }
    catch (error) { enabled = false; stopDoorAnnouncement(); throw error; }
  },

  mute() {
    enabled = false;
    stopVigilance();
    stopDoorAnnouncement();
  },

  /** Read-only warning output. The Simulation Engine owns all timing. */
  setVigilanceAlert(active) {
    if (!active || !enabled || !context) {
      stopVigilance();
      return;
    }
    if (vigilanceOscillator) return;
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    oscillator.type = "sine";
    oscillator.frequency.setValueAtTime(880, context.currentTime);
    gain.gain.setValueAtTime(0.08, context.currentTime);
    oscillator.connect(gain);
    gain.connect(context.destination);
    oscillator.start();
    vigilanceOscillator = oscillator;
    vigilanceGain = gain;
  },

  // Synthesized two-tone training cue; not a recording of the actual fleet horn.
  setHorn(active) {
    if(!active || !enabled || !context){stopHorn();return;}
    if(hornNodes.length)return;
    for(const frequency of [370,495]){
      const osc=context.createOscillator(),gain=context.createGain();
      osc.type='triangle';osc.frequency.setValueAtTime(frequency,context.currentTime);
      gain.gain.setValueAtTime(0.055,context.currentTime);
      osc.connect(gain);gain.connect(context.destination);osc.start();
      hornNodes.push({osc,gain});
    }
  },

  async playTestTone() {
    if (!enabled || !context) return;
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    oscillator.type = "sine";
    oscillator.frequency.value = 660;
    gain.gain.setValueAtTime(0.0001, context.currentTime);
    gain.gain.exponentialRampToValueAtTime(0.1, context.currentTime + 0.02);
    gain.gain.exponentialRampToValueAtTime(0.0001, context.currentTime + 0.22);
    oscillator.connect(gain);
    gain.connect(context.destination);
    oscillator.start();
    oscillator.stop(context.currentTime + 0.23);
  },
};
