import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { simulatorLocation, simulatorView } from "../data/simulatorRoutes.js";
import Simulator2DPage from "./Simulator2DPage.jsx";
import Simulator3DPage from "./Simulator3DPage.jsx";
import "../assets/styles/pages/simulator-workspace.css";

export default function SimulatorsPage({ active = true }) {
  const location = useLocation();
  const navigate = useNavigate();
  const view = simulatorView(location.search);
  const show3D = active && view === "3d";
  const [visited3D, setVisited3D] = useState(show3D);
  useEffect(() => { if (show3D) setVisited3D(true); }, [show3D]);
  function choose(next) {
    if (next === view) return;
    navigate(simulatorLocation(next, location.search, location.hash), {
      preventScrollReset: true,
    });
  }
  return (
    <section className="simulator-workspace" aria-label="Driver cabin simulator"
      hidden={!active && !visited3D} data-inactive={!active || undefined}>
      {active && (
        <div className="container simulator-view-toolbar">
          <div className="simulator-view-label">
            <label htmlFor="trainex-simulator-view">Simulator view</label>
            <small>2D and 3D share one session. Switching views keeps it running.</small>
          </div>
          <select id="trainex-simulator-view" value={view}
            onChange={(event) => choose(event.target.value)}>
            <option value="2d">2D Simulator</option>
            <option value="3d">3D Simulator</option>
          </select>
        </div>
      )}
      {active && view === "2d" && <Simulator2DPage />}
      {(show3D || visited3D) && (
        <div className="tx-retained-3d" data-inactive={!show3D || undefined}
          inert={!show3D || undefined} aria-hidden={!show3D || undefined}>
          <Simulator3DPage visible={show3D} />
        </div>
      )}
    </section>
  );
}
