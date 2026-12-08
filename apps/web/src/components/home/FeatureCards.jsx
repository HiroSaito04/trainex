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

export default function FeatureCards() {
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
      <div className="card-grid home-feature-grid">
        {features.map(({ title, description, to, label, type, number }) => (
          <Link
            className={`panel feature-card home-feature home-feature--${type}`}
            key={to}
            to={to}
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
        ))}
      </div>
    </section>
  );
}
