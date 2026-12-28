import "../assets/styles/pages/simulation.css";
import PageHeader from "../components/common/PageHeader.jsx";
import Trainex3DConnected from "../components/simulation/Trainex3DConnected.jsx";

export default function Simulator3DPage({ visible = true }) {
  return (
    <div className="container page">
      <PageHeader
        eyebrow="SIMULATION / DRIVER CABIN"
        title="3D Driver Simulation"
        description="Explore and operate an interactive 3D train cabin with functional controls, live instruments and real-time train simulation."
      />
      <Trainex3DConnected visible={visible} />
    </div>
  );
}
