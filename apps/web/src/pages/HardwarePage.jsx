import "../assets/styles/pages/hardware.css";
import "../assets/styles/pages/workspace-revision.css";
import PageHeader from "../components/common/PageHeader.jsx";
import PairingPanel from "../components/hardware/PairingPanel.jsx";
import UsbSerialPanel from "../components/hardware/UsbSerialPanel.jsx";
import HardwareSessionControls from "../components/hardware/HardwareSessionControls.jsx";
import ConnectionStatus from "../components/hardware/ConnectionStatus.jsx";
export default function HardwarePage() {
  return (
    <main className="container page hardware-page tx-hardware">
      <PageHeader
        eyebrow="HARDWARE / CONTROL CONSOLE"
        title="Connect the physical console"
        description="Use the physical console with the same simulation state as both virtual cabins. The console is part of the research prototype; ordinary virtual operation does not require it."
      />
      <div className="tx-hardware-flow">
        <span>
          <b>01</b> Start a session
        </span>
        <span>
          <b>02</b> Connect via USB or Wi-Fi
        </span>
        <span>
          <b>03</b> Verify inputs
        </span>
      </div>
      <div className="tx-hardware-grid">
        <HardwareSessionControls />
        <ConnectionStatus />
      </div>
      <section className="panel card-stack">
        <h2>Physical controls</h2>
        <p>Master Control Handle (AS5600, calibration required), left and right door enable/open/close, vigilance acknowledge and horn pushbutton. The horn produces a short simulator audio pulse.</p>
      </section>
      <section>
        <h2>Connection methods</h2>
        <div className="tx-hardware-grid">
          <UsbSerialPanel />
          <PairingPanel />
        </div>
      </section>
      <section className="panel card-stack">
        <h2>Connection troubleshooting</h2>
        <p>
          For USB serial, use a supported Chrome/Edge browser, close the
          PlatformIO Serial Monitor and select the actual ESP32 port. Wireless
          use requires a separately deployed authenticated WebSocket relay. The
          connected firmware determines which physical controls are available.
        </p>
      </section>
    </main>
  );
}
