import Button from "../common/Button.jsx";

const controls = [
  "Train Management System (TMS)",
  "Master Control Handle (MCH)",
  "Vigilance Acknowledgement Button",
  "All Doors Closed Indicating Lamp",
  "Emergency Break Buttons",
  "Door Control Buttons",
  "Horn Button",
  "Sound Chime",
];

export default function SimulatorPreview() {
  return (
    <section
      className="section home-cabin-section"
      aria-labelledby="home-cabin-title"
    >
      <div className="home-cabin-copy">
        <p className="eyebrow">FUNCTIONAL DRIVER CAB COMPONENTS</p>
        <h2 id="home-cabin-title">Get to know the controls.</h2>
        <p className="lead">
          Built around NSCR commuter train driver cabin controls, TRAINEX
          connects guided learning with hands-on simulation.
        </p>
        <div className="action-row">
          <Button to="/learn?view=components">
            Explore cabin components <span aria-hidden="true">↗</span>
          </Button>
          <Button to="/hardware" variant="secondary">
            Hardware connection
          </Button>
        </div>
      </div>
      <div className="panel list-panel home-control-panel">
        <div className="home-control-heading">
          <span>Cabin Components</span>
          <span aria-hidden="true" className="home-control-indicator" />
        </div>
        <div className="home-control-grid">
          {controls.map((name, index) => (
            <div className="numbered-row" key={name}>
              <span>{String(index + 1).padStart(2, "0")}</span>
              <strong>{name}</strong>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
