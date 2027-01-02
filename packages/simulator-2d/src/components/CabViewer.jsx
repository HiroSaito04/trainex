import '../styles/organizedCab.css';
import {CabSessionHUD,GameHUDButton} from './CabSessionHUD.jsx';
import {useCallback,useEffect,useMemo,useRef,useState} from 'react';
import bundledCabSvg from '../assets/TRAINEX-Driver-Cab-2D.svg?url';
import {CAB_PARTS,DISPLAY_DETENTS,CAB_VIEWBOX,DETENT_LABEL_X,DETENT_ROW_HEIGHT} from '../config/consoleParts.js';
import {getSvgPoint,masterDetentFromY,detentBaselineForArt,partBounds} from '../core/cabGeometry.js';
import {applyCabSvgLayers,findCabLayerBounds,isOrganizedCab} from '../core/cabSvgLayers.js';
import {contextualDriverGuide,driverControlWarning,guideFromRejection} from '../core/driverGuide.js';
import {useCabViewport} from '../hooks/useCabViewport.js';
import DisplaysOnly from './DisplaysOnly.jsx';
import CabLiveOverlay from './CabLiveOverlay.jsx';

export const DEFAULT_CAB_SVG_URL=bundledCabSvg;

function HitGeometry({shape,...rest}){
  if(shape.kind==='circle')return <circle cx={shape.cx} cy={shape.cy} r={shape.r} {...rest}/>;
  if(shape.kind==='rect')return <rect x={shape.x} y={shape.y} width={shape.w} height={shape.h} rx={shape.rx??0} {...rest}/>;
  if(shape.kind==='polygon')return <polygon points={shape.points.map(p=>p.join(',')).join(' ')} {...rest}/>;
  return null;
}

/** Details are an inline information card normally, and a temporary toast in fullscreen. */
function CabPartNotice({selection,onDismiss,autoDismiss=false}){
  useEffect(()=>{
    if(!selection)return undefined;
    const timeout=setTimeout(onDismiss,5000);
    return ()=>clearTimeout(timeout);
  },[selection,onDismiss]);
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
  const displayScrollRef=useRef(null);
  const activeScroll=()=>displaysOnly?displayScrollRef.current:viewport.scrollRef.current;
  const centerScroll=el=>{if(el)el.scrollTo({left:Math.max(0,(el.scrollWidth-el.clientWidth)/2),top:Math.max(0,(el.scrollHeight-el.clientHeight)/2),behavior:"instant"});};
  const resetZoom=()=>{viewport.fit();requestAnimationFrame(()=>centerScroll(activeScroll()));};
  const autoCenterRef=useRef(false);
  const svgRef=useRef(null);
  const artRef=useRef(null);
  const artDocumentRef=useRef(null);
  const [artLoaded,setArtLoaded]=useState(false);
  const hornHeld=useRef(false);
  const hornRelease=useRef(null);
  const [layerBindingUnavailable,setLayerBindingUnavailable]=useState(false);
  const [layerBounds,setLayerBounds]=useState({});
  const [clock,setClock]=useState(()=>new Date());
  const dragRef=useRef(null);
  const suppressClickRef=useRef(false);
  const pressTimeoutRef=useRef(null);
  const [loadError,setLoadError]=useState(false);
  const [previewDetent,setPreviewDetent]=useState(null);
  const [pressed,setPressed]=useState(null);
  const [displaysOnly,setDisplaysOnly]=useState(false);
  // Choose a larger initial view only when the actual cab frame is taller than wide.
  // Do not override manual zoom or panning on ordinary resize events.
  useEffect(()=>{
    if(displaysOnly)return;
    const el=viewport.scrollRef.current;
    if(!el)return;
    let portrait=null;
    const update=()=>{
      if(!el.clientWidth||!el.clientHeight)return;
      const next=el.clientHeight>el.clientWidth;
      if(next===portrait)return;
      portrait=next;
      autoCenterRef.current=true;
      viewport.setZoomIndex(next?2:0);
      requestAnimationFrame(()=>centerScroll(el));
    };
    update();
    const observer=new ResizeObserver(update);
    observer.observe(el);
    return()=>observer.disconnect();
  },[displaysOnly,viewport.setZoomIndex]);
  useEffect(()=>{
    if(!autoCenterRef.current)return;
    autoCenterRef.current=false;
    const frame=requestAnimationFrame(()=>centerScroll(activeScroll()));
    return()=>cancelAnimationFrame(frame);
  },[viewport.zoom,displaysOnly]);
  useEffect(()=>{
    const el=displaysOnly?displayScrollRef.current:viewport.scrollRef.current;
    if(!el)return;
    const wheel=e=>{if(!e.ctrlKey&&!e.metaKey)return;e.preventDefault();viewport.setZoom(e.deltaY<0?1:-1);};
    el.addEventListener('wheel',wheel,{passive:false});
    return()=>el.removeEventListener('wheel',wheel);
  },[displaysOnly,viewport.setZoom]);

  const [sessionBusy,setSessionBusy]=useState(false);
  const [guideEnabled,setGuideEnabled]=useState(true);
  const [explanationsEnabled,setExplanationsEnabled]=useState(true);
  const onInspect=useCallback((...args)=>{if(explanationsEnabled)inspectPart(...args);},[explanationsEnabled,inspectPart]);
  const changeExplanations=enabled=>{setExplanationsEnabled(enabled);if(!enabled)onDismiss();};
  const [guideOverride,setGuideOverride]=useState(null);
  const changeGuides=enabled=>{setGuideEnabled(enabled);if(!enabled)setGuideOverride(null);};
  const [dismissedContextKey,setDismissedContextKey]=useState(null);
  const contextGuide=useMemo(()=>contextualDriverGuide({state,sessionStatus,ready}),
    [state.speed,state.masterHandle,state.emergencyBrake,state.emergencyBrakeReleasing,state.vigilanceTrip,state.doorState,state.allDoorsClosed,state.leftDoorState,state.rightDoorState,state.leftDoorEnabled,state.rightDoorEnabled,sessionStatus,ready]);
  const guide=guideOverride || (contextGuide.key===dismissedContextKey?null:contextGuide);
  // A dismissed context may reappear only after a genuine context transition.
  useEffect(()=>setDismissedContextKey(null),[contextGuide.key,sessionId]);
  const [layerNoticeDismissed,setLayerNoticeDismissed]=useState(false);
  useEffect(()=>setLayerNoticeDismissed(false),[layerBindingUnavailable,svgUrl]);
  useEffect(()=>{
    if(!layerBindingUnavailable||layerNoticeDismissed)return undefined;
    const timer=setTimeout(()=>setLayerNoticeDismissed(true),5000);
    return ()=>clearTimeout(timer);
  },[layerBindingUnavailable,layerNoticeDismissed,svgUrl]);
  const url=loadError?bundledCabSvg:svgUrl;
  const orderedParts=useMemo(()=>[...CAB_PARTS].sort((a,b)=>{
    const area=part=>{const bounds=partBounds(layerBounds[part.id]??part.shape);return bounds.w*bounds.h;};
    return area(b)-area(a); // Larger panels below their individual buttons.
  }),[layerBounds]);
  const showNotices=(layerBindingUnavailable&&!layerNoticeDismissed)||((sessionStatus==='RUNNING'||sessionStatus==='PAUSED')&&((guideEnabled&&!!guide)||(explanationsEnabled&&!!selection)));
  const renderNotices=(floating=false)=><>
    {explanationsEnabled&&<CabPartNotice selection={selection} onDismiss={onDismiss} autoDismiss={floating}/>}
    {guideEnabled&&<CabGuideNotice guide={guide} onDismiss={dismissGuide}/>}
    {layerBindingUnavailable&&!layerNoticeDismissed&&<aside className="t2d-part-notice is-warning" role="alert"><div className="t2d-part-copy"><h3>SVG layer controls unavailable</h3><p>The new cabin SVG could not be verified. Controls are disabled until the matching artwork loads.</p></div><button type="button" className="t2d-notice-dismiss" aria-label="Dismiss artwork notice" onClick={()=>setLayerNoticeDismissed(true)}>×</button></aside>}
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
    applyCabSvgLayers(artDocumentRef.current,{
      state,previewDetent,sessionId,sessionStatus,clock,
    });
  },[artLoaded,state,previewDetent,sessionId,sessionStatus,clock]);
  const onArtLoad=useCallback(()=>{
    const doc=artDocumentRef.current;
    if(doc?.documentElement) {
      // An SVG object is a separate document; parent CSS does not cascade into it.
      doc.documentElement.style.setProperty("background", "transparent", "important");
      doc.documentElement.style.setProperty("background-color", "transparent", "important");
    }
    if(!isOrganizedCab(doc)){
      if(url!==bundledCabSvg){setLoadError(true);setArtLoaded(false);return;}
      setLayerBindingUnavailable(true);setArtLoaded(true);return;
    }
    setLayerBindingUnavailable(false);
    setLayerBounds(findCabLayerBounds(doc));
    // Bind all indicator visibility before revealing the source artwork.
    applyCabSvgLayers(doc,{state,previewDetent,sessionId,sessionStatus,clock});
    setArtLoaded(true);
  },[state,previewDetent,sessionId,sessionStatus,clock,url]);
  const onArtLoadRef=useRef(onArtLoad);
  onArtLoadRef.current=onArtLoad;
  useEffect(()=>{
    const host=artRef.current;
    const controller=new AbortController();
    artDocumentRef.current=null;
    setArtLoaded(false);
    if(!host)return;
    host.replaceChildren();
    fetch(url,{signal:controller.signal}).then(response=>{
      if(!response.ok)throw new Error('Cab artwork unavailable');
      return response.text();
    }).then(source=>{
      if(controller.signal.aborted)return;
      const parsed=new DOMParser().parseFromString(source,'image/svg+xml');
      if(!isOrganizedCab(parsed))throw new Error('Invalid cab artwork');
      const root=document.importNode(parsed.documentElement,true);
      root.style.setProperty('background','transparent','important');
      host.replaceChildren(root);
      artDocumentRef.current={documentElement:root,getElementById:id=>root.querySelector('#'+CSS.escape(id))};
      onArtLoadRef.current();
    }).catch(()=>{
      if(controller.signal.aborted)return;
      if(url!==bundledCabSvg){setLoadError(true);setArtLoaded(false);}
      else{setLayerBindingUnavailable(true);setArtLoaded(true);}
    });
    return ()=>{controller.abort();artDocumentRef.current=null;host.replaceChildren();};
  },[url]);
  // R7: guide expiry is handled by the visible-notice timer below.

  const showGuide=useCallback(next=>{
    if(next&&guideEnabled)setGuideOverride({...next,instance:Date.now()});
  },[guideEnabled]);
  const dismissGuide=useCallback(()=>{
    setDismissedContextKey(contextGuide.key);
    setGuideOverride(null);
  },[contextGuide.key]);
  const dismissGuideRef=useRef(dismissGuide);
  dismissGuideRef.current=dismissGuide;
  // Stable token: simulation ticks recreate context objects, not notice events.
  const guideToken=guideOverride || guide?.key || null;
  useEffect(()=>{
    if(!guideEnabled||!guideToken||!['RUNNING','PAUSED'].includes(sessionStatus))return undefined;
    const timer=setTimeout(()=>dismissGuideRef.current(),5000);
    return ()=>clearTimeout(timer);
  },[guideEnabled,guideToken,sessionStatus]);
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
    if(!ready||!artLoaded||layerBindingUnavailable)return;
    setPreviewDetent(null);pulse('masterHandle');
    onInspect('masterHandle',`Selected controller position ${position}.`);
    void sendWithGuide('MASTER_HANDLE_SET',position);
  },[onInspect,pulse,sendWithGuide,ready,artLoaded,layerBindingUnavailable]);

  const clickPart=useCallback(part=>{
    pulse(part.id);
    if(part.id==='masterHandle'){
      onInspect(part.id,'Drag the handle vertically or select one of the thirteen detents.');
      return;
    }
    onInspect(part.id);
    if(part.command&&part.id!=='horn')void sendWithGuide(part.command,part.value);
  },[onInspect,pulse,sendWithGuide]);

  const releaseHorn=useCallback(()=>{
    if(!hornHeld.current)return;
    hornHeld.current=false;
    const release=hornRelease.current;hornRelease.current=null;
    if(release)void release(false);
  },[]);
  const pressHorn=useCallback(()=>{
    if(!ready||hornHeld.current)return;
    hornHeld.current=true;hornRelease.current=controls.setHorn;
    pulse('horn');void controls.setHorn(true);
  },[ready,controls,pulse]);
  useEffect(()=>{
    if(!ready||sessionStatus!=='RUNNING')releaseHorn();
  },[ready,sessionStatus,releaseHorn]);
  useEffect(()=>{
    const visibility=()=>{if(document.hidden)releaseHorn();};
    window.addEventListener('blur',releaseHorn);document.addEventListener('visibilitychange',visibility);
    return()=>{window.removeEventListener('blur',releaseHorn);document.removeEventListener('visibilitychange',visibility);releaseHorn();};
  },[releaseHorn]);

  const changeView=()=>{
    releaseHorn();dragRef.current=null;setPreviewDetent(null);onDismiss();
    setDisplaysOnly(v=>!v);
  };
  const executeSession=useCallback(async action=>{
    if(typeof sessionActions?.[action]!=='function'){
      showGuide({key:'session-unavailable',tone:'warning',title:'Session action unavailable',
        description:'This cab is not connected to the website session controller.'});
      return;
    }
    releaseHorn();
    if(['pause','reset','end'].includes(action))onDismiss();
    setSessionBusy(true);
    try{
      const result=await sessionActions[action]();
      const rejected=guideFromRejection(result);
      if(rejected)showGuide(rejected);
      else setGuideOverride(null);
    }catch(error){
      showGuide({key:'session-error',tone:'warning',title:'Session action failed',
        description:error?.message??'The session controller could not complete the operation.'});
    }finally{setSessionBusy(false);}
  },[sessionActions,showGuide,releaseHorn,onDismiss]);

  function startHandle(e){
    if(e.button!==0||!ready)return;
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
      setTimeout(()=>{suppressClickRef.current=false;},0);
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
        if(part.id==='horn'&&(e.key==='Enter'||e.key===' ')){e.preventDefault();if(!e.repeat){onInspect(part.id);pressHorn();}}
        else if(part.id==='masterHandle'&&['ArrowUp','ArrowDown'].includes(e.key)){
          e.preventDefault();
          const i=Math.max(0,DISPLAY_DETENTS.indexOf(previewDetent??state.masterHandle));
          const next=DISPLAY_DETENTS[Math.max(0,Math.min(DISPLAY_DETENTS.length-1,i+(e.key==='ArrowDown'?1:-1)))];
          commitDetent(next);
        }else if(e.key==='Enter'||e.key===' '){e.preventDefault();clickPart(part);}
      },
      onBlur:()=>{if(part.id==='horn')releaseHorn();},
      ...(part.id==='horn'?{
        onPointerDown:e=>{if(e.button!==0)return;e.currentTarget.setPointerCapture?.(e.pointerId);pressHorn();},
        onPointerUp:releaseHorn,onPointerCancel:releaseHorn,onLostPointerCapture:releaseHorn,
        onKeyUp:e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();releaseHorn();}},
      }:{}),
      ...(part.id==='masterHandle'?{
        onPointerDown:startHandle,onPointerMove:trackHandle,
        onPointerUp:e=>endHandle(e,true),onPointerCancel:e=>endHandle(e,false),onLostPointerCapture:e=>endHandle(e,false),
      }:{}),
    };
  }
  return <div className="t2d-cab-viewer-layout">
    <div className={`t2d-cab-viewer ${viewport.fallback?'t2d-fallback-fullscreen':''}`}
      ref={viewport.viewerRef} data-expanded={viewport.expanded}>
      {!SessionOverlay&&<div className="t2d-game-hud" role="toolbar" aria-label="In-cab session controls">
        <CabSessionHUD status={sessionStatus} busy={sessionBusy||!artLoaded||layerBindingUnavailable} onAction={executeSession}/>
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
        <button type="button" className="t2d-pref-toggle" onClick={changeView}>{displaysOnly?'Full cab view':'Displays only view'}</button>
        <GameHUDButton icon={viewport.expanded?'collapse':'expand'}
          label={viewport.expanded?'Exit Fullscreen':'Expand'} variant="t2d-expand"
          onClick={()=>void viewport.toggleExpanded()}/>
      </div>}
      <div className="t2d-cab-stage t2d-shared-stage">
        <div className={`t2d-scroller ${displaysOnly?'t2d-hidden-cab':''}`} hidden={displaysOnly} ref={viewport.scrollRef}
          aria-label="Interactive train cab. Touch or click a component to inspect it.">
          <div className="t2d-scene" style={{width:`min(${viewport.zoom*100}%, ${viewport.zoom*100*10160/5757}cqh)`}}>
            <div ref={artRef} className="t2d-cab-art-object" role="img"
              aria-label="TRAINEX driver cab artwork with live named SVG layers"
              style={{opacity:artLoaded?1:0}}/>
            {artLoaded&&!layerBindingUnavailable&&<CabLiveOverlay state={state} sessionStatus={sessionStatus} clock={clock}/>}
            <svg className="t2d-integrated-svg" ref={svgRef} viewBox={`0 0 ${CAB_VIEWBOX.width} ${CAB_VIEWBOX.height}`}
              preserveAspectRatio="xMidYMid meet" role="group"
              aria-label="Interactive 2D train cab with precisely aligned SVG controls">
              {artLoaded&&!layerBindingUnavailable&&orderedParts.map(part=><HitGeometry key={part.id} shape={layerBounds[part.id]??part.shape}
                className={`t2d-svg-hit ${part.command?'t2d-svg-action':''} ${pressed===part.id?'is-pressed':''} ${part.group==='Cab Structure'?'t2d-svg-structure':''}`}
                role="button" tabIndex="0" aria-label={part.label} data-part-id={part.id}
                pointerEvents="all" {...shapeEvents(part)}/>)}
              {artLoaded&&!layerBindingUnavailable&&DISPLAY_DETENTS.map((pos,i)=><rect key={pos} x={DETENT_LABEL_X-15} y={detentBaselineForArt(i)-DETENT_ROW_HEIGHT/2} width="30" height={DETENT_ROW_HEIGHT}
                className="t2d-svg-hit t2d-svg-detent" role="button" tabIndex="0"
                aria-label={`Master handle ${pos}`} aria-pressed={(previewDetent??state.masterHandle)===pos}
                onClick={()=>{if(ready)commitDetent(pos);}}
                onKeyDown={e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();if(ready)commitDetent(pos);}}}/>)}
            </svg>
          </div>
        </div>
        {displaysOnly&&<div className="t2d-display-scroll" ref={displayScrollRef}><div style={{width:`${viewport.zoom*100}%`}}><DisplaysOnly state={state} sessionStatus={sessionStatus} clock={clock}/></div></div>}
        <div className="t2d-zoom-controls" role="group" aria-label="Cab zoom">
          <button type="button" aria-label="Zoom out" disabled={viewport.zoomIndex===0} onClick={()=>viewport.setZoom(-1)}>−</button>
          <button type="button" aria-label="Reset zoom to fit" onClick={resetZoom}>{Math.round(viewport.zoom*100)}%</button>
          <button type="button" aria-label="Zoom in" disabled={viewport.zoomIndex===viewport.maxZoomIndex} onClick={()=>viewport.setZoom(1)}>+</button>
        </div>
        {SessionOverlay&&<SessionOverlay displaysOnly={displaysOnly} onDisplaysOnlyChange={changeView} mode="2d" loaded={artLoaded&&!layerBindingUnavailable} busy={sessionBusy||!artLoaded||layerBindingUnavailable} status={sessionStatus} onAction={executeSession} viewport={viewport} guidesEnabled={guideEnabled} onGuidesChange={changeGuides} explanationsEnabled={explanationsEnabled} onExplanationsChange={changeExplanations}/>}
        {showNotices&&<div className="t2d-notification-stack t2d-notification-floating" aria-label="Fullscreen cab notifications">
          {renderNotices(true)}
        </div>}
      </div>

    </div>

  </div>;
}
