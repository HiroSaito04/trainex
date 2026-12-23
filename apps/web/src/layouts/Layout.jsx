import { useEffect, useState, useSyncExternalStore } from "react";
import { Outlet, ScrollRestoration, useLocation } from "react-router-dom";

import NavBar from "../components/common/NavBar.jsx";
import Footer from "../components/common/Footer.jsx";
import ScrollToTop from "../components/common/ScrollToTop.jsx";
import SplashScreen from "../components/common/SplashScreen.jsx";
import { getShowcaseReadiness, subscribeShowcaseReadiness } from "../components/home/trainShowcaseReadiness.js";
import "./HomeStartupGate.css";

const MAX_HOME_WAIT_MS = 25000;

export default function Layout() {
  const { pathname } = useLocation();
  const isHome = pathname === "/";
  const readiness = useSyncExternalStore(subscribeShowcaseReadiness, getShowcaseReadiness, getShowcaseReadiness);
  const [expired, setExpired] = useState(false);
  // Start a new deadline on each Home entry. Do not gate unrelated routes.
  useEffect(() => {
    setExpired(false);
    if (!isHome) return;
    const timer = window.setTimeout(() => setExpired(true), MAX_HOME_WAIT_MS);
    return () => window.clearTimeout(timer);
  }, [isHome]);
  const waiting = isHome && readiness === "loading" && !expired;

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
          <Outlet />
        </main>
        <Footer />
        <ScrollToTop />
        <ScrollRestoration />
      </div>
      {waiting && (
        <div className="tx-home-ready-gate">
          <SplashScreen />
        </div>
      )}
    </>
  );
}
