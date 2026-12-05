let context;
let enabled = false;
let vigilanceOscillator = null;
let vigilanceGain = null;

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

// TRAINEX recorded rail and horn loops; one authoritative audio owner.
const railLoops = {
  running: {file:'train-running.wav', level:0, rate:1, node:null, pending:null},
  horn: {file:'train-horn.wav', level:0, rate:1, node:null, pending:null},
};
const railBuffers = new Map(), decodedRailBuffers = new Map();
function loadRailClip(loop) {
  if (!railBuffers.has(loop.file)) {
    const base = import.meta.env?.BASE_URL ?? '/';
    const pending = fetch(base+'audio/'+loop.file)
      .then(r=>{if(!r.ok)throw Error('Audio unavailable: '+loop.file);return r.arrayBuffer();})
      .then(bytes=>context.decodeAudioData(bytes))
      .then(buffer=>{decodedRailBuffers.set(loop.file,buffer);return buffer;});
    railBuffers.set(loop.file,pending);
    pending.catch(()=>{if(railBuffers.get(loop.file)===pending)railBuffers.delete(loop.file);});
  }
  return railBuffers.get(loop.file);
}
function stopRailLoop(loop,tail=0) {
  const node=loop.node;
  loop.node=null;
  if(!node)return;
  const now=context.currentTime;
  const releaseAt=Math.max(now,node.started+tail);
  node.gain.gain.cancelScheduledValues(releaseAt);
  node.gain.gain.setTargetAtTime(0,releaseAt,.025);
  try{node.source.stop(releaseAt+.12);}catch{}
}
function startRailLoop(loop,buffer){
  if(!enabled || loop.level<=0 || context.state!=='running' || loop.node)return;
  const source=context.createBufferSource(),gain=context.createGain(),now=context.currentTime;
  source.buffer=buffer;source.loop=true;source.playbackRate.value=loop.rate;
  gain.gain.setValueAtTime(0,now);gain.gain.setTargetAtTime(loop.level,now,.012);
  source.connect(gain);gain.connect(context.destination);
  const node={source,gain,level:loop.level,rate:loop.rate,started:now};loop.node=node;
  source.onended=()=>{if(loop.node===node)loop.node=null;source.disconnect();gain.disconnect();};
  source.start();
}
function applyRailLoop(loop,tail=0) {
  if(!enabled || !context || loop.level<=0){stopRailLoop(loop,tail);return;}
  if(loop.node){
    const now=context.currentTime;
    if(Math.abs(loop.node.level-loop.level)>.008){
      loop.node.gain.gain.setTargetAtTime(loop.level,now,.09);loop.node.level=loop.level;
    }
    if(Math.abs(loop.node.rate-loop.rate)>.015){
      loop.node.source.playbackRate.setTargetAtTime(loop.rate,now,.15);loop.node.rate=loop.rate;
    }
    return;
  }
  const cached=decodedRailBuffers.get(loop.file);
  if(cached && context.state==='running'){startRailLoop(loop,cached);return;}
  if(loop.pending || (loop.retryAt??0)>Date.now())return;
  loop.pending=Promise.all([loadRailClip(loop),audioReady]).then(([buffer])=>startRailLoop(loop,buffer))
    .catch(error=>{loop.retryAt=Date.now()+5000;console.warn('TRAINEX recorded audio:',error);}).finally(()=>{loop.pending=null;});
}
function setRailLoop(loop,level,rate=1,tail=0){loop.level=level;loop.rate=rate;applyRailLoop(loop,tail);}
function syncRailAudio(state,status){
  const running=status==='RUNNING';
  const speed=Math.max(0,Number(state?.speed)||0);
  // Speed is km/h. Fade from rest, then increase pitch and volume gradually.
  const motion=running?Math.min(1,Math.max(0,(speed-.15)/4)):0;
  const ratio=Math.min(1,speed/80);
  setRailLoop(railLoops.running,motion*(.12+.32*ratio),.65+.55*ratio);
  setRailLoop(railLoops.horn,running && state?.hornActive===true ? .72 : 0,1,running ? .09 : 0);
}
function stopRailAudio(){for(const loop of Object.values(railLoops))setRailLoop(loop,0);}

// TRAINEX cabin welcome BEGIN
let cabinWelcomeAudio = null;
function stopCabinWelcome() {
  if (!cabinWelcomeAudio) return;
  cabinWelcomeAudio.pause();
  cabinWelcomeAudio = null;
}
async function playCabinWelcome() {
  if (cabinWelcomeAudio && !cabinWelcomeAudio.ended && !cabinWelcomeAudio.paused) return;
  const clip = new Audio((import.meta.env?.BASE_URL ?? '/') + 'audio/cabin-welcome.wav');
  cabinWelcomeAudio = clip;
  clip.volume = .78;
  clip.addEventListener('ended', () => { if (cabinWelcomeAudio === clip) cabinWelcomeAudio = null; }, {once:true});
  // This function is invoked directly by the 3D Start button's user gesture.
  try { await clip.play(); }
  catch (error) { if (cabinWelcomeAudio === clip) cabinWelcomeAudio = null; console.warn('TRAINEX cabin greeting:', error); }
}
// TRAINEX cabin welcome END
export const audioService = {
  playCabinWelcome,
  syncRailAudio,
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
    for (const loop of Object.values(railLoops)) void loadRailClip(loop).catch(()=>{});
    try { await audioReady; for(const loop of Object.values(railLoops))applyRailLoop(loop); }
    catch (error) { enabled = false; stopDoorAnnouncement(); stopRailAudio(); throw error; }
  },

  mute() {
    stopCabinWelcome();
    enabled = false;
    stopVigilance();
    stopDoorAnnouncement();
    stopRailAudio();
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
