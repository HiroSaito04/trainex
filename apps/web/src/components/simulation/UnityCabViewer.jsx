import {useEffect,useMemo,useRef,useState} from 'react';
import {serializeUnityState} from './unityState.js';
import {getTrainexSnapshot,subscribeTrainex} from '../../integrations/trainexClient.js';
import {audioService} from '../../services/audioService.js';

/** Embedded TRAINEX Unity Web build. Browser simulation-engine is authoritative. */
import '../../assets/styles/components/UnityCabViewer.css';
import MobileCameraLookPad from './MobileCameraLookPad.jsx';


function MobileCameraControls({loaded, unityRef}) {
  const held = useRef(new Map());
  const [active,setActive] = useState([]);
  const send = () => {
    const sum={x:0,y:0,z:0};
    for (const {vector} of held.current.values()) {
      sum.x += vector[0]; sum.z += vector[1];
    }
    if (loaded && unityRef.current) {
      try { unityRef.current.SendMessage('TRAINEX_Bridge','SetCameraMotion',JSON.stringify(sum)); }
      catch (error) { console.warn('TRAINEX camera input:',error); }
    }
  };
  const clear = () => { held.current.clear(); setActive([]); send(); };
  useEffect(()=>{
    if(!loaded) return;
    const timer=window.setInterval(()=>{if(held.current.size)send();},100);
    const visibility=()=>{if(document.hidden)clear();};
    window.addEventListener('blur',clear);
    document.addEventListener('visibilitychange',visibility);
    document.addEventListener('fullscreenchange',clear);
    window.screen.orientation?.addEventListener?.('change',clear);
    return ()=>{
      window.clearInterval(timer);
      window.removeEventListener('blur',clear);
      document.removeEventListener('visibilitychange',visibility);
      document.removeEventListener('fullscreenchange',clear);
      window.screen.orientation?.removeEventListener?.('change',clear);
      held.current.clear();send();
    };
  },[loaded,unityRef]);
  const directions=[
    ['forward','↑','Move forward',[0,1]],
    ['left','←','Move left',[-1,0]],
    ['back','↓','Move backward',[0,-1]],
    ['right','→','Move right',[1,0]]
  ];
  const end=e=>{
    if(held.current.delete(e.pointerId)){
      setActive([...held.current.values()].map(v=>v.id));send();
    }
  };
  if(!loaded)return null;
  return <div className="t3d-mobile-pad" role="group" aria-label="Camera movement">
    {directions.map(([id,icon,label,vector])=><button key={id} type="button"
      className={`t3d-pad-arm t3d-pad-${id}`} aria-label={label}
      data-held={active.includes(id)}
      onPointerDown={e=>{
        if(e.button!==0)return;
        e.preventDefault(); e.stopPropagation();
        e.currentTarget.setPointerCapture(e.pointerId);
        held.current.set(e.pointerId,{id,vector});
        setActive([...held.current.values()].map(v=>v.id));send();
      }}
      onPointerUp={end} onPointerCancel={end} onLostPointerCapture={end}
      onClick={e=>e.stopPropagation()}>
      <span aria-hidden="true">{icon}</span>
    </button>)}
  </div>;
}


// The canvas stage itself enters fullscreen; outside controls never consume its height.
function useSimulationFullscreen(){
  const stageRef=useRef(null);
  const [native,setNative]=useState(false);
  const [fallback,setFallback]=useState(false);
  useEffect(()=>{
    const changed=()=>setNative(document.fullscreenElement===stageRef.current);
    const escape=e=>{if(e.key==='Escape')setFallback(false);};
    document.addEventListener('fullscreenchange',changed);
    document.addEventListener('keydown',escape);
    return ()=>{
      document.removeEventListener('fullscreenchange',changed);
      document.removeEventListener('keydown',escape);
    };
  },[]);
  useEffect(()=>{
    if(!fallback)return;
    const before=document.body.style.overflow;
    document.body.style.overflow='hidden';
    return()=>{document.body.style.overflow=before;};
  },[fallback]);
  const toggleExpanded=async()=>{
    const stage=stageRef.current;
    if(fallback){setFallback(false);return;}
    if(!stage)return;
    if(document.fullscreenElement===stage){
      try{await document.exitFullscreen();}catch(err){console.warn('Fullscreen exit',err);}
      return;
    }
    if(stage.requestFullscreen){
      try{await stage.requestFullscreen();return;}
      catch{/* Browser denied fullscreen: use viewport-sized fallback. */}
    }
    setFallback(true);
  };
  return {stageRef,expanded:native||fallback,fallback,toggleExpanded};
}

function SimulationMenuIcon({name}){
  const props={width:20,height:20,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor',
    strokeWidth:2,strokeLinecap:'round',strokeLinejoin:'round','aria-hidden':true};
  return <svg {...props}>
    {name==='menu'&&<path d="M4 6h16M4 12h16M4 18h16"/>}
    {name==='close'&&<path d="m6 6 12 12M18 6 6 18"/>}
    {name==='play'&&<path d="m8 5 12 7-12 7Z" fill="currentColor" stroke="none"/>}
    {name==='pause'&&<path d="M8 5v14M16 5v14" strokeWidth="4"/>}
    {name==='reset'&&<><path d="M3 11a9 9 0 1 1 3 7"/><path d="M3 4v7h7"/></>}
    {name==='end'&&<rect x="6" y="6" width="12" height="12" rx="1.5" fill="currentColor" stroke="none"/>}
    {name==='expand'&&<path d="M9 3H3v6m12-6h6v6M3 15v6h6m12-6v6h-6"/>}
  </svg>;
}

function SimulationOverlay({loaded,busy,booting,status,onAction,viewport}){
  const [open,setOpen]=useState(false);
  const active=status==='RUNNING'||status==='PAUSED';
  const idle=status==='IDLE'||status==='ENDED'||!status;
  const disabled=busy||!loaded||!active;
  const paused=status==='PAUSED';
  const menuRef=useRef(null);
  const buttonRef=useRef(null);
  useEffect(()=>{
    if(!open)return;
    const close=e=>{
      if(!menuRef.current?.contains(e.target))setOpen(false);
    };
    const escape=e=>{
      if(e.key==='Escape'){setOpen(false);buttonRef.current?.focus();}
    };
    document.addEventListener('pointerdown',close);
    document.addEventListener('keydown',escape);
    return()=>{
      document.removeEventListener('pointerdown',close);
      document.removeEventListener('keydown',escape);
    };
  },[open]);
  const action=(name)=>{
    setOpen(false);
    void onAction(name);
  };
  return <>
    {(!loaded||idle)&&!booting&&<div className="t3d-start-overlay">
      <div className="t3d-launch-panel">
        <button type="button" className="t3d-start-button" disabled={busy}
          onClick={()=>action('start')}><SimulationMenuIcon name="play"/><span>START SIMULATION</span><span className="t3d-launch-chevron" aria-hidden="true"></span></button>
        <span className="t3d-launch-hint">{busy?'Starting Session…':''}</span>
      </div>
    </div>}
    <div className="t3d-game-menu" ref={menuRef}>
      <button ref={buttonRef} type="button" className="t3d-menu-toggle"
        aria-label={open?'Close simulation menu':'Open simulation menu'} aria-expanded={open}
        aria-controls="t3d-session-drawer" onClick={()=>setOpen(v=>!v)}>
        <SimulationMenuIcon name={open?'close':'menu'}/>
      </button>
      {open&&<div id="t3d-session-drawer" className="t3d-session-drawer"
        role="group" aria-label="Simulation controls" tabIndex={0}>
        <button type="button" disabled={disabled}
          onClick={()=>action(paused?'resume':'pause')}>
          <SimulationMenuIcon name={paused?'play':'pause'}/>{paused?'Resume':'Pause'}
        </button>
        <button type="button" disabled={disabled} onClick={()=>action('reset')}>
          <SimulationMenuIcon name="reset"/>Reset
        </button>
        <button type="button" disabled={disabled} className="t3d-menu-end" onClick={()=>action('end')}>
          <SimulationMenuIcon name="end"/>End
        </button>
        <button type="button" onClick={()=>{setOpen(false);void viewport.toggleExpanded();}}>
          <SimulationMenuIcon name={viewport.expanded?'close':'expand'}/>
          {viewport.expanded?'Exit fullscreen':'Expand'}
        </button>
      </div>}
    </div>
  </>;
}

// TRAINEX direct canvas input. Preserve down/up even between Unity frames.
function bindCabPointer(canvas,unityRef,readyRef,releaseHorn){
  let active=null,moveFrame=0,latestMove=null;
  const send=(method,payload)=>{
    try{const unity=unityRef.current;if(!unity)return;
      if(payload===undefined)unity.SendMessage('TRAINEX_Bridge',method);
      else unity.SendMessage('TRAINEX_Bridge',method,JSON.stringify(payload));
    }catch(error){console.warn('TRAINEX pointer:',error);}
  };
  const packet=(e,phase)=>{
    const rect=canvas.getBoundingClientRect();
    if(!rect.width||!rect.height)return null;
    return {phase,x:(e.clientX-rect.left)/rect.width,y:1-(e.clientY-rect.top)/rect.height,
      cssY:rect.bottom-e.clientY,cssWidth:rect.width,cssHeight:rect.height,touch:e.pointerType!=='mouse'};
  };
  const down=e=>{
    if(!readyRef.current||active!==null||e.button!==0)return;
    const data=packet(e,'down');if(!data)return;
    e.preventDefault();active=e.pointerId;
    try{canvas.setPointerCapture(active);}catch{}
    if(e.pointerType==='mouse')canvas.focus({preventScroll:true});
    send('QueueCabPointer',data);
  };
  const flushMove=()=>{if(moveFrame)cancelAnimationFrame(moveFrame);moveFrame=0;if(latestMove)send('QueueCabPointer',latestMove);latestMove=null;};
  const move=e=>{
    if(e.pointerId!==active)return;
    latestMove=packet(e,'move');if(!moveFrame)moveFrame=requestAnimationFrame(flushMove);
  };
  const up=e=>{
    if(e.pointerId!==active)return;
    flushMove();const data=packet(e,'up');active=null;
    if(data)send('QueueCabPointer',data);else send('CancelInput');
    try{if(canvas.hasPointerCapture(e.pointerId))canvas.releasePointerCapture(e.pointerId);}catch{}
  };
  const cancel=()=>{
    const id=active;active=null;if(moveFrame)cancelAnimationFrame(moveFrame);moveFrame=0;latestMove=null;
    const released=releaseHorn();send('CancelInput');
    try{if(id!==null&&canvas.hasPointerCapture(id))canvas.releasePointerCapture(id);}catch{}
    return released;
  };
  const lost=e=>{if(e.pointerId===active)cancel();};
  const visibility=()=>{if(document.hidden)cancel();};
  const listeners=[['pointerdown',down],['pointermove',move],['pointerup',up],['pointercancel',lost],['lostpointercapture',lost]];
  for(const [name,fn] of listeners)canvas.addEventListener(name,fn,{passive:false});
  window.addEventListener('pointerup',up);window.addEventListener('pointercancel',lost);
  window.addEventListener('blur',cancel);document.addEventListener('visibilitychange',visibility);
  document.addEventListener('fullscreenchange',cancel);window.screen.orientation?.addEventListener?.('change',cancel);
  return {cancel,dispose(){
    for(const [name,fn] of listeners)canvas.removeEventListener(name,fn);
    window.removeEventListener('pointerup',up);window.removeEventListener('pointercancel',lost);
    window.removeEventListener('blur',cancel);document.removeEventListener('visibilitychange',visibility);
    document.removeEventListener('fullscreenchange',cancel);window.screen.orientation?.removeEventListener?.('change',cancel);cancel();
  }};
}
// Explicit render target sizing. CSS dimensions and pointer coordinates stay independent.
// Explicit render target sizing; quality recovers after sustained high frame rates.
function createCabRenderBudget(canvas){
  const mobile=window.matchMedia('(pointer: coarse)').matches;
  // TRAINEX realistic render budget
  const maxPixels=mobile?2400000:6500000;
  let scale=1,raf=0,frames=0,start=0,low=0,high=0,disposed=false;
  const resize=()=>{
    const r=canvas.getBoundingClientRect();if(!r.width||!r.height)return;
    const dpr=Math.min(Math.max(window.devicePixelRatio||1,mobile?1.35:1.6),mobile?2:3,Math.sqrt(maxPixels/(r.width*r.height)))*scale;
    const width=Math.max(1,Math.round(r.width*dpr)),height=Math.max(1,Math.round(r.height*dpr));
    if(canvas.width!==width)canvas.width=width;if(canvas.height!==height)canvas.height=height;
  };
  const tick=now=>{
    if(disposed)return;
    if(document.hidden){start=0;frames=0;low=0;high=0;}
    else if(!start){start=now;frames=0;}
    else if(now-start>=3000){
      const fps=frames*1000/(now-start);start=now;frames=0;
      low=fps<30?low+1:0;high=fps>50?high+1:0;
      if(low>=2&&scale>.75){scale=Math.max(.75,scale-.10);low=0;resize();}
      else if(high>=3&&scale<1){scale=Math.min(1,scale+.1);high=0;resize();}
    }else frames++;
    raf=requestAnimationFrame(tick);
  };
  resize();
  const observer=typeof ResizeObserver==='function'?new ResizeObserver(resize):null;
  observer?.observe(canvas);window.addEventListener('resize',resize);
  return {start(){resize();if(!raf)raf=requestAnimationFrame(tick);},dispose(){disposed=true;cancelAnimationFrame(raf);observer?.disconnect();window.removeEventListener('resize',resize);}};
}

// TRAINEX extended state bridge
function serializeCabState(trainState,sessionStatus){
  const raw=trainState??{}, display=raw.display??{};
  const authorized=raw.departureAuthorized??display.departureAuthorized;
  return {...serializeUnityState(trainState,sessionStatus),
    emergencyBrakeReleasing:Boolean(raw.emergencyBrakeReleasing??display.emergencyBrakeReleasing),
    hasDepartureAuthorization:typeof authorized==='boolean',
    departureAuthorized:Boolean(authorized)};
}

// TRAINEX browser local clock (24-hour, local date)
function localCabClock(){
  const now=new Date(),pad=n=>String(n).padStart(2,'0');
  return {clock:pad(now.getHours())+':'+pad(now.getMinutes())+':'+pad(now.getSeconds()),
    date:pad(now.getMonth()+1)+'/'+pad(now.getDate())+'/'+now.getFullYear()};
}

export default function UnityCabViewer({trainState,ready,sessionStatus,sendInput,sessionActions}) {
  const viewport=useSimulationFullscreen();
  const canvasRef=useRef(null);
  const unityRef=useRef(null);
  // TRAINEX explicit launch gate: no manifest, loader, or WebGL until Start.
  const [bootAttempt,setBootAttempt]=useState(0);
  const [booting,setBooting]=useState(false);
  const bootLock=useRef(false);
  const pendingStart=useRef(false);
  const [phase,setPhase]=useState('Ready to launch');
  const [progress,setProgress]=useState(0);
  const [error,setError]=useState('');
  const [loaded,setLoaded]=useState(false);
  // TRAINEX cabin PA v3: Unity emits ready only after its splash and first frame.
  const [sceneReady,setSceneReady]=useState(false);
  const [busy,setBusy]=useState(false);
  const state=useMemo(()=>serializeCabState(trainState,sessionStatus),[trainState,sessionStatus]);
  const stateRef=useRef(state);stateRef.current=state;
  const sendRef=useRef(sendInput);sendRef.current=sendInput;
  const readyRef=useRef(ready);readyRef.current=ready;
  const previousPayload=useRef('');
  // TRAINEX responsive input priority
  const pointerRef=useRef(null);
  const hornHeld=useRef(false);
  const releaseHorn=()=>{
    if(!hornHeld.current)return Promise.resolve();
    hornHeld.current=false;
    if(!readyRef.current)return Promise.resolve();
    return Promise.resolve(sendRef.current?.({type:'HORN_SET',value:false,source:'3d',sessionId:getTrainexSnapshot().sessionId}))
      .catch(()=>{});
  };
  const releaseRef=useRef(releaseHorn);releaseRef.current=releaseHorn;
  useEffect(()=>{
    audioService.setVigilanceAlert(ready && state.vigilanceBuzzer);
    return ()=>audioService.setVigilanceAlert(false);
  },[ready,state.vigilanceBuzzer]);
  useEffect(()=>{
    if(!ready)hornHeld.current=false;
  },[ready]);

  useEffect(()=>{
    if(!bootAttempt)return;
    let canceled=false,instance=null,script=null,renderBudget=null;
    previousPayload.current='';
    const controller=new AbortController();
    const release=()=>{void releaseRef.current();};
    const visibility=()=>{if(document.hidden)release();};
    window.addEventListener('blur',release);
    document.addEventListener('visibilitychange',visibility);
    const onCommand=event=>{
      if(!readyRef.current || !sendRef.current) return;
      const detail=event.detail??{};
      if(typeof detail.type!=='string'||!detail.type) return;
      const value=detail.value===''?null:
        detail.value==='true'?true:detail.value==='false'?false:detail.value;
      // Ignore the legacy red reset control in older Unity builds.
      if(['EMERGENCY_BRAKE_ACTIVATE','EMERGENCY_BRAKE_RELEASE','EMERGENCY_BRAKE_RESET'].includes(detail.type))return;
      const type=detail.type;
      if(['DOOR_ENABLE_SET','DOOR_OPEN_REQUEST','DOOR_CLOSE_REQUEST','VIGILANCE_ACKNOWLEDGE'].includes(type))void audioService.playCabinButtonClick(type);
      if(type==='HORN_SET')hornHeld.current=value===true;
      Promise.resolve(sendRef.current({type,value,source:'3d',sessionId:getTrainexSnapshot().sessionId}))
        .then(result=>{if(result?.accepted===false)setError(result.reason??'TRAINEX rejected the command.');})
        .catch(err=>setError(String(err?.message??err)));
    };
    const onUnityReady=()=>{
      if(canceled)return;setSceneReady(true);
      if(!instance) return;
      instance.SendMessage('TRAINEX_Bridge','ApplyTrainStateJson',JSON.stringify({...stateRef.current,...localCabClock()}));
    };
    window.addEventListener('trainex-unity-command',onCommand);
    window.addEventListener('trainex-unity-ready',onUnityReady);
    async function initialize(){
      try {
        const result=await fetch('/unity/trainex-manifest.json',{cache:'no-cache',signal:controller.signal});
        if(!result.ok)throw new Error('Unity Web build missing. In Unity Editor choose TRAINEX â†’ 2 - Build Unity Web into TRAINEX Website.');
        const manifest=await result.json();
        if(canceled)return;
        if(!manifest?.loaderUrl||!manifest?.dataUrl||!manifest?.codeUrl||!manifest?.frameworkUrl)
          throw new Error('Unity manifest is incomplete. Rebuild Unity Web.');
        setPhase('Downloading TRAINEX Unity runtimeâ€¦');
        await new Promise((resolve,reject)=>{
          script=document.createElement('script');script.src=manifest.loaderUrl;
          script.onload=()=>resolve();script.onerror=()=>reject(new Error('Could not load Unity Web runtime.'));
          document.body.appendChild(script);
        });
        if(canceled||!canvasRef.current)return;
        if(typeof window.createUnityInstance!=='function')throw new Error('Unity loader did not define createUnityInstance.');
        const settings={
          dataUrl:manifest.dataUrl,frameworkUrl:manifest.frameworkUrl,codeUrl:manifest.codeUrl,
          streamingAssetsUrl:manifest.streamingAssetsUrl??'/unity/trainex/StreamingAssets',
          companyName:'TRAINEX',productName:'TRAINEX Unity Driver Cabin',productVersion:'0.1',
          // The browser owns canvas backing dimensions, not the CSS layout.
          devicePixelRatio:1,
          matchWebGLToCanvasSize:false,
        };
        renderBudget=createCabRenderBudget(canvasRef.current);
        instance=await window.createUnityInstance(canvasRef.current,settings,p=>{
          if(canceled)return;setProgress(Math.round(100*p));setPhase('Loading Interactive 3D Driver Cabin');
        });
        if(canceled){void instance.Quit?.();return;}
        unityRef.current=instance;renderBudget.start();setLoaded(true);setPhase('Unity Driver Cabin ready');
        instance.SendMessage('TRAINEX_Bridge','ApplyTrainStateJson',JSON.stringify({...stateRef.current,...localCabClock()}));
      } catch(err){if(!canceled){setError(String(err?.message??err));setPhase('Unity unavailable');setBooting(false);setLoaded(false);bootLock.current=false;pendingStart.current=false;renderBudget?.dispose();}}
    }
    void initialize();
    return()=>{
      release();canceled=true;controller.abort();script?.remove();renderBudget?.dispose();
      window.removeEventListener('blur',release);document.removeEventListener('visibilitychange',visibility);
      window.removeEventListener('trainex-unity-command',onCommand);
      window.removeEventListener('trainex-unity-ready',onUnityReady);
      audioService.cancelCabinAudioV3();
      unityRef.current=null;
      void instance?.Quit?.();
    };
  },[bootAttempt]);
  // Read accepted state directly from the authoritative store, before React rendering.
  useEffect(()=>{
    if(!loaded)return;
    let previousControls='';
    const read=()=>{const snap=getTrainexSnapshot();return serializeCabState(snap.trainState,snap.sessionStatus);};
    const flush=(current=read())=>{
      if(!unityRef.current)return;
      const payload=JSON.stringify({...current,...localCabClock()});
      if(payload===previousPayload.current)return;
      try{unityRef.current.SendMessage('TRAINEX_Bridge','ApplyTrainStateJson',payload);previousPayload.current=payload;}
      catch(error){console.warn('TRAINEX state bridge:',error);}
    };
    const controls=()=>{
      const current=read();
      const {speed,distanceMeters,acceleration,accelerationMps2,...discrete}=current;
      const signature=JSON.stringify(discrete);
      if(signature!==previousControls){previousControls=signature;flush(current);}
    };
    const unsubscribe=subscribeTrainex(controls);controls();
    const interval=window.setInterval(()=>flush(),100);
    return()=>{unsubscribe();window.clearInterval(interval);};
  },[loaded]);
  useEffect(()=>{
    if(!loaded||!canvasRef.current)return;
    const binding=bindCabPointer(canvasRef.current,unityRef,readyRef,()=>releaseRef.current());
    pointerRef.current=binding;
    return()=>{binding.dispose();pointerRef.current=null;};
  },[loaded]);
  useEffect(()=>{if(!ready)pointerRef.current?.cancel();},[ready]);
  useEffect(()=>{
    if(!loaded||!sceneReady||!pendingStart.current)return;
    pendingStart.current=false;bootLock.current=false;setBooting(false);
    if(!['RUNNING','PAUSED'].includes(sessionStatus)){
      void invoke('start');
    }
  },[loaded,sceneReady]);
  async function invoke(action){
    if(action==='start'&&!loaded){
      if(bootLock.current)return;
      bootLock.current=true;pendingStart.current=true;
      // Unlock audio on the actual user gesture, not after the download.
      void audioService.enable().catch(()=>{});
      setError('');setProgress(0);setPhase('Preparing driver cabin…');setBooting(true);
      setSceneReady(false);setBootAttempt(n=>n+1);return;
    }
    const callback=sessionActions?.[action];if(typeof callback!=='function')return;
    // TRAINEX post-splash greeting: sceneReady is emitted after Unity's first rendered frame.
    if(action==='start'&&loaded&&sceneReady&&!['RUNNING','PAUSED'].includes(sessionStatus)){
      audioService.armCabinIntroV3();
      void audioService.playCabinWelcomeVoice();
    }
    setBusy(true);setError('');
    try{if(['pause','reset','end'].includes(action)){audioService.cancelCabinAudioV3();await pointerRef.current?.cancel();await releaseHorn();}
      const result=await callback();if(result?.accepted===false){if(action==='start')audioService.cancelCabinIntroV3();setError(result.reason??'Session rejected.');}}
    catch(err){if(action==='start')audioService.cancelCabinIntroV3();setError(String(err?.message??err));}
    finally{setBusy(false);}
  }
  const trigger=(type,value)=>{
    if(!ready)return;
    if(['DOOR_ENABLE_SET','DOOR_OPEN_REQUEST','DOOR_CLOSE_REQUEST','VIGILANCE_ACKNOWLEDGE'].includes(type))void audioService.playCabinButtonClick(type);
    if(type==='HORN_SET')hornHeld.current=value===true;
    Promise.resolve(sendInput?.({type,value,source:'3d'}))
      .then(result=>{if(result?.accepted===false)setError(result.reason??'Command rejected.');})
      .catch(err=>setError(String(err?.message??err)));
  };
  const btn={background:'#202b3b',color:'#f4f7ff',border:'1px solid #36445b',padding:'9px 12px',borderRadius:7,cursor:'pointer'};
  return <section className="trainex-simulator-3d" aria-label="TRAINEX 3D Driver Simulation">
    <div ref={viewport.stageRef} className={`t3d-stage ${viewport.fallback?'t3d-viewport-fallback':''}`}>
      <canvas id="trainex-unity-canvas" ref={canvasRef} tabIndex={0} onPointerDown={e=>{if(e.pointerType==='mouse')e.currentTarget.focus({preventScroll:true});}} style={{display:'block',width:'100%',height:'100%',outline:'none'}} />
      {loaded&&<div className="t3d-film-grain" aria-hidden="true"/>}
      <SimulationOverlay loaded={loaded} busy={busy} booting={booting} status={sessionStatus} onAction={invoke} viewport={viewport}/>
      {error&&(!loaded||viewport.expanded)&&<div className="t3d-stage-error" role="alert">{error}</div>}

      <MobileCameraControls loaded={loaded&&['RUNNING','PAUSED'].includes(sessionStatus)} unityRef={unityRef}/>
      <MobileCameraLookPad loaded={loaded&&sceneReady&&['RUNNING','PAUSED'].includes(sessionStatus)} unityRef={unityRef}/>
      {booting&&!loaded&&<div role="status" style={{position:'absolute',inset:0,display:'flex',flexDirection:'column',alignItems:'center',justifyContent:'center',background:'rgba(7,12,19,.94)',padding:20,textAlign:'center'}}>
        <strong>{phase}</strong><div style={{width:'min(380px,90%)',height:9,background:'#2d3542',marginTop:14,borderRadius:12,overflow:'hidden'}}>
          <div style={{width:`${progress}%`,height:'100%',background:'#f5c911'}}/></div>
        <span style={{marginTop:9,fontSize:12,color:'#9ba8be'}}>{progress}% Â· First load downloads resources</span>
      </div>}
    </div>
    <div style={{padding:12,display:'flex',gap:14,flexWrap:'wrap',background:'#17202b'}}>
      <span>Speed: <strong>{state.speed.toFixed(1)} km/h</strong></span>
      <span>Travel: <strong>{Math.round(state.distanceMeters)} m</strong></span>
      <span>Master: <strong>{state.masterHandle}</strong></span>
      <span>Doors: <strong>{state.allDoorsClosed?'Secured':'Not secured'}</strong></span>
      <span role="status">Vigilance: <strong>{state.vigilanceTrip?'Penalty applied':state.vigilanceBuzzer?'Acknowledge â€” buzzer':state.vigilanceWarning?'Acknowledge':'Normal'}</strong></span>
      <span>Emergency: <strong>{state.emergencyBrakeReleasing?'Releasing':state.emergencyBrake?'Active':'Released'}</strong></span>
    </div>
    <div style={{display:'flex',gap:7,flexWrap:'wrap',padding:12}}>
      {['EB','B7','B6','B5','B4','B3','B2','B1','N','P1','P2','P3','P4'].map(detent=><button key={detent} style={{...btn,background:detent===state.masterHandle?'#255247':'#202b3b'}} disabled={!ready} onClick={()=>trigger('MASTER_HANDLE_SET',detent)}>{detent}</button>)}
      {['LEFT','RIGHT'].map(side=><div key={side} style={{display:'flex',gap:6,flexWrap:'wrap'}}>
        <button style={btn} disabled={!ready} onClick={()=>trigger('DOOR_ENABLE_SET',side)} aria-pressed={side==='LEFT'?state.leftDoorEnabled:state.rightDoorEnabled}>Enable {side.toLowerCase()}</button>
        <button style={btn} disabled={!ready} onClick={()=>trigger('DOOR_OPEN_REQUEST',side)}>Open {side.toLowerCase()}</button>
        <button style={btn} disabled={!ready} onClick={()=>trigger('DOOR_CLOSE_REQUEST',side)}>Close {side.toLowerCase()}</button>
      </div>)}
      {state.emergencyBrake&&<p role="status">{state.emergencyBrakeReleasing?'Emergency brake releasing…':state.speed>0?'Wait for a complete stop before selecting N.':state.vigilanceTrip?'Acknowledge vigilance, then return to N.':state.masterHandle==='N'?'Select EB, then return to N at standstill.':'Train stopped. Return to N to release.'}</p>}
      <button style={btn} disabled={!ready} onClick={()=>trigger('VIGILANCE_ACKNOWLEDGE',null)}>Vigilance acknowledge</button>
      <button style={{...btn,touchAction:'none'}} disabled={!ready}
        onPointerDown={e=>{if(e.button!==0)return;e.currentTarget.setPointerCapture(e.pointerId);trigger('HORN_SET',true);}}
        onPointerUp={()=>void releaseHorn()} onPointerCancel={()=>void releaseHorn()}
        onLostPointerCapture={()=>void releaseHorn()}
        onKeyDown={e=>{if((e.key===' '||e.key==='Enter')&&!e.repeat){e.preventDefault();trigger('HORN_SET',true);}}}
        onKeyUp={e=>{if(e.key===' '||e.key==='Enter'){e.preventDefault();void releaseHorn();}}}
        onBlur={()=>void releaseHorn()}>Horn (hold)</button>
    </div>
    {error&&<p role="alert" style={{color:'#f7a0a0',padding:'0 12px 12px'}}>{error}</p>}
    <p style={{padding:'0 12px 13px',fontSize:12,color:'#9ba8be'}}>Unity Web: input routed through the TRAINEX 3D control source, display-aware rendering resolution. Right-drag to look, WASD to move, Q/E vertically, left-click buttons or drag master handle.</p>
  </section>;
}
