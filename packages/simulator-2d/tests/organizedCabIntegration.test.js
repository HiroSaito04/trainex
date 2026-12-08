import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {CAB_PARTS,CAB_VIEWBOX,DISPLAY_DETENTS,DETENT_Y,PART_BY_ID} from '../src/config/consoleParts.js';
import {masterDetentFromY} from '../src/core/cabGeometry.js';
import {EXPECTED_DYNAMIC_LAYERS,applyCabSvgLayers,isOrganizedCab} from '../src/core/cabSvgLayers.js';
import {tmsReadings,tmsMode,drawTms,signedAcceleration} from '../src/core/tmsDisplay.js';
import {getCabDisplayState} from '../src/core/trainDisplayState.js';
import {createCabCommand,dispatchCabCommand} from '../src/core/cabCommands.js';
const read=p=>readFileSync(new URL(p,import.meta.url));
const art=read('../src/assets/TRAINEX-Driver-Cab-2D.svg').toString();
test('new artwork and public copy match; all IDs unique and required IDs exist',()=>{
 assert.deepEqual(read('../../../apps/web/public/models/2d/trainex-driver-cab.svg'),Buffer.from(art));
 assert.match(art,/viewBox="0 0 10160 5757"/);
 const ids=[...art.matchAll(/\bid="([^"]+)"/g)].map(m=>m[1]);
 assert.equal(new Set(ids).size,ids.length);
 for(const id of EXPECTED_DYNAMIC_LAYERS)assert.ok(ids.includes(id),id);
 for(const p of CAB_PARTS){const {x,y,w,h}=p.shape;assert.ok(x>=0&&y>=0&&x+w<=CAB_VIEWBOX.width&&y+h<=CAB_VIEWBOX.height,p.id);}
});
test('all 13 vertical positions select correct detent and align moving grip',()=>{
 const nodes=new Map(EXPECTED_DYNAMIC_LAYERS.map(id=>[id,{attributes:{},setAttribute(k,v){this.attributes[k]=v;}}]));
 const doc={documentElement:{id:'trainex-cab-2d-v2'},getElementById:id=>nodes.get(id)};
 assert.equal(isOrganizedCab(doc),true);
 DISPLAY_DETENTS.forEach((n,i)=>{
  assert.equal(masterDetentFromY(DETENT_Y[i]),n);
  assert.ok(applyCabSvgLayers(doc,{state:{masterHandle:n,allDoorsClosed:true},sessionStatus:'RUNNING'}));
  assert.equal(nodes.get('master-handle-grip').attributes.transform,`translate(0 ${DETENT_Y[i]-DETENT_Y[4]})`);
  assert.equal(nodes.get('notch-'+n.toLowerCase()).attributes.fill,'#FFDB3D');
  assert.equal(DISPLAY_DETENTS.filter(k=>nodes.get('notch-'+k.toLowerCase()).attributes.fill==='#FFDB3D').length,1);
 });
 assert.equal(nodes.get('live-all-doors-closed').attributes.fill,'#45d95f');
 assert.equal(applyCabSvgLayers({documentElement:{id:'old'}},{}),false);
});
test('door sides, horn and vigilance preserve central input contract',async()=>{
 for(const side of ['left','right'])for(const [suffix,type] of [['Open','DOOR_OPEN_REQUEST'],['Close','DOOR_CLOSE_REQUEST'],['Enable','DOOR_ENABLE_SET']]){
  const p=PART_BY_ID[side+'Door'+suffix];assert.equal(p.command,type);assert.equal(p.value,side.toUpperCase());
 }
 assert.equal(PART_BY_ID['control-emergency-brake-button'].command,null);
 assert.equal(PART_BY_ID.reverser.command,null);
 assert.equal(PART_BY_ID.vigilanceButton.command,'VIGILANCE_ACKNOWLEDGE');
 const calls=[];for(const value of [true,false])await dispatchCabCommand(c=>{calls.push(c);return {accepted:true}},'HORN_SET',{value,ready:true,sessionId:'test'});
 assert.deepEqual(calls.map(c=>c.value),[true,false]);
 assert.equal(createCabCommand('MASTER_HANDLE_SET',{value:'EB'}).value,'EB');
});
test('TMS reads actual and demand separately, and matches Unity modes and reset status',()=>{
 const s=getCabDisplayState({speed:48,masterHandle:'P4',accelerationMps2:.321,accelerationDemandMps2:.917,allDoorsClosed:true,leftDoorState:'OPEN',rightDoorState:'FAULT',emergencyBrake:false});
 const r=tmsReadings(s,'RUNNING',new Date(2026,11,8,14,5,6));
 assert.deepEqual([r.speed,r.mode,r.demand,r.actual,r.left,r.right,r.time,r.date],['48',2,'+0.917','+0.321','OPEN','FAULT','14:05:06','12/08/2026']);
 assert.equal(tmsMode({...s,speed:0},'RUNNING'),1);
 assert.equal(tmsMode({...s,speed:0,hasDepartureAuthorization:true,departureAuthorized:false},'RUNNING'),0);
 assert.equal(tmsMode({...s,masterHandle:'EB'},'RUNNING'),3);
 assert.equal(tmsReadings({...s,emergencyBrake:true,emergencyBrakeReleasing:true},'RUNNING').reset,true);
 assert.equal(signedAcceleration(-.00001),'+0.000');
 assert.equal(tmsReadings({...s,speed:48.5},'RUNNING').speed,'48');
});
test('TMS canvas draws matching atlas badges, door rows and gauge',()=>{
 const calls=[],fills=[];const ctx={clearRect(){},drawImage(...a){calls.push(a)},beginPath(){},moveTo(){},lineTo(){},closePath(){},fill(){fills.push(this.fillStyle)}};
 const atlas={};const r=tmsReadings({speed:60,masterHandle:'P4',accelerationMps2:.3,accelerationDemandMps2:.9,leftDoorState:'OPEN',rightDoorState:'FAULT',emergencyBrake:true,emergencyBrakeReleasing:true},'RUNNING');
 drawTms(ctx,atlas,true,r);assert.equal(fills.length,60);assert.ok(calls.some(a=>a[1]===1441&&a[2]===353&&a[5]===934));
 calls.length=0;drawTms(ctx,atlas,false,r);
 assert.equal(calls.filter(a=>a[1]===1372&&a[2]===647).length,32);
 assert.equal(calls.filter(a=>a[1]===1448&&a[2]===647).length,32);
 assert.ok(calls.some(a=>a[1]===1&&a[2]===473&&a[5]===960&&a[6]===519));
});
