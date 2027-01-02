import { useEffect, useState, useSyncExternalStore } from "react";
import { Outlet, ScrollRestoration, useLocation } from "react-router-dom";

import NavBar from "../components/common/NavBar.jsx";
import Footer from "../components/common/Footer.jsx";
import ScrollToTop from "../components/common/ScrollToTop.jsx";
import SplashScreen from "../components/common/SplashScreen.jsx";
import TechPopupPanel from "../components/common/TechPopupPanel.jsx";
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
  // Offline access must never depend on an optional 3D homepage preview.
  const [offline, setOffline] = useState(() => navigator.onLine === false);
  const [skipPreview, setSkipPreview] = useState(false);
  const [offerSkip, setOfferSkip] = useState(false);
  useEffect(() => {
    const check = () => setOffline(navigator.onLine === false);
    window.addEventListener("online", check);
    window.addEventListener("offline", check);
    check();
    return () => {
      window.removeEventListener("online", check);
      window.removeEventListener("offline", check);
    };
  }, []);
  useEffect(() => {
    if (!isHome) { setSkipPreview(false); setOfferSkip(false); }
  }, [isHome]);
  const waiting = isHome && readiness !== "ready" && readiness !== "failed" && !offline && !skipPreview;
  useEffect(() => {
    if (!waiting) return;
    const timer = setTimeout(() => setOfferSkip(true), 12000);
    return () => clearTimeout(timer);
  }, [waiting]);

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
          {offerSkip && <TechPopupPanel className="tx-home-load-failure" title="TRAINEX · LOADING" message="The train preview is taking longer than expected." actionLabel="Continue to TRAINEX" onAction={() => setSkipPreview(true)} />}
        </div>
      )}
    </>
  );
}
