import "./assets/styles/index.css";
import "./assets/styles/components/IndustrialPopupFrame.css";

import React from "react";
import { createRoot } from "react-dom/client";

import App from "./App.jsx";

import { initializeTrainexRuntime } from "./integrations/trainexRuntime.js";

const rootElement = document.getElementById("root");

if (!rootElement) {
  throw new Error("TRAINEX root element was not found.");
}

initializeTrainexRuntime();
createRoot(rootElement).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);

// A previously installed production PWA worker can silently return stale GLB
// or JS to localhost even while Vite is running. Development must be live.
if (import.meta.env.DEV && "serviceWorker" in navigator) {
  navigator.serviceWorker
    .getRegistrations()
    .then((registrations) =>
      Promise.all(
        registrations
          .filter((r) => r.scope.startsWith(location.origin))
          .map((r) => r.unregister()),
      ),
    )
    .catch((error) => console.warn("TRAINEX dev cache cleanup:", error));
  if ("caches" in window) {
    caches
      .keys()
      .then((keys) =>
        Promise.all(
          keys
            .filter((key) => key.startsWith("trainex-precache-"))
            .map((key) => caches.delete(key)),
        ),
      )
      .catch((error) => console.warn("TRAINEX old PWA asset cleanup:", error));
  }
}

// Production-only offline support. Run `npm run build` to generate /sw.js.
// Development stays network-first so newly edited files are never served from an old cache.
if (import.meta.env.PROD && "serviceWorker" in navigator) {
  navigator.serviceWorker
    .register("/sw.js", { scope: "/", updateViaCache: "none" })
    .catch((error) => {
      console.warn("TRAINEX offline support could not be enabled:", error);
    });
}
