import "./ScrollToTop.css";

function goTop() {
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  window.scrollTo({ top: 0, behavior: reduced ? "instant" : "smooth" });
}

// Mounted once in Layout, shared by every route. No scroll listener or delay.
export default function ScrollToTop() {
  return (
    <button type="button" className="tx-global-top" onClick={goTop}
      aria-label="Scroll to top" title="Scroll to top">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor"
        strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round"
        aria-hidden="true" focusable="false">
        <path d="M5 11l7-7 7 7M12 4v16" />
      </svg>
    </button>
  );
}
