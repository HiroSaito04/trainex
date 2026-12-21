import { useState } from "react";
import { CAB_COMPONENT_CATALOG } from "@trainex/contracts";
export default function ComponentGlossary() {
  const [query, setQuery] = useState("");
  const [status, setStatus] = useState("");
  const results = CAB_COMPONENT_CATALOG.filter(
    (c) =>
      (!status || c.status === status) &&
      `${c.title} ${c.description} ${c.kind}`
        .toLowerCase()
        .includes(query.trim().toLowerCase()),
  );
  return (
    <section className="edu-group tx-glossary">
      <div className="edu-section-heading">
        <div>
          <p className="edu-kicker">DOCUMENTED CAB EQUIPMENT</p>
          <h2>Components glossary</h2>
          <p>
            Selected functional controls, indications and reference equipment.
          </p>
        </div>
        <span className="edu-count">
          {results.length} / {CAB_COMPONENT_CATALOG.length}
        </span>
      </div>
      <div className="edu-search-bar">
        <label>
          <span>Search components</span>
          <input
            type="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Handle, doors, TMS…"
          />
        </label>
        <label>
          <span>Documented status</span>
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">All components</option>
            <option value="FUNCTIONAL INPUT">Functional inputs</option>
            <option value="FUNCTIONAL OUTPUT">Functional outputs</option>
            <option value="DISPLAY ONLY">Display-only references</option>
          </select>
        </label>
      </div>
      <p className="tx-source-note">
        Reference: Cabin Components.pdf. Brake-button identity and mapping
        require confirmation; classifications reflect the source table.
      </p>
      <div className="tx-component-grid">
        {results.map((c) => (
          <article className="tx-component-card" key={c.id}>
            <small>
              {c.kind} · {c.status}
            </small>
            <h3>{c.title}</h3>
            <p>{c.description}</p>
          </article>
        ))}
      </div>
      {!results.length && <p>No matching components.</p>}
    </section>
  );
}
