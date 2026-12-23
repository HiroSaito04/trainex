// One continuous forward pass. Reversing scroll cannot reset the train.
// A completed pass is rearmed only when the user returns to the showcase.
export function createShowcaseMotion() {
  return { y:null, direction:1, passDirection:1, completedDirection:0,
    phase:"idle", progress:0, target:0, returnDistance:0, exitSide:0,
    approachPx:1, departurePx:1, below:false };
}
const clamp = (x,a,b) => Math.max(a,Math.min(b,x));
export const easeShowcase = p => { const t=clamp(p,0,1); return t*t*(3-2*t); };
function begin(s,m,dir,initialProgress=0) {
  s.phase="running"; s.passDirection=dir; s.exitSide=0;
  s.progress=initialProgress; s.target=initialProgress;
  s.returnDistance=0;
  s.approachPx=dir<0 ? Math.max(240,m.available*.65,m.finishOffset*.65) : Math.max(160,m.available);
  s.departurePx=dir<0 ? Math.max(200,m.available*.50) : Math.max(140,m.finishOffset*.92);
}
function advance(s,pixels) {
  let left=pixels;
  if(s.target<1) {
    const used=Math.min(left,(1-s.target)*s.approachPx);
    s.target+=used/s.approachPx; left-=used;
    if(s.target>1-1e-8)s.target=1;
  }
  if(left>0)s.target=Math.min(2,s.target+left/s.departurePx);
}
export function syncShowcaseMotion(s,m) {
  const first=s.y===null;
  const delta=first?0:m.y-s.y;
  s.y=m.y;
  if(Math.abs(delta)>.5)s.direction=Math.sign(delta);
  const dir=s.direction;
  s.below=m.below;
  if(m.reduced) {
    s.phase="static";s.progress=1;s.target=1;return;
  }
  if(s.phase==="static"){s.phase="idle";s.progress=0;s.target=0;}
  // Only reset outside the upper viewport, where no train can be seen.
  if(m.above) {
    s.phase="idle";s.progress=0;s.target=0;s.completedDirection=0;s.returnDistance=0;return;
  }
  if(m.below) {
    if(s.phase==="running"){s.target=2;s.exitSide=1;}
    else {s.phase="done";s.progress=2;s.target=2;s.completedDirection=1;}
    return;
  }
  if(first) {
    if(m.canStart)begin(s,m,1,m.incoming?m.entry:1+clamp((m.offset/m.finishOffset-.08)/.92,0,1));
    else if(m.incoming){s.phase="idle";s.progress=0;s.target=0;}
    else {s.phase="done";s.progress=2;s.target=2;s.completedDirection=1;}
    return;
  }
  if(s.phase==="running") {
    // Direction changes only affect the next pass, never its current position.
    // An unchanged scroll position (resize/observer) cannot advance the train.
    if(Math.abs(delta)>.5)advance(s,Math.abs(delta));
    // On a normal downward pass use the measured section boundary as a deadline.
    if(dir>0&&!m.incoming&&m.offset>=m.finishOffset-1)s.target=2;
    return;
  }
  if(s.phase==="done") {
    if(dir===s.completedDirection){s.returnDistance=0;return;}
    if(Math.abs(delta)>.5)s.returnDistance+=Math.abs(delta);
    if(!m.canStart||s.returnDistance<48||Math.abs(delta)<=.5)return;
    begin(s,m,dir);
    return; // no large initial step when returning from the lower page
  }
  if(s.phase==="idle"&&m.canStart&&Math.abs(delta)>.5){
    begin(s,m,dir);
    if(dir>0&&m.incoming)s.target=m.entry;
  }
}
export function stepShowcaseMotion(s,dt) {
  if(s.phase!=="running")return;
  const remaining=Math.max(0,s.target-s.progress);
  // Frame-rate independent speed ceiling plus damping; wheel flicks cannot
  // teleport the model, and small reversals do not snap the perspective.
  const speed=s.exitSide===1 ? 4.5 : (s.progress<1 ? .90 : 1.65);
  const step=Math.min(remaining,speed*dt,remaining*(1-Math.exp(-12*dt)));
  s.progress+=step;
  if(s.target-s.progress<.0005)s.progress=s.target;
  if(s.progress>=2){
    s.progress=2;s.target=2;s.phase="done";
    s.completedDirection=s.exitSide||s.passDirection;s.returnDistance=0;
  }
}
export function getShowcaseTravel(s,perspectiveUnit,approachDistance,travelLimit,headOnFade) {
  const p=clamp(s.progress,0,2);
  const minimumScale=1/(1+approachDistance/Math.max(.001,perspectiveUnit));
  const scale=minimumScale+(1-minimumScale)*easeShowcase(p);
  const forward=easeShowcase(p-1);
  const x=p<=1?perspectiveUnit*(1/scale-1):-forward*travelLimit;
  return {x, opacity:1-headOnFade*easeShowcase((forward-.72)/.28),
    visible:s.phase==="running"||s.phase==="static"};
}
