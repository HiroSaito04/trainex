import ComponentGlossary from "../components/education/ComponentGlossary.jsx";
import GlossaryPage from "./GlossaryPage.jsx";
import "../assets/styles/pages/workspace-revision.css";
import { Link, useSearchParams } from "react-router-dom";
import { listLessons } from "@trainex/educational-content";
import PageHeader from "../components/common/PageHeader.jsx";
import "../assets/styles/pages/education.css";

export default function LearningPage() {
  const lessons = listLessons();
  const [params, setParams] = useSearchParams();
  const view = ["railway", "components"].includes(params.get("view"))
    ? params.get("view")
    : "materials";
  return (
    <main className="container page edu-page">
      <PageHeader
        eyebrow="LEARN / KNOWLEDGE"
        title="Learn the train driver cab"
        description="Study real driver-cab equipment and railway operating concepts: traction, braking, instruments, doors and safety."
      />
      <div className="tx-workspace-toolbar">
        <label htmlFor="learn-view">Learning library</label>
        <select
          id="learn-view"
          value={view}
          onChange={(e) =>
            setParams(
              e.target.value === "materials" ? {} : { view: e.target.value },
            )
          }
        >
          <option value="materials">Learning Materials</option>
          <option value="railway">Railway Glossary</option>
          <option value="components">Components Glossary</option>
        </select>
        <Link to="/train">Training checklists →</Link>
      </div>
      {view === "railway" ? (
        <GlossaryPage embedded />
      ) : view === "components" ? (
        <ComponentGlossary />
      ) : (
        <section
          className="edu-group edu-group--lessons"
          aria-labelledby="learn-lessons-heading"
        >
          <div className="edu-section-heading">
            <div>
              <p className="edu-kicker">START HERE</p>
              <h2 id="learn-lessons-heading">Lessons</h2>
              <p>
                Focused railway lessons. Read a section at a time, then check
                your understanding.
              </p>
            </div>
            <span className="edu-count">{lessons.length} lessons</span>
          </div>
          <div className="edu-resource-grid">
            {lessons.map((lesson, index) => (
              <article className="edu-resource-card" key={lesson.id}>
                <span className="edu-number">
                  {String(index + 1).padStart(2, "0")}
                </span>
                <div className="edu-resource-body">
                  <span className="edu-meta">
                    {lesson.level} · {lesson.estimatedMinutes} min
                  </span>
                  <h3>
                    <Link to={`/learn/lessons/${lesson.id}`}>
                      {lesson.title}
                    </Link>
                  </h3>
                  <p>{lesson.summary}</p>
                  <Link
                    className="edu-action-link"
                    to={`/learn/lessons/${lesson.id}`}
                  >
                    Read lesson <span aria-hidden="true">→</span>
                  </Link>
                </div>
              </article>
            ))}
          </div>
        </section>
      )}
      <p className="edu-disclaimer">
        The control layout in these lessons is a teaching example. Actual cab
        equipment and railway procedures vary; these lessons are not an official
        operating manual.
      </p>
    </main>
  );
}
