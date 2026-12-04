import test from 'node:test';
import assert from 'node:assert/strict';
import {serializeUnityState} from '../apps/web/src/components/simulation/unityState.js';
import {VIGILANCE_CONFIGURATION as config} from '../packages/simulation-engine/src/config/vigilanceConfiguration.js';
import {advanceVigilance} from '../packages/simulation-engine/src/systems/vigilanceSystem.js';
test('Unity payload includes operational indications',()=>{
 const state=serializeUnityState({speed:12, leftDoorEnabled:true, vigilanceWarning:true,vigilanceBuzzer:true,hornActive:true,emergencyBrakeReleasing:true},'RUNNING');
 assert.equal(state.speed,12);
 for(const field of ['leftDoorEnabled','vigilanceWarning','vigilanceBuzzer','hornActive','emergencyBrakeReleasing'])assert.equal(state[field],true);
 assert.equal(state.rightDoorEnabled,false);
 assert.equal(state.sessionStatus,'RUNNING');
});
test('Unity payload supports display fallback and finite numbers',()=>{
 const s=serializeUnityState({display:{speed:42,masterHandle:'P2'},distanceMeters:Infinity});
 assert.equal(s.speed,42);assert.equal(s.masterHandle,'P2');assert.equal(s.distanceMeters,0);
});
test('vigilance separates visual warning and buzzer',()=>{
 const state={speed:20,vigilanceElapsedSeconds:0,vigilanceTrip:false,emergencyBrake:false};
 const warning=advanceVigilance(state,30,config);
 assert.equal(warning.vigilanceWarning,true);assert.equal(warning.vigilanceBuzzer,false);
 const buzzer=advanceVigilance(warning,2.5,config);
 assert.equal(buzzer.vigilanceBuzzer,true);assert.equal(buzzer.emergencyBrake,false);
 const trip=advanceVigilance(buzzer,2.5,config);
 assert.equal(trip.vigilanceTrip,true);assert.equal(trip.emergencyBrake,true);assert.equal(trip.vigilanceBuzzer,false);
});
