import { useEffect, useId, useRef, useState } from "react";
import SimulatorGuideModal from "./SimulatorGuideModal.jsx";
import "../../assets/styles/components/UnityCabViewer.css";
import "../../assets/styles/components/SimulatorOverlay.css";
import "../../assets/styles/components/SimulatorFrame.css";

function SimulationMenuIcon({ name }) {
  const props = {
    width: 20,
    height: 20,
    viewBox: "0 0 24 24",
    fill: "none",
    stroke: "currentColor",
    strokeWidth: 2,
    strokeLinecap: "round",
    strokeLinejoin: "round",
    "aria-hidden": true,
  };
  return (
    <svg {...props}>
      {name === "menu" && <path d="M4 6h16M4 12h16M4 18h16" />}
      {name === "close" && <path d="m6 6 12 12M18 6 6 18" />}
      {name === "play" && (
        <path d="m8 5 12 7-12 7Z" fill="currentColor" stroke="none" />
      )}
      {name === "download" && <path d="M12 3v12m-5-5 5 5 5-5M4 17v4h16v-4" />}
      {name === "pause" && <path d="M8 5v14M16 5v14" strokeWidth="4" />}
      {name === "reset" && (
        <>
          <path d="M3 11a9 9 0 1 1 3 7" />
          <path d="M3 4v7h7" />
        </>
      )}
      {name === "end" && (
        <rect
          x="6"
          y="6"
          width="12"
          height="12"
          rx="1.5"
          fill="currentColor"
          stroke="none"
        />
      )}
      {name === "guide" && (
        <>
          <path d="M12 6v15M3 4c4-1 7 0 9 2 2-2 5-3 9-2v15c-4-1-7 0-9 2-2-2-5-3-9-2Z" />
        </>
      )}
      {name === "expand" && <path d="M9 3H3v6m12-6h6v6M3 15v6h6m12-6v6h-6" />}
    </svg>
  );
}

export default function SimulatorOverlay({
  loaded,
  busy,
  booting = false,
  launchLabel = "START SIMULATION",
  launchAction = "start",
  launchDisabled = false,
  launchHint = "",
  status,
  onAction,
  viewport,
  mode = "3d",
  guidesEnabled = true,
  onGuidesChange,
  explanationsEnabled = true,
  onExplanationsChange,
  displaysOnly = false,
  onDisplaysOnlyChange,
  children,
}) {
  const [open, setOpen] = useState(false);
  const [guide, setGuide] = useState(false);
  const id = useId();
  const active = status === "RUNNING" || status === "PAUSED";
  const idle = status === "IDLE" || status === "ENDED" || !status;
  const disabled = busy || !loaded || !active;
  const paused = status === "PAUSED";
  const menuRef = useRef(null);
  const buttonRef = useRef(null);
  useEffect(() => {
    if (!open) return;
    const close = (e) => {
      if (!menuRef.current?.contains(e.target)) setOpen(false);
    };
    const escape = (e) => {
      if (e.key === "Escape") {
        setOpen(false);
        buttonRef.current?.focus();
      }
    };
    document.addEventListener("pointerdown", close);
    document.addEventListener("keydown", escape);
    return () => {
      document.removeEventListener("pointerdown", close);
      document.removeEventListener("keydown", escape);
    };
  }, [open]);
  const changeGuides = () => onGuidesChange?.(!guidesEnabled);
  const openGuide = () => {
    setOpen(false);
    setGuide(true);
  };
  const action = (name) => {
    setOpen(false);
    void onAction(name);
  };
  return (
    <>
      {(!loaded || idle) && !booting && (
        <div className="t3d-start-overlay">
          <div className="t3d-launch-panel">
            <button
              type="button"
              className="t3d-start-button"
              disabled={busy || launchDisabled}
              onClick={() => action(launchAction)}
            >
              <SimulationMenuIcon name={launchAction === "download" ? "download" : "play"} />
              <span>{launchLabel}</span>
              <span className="t3d-launch-chevron" aria-hidden="true"></span>
            </button>
            <span className="t3d-launch-hint">
              {busy ? "Starting Session…" : launchHint}
            </span>
          </div>
        </div>
      )}
      <div className="t3d-game-menu" ref={menuRef}>
        <button
          ref={buttonRef}
          type="button"
          className="t3d-menu-toggle"
          aria-label={open ? "Close simulation menu" : "Open simulation menu"}
          aria-expanded={open}
          aria-controls={id}
          onClick={() => setOpen((v) => !v)}
        >
          <SimulationMenuIcon name={open ? "close" : "menu"} />
        </button>
        {open && (
          <div
            id={id}
            className="t3d-session-drawer"
            role="group"
            aria-label="Simulation controls"
            tabIndex={0}
          >
            <button
              type="button"
              disabled={disabled}
              onClick={() => action(paused ? "resume" : "pause")}
            >
              <SimulationMenuIcon name={paused ? "play" : "pause"} />
              {paused ? "Resume" : "Pause"}
            </button>
            <button
              type="button"
              disabled={disabled}
              onClick={() => action("reset")}
            >
              <SimulationMenuIcon name="reset" />
              Reset
            </button>
            <button
              type="button"
              disabled={disabled}
              className="t3d-menu-end"
              onClick={() => action("end")}
            >
              <SimulationMenuIcon name="end" />
              End
            </button>
            <button
              type="button"
              onClick={() => {
                setOpen(false);
                void viewport.toggleExpanded();
              }}
            >
              <SimulationMenuIcon
                name={viewport.expanded ? "close" : "expand"}
              />
              {viewport.expanded ? "Exit fullscreen" : "Expand"}
            </button>
            {mode === "2d" && onDisplaysOnlyChange && (
              <button
                type="button"
                aria-pressed={displaysOnly}
                onClick={() => {
                  setOpen(false);
                  onDisplaysOnlyChange();
                }}
              >
                <SimulationMenuIcon name="expand" />
                {displaysOnly ? "Full cab view" : "Displays only view"}
              </button>
            )}
            {mode === "3d" ? (
              <button type="button" onClick={openGuide}>
                <SimulationMenuIcon name="guide" />
                Guide
              </button>
            ) : (
              <div
                className="trainex-help-switches"
                role="group"
                aria-label="Help preferences"
              >
                <button
                  type="button"
                  role="switch"
                  aria-label="Guide"
                  aria-checked={guidesEnabled}
                  className="trainex-help-switch"
                  onClick={changeGuides}
                >
                  <span>Guide</span>
                  <span className="trainex-switch-value" aria-hidden="true">
                    {guidesEnabled ? "On" : "Off"}
                  </span>
                </button>
                <button
                  type="button"
                  role="switch"
                  aria-label="Explanation"
                  aria-checked={explanationsEnabled}
                  className="trainex-help-switch"
                  onClick={() => onExplanationsChange?.(!explanationsEnabled)}
                >
                  <span>Explanation</span>
                  <span className="trainex-switch-value" aria-hidden="true">
                    {explanationsEnabled ? "On" : "Off"}
                  </span>
                </button>
              </div>
            )}
            {children}
          </div>
        )}
      </div>
      {mode === "3d" && guide && (
        <SimulatorGuideModal
          onClose={() => {
            setGuide(false);
            buttonRef.current?.focus();
          }}
        />
      )}
    </>
  );
}
