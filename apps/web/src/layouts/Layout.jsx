import { useEffect, useState, useSyncExternalStore } from "react";
import { Outlet, ScrollRestoration, useLocation } from "react-router-dom";

import NavBar from "../components/common/NavBar.jsx";
import Footer from "../components/common/Footer.jsx";
import ScrollToTop from "../components/common/ScrollToTop.jsx";
import SplashScreen from "../components/common/SplashScreen.jsx";
import { getShowcaseReadiness, subscribeShowcaseReadiness } from "../components/home/trainShowcaseReadiness.js";
import "./HomeStartupGate.css";
import SimulatorsPage from "../pages/SimulatorsPage.jsx";

export default function Layout() {
  const { pathname } = useLocation();
  const isHome = pathname === "/";
  const isSimulator = /^\/simulators\/?$/.test(pathname);
  const [visitedSimulator, setVisitedSimulator] = useState(isSimulator);
  useEffect(() => { if (isSimulator) setVisitedSimulator(true); }, [isSimulator]);
  const readiness = useSyncExternalStore(subscribeShowcaseReadiness, getShowcaseReadiness, getShowcaseReadiness);
  // No elapsed-time bypass: reveal only when the model has parsed and rendered.
  // A real failure offers an explicit retry instead of silently revealing an empty model.
  const waiting = isHome && readiness !== "ready";

  useEffect(() => {
    if (isHome && readiness === "ready") {
      try {
        sessionStorage.setItem("trainex-splash-seen", "1");
        localStorage.setItem("trainex-splash-seen", "1");
      } catch {}
    }
  }, [isHome, readiness]);

  return (
    <>
      {/* Inert blocks clicks and focus, but does not hide or resize WebGL. */}
      <div className="app-shell" inert={waiting || undefined} aria-busy={waiting || undefined}>
        <NavBar />
        <main id="main-content" className="main-content">
          {(isSimulator || visitedSimulator) && <SimulatorsPage active={isSimulator} />}
          {!isSimulator && <Outlet />}
        </main>
        <Footer />
        <ScrollToTop />
        <ScrollRestoration />
      </div>
      {waiting && (
        <div className="tx-home-ready-gate">
          <SplashScreen />
          {readiness === "failed" && <div className="tx-home-load-failure" role="alert">
            <p>Unable to open the train preview. Check your connection or graphics support.</p>
            <button type="button" onClick={() => window.location.reload()}>Retry</button>
          </div>}
        </div>
      )}
    </>
  );
}
