import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import {
  simulatorLocation,
  simulatorView,
  pauseForViewChange,
} from "../data/simulatorRoutes.js";
import {
  getTrainexSnapshot,
  pauseTrainexSession,
} from "../integrations/trainexClient.js";
import Simulator2DPage from "./Simulator2DPage.jsx";
import Simulator3DPage from "./Simulator3DPage.jsx";
import "../assets/styles/pages/simulator-workspace.css";

export default function SimulatorsPage() {
  const location = useLocation();
  const navigate = useNavigate();
  const requested = simulatorView(location.search);
  const [view, setView] = useState(requested);
  const [error, setError] = useState("");
  const switching = requested !== view;

  // Reconcile URL changes (including browser Back/Forward) before unmounting
  // the current simulator. Pause the shared session; never start a new one.
  useEffect(() => {
    if (requested === view) return;
    let canceled = false;
    setError("");
    pauseForViewChange(getTrainexSnapshot, pauseTrainexSession)
      .then(() => {
        if (!canceled) setView(requested);
      })
      .catch((err) => {
        if (canceled) return;
        setError(String(err?.message ?? err));
        navigate(simulatorLocation(view, location.search, location.hash), {
          replace: true,
          preventScrollReset: true,
        });
      });
    return () => {
      canceled = true;
    };
  }, [requested, view, navigate, location.search, location.hash]);

  function choose(next) {
    if (next === view || switching) return;
    setError("");
    navigate(simulatorLocation(next, location.search, location.hash), {
      preventScrollReset: true,
    });
  }

  return (
    <section
      className="simulator-workspace"
      aria-label="Driver cabin simulator"
    >
      <div className="container simulator-view-toolbar">
        <div className="simulator-view-label">
          <label htmlFor="trainex-simulator-view">Simulator view</label>
          <small>
            2D and 3D share one session. Switching views pauses an active
            session.
          </small>
        </div>
        <select
          id="trainex-simulator-view"
          value={view}
          disabled={switching}
          onChange={(event) => choose(event.target.value)}
        >
          <option value="2d">2D Simulator</option>
          <option value="3d">3D Simulator</option>
        </select>
        {switching && (
          <span className="simulator-view-message" role="status">
            Switching simulator…
          </span>
        )}
        {error && (
          <p
            className="simulator-view-message simulator-view-error"
            role="alert"
          >
            {error}
          </p>
        )}
      </div>
      {view === "2d" ? <Simulator2DPage /> : <Simulator3DPage />}
    </section>
  );
}
