import { Navigate, useLocation } from "react-router-dom";
import { simulatorLocation } from "../../data/simulatorRoutes.js";

export default function LegacySimulatorRedirect({ view }) {
  const { search, hash } = useLocation();
  return <Navigate to={simulatorLocation(view, search, hash)} replace />;
}
