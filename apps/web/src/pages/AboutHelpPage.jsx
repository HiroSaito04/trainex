import PageHeader from "../components/common/PageHeader.jsx";
import { projectTeam, manuscriptRecipients } from "../data/projectTeam.js";
import TeamMemberCard from "../components/about/TeamMemberCard.jsx";
import "../assets/styles/pages/education.css";
import "../assets/styles/pages/workspace-revision.css";
import "../assets/styles/pages/about-team.css";

export default function AboutHelpPage() {
  return (
    <main className="container page edu-page tx-about">
      <PageHeader
        eyebrow="ABOUT TRAINEX"
        title="About TRAINEX"
        description="A web-based interactive train driver's cab simulator and learning platform for railway engineering education."
      />
      <section className="tx-about-hero">
        <img src="/images/trainex-app-icon.svg" alt="TRAINEX icon" />
        <div>
          <p className="edu-kicker">
            Rolling Stock Engineering and Management
          </p>
          <h2>Connecting classroom concepts with interactive cab operation</h2>
          <p>
            TRAINEX is designed to support selected learning objectives of REMA
            306 — Rolling Stock Engineering and Management, including component
            identification, system indications and fundamental operating
            relationships.
          </p>
        </div>
      </section>
      <section className="edu-group">
        <p className="edu-kicker">THE PROJECT</p>
        <h2>Development and evaluation</h2>
        <p>
          TRAINEX: Development and Evaluation of a Web-Based Interactive Train
          Driver’s Cab Simulator for Learning Effectiveness in REMA 306 —
          Rolling Stock Engineering and Management.
        </p>
        <div className="tx-component-grid">
          <article className="tx-component-card">
            <h3>Interactive virtual cab</h3>
            <p>
              2D control-desk and 3D cabin views demonstrate selected NSCR-based
              controls through shared simulation logic.
            </p>
          </article>
          <article className="tx-component-card">
            <h3>Physical control console</h3>
            <p>
              The research prototype integrates a physical console using an
              ESP32 and selected input devices. Virtual views remain
              independently operable.
            </p>
          </article>
          <article className="tx-component-card">
            <h3>Research evaluation</h3>
            <p>
              The planned study compares TRAINEX-assisted and conventional
              classroom instruction using knowledge-based pretests and
              posttests, with functional, instructional and usability
              validation.
            </p>
          </article>
        </div>
        <p className="tx-source-note">
          The manuscript proposes evaluation of TRAINEX for academic instruction,
          demonstration and research, and not for professional certification.
        </p>
      </section>
      <section className="edu-group">
        <p className="edu-kicker">THE TEAM</p>
        <h2>Development and research</h2>
        <p>BS Railway Engineering Management 4-2 · Group 4</p>
        <div className="tx-team-grid">
          {projectTeam.map((member) => (
            <TeamMemberCard key={member.id} member={member} />
          ))}
        </div>
        <p className="tx-source-note">
          Manuscript presented to {manuscriptRecipients.join(" and ")} ·
          November 2026 · REMA 406: REM Project 1.
        </p>
      </section>
    </main>
  );
}
