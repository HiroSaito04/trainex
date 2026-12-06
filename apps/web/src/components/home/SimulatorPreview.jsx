import Button from "../common/Button.jsx";

// Twelve manuscript-scope components grouped into eight readable systems.
const controls = [
  "Train Management System (TMS)",
  "Master Control Handle (including EB)",
  "Horn Button",
  "Vigilance Acknowledgement Button",
  "Left Door Enable, Open and Close",
  "Right Door Enable, Open and Close",
  "All Doors Closed Indicating Lamp",
  "Security Brake Pushbutton (documented scope)",
];

export default function SimulatorPreview() {
  return (
    <section className="section home-cabin-section" aria-labelledby="home-cabin-title">
      <div className="home-cabin-copy">
        <p className="eyebrow">DOCUMENTED DRIVER CAB COMPONENTS</p>
        <h2 id="home-cabin-title">Get to know the controls.</h2>
        <p className="lead">Built around NSCR commuter train driver cabin controls, TRAINEX connects guided learning with hands-on simulation.</p>
        <div className="action-row">
          <Button to="/learn?view=components">Explore cabin components <span aria-hidden="true">↗</span></Button>
          <Button to="/hardware" variant="secondary">Hardware connection</Button>
        </div>
      </div>
      <div className="panel list-panel home-control-panel">
        <div className="home-control-heading"><span>Cabin systems</span><span aria-hidden="true" className="home-control-indicator"/></div>
        <div className="home-control-grid">
          {controls.map((name, index) => (
            <div className="numbered-row" key={name}><span>{String(index + 1).padStart(2, "0")}</span><strong>{name}</strong></div>
          ))}
        </div>
        <p className="home-control-source">The component table also identifies the Driver Cab Chime as an audio output. Security Brake Pushbutton is in the manuscript scope; its separate virtual button mapping is not yet confirmed across both simulators.</p>
      </div>
    </section>
  );
}
