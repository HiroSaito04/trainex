import test from 'node:test';
import assert from 'node:assert/strict';
import {createEngine} from '@trainex/simulation-engine';

const input=(engine,type,value)=>engine.sendCommand({type,value,sessionId:engine.getSessionInfo().sessionId,source:'3d'});
test('web session starts with both passenger door banks open and lamp dark',()=>{
 const engine=createEngine({startDoorsOpen:true});engine.startSession();const s=engine.getState();
 assert.equal(s.leftDoorState,'OPEN');assert.equal(s.rightDoorState,'OPEN');assert.equal(s.allDoorsClosed,false);
 assert.equal(input(engine,'MASTER_HANDLE_SET','P4').accepted,false);
 engine.destroy();
});
test('doors close independently, traction follows authoritative engine and train travels',()=>{
 const engine=createEngine({startDoorsOpen:true});engine.startSession();
 assert.equal(input(engine,'DOOR_CLOSE_REQUEST','LEFT').accepted,true);
 engine.step(3.2);assert.equal(engine.getState().allDoorsClosed,false);
 assert.equal(input(engine,'DOOR_CLOSE_REQUEST','RIGHT').accepted,true);
 engine.step(3.2);assert.equal(engine.getState().allDoorsClosed,true);
 assert.equal(input(engine,'MASTER_HANDLE_SET','P4').accepted,true);
 engine.step(5);assert(engine.getState().distanceMeters>0);
 engine.destroy();
});
test('emergency brake applies automatically at EB and resets by returning master to N at rest',()=>{
 const e=createEngine({startDoorsOpen:true});e.startSession();
 input(e,'DOOR_CLOSE_REQUEST','LEFT');input(e,'DOOR_CLOSE_REQUEST','RIGHT');e.step(3.2);
 input(e,'MASTER_HANDLE_SET','P4');e.step(5);
 assert.equal(input(e,'MASTER_HANDLE_SET','EB').accepted,true);assert.equal(e.getState().emergencyBrake,true);
 assert.equal(input(e,'MASTER_HANDLE_SET','N').accepted,true);
 e.step(10);assert.equal(e.getState().speed,0);e.step(3.1);
 assert.equal(e.getState().emergencyBrake,false);e.destroy();
});
