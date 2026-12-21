import { useEffect, useRef, useState } from "react";
import "../assets/styles/pages/home.css";
import "../components/home/HomeRail.css";
import TrainShowcase from "../components/home/TrainShowcase.jsx";
import HeroSection from "../components/home/HeroSection.jsx";
import FeatureCards from "../components/home/FeatureCards.jsx";
import SimulatorPreview from "../components/home/SimulatorPreview.jsx";

export default function HomePage() {
  const root = useRef(null);
  const [showTop, setShowTop] = useState(false);
  useEffect(() => {
    let frame = 0;
    const update = () => {
      frame = 0;
      setShowTop(window.scrollY > Math.max(320, window.innerHeight * 0.65));
    };
    const onScroll = () => {
      if (!frame) frame = requestAnimationFrame(update);
    };
    update();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => {
      window.removeEventListener("scroll", onScroll);
      if (frame) cancelAnimationFrame(frame);
    };
  }, []);
  const goTop = () =>
    window.scrollTo({
      top: 0,
      behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches
        ? "instant"
        : "smooth",
    });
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
      {showTop && (
        <button
          type="button"
          className="tx-home-top"
          onClick={goTop}
          aria-label="Scroll to top"
          title="Scroll to top"
        >
          <svg
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
            aria-hidden="true"
          >
            <path d="M5 11l7-7 7 7M12 4v16" />
          </svg>
        </button>
      )}
    </div>
  );
}
