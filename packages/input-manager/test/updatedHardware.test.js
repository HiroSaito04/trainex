import test from 'node:test';import assert from 'node:assert/strict';
import {mapControlToCommand} from '../src/mappings/controlMappings.js';
test('obsolete release rejected; master handle and vigilance normalize',()=>{
 assert.equal(mapControlToCommand('EMERGENCY_BRAKE_RELEASE',null),null);
 assert.deepEqual(mapControlToCommand('MASTER_HANDLE','B7'),{type:'MASTER_HANDLE_SET',value:'B7'});
 assert.deepEqual(mapControlToCommand('VIGILANCE_ACKNOWLEDGE',null),{type:'VIGILANCE_ACKNOWLEDGE',value:null});
});
