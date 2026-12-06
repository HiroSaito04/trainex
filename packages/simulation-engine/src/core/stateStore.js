import { selectDisplayState } from '../state/stateSelectors.js';
import { TRAIN_DYNAMICS } from '../config/trainDynamics.js';
import { accelerationDemand } from '../systems/accelerationDemand.js';

function freezeSnapshot(state,dynamics) {
  const next={...state,accelerationDemandMps2:accelerationDemand(state,dynamics)};
  return Object.freeze({...next,display:selectDisplayState(next)});
}

export function createStateStore(initialState,dynamics=TRAIN_DYNAMICS) {
  let snapshot = freezeSnapshot(initialState,dynamics);
  const listeners = new Set();
  return {
    getState: () => snapshot,
    setState(nextState) {
      const next = freezeSnapshot(nextState,dynamics);
      snapshot = next;
      for (const listener of [...listeners]) listener(next);
      return next;
    },
    subscribe(listener) {
      if (typeof listener !== 'function') throw new TypeError('Listener must be a function');
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}
