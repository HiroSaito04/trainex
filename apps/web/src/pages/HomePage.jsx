import { useEffect, useRef } from "react";
import "../assets/styles/pages/home.css";
import "../components/home/HomeRail.css";
import TrainShowcase from "../components/home/TrainShowcase.jsx";
import HeroSection from "../components/home/HeroSection.jsx";
import FeatureCards from "../components/home/FeatureCards.jsx";
import SimulatorPreview from "../components/home/SimulatorPreview.jsx";

export default function HomePage() {
  const root = useRef(null);
  useEffect(() => {
    if (
      !window.IntersectionObserver ||
      matchMedia("(prefers-reduced-motion: reduce)").matches
    )
      return;
    const nodes = root.current.querySelectorAll(
      ".home-section-heading, .home-cabin-copy, .home-control-heading, .home-control-grid .numbered-row",
    );
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries)
          if (entry.isIntersecting) {
            entry.target.classList.add("home-revealed");
            observer.unobserve(entry.target);
          }
      },
      { threshold: 0.12 },
    );
    nodes.forEach((node) => {
      node.classList.add("home-reveal");
      observer.observe(node);
    });
    return () => {
      observer.disconnect();
      nodes.forEach((node) =>
        node.classList.remove("home-reveal", "home-revealed"),
      );
    };
  }, []);
  return (
    <div className="trainex-home" ref={root}>
      <HeroSection />
      <TrainShowcase />
      <div className="container home-content">
        <FeatureCards />
        <SimulatorPreview />
      </div>

    </div>
  );
}
