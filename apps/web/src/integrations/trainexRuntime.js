import { createEngine } from "@trainex/simulation-engine";
import { createInputManager } from "@trainex/input-manager";

import { registerTrainexRuntime } from "./trainexClient.js";

let installation = null;

export function initializeTrainexRuntime() {
  if (installation) {
    return installation;
  }

  // One authoritative engine instance.
  const engine = createEngine({
    autoTick: true,
    // Both the 2D and 3D web views begin each TRAINEX session with doors open.
    startDoorsOpen: true,
  });

  // All operating commands pass through this manager.
  const inputManager = createInputManager({
    dispatchCommand: (command) => engine.sendCommand(command),

    getSessionId: () => engine.getSessionInfo().sessionId,
  });

  let lastStartOptions = {};
  let resetInFlight = null;

  const runtime = {
    getState() {
      return engine.getState();
    },

    subscribe(listener) {
      return engine.subscribe(listener);
    },

    getSessionStatus() {
      return engine.getSessionStatus();
    },

    getSessionInfo() {
      return engine.getSessionInfo();
    },

    sendCommand(command) {
      return inputManager.submit(command);
    },

    startSession(options = {}) {
      lastStartOptions = { ...options };
      inputManager.resetSequenceHistory();
      return engine.startSession(options);
    },

    pauseSession() {
      return engine.pauseSession();
    },

    resumeSession() {
      return engine.resumeSession();
    },

    resetSession() {
      if (resetInFlight) return resetInFlight;
      // End/start is the working lifecycle; keep the existing engine and Unity instance.
      resetInFlight = (async () => {
        const ended = await engine.endSession();
        if (ended?.accepted === false) return ended;
        inputManager.resetSequenceHistory();
        return await engine.startSession(lastStartOptions);
      })().finally(() => {
        resetInFlight = null;
      });
      return resetInFlight;
    },

    async endSession() {
      const result = await engine.endSession();
      if (result?.accepted !== false) {
        inputManager.resetSequenceHistory();
        lastStartOptions = {};
        console.info("[TRAINEX session] End accepted; transient input history cleared");
      }
      return result;
    },

    destroy() {
      engine.destroy();
    },
  };

  const unregister = registerTrainexRuntime(runtime);

  installation = {
    engine,
    inputManager,
    runtime,

    dispose() {
      if (installation !== this) return;

      unregister();
      engine.destroy();
      installation = null;
    },
  };

  return installation;
}

// Clean up if Vite replaces this module during development.
if (import.meta.hot) {
  import.meta.hot.dispose(() => {
    installation?.dispose();
  });
}
