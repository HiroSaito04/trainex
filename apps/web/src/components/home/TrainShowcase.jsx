import {useEffect,useRef,useState} from "react";
import * as THREE from "three";
import {GLTFLoader} from "three/addons/loaders/GLTFLoader.js";

import { RoomEnvironment } from "three/addons/environments/RoomEnvironment.js";
import "./TrainShowcase.css";
import { preloadTrainAsset, releaseTrainAsset, loadPlainTrainAsset } from "./trainShowcaseAsset.js";

export default function TrainShowcase(){
 const stage=useRef(null), api=useRef(null), section=useRef(null), door=useRef(false);
 const [status,setStatus]=useState("loading"), [opened,setOpened]=useState(false);
 useEffect(()=>{
 const task=preloadTrainAsset();
 const el=stage.current; let renderer, dead=false, frame=0, visible=true, model, angle=THREE.MathUtils.degToRad(25), targetAngle=THREE.MathUtils.degToRad(25), travel=0, targetTravel=0, progress=0;
 let travelLimit=4.8;
 const leaves=[], targets=[], scene=new THREE.Scene(), camera=new THREE.PerspectiveCamera(38,1,.1,200);
 const reduced=matchMedia("(prefers-reduced-motion: reduce)");
 try{renderer=new THREE.WebGLRenderer({alpha:true,antialias:true});}catch{task.then(()=>releaseTrainAsset(task),()=>{});setStatus("failed");return;}
 renderer.setPixelRatio(Math.min(devicePixelRatio,1.5));renderer.outputColorSpace=THREE.SRGBColorSpace;
 renderer.toneMapping=THREE.ACESFilmicToneMapping;renderer.toneMappingExposure=.57;
 let env;
 el.appendChild(renderer.domElement);
 const canvas=renderer.domElement;
 canvas.tabIndex=0; canvas.setAttribute("aria-label","Interactive train. Drag horizontally to rotate. Press left or right arrow to rotate, up or down arrow to operate passenger doors.");
 let pointer=null;
 const toggle=()=>{door.current=!door.current;setOpened(door.current);};
 const ray=new THREE.Raycaster(), mouse=new THREE.Vector2();
 const down=e=>{if(e.button!==0)return;pointer={id:e.pointerId,x:e.clientX,y:e.clientY,a:targetAngle};};
 const move=e=>{if(!pointer||pointer.id!==e.pointerId)return;const dx=e.clientX-pointer.x,dy=e.clientY-pointer.y;if(Math.abs(dx)>8&&Math.abs(dx)>Math.abs(dy)){canvas.setPointerCapture(e.pointerId);targetAngle=THREE.MathUtils.clamp(pointer.a-dx*.008,-THREE.MathUtils.degToRad(75),THREE.MathUtils.degToRad(75));}};
 const up=e=>{if(!pointer||pointer.id!==e.pointerId)return;const p=pointer;pointer=null;if(Math.hypot(e.clientX-p.x,e.clientY-p.y)>8)return;const r=canvas.getBoundingClientRect();mouse.set((e.clientX-r.left)/r.width*2-1,1-(e.clientY-r.top)/r.height*2);ray.setFromCamera(mouse,camera);const hit=ray.intersectObjects([...leaves.map(l=>l.leaf),...targets],true)[0];if(hit){const front=ray.intersectObjects(scene.children.filter(o=>o.visible),true).find(h=>{let o=h.object;while(o){if(!o.visible||o.material?.visible===false)return false;o=o.parent;}return true;});if(!front||front.distance>=hit.distance-.12)toggle();}};
 const cancel=()=>{pointer=null;};
 const keydown=e=>{if(["ArrowLeft","ArrowRight","ArrowUp","ArrowDown","Enter"," "].includes(e.key)){e.preventDefault();if(e.key==="ArrowLeft"||e.key==="ArrowRight"){targetAngle=THREE.MathUtils.clamp(targetAngle+(e.key==="ArrowLeft"?.22:-.22),-THREE.MathUtils.degToRad(75),THREE.MathUtils.degToRad(75));}else toggle();}};
 canvas.addEventListener("pointerdown",down);canvas.addEventListener("pointermove",move);canvas.addEventListener("pointerup",up);canvas.addEventListener("pointercancel",cancel);canvas.addEventListener("keydown",keydown);
 let trainBounds=new THREE.Box3(new THREE.Vector3(-10,0,-1.8),new THREE.Vector3(10,5.5,1.8));
 let fitPoints=[];
 function updateBounds(){
   fitPoints=[];
   trainRoot.updateMatrixWorld(true);
   const bounds=new THREE.Box3();
   trainRoot.traverseVisible(o=>{
     if(!o.isMesh||!o.geometry||o.material?.visible===false)return;
     if(!o.geometry.boundingBox)o.geometry.computeBoundingBox();
     const b=o.geometry.boundingBox.clone().applyMatrix4(o.matrixWorld);
     bounds.union(b);
     const local=o.geometry.boundingBox;
     for(const x of [local.min.x,local.max.x])for(const y of [local.min.y,local.max.y])for(const z of [local.min.z,local.max.z])fitPoints.push(new THREE.Vector3(x,y,z).applyMatrix4(o.matrixWorld).sub(trainRoot.position));
   });
   if(!bounds.isEmpty()){bounds.translate(trainRoot.position.clone().negate());trainBounds=bounds;}
 }
 let lastPose = null;
 function pose(a, force=false){
   const aspect=camera.aspect, fov=camera.fov;
   if(!force && lastPose && Math.abs(a-lastPose.a)<.0005 &&
      aspect===lastPose.aspect && fov===lastPose.fov)return;
   lastPose={a,aspect,fov};
   const center=trainBounds.getCenter(new THREE.Vector3());
   const size=trainBounds.getSize(new THREE.Vector3());
   const outward=new THREE.Vector3(-Math.cos(a),.13,Math.sin(a)).normalize();
   const right=new THREE.Vector3().crossVectors(new THREE.Vector3(0,1,0),outward).normalize();
   const up=new THREE.Vector3().crossVectors(outward,right).normalize();
   const tanY=Math.tan(THREE.MathUtils.degToRad(fov/2))*.975;
   const tanX=Math.tan(THREE.MathUtils.degToRad(fov/2))*aspect*.985;
   // Solve the tightest perspective fit with a free aim point instead
   // of reserving a fixed empty margin on one side of the viewport.
   // Include both longitudinal endpoints so scrolling never chases the train.
   center.x-=travelLimit/2;
   let maxX=-Infinity,minX=Infinity,maxY=-Infinity,minY=Infinity,maxDepth=-Infinity;
   const points=fitPoints.length?fitPoints:[
     ...[-1,1].flatMap(i=>[-1,1].flatMap(j=>[-1,1].map(k=>
       new THREE.Vector3(i<0?trainBounds.min.x:trainBounds.max.x,
         j<0?trainBounds.min.y:trainBounds.max.y,k<0?trainBounds.min.z:trainBounds.max.z))))
   ];
   for(const p of points){
     for(const endpoint of [0,-travelLimit]){
       const x=p.x-center.x+endpoint,y=p.y-center.y,z=p.z-center.z;
       const depth=x*outward.x+y*outward.y+z*outward.z;
       const px=x*right.x+y*right.y+z*right.z;
       const py=x*up.x+y*up.y+z*up.z;
       maxDepth=Math.max(maxDepth,depth);
       maxX=Math.max(maxX,px+tanX*depth);minX=Math.min(minX,px-tanX*depth);
       maxY=Math.max(maxY,py+tanY*depth);minY=Math.min(minY,py-tanY*depth);
     }
   }
   const distance=Math.max((maxX-minX)/(2*tanX),(maxY-minY)/(2*tanY),
     maxDepth+camera.near*2,size.y*.75,1)*1.012;
   const slackX=Math.max(0,tanX*distance-(maxX-minX)/2);
   // If there is spare space, bias slightly right, never at the expense
   // of model scale or cutting off a coupler/pantograph.
   const shiftX=(maxX+minX)/2-(aspect>1.35?Math.min(slackX*.6,distance*tanX*.10):0);
   const shiftY=(maxY+minY)/2;
   center.addScaledVector(right,shiftX).addScaledVector(up,shiftY);
   camera.clearViewOffset();
   camera.position.copy(center).addScaledVector(outward,distance);
   camera.lookAt(center);
 }

 scene.add(new THREE.HemisphereLight(0xe9f1ff,0x45454a,.42));
 const key=new THREE.DirectionalLight(0xfff4e6,1.05);key.position.set(-9,12,8);scene.add(key);
 const fill=new THREE.DirectionalLight(0xd9e7ff,.32);fill.position.set(6,8,-9);scene.add(fill);
 const mat=(color,metalness=0,roughness=.45)=>new THREE.MeshStandardMaterial({color,metalness,roughness});
 const red=mat(0xa91320), silver=mat(0xb3b8bd,.55,.34), black=mat(0x181d23), glass=mat(0x243b49,.15,.18); glass.transparent=true;glass.opacity=.72;glass.depthWrite=false;
 function box(parent,w,h,d,x,y,z,m){const o=new THREE.Mesh(new THREE.BoxGeometry(w,h,d),m);o.position.set(x,y,z);parent.add(o);return o;}
 function dispose(root){const materials=new Set(),textures=new Set(),geos=new Set();root.traverse(o=>{if(o.geometry)geos.add(o.geometry);for(const m of (Array.isArray(o.material)?o.material:o.material?[o.material]:[])){materials.add(m);for(const v of Object.values(m))if(v?.isTexture)textures.add(v);}});geos.forEach(x=>x.dispose());materials.forEach(x=>x.dispose());textures.forEach(x=>x.dispose());}
 setStatus("loading");
 const trainRoot=new THREE.Group();scene.add(trainRoot);
 const loader=new GLTFLoader();
 async function loadModel(){
   try {
     const asset=await task;
     if(dead)return;
     try {
       return await loader.parseAsync(asset.bytes,new window.URL(".",new window.URL(asset.url,location.href)).href);
     } catch(error) {
       if(dead||!asset.url.endsWith(".gz"))throw error;
       console.warn("Train parsing failed; trying standard GLB",error);
       const fallback=await loadPlainTrainAsset();
       if(dead)return;
       return loader.parseAsync(fallback.bytes,new window.URL(".",new window.URL(fallback.url,location.href)).href);
     }
   } finally {
     if(!dead)releaseTrainAsset(task);
   }
 }
 loadModel().then(g=>{
 if(!g)return;
 if(dead){dispose(g.scene);return;}
 const pmrem=new THREE.PMREMGenerator(renderer); const room=new RoomEnvironment(); env=pmrem.fromScene(room,.04); scene.environment=env.texture; scene.environmentIntensity=.48; room.dispose(); pmrem.dispose();
 model=g.scene; for(const name of ["Elevated_Railroad","Ground","CUT_Cab_Shell_B","CUT_Cab_Shell_B_Cavity"]){const o=model.getObjectByName(name);if(o)o.visible=false;} model.position.set(0,-19.505352,102.100883);trainRoot.add(model); model.traverse(o=>{if(/^DEC_[LR]_/.test(o.name)||/^DEC_[AB][LR]_(Lbl|Pic|R80|CabNo)/.test(o.name))o.visible=false;});
 const coach=new THREE.Group();trainRoot.add(coach);
 // Showcase-only passenger compartment; leave the original driver cabin untouched.
 const floorMat=mat(0x45494d,0,.83), wallMat=mat(0xb9bfc2,0,.65), seatMat=mat(0x344f65,0,.52), poleMat=mat(0x929da4,.65,.3);
 const interior=new THREE.Group();coach.add(interior);
 // Bogie mesh bounds reach y=1.278 in showcase coordinates.
 // Keep a solid opaque deck above the running gear, including both doorways.
 box(interior,11.8,.18,2.78,1.35,1.22,0,floorMat);
 for(const side of [-1,1])for(const x of [-2.65,5.35]){
   box(interior,1.35,.17,.18,x,1.225,side*1.40,floorMat);
 }
 box(interior,11.8,.10,2.65,1.35,3.13,0,wallMat);
 for(const x of [-4.55,7.25])box(interior,.10,2.08,2.65,x,2.1,0,wallMat);
 for(const side of [-1,1]){
  for(const [a,b] of [[-4.5,-3.45],[-1.85,4.55],[6.15,7.2]]){
   const w=b-a,c=(a+b)/2;
   box(interior,w,.55,.07,c,1.40,side*1.30,wallMat);
   box(interior,w,.20,.07,c,3.02,side*1.30,wallMat);
   for(let x=a+.35;x<b-.25;x+=.62){
    box(interior,.57,.12,.52,x,1.73,side*.99,seatMat);
    box(interior,.57,.53,.12,x,2.00,side*1.20,seatMat);
    box(interior,.12,.42,.12,x,1.52,side*.99,poleMat);
   }
  }
  for(const x of [-3.5,-1.8,4.5,6.2]){
   const pole=new THREE.Mesh(new THREE.CylinderGeometry(.025,.025,1.72,10),poleMat);pole.position.set(x,2.17,side*.77);interior.add(pole);
  }
 }
 box(interior,10.8,.035,.16,1.35,3.05,0,mat(0xe0e2df,0,.5));

 function rounded(w,h,r){const p=new THREE.Shape();const x=-w/2,y=-h/2;p.moveTo(x+r,y);p.lineTo(x+w-r,y);p.quadraticCurveTo(x+w,y,x+w,y+r);p.lineTo(x+w,y+h-r);p.quadraticCurveTo(x+w,y+h,x+w-r,y+h);p.lineTo(x+r,y+h);p.quadraticCurveTo(x,y+h,x,y+h-r);p.lineTo(x,y+r);p.quadraticCurveTo(x,y,x+r,y);return p;}
 function panel(parent,w,h,r,depth,x,y,z,material,hole){
 const shape=rounded(w,h,r);
 if(hole){const path=rounded(hole[0],hole[1],hole[2]);path.curves.forEach(c=>{for(const k of ["v0","v1","v2","v3"])if(c[k])c[k].y+=hole[3];});shape.holes.push(path);}
 const geo=new THREE.ExtrudeGeometry(shape,{depth,bevelEnabled:false,curveSegments:8});geo.translate(0,0,-depth/2);
 const mesh=new THREE.Mesh(geo,material);mesh.position.set(x,y,z);parent.add(mesh);return mesh;}
 for(const side of [-1,1]){
 for(const x of [-2.65,5.35]){
 const hit=panel(coach,1.40,1.89,.09,.04,x,2.055,side*1.42,new THREE.MeshBasicMaterial({visible:false})); targets.push(hit);
 panel(coach,1.51,2.00,.12,.12,x,2.055,side*1.42,silver,[1.42,1.91,.09,0]);
 panel(coach,1.43,1.92,.09,.07,x,2.055,side*1.47,black,[1.35,1.84,.07,0]);
 for(const d of [-1,1]){
 const leaf=new THREE.Group();leaf.position.set(x+d*.335,2.055,side*1.49);coach.add(leaf);
 panel(leaf,.66,1.83,.045,.065,0,0,0,silver,[.43,.88,.10,.28]);
 panel(leaf,.45,.90,.11,.045,0,.28,side*.018,black,[.37,.82,.085,0]);
 panel(leaf,.38,.83,.085,.025,0,.28,0,glass);
 leaves.push({leaf,x:leaf.position.x,d,side});
 }}
 for(const x of [-.65,2.95]){
 panel(coach,1.43,.85,.14,.13,x,2.49,side*1.42,black,[1.24,.66,.09,0]);
 panel(coach,1.25,.67,.09,.035,x,2.49,side*1.38,glass);
 }
 }
 updateBounds();pose(angle,true);
 // Warm the initial view and GPU texture uploads before the user scrolls here.
 renderer.render(scene,camera);
 setStatus("ready");
 }).catch(error=>{if(!dead){console.error("TRAiNEX showcase load failed",error);setStatus("failed");}});
 const resize=()=>{const w=el.clientWidth,h=el.clientHeight;if(!w||!h)return;travelLimit=w<=800?2.4:4.8;targetTravel=Math.min(targetTravel,travelLimit);travel=Math.min(travel,travelLimit);renderer.setSize(w,h,false);camera.aspect=w/h;camera.fov=w/h<1?49:38;camera.updateProjectionMatrix();pose(angle,true);};
 const ro=new ResizeObserver(resize);ro.observe(el);resize();
 let previousScrollY=window.scrollY, velocity=0, opacity=1, resetting=false;
 let upward=0, pending=0;
 const reset=()=>{travel=targetTravel=velocity=pending=upward=0;resetting=false;opacity=1;trainRoot.position.x=0;canvas.style.opacity="1";};
 const io=new IntersectionObserver(([e])=>{
   visible=e.isIntersecting;
   if(!visible)reset();
   previousScrollY=window.scrollY;
 });io.observe(el);
 const scroll=()=>{
   const y=window.scrollY,delta=y-previousScrollY;previousScrollY=y;
   if(!visible||!model||reduced.matches)return;
   const r=section.current.getBoundingClientRect();
   if(delta<0){
     upward+=-delta;
     if(upward>18 && (travel>.015||targetTravel>.015)){resetting=true;pending=0;}
     return;
   }
   if(delta<=0)return;
   upward=0;
   if(r.bottom<=0||r.top>Math.min(110,innerHeight*.13))return;
   const step=travelLimit*delta/Math.max(1,r.height*.65);
   if(resetting)pending=Math.min(travelLimit,pending+step);
   else targetTravel=Math.min(travelLimit,targetTravel+step);
 };
 window.addEventListener("scroll",scroll,{passive:true});
 let lastTime=performance.now();
 function tick(now=performance.now()){
 frame=requestAnimationFrame(tick);
 const dt=Math.min(.05,Math.max(0,(now-lastTime)/1000));lastTime=now;
 if(!model||!visible||document.hidden)return;
 angle=reduced.matches?targetAngle:THREE.MathUtils.lerp(angle,targetAngle,1-Math.exp(-12*dt));
 if(reduced.matches)reset();
 else if(resetting){
   // Hold the current pose while fading; never render reverse travel.
   opacity=Math.max(0,opacity-dt/ .18);
   if(opacity===0){travel=velocity=0;targetTravel=pending;pending=0;resetting=false;}
 }else{
   opacity=Math.min(1,opacity+dt/.24);
   // Critically damped forward-only motion, with a bounded speed.
   const gap=Math.max(0,targetTravel-travel);
   const desired=Math.min(travelLimit*.85,Math.sqrt(2*travelLimit*2.2*gap),gap*4);
   const change=travelLimit*2.2*dt;
   velocity+=THREE.MathUtils.clamp(desired-velocity,-change,change);
   travel=Math.min(targetTravel,travel+Math.max(0,velocity)*dt);
   if(targetTravel-travel<.0005){travel=targetTravel;velocity=0;}
 }
 canvas.style.opacity=String(opacity);
 trainRoot.position.x=-travel;pose(angle);
 progress=reduced.matches?Number(door.current):THREE.MathUtils.lerp(progress,Number(door.current),.09);
 for(const {leaf,x,d,side} of leaves){leaf.position.x=x+d*.67*progress;leaf.position.z=side*(1.49+.075*progress);}
 renderer.render(scene,camera);
 }tick();
 const lost=e=>{e.preventDefault();setStatus("failed");};renderer.domElement.addEventListener("webglcontextlost",lost);
 return()=>{dead=true;task.then(()=>releaseTrainAsset(task),()=>{});cancelAnimationFrame(frame);window.removeEventListener("scroll",scroll);io.disconnect();ro.disconnect();canvas.removeEventListener("pointerdown",down);canvas.removeEventListener("pointermove",move);canvas.removeEventListener("pointerup",up);canvas.removeEventListener("pointercancel",cancel);canvas.removeEventListener("keydown",keydown);dispose(scene);env?.dispose();renderer.domElement.removeEventListener("webglcontextlost",lost);renderer.dispose();renderer.domElement.remove();api.current=null;};
 },[]);
 return <section ref={section} className="tx-showcase" aria-labelledby="tx-show-title">
 <span className="tx-show-word" aria-hidden="true">TRAiNEX</span>
 <div className="tx-show-head"><p className="tx-show-kicker">TRAiNEX SIMULATOR</p><h2 id="tx-show-title">Driver Controls.<br/><em>Reimagined.</em></h2><p>Acquire knowledge of basic railway operations and driver techniques.</p></div>
 <div className="tx-show-stage" ref={stage}/>
 {status!=="ready"&&<div className="tx-show-status" role="status">{status==="failed"?"Unable to load the 3D preview. Reload to retry.":"Loading train model…"}</div>}
 </section>;
}
