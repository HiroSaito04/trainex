import { useSyncExternalStore } from "react";
import UnityCabViewer from "./UnityCabViewer.jsx";
import { audioService } from "../../services/audioService.js";
import {
  subscribeTrainex,
  getTrainexSnapshot,
  sendTrainexInput,
  startTrainexSession,
  pauseTrainexSession,
  resumeTrainexSession,
  resetTrainexSession,
  endTrainexSession,
} from "../../integrations/trainexClient.js";

// Both views use ONE shared simulation state. Only the display technology changes.
const sessionActions = {
  start: (...args) => {
    audioService.setCabinWelcomeEnabled(true);
    void audioService.enable().catch(() => {});
    return startTrainexSession(...args);
  },
  pause: pauseTrainexSession,
  resume: (...args) => {
    void audioService.enable().catch(() => {});
    return resumeTrainexSession(...args);
  },
  reset: resetTrainexSession,
  end: endTrainexSession,
};
export default function Trainex3DConnected({ visible = true }) {
  const snap = useSyncExternalStore(
    subscribeTrainex,
    getTrainexSnapshot,
    getTrainexSnapshot,
  );
  const shared = {
    trainState: snap.trainState,
    ready: snap.ready,
    sessionId: snap.sessionId,
    sessionStatus: snap.sessionStatus,
    sendInput: sendTrainexInput,
    sessionActions,
  };
  return <UnityCabViewer {...shared} visible={visible} />;
}
