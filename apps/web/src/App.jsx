import { useEffect, useState } from "react";
import SplashScreen, {
  SPLASH_DURATION_MS,
} from "./components/common/SplashScreen.jsx";
import {
  createBrowserRouter,
  Navigate,
  RouterProvider,
  useParams,
} from "react-router-dom";
import Layout from "./layouts/Layout.jsx";
import HomePage from "./pages/HomePage.jsx";
import SimulatorsPage from "./pages/SimulatorsPage.jsx";
import LegacySimulatorRedirect from "./components/common/LegacySimulatorRedirect.jsx";
import TrainingPage from "./pages/TrainingPage.jsx";
import LearningPage from "./pages/LearningPage.jsx";
import GlossaryPage from "./pages/GlossaryPage.jsx";
import LessonDetailPage from "./pages/LessonDetailPage.jsx";
import ComponentDetailPage from "./pages/ComponentDetailPage.jsx";
import GuideDetailPage from "./pages/GuideDetailPage.jsx";
import HardwarePage from "./pages/HardwarePage.jsx";
import AboutHelpPage from "./pages/AboutHelpPage.jsx";
import NotFoundPage from "./pages/NotFoundPage.jsx";

const router = createBrowserRouter([
  {
    element: <Layout />,
    children: [
      { path: "/", element: <HomePage /> },
      { path: "/simulators", element: <SimulatorsPage /> },
      {
        path: "/simulators/2d",
        element: <LegacySimulatorRedirect view="2d" />,
      },
      {
        path: "/simulators/3d",
        element: <LegacySimulatorRedirect view="3d" />,
      },
      {
        path: "/simulation/3d",
        element: <LegacySimulatorRedirect view="3d" />,
      },
      { path: "/learn", element: <LearningPage /> },
      { path: "/learn/lessons/:lessonId", element: <LessonDetailPage /> },
      {
        path: "/learn/components/:componentId",
        element: <ComponentDetailPage />,
      },
      { path: "/glossary", element: <GlossaryPage /> },
      { path: "/train", element: <TrainingPage /> },
      { path: "/training", element: <Navigate to="/train" replace /> },
      { path: "/about", element: <AboutHelpPage /> },
      { path: "/about/guide", element: <Navigate to="/about" replace /> },
      { path: "/about/guide/:guideId", element: <GuideDetailPage /> },
      { path: "/learn/guides/:guideId", element: <LegacyGuideRedirect /> },
      { path: "/hardware", element: <HardwarePage /> },
      { path: "*", element: <NotFoundPage /> },
    ],
  },
]);
function LegacyGuideRedirect() {
  const { guideId } = useParams();
  return (
    <Navigate to={`/about/guide/${encodeURIComponent(guideId)}`} replace />
  );
}
export default function App() {
  const [showSplash, setShowSplash] = useState(() => {
    try {
      return (
        localStorage.getItem("trainex-splash-seen") !== "1" &&
        sessionStorage.getItem("trainex-splash-seen") !== "1" &&
        location.pathname === "/"
      );
    } catch {
      return location.pathname === "/";
    }
  });

  const [showcaseSettled, setShowcaseSettled] = useState(false);
  const [splashMinimumDone, setSplashMinimumDone] = useState(false);

  useEffect(() => {
    const settled = () => setShowcaseSettled(true);
    window.addEventListener("trainex-showcase-settled", settled);
    if (window.__trainexShowcaseSettled) settled();
    return () => window.removeEventListener("trainex-showcase-settled", settled);
  }, []);

  useEffect(() => {
    const root = document.documentElement;
    const old = root.style.overscrollBehaviorX;
    root.style.overscrollBehaviorX = "none";
    return () => {
      root.style.overscrollBehaviorX = old;
    };
  }, []);
  // Show once when the web app opens, not on each internal route change.
  useEffect(() => {
    if (!showSplash) return;
    const duration = window.matchMedia("(prefers-reduced-motion: reduce)")
      .matches
      ? 500
      : SPLASH_DURATION_MS;
    const timer = window.setTimeout(() => setSplashMinimumDone(true), duration);
    // Do not trap visitors behind the splash on a slow or failed connection.
    const timeout = window.setTimeout(() => setShowcaseSettled(true), 12000);
    return () => { window.clearTimeout(timer); window.clearTimeout(timeout); };
  }, [showSplash]);

  useEffect(() => {
    if (!showSplash || !splashMinimumDone || !showcaseSettled) return;
    try {
      sessionStorage.setItem("trainex-splash-seen", "1");
      localStorage.setItem("trainex-splash-seen", "1");
    } catch {}
    setShowSplash(false);
  }, [showSplash, splashMinimumDone, showcaseSettled]);

  // Mount and warm WebGL during the original splash, not after it.
  return <>
    <div style={{display:"contents"}} inert={showSplash || undefined}><RouterProvider router={router} /></div>
    {showSplash && <div className={showcaseSettled ? "" : "trainex-splash-waiting"}><SplashScreen /></div>}
  </>;
}
