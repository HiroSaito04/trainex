import { useEffect, useRef } from "react";
import Button from "../common/Button.jsx";
import "./SimulatorPreview.css";

const controls = [
  { name: "Train Management System (TMS)", icon: "screen" },
  { name: "Master Control Handle (MCH)", icon: "handle" },
  { name: "Vigilance Acknowledgement Button", icon: "vigilance" },
  { name: "All Doors Closed Indicating Lamp", icon: "lamp" },
  { name: "Emergency Brake Buttons", icon: "brake" },
  { name: "Door Control Buttons", icon: "doors" },
  { name: "Horn Button", icon: "horn" },
  { name: "Sound Chime", icon: "chime" },
];

// Schematic illustrations, not representations of actual switch positions.
function ControlIcon({ type }) {
  const shapes = {
    screen: <><rect x="3" y="4" width="26" height="20" rx="2"/><path d="M6 8h20v12H6zM9 16l4-4 4 3 6-5M12 28h8M16 24v4"/></>,
    handle: <><path d="M5 24h22l2 4H3zM9 24v-5a7 7 0 0 1 14 0v5M16 19l7-11"/><rect x="20" y="3" width="10" height="6" rx="2" transform="rotate(-28 25 6)"/><path d="M6 13l2 2M16 9v3M26 14l-2 2"/></>,
    vigilance: <><circle cx="16" cy="16" r="12"/><circle cx="16" cy="16" r="8"/><path d="m12 16 3 3 5-6"/></>,
    lamp: <><rect x="6" y="6" width="20" height="20" rx="4"/><circle cx="16" cy="16" r="5"/><path d="M16 1v2M16 29v2M1 16h2M29 16h2"/></>,
    brake: <><rect x="4" y="22" width="24" height="5" rx="1"/><path d="M10 22v-6h12v6M6 15v-3a10 10 0 0 1 20 0v3z"/><path d="M16 6v4"/></>,
    doors: <><rect x="4" y="4" width="24" height="24" rx="2"/><path d="M16 4v24M13 16H7m0 0 3-3m-3 3 3 3M19 16h6m0 0-3-3m3 3-3 3"/></>,
    horn: <><path d="M4 12h6l13-6v20l-13-6H4zM10 20l2 7h4l-2-5M27 11l3-2M27 16h4M27 21l3 2"/></>,
    chime: <><path d="M7 23h18l-3-5v-6a6 6 0 0 0-12 0v6zM13 26a3 3 0 0 0 6 0M16 3v3M6 7l-3 4M26 7l3 4"/></>,
  };
  return (
    <svg viewBox="0 0 32 32" fill="none" stroke="currentColor" strokeWidth="1.65"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">
      {shapes[type]}
    </svg>
  );
}

// Only animate content that starts below the viewport. Each item enters once
// per mount, so reversing scroll never hides or resets already revealed cards.
function setupCabinReveal(section) {
  if (!section || typeof IntersectionObserver !== "function") return;
  const motion = window.matchMedia("(prefers-reduced-motion: reduce)");
  if (motion.matches) return;

  const items = [...section.querySelectorAll("[data-cab-motion]")];
  const pending = new Set();
  const reveal = (item) => {
    if (!pending.delete(item)) return;
    item.dataset.cabReveal = "entered";
    observer.unobserve(item);
  };
  const observer = new IntersectionObserver((entries) => {
    for (const entry of entries) {
      if (entry.isIntersecting) reveal(entry.target);
    }
  }, { threshold: 0.08 });

  // Do not hide content already visible (e.g. restored scroll position).
  const viewportBottom = window.innerHeight || document.documentElement.clientHeight;
  for (const item of items) {
    if (item.getBoundingClientRect().top >= viewportBottom) {
      pending.add(item);
      item.dataset.cabReveal = "pending";
      observer.observe(item);
    }
  }

  // Keyboard navigation must never wait for a decorative animation.
  const onFocus = (event) => {
    const item = event.target.closest?.("[data-cab-motion]");
    if (item && section.contains(item)) reveal(item);
  };
  const onMotionChange = (event) => {
    if (!event.matches) return;
    for (const item of pending) {
      delete item.dataset.cabReveal;
    }
    pending.clear();
    observer.disconnect();
    for (const item of items) delete item.dataset.cabReveal;
  };
  section.addEventListener("focusin", onFocus);
  if (motion.addEventListener) motion.addEventListener("change", onMotionChange);
  else motion.addListener?.(onMotionChange);

  return () => {
    observer.disconnect();
    section.removeEventListener("focusin", onFocus);
    if (motion.removeEventListener) motion.removeEventListener("change", onMotionChange);
    else motion.removeListener?.(onMotionChange);
    for (const item of items) delete item.dataset.cabReveal;
  };
}

export default function SimulatorPreview() {
  const sectionRef = useRef(null);
  useEffect(() => setupCabinReveal(sectionRef.current), []);
  return (
    <section ref={sectionRef} className="section home-cabin-section tx-cab" aria-labelledby="home-cabin-title">
      <div className="tx-cab-copy">
        <p className="tx-cab-kicker" data-cab-motion="kicker"><span aria-hidden="true" />Functional driver cab components</p>
        <h2 id="home-cabin-title" data-cab-motion="heading">Get to know the <span>controls.</span></h2>
        <p className="tx-cab-lead" data-cab-motion="lead">
          Built around NSCR commuter train driver cabin controls, TRAINEX connects guided learning with hands-on simulation.
        </p>
        <div className="tx-cab-actions" data-cab-motion="actions">
          <Button to="/learn?view=components">Explore components <span aria-hidden="true">↗</span></Button>
          <Button to="/hardware" variant="secondary">Hardware connection</Button>
        </div>
      </div>
      <div className="tx-cab-panel" aria-labelledby="tx-cab-panel-title">
        <div className="tx-cab-panel-head" data-cab-motion="panel-head">
          <h3 id="tx-cab-panel-title">Cabin components</h3>
          <span className="tx-cab-count">08 <span>components</span></span>
        </div>
        <ul className="tx-cab-grid" role="list">
          {controls.map(({ name, icon }, index) => (
            <li className="tx-cab-tile" key={icon} data-cab-motion="tile">
              <div className="tx-cab-tile-top">
                <span className="tx-cab-icon"><ControlIcon type={icon} /></span>
                <span className="tx-cab-number" aria-hidden="true">{String(index + 1).padStart(2, "0")}</span>
              </div>
              <span className="tx-cab-name">{name}</span>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
