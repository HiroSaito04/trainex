import { useEffect, useRef, useState } from "react";
import { createLookPad } from "./mobileLookPad.js";

const mobileQuery =
  "(pointer:coarse), (any-pointer:coarse) and (max-width:900px)";

export default function MobileCameraLookPad({ loaded, unityRef }) {
  const surface = useRef(null);
  const controller = useRef(null);
  const [knob, setKnob] = useState({ dx: 0, dy: 0, held: false });
  useEffect(() => {
    if (!loaded) return;
    const media = window.matchMedia(mobileQuery);
    const pad = createLookPad({
      requestFrame: (fn) => window.requestAnimationFrame(fn),
      cancelFrame: (id) => window.cancelAnimationFrame(id),
      send: (delta) => {
        try {
          unityRef.current?.SendMessage(
            "TRAINEX_Bridge",
            "LookCamera",
            JSON.stringify(delta),
          );
        } catch (error) {
          console.warn("TRAINEX camera look:", error);
        }
      },
      onVector: (v, held) => setKnob({ dx: v.dx, dy: v.dy, held }),
    });
    controller.current = pad;
    const clear = () => {
      const id = pad.pointer;
      pad.cancel();
      if (id !== null && surface.current?.hasPointerCapture(id)) {
        try {
          surface.current.releasePointerCapture(id);
        } catch {}
      }
    };
    const visibility = () => {
      if (document.hidden) clear();
    };
    window.addEventListener("blur", clear);
    document.addEventListener("visibilitychange", visibility);
    document.addEventListener("fullscreenchange", clear);
    window.screen.orientation?.addEventListener?.("change", clear);
    media.addEventListener?.("change", clear);
    return () => {
      clear();
      controller.current = null;
      window.removeEventListener("blur", clear);
      document.removeEventListener("visibilitychange", visibility);
      document.removeEventListener("fullscreenchange", clear);
      window.screen.orientation?.removeEventListener?.("change", clear);
      media.removeEventListener?.("change", clear);
    };
  }, [loaded, unityRef]);
  if (!loaded) return null;
  const end = (e) => {
    e.stopPropagation();
    controller.current?.end(e.pointerId);
  };
  return (
    <button
      ref={surface}
      type="button"
      className="t3d-mobile-look-pad"
      aria-label="Camera rotation. Drag the circular joystick to look around."
      data-held={knob.held}
      onPointerDown={(e) => {
        if (e.button !== 0) return;
        e.preventDefault();
        e.stopPropagation();
        const pad = controller.current;
        if (
          !pad?.start(
            e.pointerId,
            e.clientX,
            e.clientY,
            e.currentTarget.getBoundingClientRect(),
          )
        )
          return;
        try {
          e.currentTarget.setPointerCapture(e.pointerId);
        } catch {
          pad.cancel();
        }
      }}
      onPointerMove={(e) => {
        if (controller.current?.pointer !== e.pointerId) return;
        e.preventDefault();
        e.stopPropagation();
        controller.current.move(
          e.pointerId,
          e.clientX,
          e.clientY,
          e.currentTarget.getBoundingClientRect(),
        );
      }}
      onPointerUp={end}
      onPointerCancel={end}
      onLostPointerCapture={end}
      onClick={(e) => e.stopPropagation()}
      onKeyDown={(e) => {
        const directions = {
          ArrowLeft: [-9, 0],
          ArrowRight: [9, 0],
          ArrowUp: [0, -9],
          ArrowDown: [0, 9],
        };
        const direction = directions[e.key];
        if (!direction) return;
        e.preventDefault();
        e.stopPropagation();
        try {
          unityRef.current?.SendMessage(
            "TRAINEX_Bridge",
            "LookCamera",
            JSON.stringify({ x: direction[0], y: direction[1] }),
          );
        } catch (error) {
          console.warn("TRAINEX camera look:", error);
        }
      }}
    >
      <svg className="t3d-look-arrows" viewBox="0 0 100 100" aria-hidden="true">
        <path
          d="M50 7 45 15h10ZM50 93l-5-8h10ZM7 50l8-5v10ZM93 50l-8-5v10Z"
          fill="currentColor"
        />
      </svg>
      <span
        className="t3d-look-knob"
        aria-hidden="true"
        style={{ left: `${50 + knob.dx * 33}%`, top: `${50 + knob.dy * 33}%` }}
      >
        <svg
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.4"
        >
          <circle cx="12" cy="12" r="5" />
          <path d="M12 2v5m0 10v5M2 12h5m10 0h5" />
        </svg>
      </span>
    </button>
  );
}
