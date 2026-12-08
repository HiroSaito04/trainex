import {CAB_PARTS,DISPLAY_DETENTS,DETENT_Y} from '../config/consoleParts.js';
export const CAB_LAYER_IDS=Object.freeze({lever:'master-handle-grip',closedLamp:'live-all-doors-closed',vigilanceLamp:'live-vigilance-indicator'});
export const CAB_HIT_LAYERS=Object.freeze(Object.fromEntries(CAB_PARTS.map(p=>[p.id,p.layerId])));
export const CAB_HIT_LAYER_FALLBACKS=Object.freeze({});
export const LEGACY_CAB_HIT_LAYER_IDS=Object.freeze([]);
export const EXPECTED_DYNAMIC_LAYERS=Object.freeze([...Object.values(CAB_LAYER_IDS),...DISPLAY_DETENTS.map(n=>`notch-${n.toLowerCase()}`),...Object.values(CAB_HIT_LAYERS)]);
export function isOrganizedCab(doc){
 return doc?.documentElement?.id==='trainex-cab-2d-v2'&&EXPECTED_DYNAMIC_LAYERS.every(id=>doc.getElementById(id));
}
export function findCabLayerBounds(doc){
 return isOrganizedCab(doc)?Object.fromEntries(CAB_PARTS.map(p=>[p.id,p.shape])):{};
}
export function formatCabClock(now=new Date()){
 const pad=n=>String(n).padStart(2,'0');
 return {time:`${pad(now.getHours())}:${pad(now.getMinutes())}:${pad(now.getSeconds())}`,date:`${pad(now.getMonth()+1)}/${pad(now.getDate())}/${now.getFullYear()}`};
}
export function applyCabSvgLayers(doc,{state={},previewDetent=null,sessionStatus='IDLE'}={}){
 if(!isOrganizedCab(doc))return false;
 const get=id=>doc.getElementById(id);
 const active=previewDetent??state.masterHandle??'N';
 const index=Math.max(0,DISPLAY_DETENTS.indexOf(DISPLAY_DETENTS.includes(active)?active:'N'));
 get(CAB_LAYER_IDS.lever).setAttribute('transform',`translate(0 ${DETENT_Y[index]-DETENT_Y[4]})`);
 for(const n of DISPLAY_DETENTS)get(`notch-${n.toLowerCase()}`).setAttribute('fill',n===DISPLAY_DETENTS[index]?'#FFDB3D':'#d5d9de');
 const running=sessionStatus==='RUNNING'||sessionStatus==='PAUSED';
 get(CAB_LAYER_IDS.closedLamp).setAttribute('fill',running&&state.allDoorsClosed===true?'#45d95f':'#343b3d');
 get(CAB_LAYER_IDS.vigilanceLamp).setAttribute('fill',running&&(state.vigilanceWarning||state.vigilanceBuzzer||state.vigilanceTrip)?'#45d95f':'#343b3d');
 return true;
}
