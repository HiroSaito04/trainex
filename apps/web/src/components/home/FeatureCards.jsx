import { useEffect, useRef } from "react";
import { Link } from "react-router-dom";

const features = [
  {
    title: "2D Driver Controls",
    description:
      "Learn the controls through a simplified, accessible interactive panel.",
    to: "/simulators?view=2d",
    label: "Open 2D simulator",
    type: "panel",
    number: "01",
  },
  {
    title: "3D Cabin Exploration",
    description:
      "Step inside the driver's workspace and interact with supported cabin components.",
    to: "/simulators?view=3d",
    label: "Enter 3D cabin",
    type: "cube",
    number: "02",
  },
  {
    title: "Training Scenarios",
    description:
      "Practise structured driver-control exercises using the simulators.",
    to: "/train",
    label: "Browse scenarios",
    type: "check",
    number: "03",
  },
];

function FeatureIcon({ type }) {
  return (
    <svg
      viewBox="0 0 48 48"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {type === "panel" ? (
        <>
          <rect x="6" y="10" width="36" height="28" rx="3" />
          <path d="M11 16h26M17 22v10M13 26h8M27 22h10M27 28h10M27 33h6" />
        </>
      ) : type === "cube" ? (
        <>
          <path d="m24 5 17 10v19L24 44 7 34V15L24 5Zm0 20 17-10M24 25 7 15M24 25v19" />
          <path d="m16 10 17 10" opacity=".5" />
        </>
      ) : (
        <>
          <rect x="10" y="8" width="28" height="34" rx="3" />
          <path d="M19 8V5h10v3M16 19l3 3 5-6M28 19h5M16 30l3 3 5-6M28 30h5" />
        </>
      )}
    </svg>
  );
}

function Car({ feature, repeated = false }) {
  const { title, description, to, label, type, number } = feature;
  return (
    <div className="tx-car">
      <Link
        className={`panel feature-card home-feature home-feature--${type}`}
        to={to}
        tabIndex={repeated ? -1 : undefined}
        onMouseDown={repeated ? (event) => event.preventDefault() : undefined}
      >
        <div className="home-feature-top">
          <div className="feature-icon">
            <FeatureIcon type={type} />
          </div>
          <span className="home-feature-number" aria-hidden="true">
            {number}
          </span>
        </div>
        <h3>{title}</h3>
        <p>{description}</p>
        <span className="card-link home-feature-link">
          {label}
          <span aria-hidden="true">↗</span>
        </span>
      </Link>
      <div className="tx-car-running" aria-hidden="true">
        <i />
        <i />
      </div>
    </div>
  );
}

const TRAIN_SPEED = 78; // CSS pixels per second, independent of refresh rate.

export default function FeatureCards() {
  const rail = useRef(null);
  const viewport = useRef(null);
  const original = useRef(null);

  useEffect(() => {
    const el = rail.current;
    const scroll = viewport.current;
    const group = original.current;
    if (!el || !scroll || !group) return;

    const motion = window.matchMedia("(prefers-reduced-motion: reduce)");
    let visible = !window.IntersectionObserver;
    let frame = 0;
    let lastTime = 0;
    let position = scroll.scrollLeft;
    let lastWritten = position;
    let cycle = 0;
    let disposed = false;

    const canRun = () =>
      !disposed && visible && !document.hidden && !motion.matches && cycle > 0;

    function stop() {
      if (frame) cancelAnimationFrame(frame);
      frame = 0;
      lastTime = 0;
      el.dataset.running = "false";
    }
    function sync() {
      if (!canRun()) {
        stop();
        return;
      }
      if (!frame) {
        position = scroll.scrollLeft;
        lastWritten = position;
        lastTime = 0;
        el.dataset.running = "true";
        frame = requestAnimationFrame(tick);
      }
    }
    function tick(now) {
      frame = 0;
      if (!canRun()) {
        stop();
        return;
      }
      // Keep subpixel progress even where scrollLeft is rounded by the browser.
      const actual = scroll.scrollLeft;
      if (Math.abs(actual - lastWritten) > 1.5) position = actual;
      if (lastTime) {
        const dt = Math.min(50, now - lastTime) / 1000;
        position = (position + TRAIN_SPEED * dt) % cycle;
        scroll.scrollLeft = position;
        lastWritten = scroll.scrollLeft;
      }
      lastTime = now;
      frame = requestAnimationFrame(tick);
    }
    function measure() {
      cycle = group.getBoundingClientRect().width;
      if (motion.matches) {
        stop();
      } else {
        sync();
      }
    }
    function onMotion() {
      if (motion.matches) stop();
      measure();
    }

    const observer = window.IntersectionObserver
      ? new IntersectionObserver(
          ([entry]) => {
            visible = entry.isIntersecting;
            sync();
          },
          { threshold: 0.01 },
        )
      : null;
    observer?.observe(el);
    const resize = window.ResizeObserver ? new ResizeObserver(measure) : null;
    resize?.observe(group);
    resize?.observe(scroll);
    window.addEventListener("resize", measure, { passive: true });
    document.addEventListener("visibilitychange", sync);
    motion.addEventListener?.("change", onMotion);
    measure();

    return () => {
      disposed = true;
      stop();
      observer?.disconnect();
      resize?.disconnect();
      window.removeEventListener("resize", measure);
      document.removeEventListener("visibilitychange", sync);
      motion.removeEventListener?.("change", onMotion);
    };
  }, []);

  return (
    <section
      className="section home-features"
      id="home-explore"
      aria-labelledby="home-explore-title"
    >
      <div className="home-section-heading">
        <div>
          <p className="eyebrow">EXPLORE TRAINEX</p>
          <h2 id="home-explore-title">Choose your experience.</h2>
        </div>
        <Link to="/learn" className="home-section-link">
          Learning materials <span aria-hidden="true">↗</span>
        </Link>
      </div>
      <div className="tx-consist" ref={rail}>
        <div
          className="tx-consist-scroll"
          ref={viewport}
          tabIndex={0}
          role="region"
          aria-label="Train-car learning features; scroll horizontally to explore"
        >
          <div className="tx-consist-track">
            <div className="tx-consist-group" ref={original}>
              {features.map((feature) => (
                <Car key={feature.to} feature={feature} />
              ))}
            </div>
            <div
              className="tx-consist-group tx-consist-copy"
              aria-hidden="true"
            >
              {features.map((feature) => (
                <Car key={feature.to} feature={feature} repeated />
              ))}
            </div>
          </div>
        </div>
        <div className="tx-consist-rail" aria-hidden="true" />
      </div>
    </section>
  );
}
