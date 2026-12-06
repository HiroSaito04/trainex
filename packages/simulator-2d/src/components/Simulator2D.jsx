import {useCallback,useState} from 'react';
import CabViewer from './CabViewer.jsx';
import {PART_BY_ID} from '../config/consoleParts.js';
import {getCabDisplayState} from '../core/trainDisplayState.js';
import {useCabControls} from '../hooks/useCabControls.js';

/**
 * The full simulator owns no train physics or session state. The website passes
 * the one engine snapshot and the existing Centralized Input Manager dispatcher.
 */
export default function Simulator2D({trainState=null,sendInput,ready=false,sessionId=null,svgUrl,sessionStatus='IDLE',sessionActions=null,SessionOverlay=null}){
 const state=getCabDisplayState(trainState);
 const controls=useCabControls({sendInput,sessionId,ready});
 const [selection,setSelection]=useState(null);
 const onDismiss=useCallback(()=>setSelection(null),[]);
 const onInspect=useCallback((id,note='')=>{
   const part=PART_BY_ID[id];if(!part)return;
   setSelection({...part,note});
 },[]);
 return <section className="trainex-simulator-2d" aria-label="Interactive TRAINEX 2D driver cab">
   <CabViewer state={state} ready={ready} controls={controls} svgUrl={svgUrl}
      sessionStatus={sessionStatus} sessionId={sessionId} sessionActions={sessionActions} SessionOverlay={SessionOverlay}
      selection={selection} onInspect={onInspect} onDismiss={onDismiss}/>
 </section>;
}
