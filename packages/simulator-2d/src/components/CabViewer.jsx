import {CabSessionHUD,GameHUDButton} from './CabSessionHUD.jsx';
import {useCallback,useEffect,useMemo,useRef,useState} from 'react';
import bundledCabSvg from '../assets/TRAINEX-Driver-Cab-2D.svg?url';
import {CAB_PARTS,DISPLAY_DETENTS,CAB_VIEWBOX} from '../config/consoleParts.js';
import {getSvgPoint,masterDetentFromY,detentBaselineForArt,partBounds} from '../core/cabGeometry.js';
import {applyCabSvgLayers,findCabLayerBounds} from '../core/cabSvgLayers.js';
import {contextualDriverGuide,driverControlWarning,guideFromRejection} from '../core/driverGuide.js';
import {useCabViewport} from '../hooks/useCabViewport.js';

export const DEFAULT_CAB_SVG_URL='/models/2d/trainex-driver-cab.svg';

function HitGeometry({shape,...rest}){
  if(shape.kind==='circle')return <circle cx={shape.cx} cy={shape.cy} r={shape.r} {...rest}/>;
  if(shape.kind==='rect')return <rect x={shape.x} y={shape.y} width={shape.w} height={shape.h} rx={shape.rx??0} {...rest}/>;
  if(shape.kind==='polygon')return <polygon points={shape.points.map(p=>p.join(',')).join(' ')} {...rest}/>;
  return null;
}

/** Details are an inline information card normally, and a temporary toast in fullscreen. */
function CabPartNotice({selection,onDismiss,autoDismiss=false}){
  useEffect(()=>{
    if(!selection||!autoDismiss)return undefined;
    const timeout=setTimeout(onDismiss,8500);
    return ()=>clearTimeout(timeout);
  },[selection,onDismiss,autoDismiss]);
  if(!selection)return null;
  return <aside className="t2d-part-notice" role="status" aria-live="polite" aria-atomic="true">
    <div className="t2d-part-copy">
      <small>{selection.group} · CAB COMPONENT</small>
      <h3>{selection.label}</h3>
      <p>{selection.description}</p>
      {selection.note&&<p className="t2d-part-note">{selection.note}</p>}
    </div>
    <button type="button" className="t2d-notice-dismiss" aria-label="Close component information" onClick={onDismiss}>×</button>
  </aside>;
}

/** Context-sensitive driving hints, warnings and rejected-command explanations. */
function CabGuideNotice({guide,onDismiss}){
  if(!guide)return null;
  return <aside className={`t2d-part-notice t2d-guide-notice ${guide.tone==='warning'?'is-warning':''}`}
    role={guide.tone==='warning'?'alert':'status'} aria-live={guide.tone==='warning'?'assertive':'polite'}>
    <div className="t2d-part-copy">
      <small>{guide.tone==='warning'?'⚠ OPERATING WARNING':'✦ DRIVER GUIDE'}</small>
      <h3>{guide.title}</h3>
      <p>{guide.description}</p>
    </div>
    <button type="button" className="t2d-notice-dismiss" aria-label="Dismiss driving guide" onClick={onDismiss}>×</button>
  </aside>;
}

export default function CabViewer({state,ready,controls,selection,onInspect:inspectPart,onDismiss,
  svgUrl=DEFAULT_CAB_SVG_URL,sessionStatus='IDLE',sessionActions=null,sessionId=null,SessionOverlay=null}){
  const viewport=useCabViewport();
  const svgRef=useRef(null);
  const artRef=useRef(null);
  const [artLoaded,setArtLoaded]=useState(false);
  const [layerBindingUnavailable,setLayerBindingUnavailable]=useState(false);
  const [layerBounds,setLayerBounds]=useState({});
  const [clock,setClock]=useState(()=>new Date());
  const dragRef=useRef(null);
  const hornRef=useRef(false);
  const hornRelease=useRef(()=>{});
  hornRelease.current=()=>{if(hornRef.current){hornRef.current=false;void controls.setHorn(false);}};
  useEffect(()=>{
    const release=()=>hornRelease.current();
    window.addEventListener('blur',release);
    const visibility=()=>{if(document.hidden)release();};
    document.addEventListener('visibilitychange',visibility);
    return()=>{release();window.removeEventListener('blur',release);document.removeEventListener('visibilitychange',visibility);};
  },[]);
  useEffect(()=>{if(!ready)hornRelease.current();},[ready]);
  function startHorn(){if(ready&&!hornRef.current){hornRef.current=true;void controls.setHorn(true);onInspect('horn');}}
  const suppressClickRef=useRef(false);
  const pressTimeoutRef=useRef(null);
  const [loadError,setLoadError]=useState(false);
  const [previewDetent,setPreviewDetent]=useState(null);
  const [pressed,setPressed]=useState(null);
  const [keyboardFocus,setKeyboardFocus]=useState(null);
  const [sessionBusy,setSessionBusy]=useState(false);
  const [guideEnabled,setGuideEnabled]=useState(true);
  const [explanationsEnabled,setExplanationsEnabled]=useState(true);
  const changeExplanations=enabled=>{
    setExplanationsEnabled(enabled);
    if(!enabled)onDismiss();
  };
  const onInspect=useCallback((...args)=>{
    if(explanationsEnabled)inspectPart(...args);
  },[explanationsEnabled,inspectPart]);
  const [guideOverride,setGuideOverride]=useState(null);
  const [dismissedContextKey,setDismissedContextKey]=useState(null);
  const changeGuides=enabled=>{
    setGuideEnabled(enabled);
    if(!enabled)setGuideOverride(null);
  };
  const contextGuide=useMemo(()=>contextualDriverGuide({state,sessionStatus,ready}),
    [state.speed,state.masterHandle,state.emergencyBrake,state.emergencyBrakeReleasing,state.vigilanceTrip,state.doorState,state.allDoorsClosed,state.leftDoorState,state.rightDoorState,state.leftDoorEnabled,state.rightDoorEnabled,sessionStatus,ready]);
  const guide=guideOverride || (contextGuide.key===dismissedContextKey?null:contextGuide);
  const url=loadError?bundledCabSvg:svgUrl;
  const orderedParts=useMemo(()=>[...CAB_PARTS].sort((a,b)=>{
    const area=part=>{const bounds=partBounds(layerBounds[part.id]??part.shape);return bounds.w*bounds.h;};
    return area(b)-area(a); // Larger panels below their individual buttons.
  }),[layerBounds]);
  const visibleGuide=guideEnabled&&(guideOverride||sessionStatus==='RUNNING'||sessionStatus==='PAUSED')?guide:null;
  const showNotices=!!visibleGuide||(explanationsEnabled&&!!selection)||layerBindingUnavailable;
  const renderNotices=(floating=false)=><>
    {explanationsEnabled&&<CabPartNotice selection={selection} onDismiss={onDismiss} autoDismiss={floating}/>}
    {visibleGuide&&<CabGuideNotice guide={visibleGuide} onDismiss={dismissGuide}/>}
    {layerBindingUnavailable&&<aside className="t2d-part-notice is-warning" role="alert"><div className="t2d-part-copy"><h3>SVG layer controls unavailable</h3><p>The SVG is visible, but this browser could not access its named layers. Use a same-origin SVG URL and allow SVG object loading.</p></div></aside>}
  </>;

  useEffect(()=>()=>{if(pressTimeoutRef.current)clearTimeout(pressTimeoutRef.current);},[]);
  useEffect(()=>setPreviewDetent(null),[state.masterHandle]);
  useEffect(()=>{setLoadError(false);setArtLoaded(false);setLayerBindingUnavailable(false);setLayerBounds({});},[svgUrl]);
  useEffect(()=>{
    const timer=setInterval(()=>setClock(new Date()),1000);
    return ()=>clearInterval(timer);
  },[]);
  useEffect(()=>{
    if(!artLoaded)return;
    applyCabSvgLayers(artRef.current?.contentDocument,{
      state,previewDetent,sessionId,sessionStatus,clock,
    });
  },[artLoaded,state,previewDetent,sessionId,sessionStatus,clock]);
  const onArtLoad=useCallback(()=>{
    const doc=artRef.current?.contentDocument;
    if(!doc?.getElementById){setLayerBindingUnavailable(true);setArtLoaded(true);return;}
    setLayerBindingUnavailable(false);
    setLayerBounds(findCabLayerBounds(doc));
    // Bind all indicator visibility before revealing the source artwork.
    applyCabSvgLayers(doc,{state,previewDetent,sessionId,sessionStatus,clock});
    setArtLoaded(true);
  },[state,previewDetent,sessionId,sessionStatus,clock]);
  useEffect(()=>{
    if(!guideOverride)return undefined;
    const timeout=setTimeout(()=>setGuideOverride(null),8500);
    return ()=>clearTimeout(timeout);
  },[guideOverride]);

  const showGuide=useCallback(next=>{
    if(next&&guideEnabled)setGuideOverride({...next,instance:Date.now()});
  },[guideEnabled]);
  const dismissGuide=useCallback(()=>{
    if(guideOverride)setGuideOverride(null);
    else setDismissedContextKey(contextGuide.key);
  },[guideOverride,contextGuide.key]);
  const pulse=useCallback(id=>{
    setPressed(id);
    if(pressTimeoutRef.current)clearTimeout(pressTimeoutRef.current);
    pressTimeoutRef.current=setTimeout(()=>setPressed(null),200);
  },[]);

  const sendWithGuide=useCallback(async(type,value=null)=>{
    const preflight=driverControlWarning(type,{state,ready,value});
    if(preflight){showGuide(preflight);return {accepted:false,reason:preflight.description};}
    let result;
    if(type==='MASTER_HANDLE_SET')result=await controls.setMasterHandle(value);
    else if(type==='DOOR_ENABLE_SET')result=await controls.enableDoors(value);
    else if(type==='DOOR_OPEN_REQUEST')result=await controls.openDoors(value);
    else if(type==='DOOR_CLOSE_REQUEST')result=await controls.closeDoors(value);
    else if(type==='EMERGENCY_BRAKE_ACTIVATE')result=await controls.activateEmergency();
    else if(type==='VIGILANCE_ACKNOWLEDGE')result=await controls.acknowledgeVigilance();
    const rejected=guideFromRejection(result);
    if(rejected)showGuide(rejected);
    return result;
  },[state,ready,controls,showGuide]);

  const commitDetent=useCallback(position=>{
    setPreviewDetent(null);pulse('masterHandle');
    onInspect('masterHandle',`Selected controller position ${position}.`);
    void sendWithGuide('MASTER_HANDLE_SET',position);
  },[onInspect,pulse,sendWithGuide]);

  const clickPart=useCallback(part=>{
    pulse(part.id);
    if(part.id==='masterHandle'){
      onInspect(part.id,'Drag the handle vertically or select one of the thirteen detents.');
      return;
    }
    onInspect(part.id);
    if(part.command)void sendWithGuide(part.command,part.value);
  },[onInspect,pulse,sendWithGuide]);

  const executeSession=useCallback(async action=>{
    if(typeof sessionActions?.[action]!=='function'){
      showGuide({key:'session-unavailable',tone:'warning',title:'Session action unavailable',
        description:'This cab is not connected to the website session controller.'});
      return;
    }
    setSessionBusy(true);
    try{
      if(['pause','reset','end'].includes(action)){hornRelease.current();onDismiss();}
      const result=await sessionActions[action]();
      const rejected=guideFromRejection(result);
      if(rejected)showGuide(rejected);
      else setGuideOverride(null);
    }catch(error){
      showGuide({key:'session-error',tone:'warning',title:'Session action failed',
        description:error?.message??'The session controller could not complete the operation.'});
    }finally{setSessionBusy(false);}
  },[sessionActions,showGuide,onDismiss]);

  function startHandle(e){
    if(e.button!==0)return;
    dragRef.current={pointer:e.pointerId,last:null};
    e.currentTarget.setPointerCapture?.(e.pointerId);
    trackHandle(e);
  }
  function trackHandle(e){
    if(dragRef.current?.pointer!==e.pointerId)return;
    const p=getSvgPoint(e.clientX,e.clientY,svgRef.current);
    if(!p)return;
    const position=masterDetentFromY(p.y);
    dragRef.current.last=position;
    setPreviewDetent(position);
  }
  function endHandle(e,commit){
    const drag=dragRef.current;
    if(!drag||drag.pointer!==e.pointerId)return;
    dragRef.current=null;
    if(e.currentTarget.hasPointerCapture?.(e.pointerId))e.currentTarget.releasePointerCapture(e.pointerId);
    if(commit&&drag.last){
      suppressClickRef.current=true;
      commitDetent(drag.last);
    }else setPreviewDetent(null);
  }
  function shapeEvents(part){
    return {
      onClick:e=>{
        e.stopPropagation();
        if(part.id==='masterHandle'&&suppressClickRef.current){suppressClickRef.current=false;return;}
        clickPart(part);
      },
      onKeyDown:e=>{
        if(part.id==='horn'&&['Enter',' '].includes(e.key)){e.preventDefault();startHorn();}
        else if(part.id==='masterHandle'&&['ArrowUp','ArrowDown'].includes(e.key)){
          e.preventDefault();
          const i=Math.max(0,DISPLAY_DETENTS.indexOf(previewDetent??state.masterHandle));
          const next=DISPLAY_DETENTS[Math.max(0,Math.min(DISPLAY_DETENTS.length-1,i+(e.key==='ArrowDown'?1:-1)))];
          commitDetent(next);
        }else if(e.key==='Enter'||e.key===' '){e.preventDefault();clickPart(part);}
      },
      onFocus:()=>setKeyboardFocus(part.id),
      onBlur:()=>{setKeyboardFocus(null);if(part.id==='horn')hornRelease.current();},
      ...(part.id==='horn'?{
        onPointerDown:e=>{if(e.button===0){e.currentTarget.setPointerCapture?.(e.pointerId);startHorn();}},
        onPointerUp:()=>hornRelease.current(),onPointerCancel:()=>hornRelease.current(),onLostPointerCapture:()=>hornRelease.current(),
        onKeyUp:e=>{if(['Enter',' '].includes(e.key)){e.preventDefault();hornRelease.current();}},
      }:{}),
      ...(part.id==='masterHandle'?{
        onPointerDown:startHandle,onPointerMove:trackHandle,
        onPointerUp:e=>endHandle(e,true),onPointerCancel:e=>endHandle(e,false),
      }:{}),
    };
  }
  return <div className="t2d-cab-viewer-layout">
    <div className={`t2d-cab-viewer ${viewport.fallback?'t2d-fallback-fullscreen':''}`}
      ref={viewport.viewerRef} data-expanded={viewport.expanded}>
      {!SessionOverlay&&<div className="t2d-game-hud" role="toolbar" aria-label="In-cab session controls">
        <CabSessionHUD status={sessionStatus} busy={sessionBusy} onAction={executeSession}/>
        <div className="t2d-notice-preferences" role="group" aria-label="Cab help display options">
          <button type="button" className="t2d-pref-toggle" aria-pressed={guideEnabled}
            onClick={()=>changeGuides(!guideEnabled)} title="Show or hide driver guide notifications">
            <span className="t2d-pref-indicator" aria-hidden="true"/>Guide {guideEnabled?'On':'Off'}
          </button>
          <button type="button" className="t2d-pref-toggle" aria-pressed={explanationsEnabled}
            onClick={()=>changeExplanations(!explanationsEnabled)} title="Show or hide cab component descriptions">
            <span className="t2d-pref-indicator" aria-hidden="true"/>Explanations {explanationsEnabled?'On':'Off'}
          </button>
        </div>
        <GameHUDButton icon={viewport.expanded?'collapse':'expand'}
          label={viewport.expanded?'Exit Fullscreen':'Expand'} variant="t2d-expand"
          onClick={()=>void viewport.toggleExpanded()}/>
      </div>}
      <div className={`t2d-cab-stage ${SessionOverlay?"t2d-shared-stage":""}`}>
        <div className="t2d-scroller" ref={viewport.scrollRef}
          aria-label="Interactive train cab. Touch or click a component to inspect it.">
          <div className="t2d-scene">
            <object ref={artRef} className="t2d-cab-art-object" data={url} type="image/svg+xml"
              aria-label="TRAINEX driver cab artwork with live named SVG layers"
              style={{opacity:artLoaded?1:0}} onLoad={onArtLoad}
              onError={()=>{if(!loadError){setLoadError(true);setArtLoaded(false);}}}/>
            <svg className="t2d-integrated-svg" ref={svgRef} viewBox="0 0 1800 863.7295081967"
              preserveAspectRatio="xMidYMid meet" role="group"
              aria-label="Interactive 2D train cab with precisely aligned SVG controls">
              {orderedParts.map(part=><HitGeometry key={part.id} shape={layerBounds[part.id]??part.shape}
                className={`t2d-svg-hit ${part.command?'t2d-svg-action':''} ${pressed===part.id?'is-pressed':''} ${keyboardFocus===part.id?'is-focused':''} ${part.group==='Cab Structure'?'t2d-svg-structure':''}`}
                role="button" tabIndex="0" aria-label={part.label} data-part-id={part.id}
                pointerEvents="all" {...shapeEvents(part)}/>)}
              {DISPLAY_DETENTS.map((pos,i)=><rect key={pos} x="860" y={detentBaselineForArt(i)-8} width="41" height="12"
                className="t2d-svg-hit t2d-svg-detent" role="button" tabIndex="0"
                aria-label={`Master handle ${pos}`} aria-pressed={(previewDetent??state.masterHandle)===pos}
                onClick={()=>commitDetent(pos)}
                onKeyDown={e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();commitDetent(pos);}}}/>)}
            </svg>
          </div>
        </div>
        {SessionOverlay&&<SessionOverlay mode="2d" loaded={artLoaded} busy={sessionBusy} status={sessionStatus} onAction={executeSession} viewport={viewport}
          guidesEnabled={guideEnabled} onGuidesChange={changeGuides}
          explanationsEnabled={explanationsEnabled} onExplanationsChange={changeExplanations}/>}
        {showNotices&&<div className="t2d-notification-stack t2d-notification-floating" aria-label="In-cab notifications">
          {renderNotices(true)}
        </div>}
      </div>
    </div>
    <details className="t2d-mobile-handle"><summary>Master handle · Thirteen positions</summary>
      <div className="t2d-detent-buttons">{DISPLAY_DETENTS.map(pos=><button key={pos} type="button"
        disabled={!ready} aria-pressed={state.masterHandle===pos} onClick={()=>commitDetent(pos)}>{pos}</button>)}</div>
    </details>
  </div>;
}
