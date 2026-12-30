import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import BrandWordmark from "./BrandWordmark.jsx";
import "../../assets/styles/components/Footer.css";

export default function Footer() {
  const year = new Date().getFullYear();
  const [offlineStatus, setOfflineStatus] = useState("checking");
  const [connected, setConnected] = useState(() => navigator.onLine !== false);
  useEffect(() => {
    if (!import.meta.env.PROD || !("serviceWorker" in navigator) || !("caches" in window)) {
      setOfflineStatus("unavailable");
      return;
    }
    let alive = true, sequence = 0;
    const checks = new Set();
    const check = () => {
      if (!alive) return;
      setConnected(navigator.onLine !== false);
      const current = ++sequence;
      const worker = navigator.serviceWorker.controller;
      if (!worker || typeof MessageChannel !== "function") {
        setOfflineStatus("checking");
        return;
      }
      const channel = new MessageChannel();
      let timer;
      const finish = value => {
        clearTimeout(timer);
        channel.port1.close();
        checks.delete(finish);
        if (alive && current === sequence) setOfflineStatus(value);
      };
      checks.add(finish);
      timer = setTimeout(() => finish("unavailable"), 3000);
      channel.port1.onmessage = ({data}) => finish(
        data?.type === "TRAINEX_OFFLINE_SHELL_V1" && data.ready ? "ready" : "unavailable"
      );
      try { worker.postMessage("TRAINEX_OFFLINE_SHELL_CHECK_V1", [channel.port2]); }
      catch { finish("unavailable"); }
    };
    check();
    navigator.serviceWorker.ready.then(check).catch(() => {});
    navigator.serviceWorker.addEventListener("controllerchange", check);
    window.addEventListener("online", check);
    window.addEventListener("offline", check);
    window.addEventListener("focus", check);
    return () => {
      alive = false;
      for (const finish of checks) finish("unavailable");
      navigator.serviceWorker.removeEventListener("controllerchange", check);
      window.removeEventListener("online", check);
      window.removeEventListener("offline", check);
      window.removeEventListener("focus", check);
    };
  }, []);

  return (
    <footer className="trainex-footer">
      <div className="container trainex-footer-inner">
        <div className="trainex-footer-main">
          <div className="trainex-footer-brand">
            <Link
              to="/"
              className="trainex-footer-logo"
              aria-label="TRAINEX home"
            >
              <BrandWordmark />
            </Link>
          </div>
        </div>

        <p className="trainex-footer-disclaimer">
          <strong>Educational use only.</strong> TRAINEX is a learning
          simulator, not a substitute for certified railway operating procedures
          or professional driver training.
        </p>

        {import.meta.env.PROD && <p className="trainex-footer-disclaimer" role="status">
          {offlineStatus === "ready"
            ? (connected ? "Website saved for offline use." : "Offline mode · website available.")
            : offlineStatus === "checking"
              ? "Preparing offline access. Keep TRAINEX open while connected."
              : "Offline website not verified. Reconnect or reopen TRAINEX to retry."}
          {" "}The 3D simulator requires its own completed download on this device.
        </p>}
        <div className="trainex-footer-bottom">
          <span>
            © {year} TRAINEX | Developed by Trainex Group / REM GROUP 4 A.Y.
            2026-2027 4th Year | All rights reserved.
          </span>
        </div>
      </div>
    </footer>
  );
}
