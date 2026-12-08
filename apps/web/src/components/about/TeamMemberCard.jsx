import { useState } from "react";

// Vite resolves only files that actually exist. Add a photo with the member ID
// as its filename (e.g. mike.jpg) in src/assets/team. No missing-image requests.
const portraits = import.meta.glob(
  "../../assets/team/*.{jpg,jpeg,png,webp,avif}",
  { eager: true, query: "?url", import: "default" },
);
const photoFor = (id) => {
  const entry = Object.entries(portraits)
    .sort(([a], [b]) => a.localeCompare(b))
    .find(([file]) => file.split("/").pop().split(".")[0] === id);
  return entry?.[1] ?? null;
};
export default function TeamMemberCard({ member }) {
  const photo = photoFor(member.id);
  const [failed, setFailed] = useState(false);
  return (
    <article
      className={`tx-team-card${member.lead ? " tx-team-card-lead" : ""}`}
    >
      <div className="tx-team-portrait">
        {photo && !failed ? (
          <img
            src={photo}
            alt={member.name}
            loading="lazy"
            decoding="async"
            onError={() => setFailed(true)}
          />
        ) : (
          <span aria-hidden="true">{member.initials}</span>
        )}
      </div>
      <div className="tx-team-info">
        <h3>{member.name}</h3>
        <ul>
          {member.roles.map((role) => (
            <li key={role}>{role}</li>
          ))}
        </ul>
      </div>
    </article>
  );
}
