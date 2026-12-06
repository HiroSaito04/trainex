import { tractionNotchDemand } from './tractionSystem.js';
import { serviceNotchDemand } from './brakingSystem.js';

// Nominal accepted control demand, not measured acceleration or permission to move.
// A latched emergency brake overrides the handle until release completes.
export function accelerationDemand(state,dynamics){
 if(state.emergencyBrake||state.masterHandle==='EB')return -dynamics.emergencyBrakeDecelerationMps2;
 if(/^P[1-4]$/.test(state.masterHandle))return tractionNotchDemand(state.masterHandle,dynamics);
 if(/^B[1-7]$/.test(state.masterHandle))return serviceNotchDemand(state.masterHandle,dynamics);
 return 0;
}
