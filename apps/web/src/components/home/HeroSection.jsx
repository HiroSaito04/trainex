import Button from "../common/Button.jsx";
import BrandWordmark from "../common/BrandWordmark.jsx";

export default function HeroSection() {
  return (
    <section className="hero home-hero" aria-labelledby="home-hero-title">
      <figure className="home-hero-image">
        <img
          src="/trainex-cabin-cover-v2.webp"
          width="1648"
          height="928"
          alt="TRAINEX driver cabin with control desk and railway view"
          fetchPriority="high"
        />
      </figure>
      <div className="home-hero-overlay" aria-hidden="true" />
      <div className="hero-copy home-hero-copy">
        <div className="home-hero-brand">
          <img src="/icon-192.png" alt="" width="48" height="48" />
          <BrandWordmark className="hero-wordmark" />
        </div>
        <p className="home-kicker">
          <span aria-hidden="true" /> DRIVER CAB SIMULATION
        </p>
        <h1 id="home-hero-title">
          Take the
          <br className="home-hero-break" /> driver's seat.
        </h1>
        <p className="lead">
          Explore the NSCR commuter train cabin, practise driver controls and
          build familiarity with railway operating procedures.
        </p>
        <div className="action-row home-hero-actions">
          <Button to="/simulators?view=3d">
            <svg
              viewBox="0 0 24 24"
              width="18"
              height="18"
              fill="currentColor"
              aria-hidden="true"
            >
              <path d="m8 5 12 7-12 7z" />
            </svg>{" "}
            Launch 3D Simulator
          </Button>
          <Button to="/simulators?view=2d" variant="secondary">
            Explore 2D Controls <span aria-hidden="true">↗</span>
          </Button>
        </div>
        <a className="home-hero-learn" href="#home-explore">
          Explore learning and training <span aria-hidden="true">↓</span>
        </a>
      </div>
    </section>
  );
}
