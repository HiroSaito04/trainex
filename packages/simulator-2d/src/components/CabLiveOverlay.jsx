import {useEffect,useRef,useState} from 'react';
import screen01 from '../assets/tms/TMS_Screen_01.png?url';
import screen02 from '../assets/tms/TMS_Screen_02.png?url';
import atlasUrl from '../assets/tms/TrainexTmsAtlas.png?url';
import {CAB_VIEWBOX} from '../config/consoleParts.js';
import {drawTms,tmsReadings,TMS_WIDTH,TMS_HEIGHT} from '../core/tmsDisplay.js';
const screens=[{"x": 460.48433170537226, "y": 119.7259842519685, "w": 191.0423602113027, "h": 113.19259842519685}, {"x": 902.4558523538989, "y": 123.72582677165354, "w": 191.04262600086383, "h": 113.19275590551182}];
let atlasPromise;
function loadAtlas(){
 if(!atlasPromise)atlasPromise=new Promise((resolve,reject)=>{
  const img=new Image();img.onload=()=>resolve(img);img.onerror=reject;img.src=atlasUrl;
 }).catch(error=>{atlasPromise=null;throw error;});
 return atlasPromise;
}
function Screen({first,atlas,readings,error,layout}){
 const ref=useRef(null);
 const [artError,setArtError]=useState(false);
 const signature=JSON.stringify(readings);
 useEffect(()=>{
  if(!atlas||!ref.current)return;
  const ctx=ref.current.getContext('2d');if(!ctx)return;
  ctx.imageSmoothingEnabled=true;ctx.imageSmoothingQuality='high';
  drawTms(ctx,atlas,first,JSON.parse(signature));
 },[atlas,first,signature]);
 const b=layout?.screens[first?0:1]??screens[first?0:1];
 const size=layout??CAB_VIEWBOX;
 return <div className="t2d-tms-screen" style={{left:`${b.x/size.width*100}%`,top:`${b.y/size.height*100}%`,width:`${b.w/size.width*100}%`,height:`${b.h/size.height*100}%`}} aria-hidden="true">
  <img src={first?screen01:screen02} alt="" draggable={false} onError={()=>setArtError(true)}/>
  <canvas ref={ref} width={TMS_WIDTH} height={TMS_HEIGHT}/>
  {(error||artError)&&<span className="t2d-tms-error">TMS unavailable</span>}
 </div>;
}
export default function CabLiveOverlay({state,sessionStatus,clock,layout}){
 const [atlas,setAtlas]=useState(null),[error,setError]=useState(false);
 useEffect(()=>{let alive=true;loadAtlas().then(a=>{if(alive)setAtlas(a);},()=>{if(alive)setError(true);});return()=>{alive=false;};},[]);
 const readings=tmsReadings(state,sessionStatus,clock);
 return <><Screen first atlas={atlas} readings={readings} error={error} layout={layout}/><Screen first={false} atlas={atlas} readings={readings} error={error} layout={layout}/></>;
}
