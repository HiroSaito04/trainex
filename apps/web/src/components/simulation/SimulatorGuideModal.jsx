import { useEffect, useRef, useState } from "react";

const mediaQuery =
  "(pointer:coarse), (any-pointer:coarse) and (max-width:900px)";
const desktopControls = [
  ["W / A / S / D", "Move the camera forward, left, backward and right."],
  ["Q / E", "Move the camera vertically."],
  ["Right mouse drag", "Rotate the camera to look around."],
  ["Left click", "Operate the modeled cabin buttons."],
  ["Left drag", "Move the master handle through its detents."],
  ["Hold horn", "Sound the horn; release to stop."],
];
const mobileControls = [
  ["Left D-pad", "Move forward, backward, left or right."],
  ["Right circular pad", "Drag to rotate the camera. Release to stop."],
  ["Tap", "Operate the modeled cabin buttons."],
  ["Drag master handle", "Select the desired detent directly."],
  ["Hold horn", "Sound the horn; release to stop."],
];
export default function SimulatorGuideModal({ onClose }) {
  const dialog = useRef(null);
  const [device, setDevice] = useState(() =>
    window.matchMedia(mediaQuery).matches ? "mobile" : "pc",
  );
  useEffect(() => {
    dialog.current?.showModal();
  }, []);
  const controls = device === "mobile" ? mobileControls : desktopControls;
  return (
    <dialog
      ref={dialog}
      className="trainex-guide-dialog"
      onCancel={(e) => {
        e.preventDefault();
        onClose();
      }}
      aria-label="Control guide"
    >
      <header>
        <div>
          <small>TRAINEX · 3D SIMULATOR</small>
          <h2>Control guide</h2>
        </div>
        <button type="button" onClick={onClose} aria-label="Close guide">
          ×
        </button>
      </header>
      <div
        className="trainex-guide-devices"
        role="group"
        aria-label="Control device"
      >
        <button
          type="button"
          aria-pressed={device === "pc"}
          onClick={() => setDevice("pc")}
        >
          PC
        </button>
        <button
          type="button"
          aria-pressed={device === "mobile"}
          onClick={() => setDevice("mobile")}
        >
          Mobile
        </button>
      </div>
      <dl className="trainex-guide-controls">
        {controls.map(([control, description]) => (
          <div key={control}>
            <dt>{control}</dt>
            <dd>{description}</dd>
          </div>
        ))}
      </dl>
    </dialog>
  );
}
