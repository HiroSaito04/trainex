import {useEffect,useMemo,useRef,useState} from 'react';
import {serializeUnityState} from './unityState.js';
import {audioService} from '../../services/audioService.js';

/** Embedded TRAINEX Unity Web build. Browser simulation-engine is authoritative. */
export default function UnityCabViewer({trainState,ready,sessionStatus,sendInput,sessionActions}) {
  const canvasRef=useRef(null);
  const unityRef=useRef(null);
  const [phase,setPhase]=useState('Checking Unity resourcesâ€¦');
  const [progress,setProgress]=useState(0);
  const [error,setError]=useState('');
  const [loaded,setLoaded]=useState(false);
  const [busy,setBusy]=useState(false);
  const state=useMemo(()=>serializeUnityState(trainState,sessionStatus),[trainState,sessionStatus]);
  const stateRef=useRef(state);stateRef.current=state;
  const sendRef=useRef(sendInput);sendRef.current=sendInput;
  const readyRef=useRef(ready);readyRef.current=ready;
  const previousPayload=useRef('');
  const hornHeld=useRef(false);
  const releaseHorn=()=>{
    if(!hornHeld.current)return Promise.resolve();
    hornHeld.current=false;
    audioService.setHorn(false);
    if(!readyRef.current)return Promise.resolve();
    return Promise.resolve(sendRef.current?.({type:'HORN_SET',value:false,source:'3d'}))
      .catch(()=>{});
  };
  const releaseRef=useRef(releaseHorn);releaseRef.current=releaseHorn;
  useEffect(()=>{
    audioService.setVigilanceAlert(ready && state.vigilanceBuzzer);
    return ()=>audioService.setVigilanceAlert(false);
  },[ready,state.vigilanceBuzzer]);
  useEffect(()=>{
    audioService.setHorn(ready && state.hornActive);
    return ()=>audioService.setHorn(false);
  },[ready,state.hornActive]);
  useEffect(()=>{
    if(!ready)hornHeld.current=false;
  },[ready]);

  useEffect(()=>{
    let canceled=false,instance=null,script=null;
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
      // The dedicated red control is reset; emergency application remains on EB.
      const type=detail.type==='EMERGENCY_BRAKE_ACTIVATE'?'EMERGENCY_BRAKE_RELEASE':detail.type;
      if(type==='HORN_SET')hornHeld.current=value===true;
      Promise.resolve(sendRef.current({type,value,source:'3d'}))
        .then(result=>{if(result?.accepted===false)setError(result.reason??'TRAINEX rejected the command.');})
        .catch(err=>setError(String(err?.message??err)));
    };
    const onUnityReady=()=>{
      if(!instance) return;
      instance.SendMessage('TRAINEX_Bridge','ApplyTrainStateJson',JSON.stringify({...stateRef.current,clock:new Date().toLocaleTimeString('en-GB',{hour12:false})}));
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
          // Cap high-DPI WebGL fill-rate cost without resizing the visible page.
          devicePixelRatio:1,
        };
        instance=await window.createUnityInstance(canvasRef.current,settings,p=>{
          if(canceled)return;setProgress(Math.round(100*p));setPhase('Loading interactive 3D cabinâ€¦');
        });
        if(canceled){void instance.Quit?.();return;}
        unityRef.current=instance;setLoaded(true);setPhase('Unity Driver Cabin ready');
        instance.SendMessage('TRAINEX_Bridge','ApplyTrainStateJson',JSON.stringify({...stateRef.current,clock:new Date().toLocaleTimeString('en-GB',{hour12:false})}));
      } catch(err){if(!canceled){setError(String(err?.message??err));setPhase('Unity unavailable');}}
    }
    void initialize();
    return()=>{
      release();canceled=true;controller.abort();script?.remove();
      window.removeEventListener('blur',release);document.removeEventListener('visibilitychange',visibility);
      window.removeEventListener('trainex-unity-command',onCommand);
      window.removeEventListener('trainex-unity-ready',onUnityReady);
      unityRef.current=null;
      void instance?.Quit?.();
    };
  },[]);
  // Avoid flooding Unity/Wasm with JSON on every React physics tick.
  // The simulation engine stays authoritative; Unity interpolates between states.
  useEffect(()=>{
    if(!loaded)return;
    let stopped=false;
    const flush=()=>{
      if(stopped || !unityRef.current)return;
      const payload=JSON.stringify({...stateRef.current,
        clock:new Date().toLocaleTimeString('en-GB',{hour12:false})});
      if(payload===previousPayload.current)return;
      try{
        unityRef.current.SendMessage('TRAINEX_Bridge','ApplyTrainStateJson',payload);
        previousPayload.current=payload;
      }catch(err){setError(String(err?.message??err));}
    };
    flush();
    const interval=window.setInterval(flush,125); // Max 8 simulation updates/sec to WebAssembly.
    return()=>{stopped=true;window.clearInterval(interval);};
  },[loaded]);
  async function invoke(action){
    const callback=sessionActions?.[action];if(typeof callback!=='function')return;
    setBusy(true);setError('');
    try{if(['pause','reset','end'].includes(action))await releaseHorn();
      const result=await callback();if(result?.accepted===false)setError(result.reason??'Session rejected.');}
    catch(err){setError(String(err?.message??err));}
    finally{setBusy(false);}
  }
  const trigger=(type,value)=>{
    if(!ready)return;
    if(type==='HORN_SET')hornHeld.current=value===true;
    Promise.resolve(sendInput?.({type,value,source:'3d'}))
      .then(result=>{if(result?.accepted===false)setError(result.reason??'Command rejected.');})
      .catch(err=>setError(String(err?.message??err)));
  };
  const btn={background:'#202b3b',color:'#f4f7ff',border:'1px solid #36445b',padding:'9px 12px',borderRadius:7,cursor:'pointer'};
  return <section aria-label="TRAINEX Unity 3D train simulator" style={{border:'1px solid #293447',borderRadius:12,overflow:'hidden',background:'#0e141d',color:'#eff4fb'}}>
    <header style={{display:'flex',flexWrap:'wrap',alignItems:'center',justifyContent:'space-between',gap:8,padding:12,background:'#18212e'}}>
      <strong>TRAINEX 3D Driver Simulation</strong>
      <div style={{display:'flex',gap:6,flexWrap:'wrap'}}>
        <button style={btn} disabled={busy||!['IDLE','ENDED'].includes(sessionStatus)} onClick={()=>invoke('start')}>Start</button>
        <button style={btn} disabled={busy||sessionStatus!=='RUNNING'} onClick={()=>invoke('pause')}>Pause</button>
        <button style={btn} disabled={busy||sessionStatus!=='PAUSED'} onClick={()=>invoke('resume')}>Resume</button>
        <button style={btn} disabled={busy} onClick={()=>invoke('reset')}>Reset</button>
        <button style={btn} disabled={busy} onClick={()=>invoke('end')}>End</button>
      </div>
    </header>
    <div style={{position:'relative',aspectRatio:'16/9',background:'#0a1017',minHeight:240}}>
      <canvas id="trainex-unity-canvas" ref={canvasRef} tabIndex={0} style={{display:'block',width:'100%',height:'100%',outline:'none'}} />
      {!loaded&&<div style={{position:'absolute',inset:0,display:'flex',flexDirection:'column',alignItems:'center',justifyContent:'center',background:'rgba(7,12,19,.94)',padding:20,textAlign:'center'}}>
        <strong>{phase}</strong><div style={{width:'min(380px,90%)',height:9,background:'#2d3542',marginTop:14,borderRadius:12,overflow:'hidden'}}>
          <div style={{width:`${progress}%`,height:'100%',background:'#f5c911'}}/></div>
        <span style={{marginTop:9,fontSize:12,color:'#9ba8be'}}>{progress}% Â· First load downloads Unity and model resources</span>
      </div>}
    </div>
    <div style={{padding:12,display:'flex',gap:14,flexWrap:'wrap',background:'#17202b'}}>
      <span>Speed: <strong>{state.speed.toFixed(1)} km/h</strong></span>
      <span>Travel: <strong>{Math.round(state.distanceMeters)} m</strong></span>
      <span>Master: <strong>{state.masterHandle}</strong></span>
      <span>Doors: <strong>{state.allDoorsClosed?'Secured':'Not secured'}</strong></span>
      <span role="status">Vigilance: <strong>{state.vigilanceTrip?'Penalty applied':state.vigilanceBuzzer?'Acknowledge â€” buzzer':state.vigilanceWarning?'Acknowledge':'Normal'}</strong></span>
      <span>Emergency: <strong>{state.emergencyBrake?'Active':'Clear'}</strong></span>
    </div>
    <div style={{display:'flex',gap:7,flexWrap:'wrap',padding:12}}>
      {['EB','B7','B6','B5','B4','B3','B2','B1','N','P1','P2','P3','P4'].map(detent=><button key={detent} style={{...btn,background:detent===state.masterHandle?'#255247':'#202b3b'}} disabled={!ready} onClick={()=>trigger('MASTER_HANDLE_SET',detent)}>{detent}</button>)}
      {['LEFT','RIGHT'].map(side=><div key={side} style={{display:'flex',gap:6,flexWrap:'wrap'}}>
        <button style={btn} disabled={!ready} onClick={()=>trigger('DOOR_ENABLE_SET',side)} aria-pressed={side==='LEFT'?state.leftDoorEnabled:state.rightDoorEnabled}>Enable {side.toLowerCase()}</button>
        <button style={btn} disabled={!ready} onClick={()=>trigger('DOOR_OPEN_REQUEST',side)}>Open {side.toLowerCase()}</button>
        <button style={btn} disabled={!ready} onClick={()=>trigger('DOOR_CLOSE_REQUEST',side)}>Close {side.toLowerCase()}</button>
      </div>)}
      <button style={btn} disabled={!ready} onClick={()=>trigger('EMERGENCY_BRAKE_RELEASE',null)}>EB reset</button>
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
    <p style={{padding:'0 12px 13px',fontSize:12,color:'#9ba8be'}}>Unity Web: input routed through the TRAINEX 3D control source, DPI capped for performance. Right-drag to look, WASD to move, Q/E vertically, left-click buttons or drag master handle. Graphics are rendered by Unity; the website engine remains authoritative.</p>
  </section>;
}
