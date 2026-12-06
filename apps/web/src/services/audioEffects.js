// TRAINEX media effects: independent of Unity's and Web Audio's AudioContexts.
const base=import.meta.env?.BASE_URL??'/';
const specs={
  running:{file:'train-running.wav',loop:true},
  horn:{file:'train-horn.wav',loop:true},
  vigilance:{file:'cab-vigilance-buzzer.wav',loop:true},
  click:{file:'cab-button-click.wav'},
  master0:{file:'cab-master-detent.wav'},
  master1:{file:'cab-master-detent.wav'},
  master2:{file:'cab-master-detent.wav'},
  master3:{file:'cab-master-detent.wav'},
  test:{file:'cab-test-tone.wav'},
  voice:{file:'cab-voice-welcome.wav'},
};
export function createCabinEffects({makeAudio=src=>new Audio(src),warn=(...args)=>console.warn(...args)}={}){
  const tracks=new Map();
  const masterKeys=['master0','master1','master2','master3'];
  let nextMaster=0;
  function track(key){
    if(tracks.has(key))return tracks.get(key);
    const spec=specs[key],audio=makeAudio(base+'audio/'+spec.file);
    audio.preload='auto';audio.loop=!!spec.loop;audio.volume=0;
    if(key==='running'&&'preservesPitch' in audio)audio.preservesPitch=false;
    const t={key,audio,loop:!!spec.loop,wanted:false,primed:false,pending:false,blocked:false,seq:0,finish:null,error:null};
    audio.addEventListener('ended',()=>{if(!t.loop&&t.wanted)finish(t);});
    audio.addEventListener('error',()=>{
      t.error=audio.error?.message||'Media load error';
      t.blocked=true;t.pending=false;t.seq++;
      warn('TRAINEX media:',key,t.error);
      if(!t.loop&&t.wanted)finish(t);
    });
    tracks.set(key,t);return t;
  }
  function rewind(t){try{t.audio.currentTime=0;}catch{}}
  function stop(t){
    t.seq++;t.pending=false;t.wanted=false;t.finish=null;
    t.audio.pause();rewind(t);
  }
  function finish(t){
    const done=t.finish;stop(t);done?.();
  }
  function request(t,prime=false){
    if(t.pending)return;
    const seq=++t.seq;t.pending=true;
    if(prime)t.audio.volume=0;
    const fail=error=>{
      if(seq!==t.seq)return;
      t.pending=false;t.blocked=true;t.error=String(error?.message??error);
      warn('TRAINEX media playback:',t.key,t.error);
      if(!t.loop&&t.wanted)finish(t);
    };
    try{
      // play() must be invoked synchronously inside the user gesture when unlocking.
      Promise.resolve(t.audio.play()).then(()=>{
        if(seq!==t.seq)return;
        t.pending=false;t.primed=true;t.blocked=false;t.error=null;
        if(!t.wanted){t.audio.pause();rewind(t);}
      },fail);
    }catch(error){fail(error);}
  }
  function unlock(){
    for(const key of Object.keys(specs)){
      const t=track(key);
      if(t.pending)continue;
      if(t.wanted&&t.audio.paused){t.blocked=false;request(t);}
      else if(!t.wanted&&!t.primed){t.blocked=false;request(t,true);}
    }
  }
  function setLoop(key,level,rate=1){
    const volume=Math.max(0,Math.min(1,Number(level)||0));
    if(volume===0){
      const t=tracks.get(key);
      if(t?.wanted)stop(t);
      return;
    }
    const t=track(key);
    t.wanted=true;t.audio.volume=volume;
    t.audio.playbackRate=rate;
    if(t.audio.paused&&!t.pending&&!t.blocked)request(t);
  }
  function oneShot(key,volume,done=null,file=null){
    const t=track(key);
    // A fresh press replaces an unfinished click. No delayed click queue.
    stop(t);t.blocked=false;t.error=null;
    if(file&&t.file!==file){t.audio.src=base+'audio/'+file;t.file=file;}
    t.wanted=true;t.finish=done;t.audio.volume=volume;
    rewind(t);request(t);
    const seq=t.seq;
    return ()=>{if(t.seq===seq)stop(t);};
  }
  // A small pool lets fast detents ring out without queuing stale clicks.
  function masterClick(){
    const key=masterKeys.find(k=>!tracks.get(k)?.wanted)??masterKeys[nextMaster++%masterKeys.length];
    return oneShot(key,.95);
  }
  function stopMaster(){for(const key of masterKeys)stopKey(key);}
  function stopKey(key){const t=tracks.get(key);if(t)stop(t);}
  function stopAll(){for(const t of tracks.values())stop(t);}
  function diagnostics(){
    return Object.fromEntries([...tracks].map(([key,t])=>[key,{
      wanted:t.wanted,paused:t.audio.paused,primed:t.primed,blocked:t.blocked,
      pending:t.pending,volume:t.audio.volume,readyState:t.audio.readyState,error:t.error,
    }]));
  }
  return {unlock,setLoop,oneShot,masterClick,stopMaster,stopKey,stopAll,diagnostics};
}
