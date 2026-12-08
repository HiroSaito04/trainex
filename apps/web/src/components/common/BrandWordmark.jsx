import { useId } from "react";
import { WORDMARK_VIEWBOX, WORDMARK_GLYPHS } from "./brandGeometry.js";
import "../../assets/styles/components/BrandWordmark.css";

export default function BrandWordmark({ className = "", animated = false }) {
  const id = useId().replace(/[^a-zA-Z0-9_-]/g, "");
  const metal = `${id}-metal`;
  const shine = `${id}-shine`;
  const mask = `${id}-mask`;
  const letters = WORDMARK_GLYPHS.map(({ x, d }, i) => (
    <path
      key={i}
      d={d}
      transform={`translate(${x} 0)`}
      fillRule="evenodd"
      clipRule="evenodd"
      pathLength="1"
      style={{ "--letter-index": i }}
    />
  ));
  return (
    <svg
      className={`brand-wordmark ${animated ? "brand-wordmark--animated" : ""} ${className}`.trim()}
      viewBox={WORDMARK_VIEWBOX}
      role="img"
      aria-label="TRAINEX"
      focusable="false"
    >
      <defs>
        <linearGradient id={metal} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="var(--logo-top)" />
          <stop offset=".44" stopColor="var(--logo-bottom)" />
          <stop offset=".49" stopColor="var(--logo-middle)" />
          <stop offset=".54" stopColor="var(--logo-middle)" />
          <stop offset="1" stopColor="var(--logo-bottom)" />
        </linearGradient>
        <linearGradient id={shine}>
          <stop stopColor="var(--brand-white)" stopOpacity="0" />
          <stop offset=".5" stopColor="var(--brand-white)" stopOpacity=".9" />
          <stop offset="1" stopColor="var(--brand-white)" stopOpacity="0" />
        </linearGradient>
        <clipPath id={mask}>
          <g transform="translate(16 7) skewX(-10)">{letters}</g>
        </clipPath>
      </defs>
      {animated && (
        <g
          className="brand-construction"
          fill="none"
          stroke="currentColor"
          strokeWidth=".6"
        >
          <path d="M5 7H405M5 57H405M16 0V65M398 0V65" strokeDasharray="3 5" />
          <path d="M5 3V11M1 7H9M401 53V61M397 57H405" />
        </g>
      )}
      <g
        transform="translate(16 7) skewX(-10)"
        className="brand-metal"
        fill={`url(#${metal})`}
        stroke="var(--logo-edge)"
        strokeWidth=".45"
      >
        {letters}
      </g>
      {animated && (
        <>
          <g
            transform="translate(16 7) skewX(-10)"
            className="brand-outline"
            fill="none"
            stroke="var(--logo-edge)"
            strokeWidth="1.05"
          >
            {letters}
          </g>
          <g clipPath={`url(#${mask})`}>
            <rect
              className="brand-shine"
              x="-120"
              y="0"
              width="105"
              height="70"
              fill={`url(#${shine})`}
              transform="skewX(-15)"
            />
          </g>
        </>
      )}
      <g className="brand-signal" transform="translate(354 62) skewX(-22)">
        <path d="M0 0H25V4H0Z" fill="var(--brand-red)" />
        <path d="M29 0H43V4H29Z" fill="var(--brand-gold)" />
      </g>
    </svg>
  );
}
