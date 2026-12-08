// Port of the existing Unity TrainexTmsDisplay layout, atlas and state rules.
// No simulation state is produced or modified here.
import {formatCabClock} from './cabSvgLayers.js';
export const TMS_WIDTH=1200,TMS_HEIGHT=711;
const glyphs='0123456789:+-./ kmh';
const topX=[138,243,355,466,575,681,793,905],bottomX=[137,244,352,464,574,680,790,903];
const gradient=["#1fc95a", "#22c959", "#25c958", "#28c957", "#2aca56", "#2dca55", "#30ca53", "#33ca52", "#36ca51", "#38ca50", "#3bca4f", "#3eca4e", "#41cb4d", "#44cb4c", "#47cb4b", "#4acb4a", "#4ccb49", "#4fcb47", "#52cb46", "#55cc45", "#58cc44", "#5acc43", "#5dcc42", "#60cc41", "#63cc40", "#66cc3f", "#69cd3e", "#6ccd3d", "#6ecd3b", "#71cd3a", "#74cd39", "#77cd38", "#7acd37", "#7cce36", "#7fce35", "#82ce34", "#85ce33", "#88ce32", "#8bce31", "#8ece2f", "#90ce2e", "#93cf2d", "#96cf2c", "#99cf2b", "#9ccf2a", "#9ecf29", "#a1cf28", "#a4cf27", "#a7d026", "#aad025", "#add023", "#afd022", "#b2d021", "#b5d020", "#b8d01f", "#bbd11e", "#bed11d", "#c0d11c", "#c3d11b", "#c6d11a", "#c9d119", "#ccd117", "#cfd116", "#d2d215", "#d4d214", "#d7d213", "#dad212", "#dbd012", "#dbcf12", "#dccd12", "#dccc13", "#ddca13", "#ddc813", "#dec713", "#dec513", "#dfc414", "#dfc214", "#e0c114", "#e0bf14", "#e1bd14", "#e1bc14", "#e2ba14", "#e2b815", "#e3b715", "#e3b515", "#e4b415", "#e4b215", "#e5b116", "#e5af16", "#e6ad16", "#e6ac16", "#e7aa16", "#e7a916", "#e8a716", "#e9a517", "#e9a417", "#eaa217", "#eaa117", "#eb9f17", "#eb9d18", "#ec9c18", "#ec9a18", "#ed9918", "#ed9718", "#ee9618", "#ee9418", "#ef9219", "#ef9119", "#f08f19", "#f08d19", "#f18c19", "#f18a1a", "#f2891a", "#f2871a", "#f3861a", "#f3841a", "#f4821a", "#f4811a", "#f57f1b", "#f57e1b", "#f67c1b"];
const finite=n=>Number.isFinite(n)?n:0;
const clamp=(n,a,b)=>Math.min(b,Math.max(a,n));
export function tmsMode(s,status){
 if(s.emergencyBrake||s.masterHandle==='EB')return 3;
 if(finite(s.speed)>.05)return 2;
 if(status==='RUNNING'&&s.allDoorsClosed&&(!s.hasDepartureAuthorization||s.departureAuthorized))return 1;
 return 0;
}
export function signedAcceleration(n){
 n=finite(n);if(Math.abs(n)<.0005)n=0;
 return `${n>=0?'+':''}${n.toFixed(3)}`;
}
const roundEven=n=>n-Math.floor(n)===.5?Math.floor(n)+(Math.floor(n)%2):Math.round(n);
export function tmsReadings(s,status,clock=new Date()){
 const now=formatCabClock(clock);
 return {...now,speed:String(clamp(roundEven(finite(s.speed)),0,999)).padStart(2,'0'),
  gauge:clamp(finite(s.speed),0,120),mode:tmsMode(s,status),
  demand:signedAcceleration(s.accelerationDemandMps2),actual:signedAcceleration(s.accelerationMps2),
  eb:s.emergencyBrake===true,reset:s.emergencyBrakeReleasing===true,
  left:String(s.leftDoorState??'UNKNOWN').toUpperCase(),right:String(s.rightDoorState??'UNKNOWN').toUpperCase()};
}
function tile(ctx,atlas,x,y,w,h,ax,ay,aw,ah){ctx.drawImage(atlas,ax,ay,aw,ah,x,y,w,h);}
function text(ctx,atlas,value,cx,cy,h,maxWidth){
 if(!value)return;
 const w=Math.min(h*.64,maxWidth/value.length);h=w/.64;
 let x=cx-w*value.length/2;
 for(const ch of value){
  const k=glyphs.indexOf(ch);
  if(k>=0)tile(ctx,atlas,x,cy-h/2,w,h,(k%16)*128+20,Math.floor(k/16)*160+23,88,120);
  x+=w;
 }
}
function badge(ctx,atlas,i,x,y,w,h){tile(ctx,atlas,x,y,w,h,(i%4)*480+1,352+Math.floor(i/4)*120+1,478,118);}
function gauge(ctx,speed){
 const f=clamp(speed/120,0,1);
 const point=(p,rx,ry)=>{const a=(135+270*p)*Math.PI/180;return [361.5+rx*Math.cos(a),374.5+ry*Math.sin(a)];};
 for(let i=0;i<Math.ceil(f*120);i++){
  const a=i/120,b=Math.min((i+1)/120,f);
  const pts=[point(a,269,230),point(b,269,230),point(b,241,206),point(a,241,206)];
  ctx.beginPath();ctx.moveTo(...pts[0]);for(const p of pts.slice(1))ctx.lineTo(...p);ctx.closePath();
  ctx.fillStyle=gradient[i];ctx.fill();
 }
}
function doors(ctx,atlas,state,xs,y){
 if(state!=='OPEN'&&state!=='FAULT')return;
 for(const x of xs)for(let j=0;j<4;j++)tile(ctx,atlas,x+3+j*18.7,y+3,15.1,53,state==='FAULT'?1448:1372,647,1,1);
}
export function drawTms(ctx,atlas,first,r){
 ctx.clearRect(0,0,TMS_WIDTH,TMS_HEIGHT);
 text(ctx,atlas,r.date,848,first?66:76,42,205);
 text(ctx,atlas,r.time,1045,first?66:76,42,158);
 if(first){
  gauge(ctx,r.gauge);
  text(ctx,atlas,r.speed,361,374,126,240);
  badge(ctx,atlas,r.mode,934,205,188,47);
  text(ctx,atlas,r.demand,865,395,60,205);
  text(ctx,atlas,r.actual,965,451,28,126);
 }else{
  text(ctx,atlas,r.speed+' km/h',367,520,46,234);
  badge(ctx,atlas,r.eb?6:5,960,473,119,42);
  badge(ctx,atlas,r.reset?4:5,960,519,119,42);
  doors(ctx,atlas,r.left,topX,160);doors(ctx,atlas,r.right,bottomX,375);
 }
}
