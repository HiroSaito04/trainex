import { useEffect } from "react";
import { CAB_COMPONENT_BY_ID } from "@trainex/contracts";

// A nonblocking in-cab information popup: does not interrupt held controls.
export default function CabComponentExplanation({ selection, onClose }) {
  useEffect(() => {
    if (!selection) return;
    const timeout = setTimeout(onClose, 6500);
    return () => clearTimeout(timeout);
  }, [selection, onClose]);
  const component = CAB_COMPONENT_BY_ID[selection?.id];
  if (!component) return null;
  return (
    <aside className="trainex-cab-explanation" role="status" aria-live="polite">
      <div>
        <small>CAB COMPONENT</small>
        <h3>{component.title}</h3>
        <p>{component.description}</p>
      </div>
      <button
        type="button"
        onClick={onClose}
        aria-label="Close component explanation"
      >
        ×
      </button>
    </aside>
  );
}
