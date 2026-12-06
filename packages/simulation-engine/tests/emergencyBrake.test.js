import test from 'node:test';
import assert from 'node:assert/strict';
import { createEngine } from '../src/index.js';

test('emergency brake overrides traction; premature N cannot release at standstill', () => {
  const e = createEngine();
  e.startSession();
  e.sendCommand({ type: 'MASTER_HANDLE_SET', value: 'P3' });
  e.step(4);
  const before=e.getState().speed;
  assert.equal(e.sendCommand({type:'EMERGENCY_BRAKE_ACTIVATE'}).accepted,true);
  e.step(.5);
  assert.ok(e.getState().speed<before);
  assert.equal(e.getState().display.emergencyBrake,true);
  assert.equal(e.sendCommand({type:'MASTER_HANDLE_SET',value:'P3'}).accepted,false);
  e.sendCommand({type:'MASTER_HANDLE_SET',value:'N'});
  e.step(15);
  assert.equal(e.getState().speed,0);
  assert.equal(e.getState().emergencyBrake,true);
  assert.equal(e.sendCommand({type:'EMERGENCY_BRAKE_RESET'}).accepted,false);
  assert.equal(e.sendCommand({type:'EMERGENCY_BRAKE_RELEASE'}).accepted,false);
  e.sendCommand({type:'MASTER_HANDLE_SET',value:'EB'});
  e.sendCommand({type:'MASTER_HANDLE_SET',value:'N'});
  e.step(3);
  assert.equal(e.getState().emergencyBrake,false);
});
