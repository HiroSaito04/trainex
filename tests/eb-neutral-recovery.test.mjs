import test from 'node:test';
import assert from 'node:assert/strict';
import {TrainSimulationEngine} from '../packages/simulation-engine/src/core/TrainSimulationEngine.js';
import {createInputManager} from '../packages/input-manager/src/index.js';
import {validateCommand,validateHardwareInput} from '../packages/contracts/src/index.js';
import {displayAcceleration,getCabDisplayState} from '../packages/simulator-2d/src/core/trainDisplayState.js';
import {serializeUnityState} from '../apps/web/src/components/simulation/unityState.js';
import {PART_BY_ID} from '../packages/simulator-2d/src/config/consoleParts.js';
import {normalizeKeyboard} from '../packages/input-manager/src/normalizers/keyboardNormalizer.js';

const fresh=(options={})=>{const e=new TrainSimulationEngine(options);e.startSession();return e;};
const h=(e,value)=>e.sendCommand({type:'MASTER_HANDLE_SET',value});
const stop=e=>{h(e,'P4');e.step(5);h(e,'EB');e.step(15);assert.equal(e.getState().speed,0);};
const state=e=>e.getState();
test('actual acceleration is signed and synchronized, standstill is +0.000',()=>{
 const e=fresh();assert.equal(displayAcceleration(state(e).accelerationMps2),'+0.000');
 h(e,'P4');e.step(1);assert.equal(displayAcceleration(state(e).accelerationMps2),'+0.917');
 assert.equal(serializeUnityState(state(e),'RUNNING').acceleration,state(e).accelerationMps2);
 assert.equal(serializeUnityState(state(e),'RUNNING').accelerationMps2,state(e).accelerationMps2);
 assert.equal(getCabDisplayState(state(e)).accelerationMps2,state(e).accelerationMps2);
 assert.equal(state(e).display.accelerationMps2,state(e).accelerationMps2);
 h(e,'N');e.step(1.5);assert.equal(displayAcceleration(state(e).accelerationMps2),'-0.080');
 h(e,'EB');e.step(.05);assert.equal(displayAcceleration(state(e).accelerationMps2),'-1.306');
 e.step(10);assert.equal(displayAcceleration(state(e).accelerationMps2),'+0.000');
 assert.equal(displayAcceleration(-0.0001),'+0.000');assert.equal(displayAcceleration(NaN),'—');
});
test('stop in EB, N, 3 seconds, then traction',()=>{
 const e=fresh();stop(e);assert.equal(state(e).emergencyBrake,true);
 h(e,'N');assert.equal(state(e).emergencyBrakeReleasing,true);
 assert.equal(h(e,'P4').accepted,false);e.step(2.95);
 assert.equal(state(e).emergencyBrake,true);e.step(.05);
 assert.equal(state(e).emergencyBrake,false);assert.equal(state(e).emergencyBrakeReleasing,false);
 assert.equal(h(e,'P1').accepted,true);
});
test('premature N is not a release, even when N is reported again after stop',()=>{
 const e=fresh();h(e,'P4');e.step(3);h(e,'EB');h(e,'N');e.step(20);
 assert.equal(state(e).speed,0);assert.equal(state(e).emergencyBrake,true);
 h(e,'N');e.step(5);assert.equal(state(e).emergencyBrake,true);
 h(e,'EB');h(e,'N');e.step(3);assert.equal(state(e).emergencyBrake,false);
});
test('EB remains latched through B; fresh N after standstill releases',()=>{
 const e=fresh();h(e,'P4');e.step(3);h(e,'EB');h(e,'B7');e.step(15);
 h(e,'N');assert.equal(state(e).emergencyBrakeReleasing,true);e.step(3);assert.equal(state(e).emergencyBrake,false);
});
test('intermediate physical detents after stop are accepted and duplicate N does not restart',()=>{
 const e=fresh();stop(e);
 for(const p of ['B7','B6','B5','B4','B3','B2','B1','N'])assert.equal(h(e,p).accepted,true);
 e.step(2);h(e,'N');e.step(1);assert.equal(state(e).emergencyBrake,false);
});
test('leaving N cancels release; EB reapplication restarts recovery',()=>{
 const e=fresh();stop(e);h(e,'N');e.step(1);h(e,'B2');e.step(5);
 assert.equal(state(e).emergencyBrake,true);assert.equal(state(e).emergencyBrakeReleasing,false);
 h(e,'N');e.step(3);assert.equal(state(e).emergencyBrake,false);
 h(e,'EB');h(e,'N');e.step(1);h(e,'EB');e.step(5);
 assert.equal(state(e).emergencyBrake,true);h(e,'N');e.step(3);assert.equal(state(e).emergencyBrake,false);
});
test('vigilance must be acknowledged; acknowledgement is not a reset',()=>{
 const e=fresh();h(e,'P4');e.step(45);assert.equal(state(e).vigilanceTrip,true);
 h(e,'EB');e.step(60);assert.equal(state(e).speed,0);h(e,'N');e.step(4);
 assert.equal(state(e).emergencyBrake,true);assert.equal(state(e).emergencyBrakeReleasing,false);
 e.sendCommand({type:'VIGILANCE_ACKNOWLEDGE'});e.step(4);assert.equal(state(e).emergencyBrake,true);
 h(e,'EB');h(e,'N');e.step(3);assert.equal(state(e).emergencyBrake,false);
});
test('door interlock remains after brake release; pause freezes release',()=>{
 const e=fresh({startDoorsOpen:true});h(e,'EB');h(e,'N');e.step(1);e.pauseSession();
 assert.equal(e.step(20),false);assert.equal(state(e).emergencyBrake,true);
 e.resumeSession();e.step(2);assert.equal(state(e).emergencyBrake,false);
 assert.equal(h(e,'P1').accepted,false);
});
test('legacy release command, keyboard, and physical button paths removed',()=>{
 const e=fresh();h(e,'EB');
 for(const type of ['EMERGENCY_BRAKE_RESET','EMERGENCY_BRAKE_RELEASE']){
  assert.equal(e.sendCommand({type}).accepted,false);
  assert.equal(validateCommand({type,source:'2d',sessionId:'s'}).valid,false);
 }
 assert.equal(PART_BY_ID.emergencyRelease.command,null);assert.equal(normalizeKeyboard({key:'r'}),null);
 assert.equal(validateHardwareInput({controlId:'EMERGENCY_BRAKE_RELEASE',value:true,sequence:1,deviceId:'esp'}).valid,false);
});
test('2D, 3D and hardware route the same EB-to-N command through input manager',async()=>{
 for(const source of ['2d','3d','hardware']){
  const e=fresh(), sessionId=e.getSessionInfo().sessionId;
  const inputs=createInputManager({getSessionId:()=>sessionId,dispatchCommand:e.sendCommand});
  let sequence=0;
  const send=value=>inputs.submit(source==='hardware'?{source,deviceId:'esp',sequence:++sequence,controlId:'MASTER_HANDLE',value,sessionId}:{source,type:'MASTER_HANDLE_SET',value,sessionId});
  assert.equal((await send('P4')).accepted,true);e.step(3);
  assert.equal((await send('EB')).accepted,true);e.step(15);
  assert.equal((await send('N')).accepted,true);e.step(3);
  assert.equal(state(e).emergencyBrake,false);
 }
});

test('rounded 0 km/h does not permit release while the train is still moving',()=>{
 const e=fresh();h(e,'P1');e.step(.2);h(e,'EB');
 assert.ok(state(e).speed>0&&state(e).speed<.5);
 h(e,'N');e.step(4);
 assert.equal(state(e).speed,0);assert.equal(state(e).emergencyBrake,true);
});

test('separate security brake activation recovers from non-EB handle directly to N',()=>{
 const e=fresh();h(e,'P4');e.step(3);
 assert.equal(e.sendCommand({type:'EMERGENCY_BRAKE_ACTIVATE'}).accepted,true);
 e.step(15);assert.equal(state(e).speed,0);assert.equal(state(e).masterHandle,'P4');
 h(e,'N');assert.equal(state(e).emergencyBrakeReleasing,true);
 e.step(3);assert.equal(state(e).emergencyBrake,false);
});
test('vigilance penalty recovers with acknowledgement then neutral without extra EB selection',()=>{
 const e=fresh();h(e,'P4');e.step(90);
 assert.equal(state(e).vigilanceTrip,true);assert.equal(state(e).speed,0);
 e.sendCommand({type:'VIGILANCE_ACKNOWLEDGE'});
 assert.equal(state(e).emergencyBrake,true);h(e,'N');
 assert.equal(state(e).emergencyBrakeReleasing,true);e.step(3);
 assert.equal(state(e).emergencyBrake,false);
});

import {applyCabSvgLayers,CAB_LAYER_IDS} from '../packages/simulator-2d/src/core/cabSvgLayers.js';
test('2D release indicator remains ON after release, OFF while EB latched',()=>{
 const nodes=new Map(Object.values(CAB_LAYER_IDS).map(id=>[id,{style:{},setAttribute(){}}]));
 const doc={getElementById:id=>nodes.get(id)};
 const e=fresh();
 const render=()=>applyCabSvgLayers(doc,{state:state(e),sessionStatus:'RUNNING'});
 const on=id=>nodes.get(id).style.display!=='none';
 render();assert.equal(on(CAB_LAYER_IDS.releaseOn),true);
 stop(e);render();assert.equal(on(CAB_LAYER_IDS.ebOn),true);assert.equal(on(CAB_LAYER_IDS.releaseOn),false);
 h(e,'N');e.step(2.95);render();assert.equal(on(CAB_LAYER_IDS.releaseOn),false);
 e.step(.05);render();assert.equal(on(CAB_LAYER_IDS.ebOn),false);assert.equal(on(CAB_LAYER_IDS.releaseOn),true);
 e.step(5);render();assert.equal(on(CAB_LAYER_IDS.releaseOn),true);
});
