import "../assets/styles/pages/home.css";
import HeroSection from "../components/home/HeroSection.jsx";
import FeatureCards from "../components/home/FeatureCards.jsx";
import SimulatorPreview from "../components/home/SimulatorPreview.jsx";

export default function HomePage() {
  return (
    <div className="trainex-home">
      <HeroSection />
      <div className="container home-content">
        <FeatureCards />
        <SimulatorPreview />
      </div>
    </div>
  );
}
