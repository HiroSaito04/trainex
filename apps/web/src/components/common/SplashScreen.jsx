import BrandWordmark from "./BrandWordmark.jsx";
import "../../assets/styles/components/SplashScreen.css";

export const SPLASH_DURATION_MS = 5300;

export default function SplashScreen() {
  return (
    <main
      className="trainex-splash"
      role="status"
      aria-live="polite"
      aria-label="TRAINEX is opening"
    >
      <header className="trainex-splash__branding">
        <h1 className="trainex-splash__wordmark">
          <BrandWordmark animated />
        </h1>
        <div className="trainex-splash__progress-track" aria-hidden="true">
          <div className="trainex-splash__progress-fill" />
        </div>
      </header>
      <div className="trainex-splash__rail-scene" aria-hidden="true">
        <img
          className="trainex-splash__train"
          src="/images/train-side-silver.svg"
          alt=""
          width="7700"
          height="500"
          draggable="false"
          fetchPriority="high"
        />
        <div className="trainex-splash__track" />
      </div>
    </main>
  );
}
