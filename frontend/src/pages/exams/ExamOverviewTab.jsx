import { Badge } from "../../components/ui.jsx";
import { markingRulesText } from "../../utils/format.js";
import AssignedStudents from "./AssignedStudents.jsx";
import { DIFFICULTY_TONES } from "./labels.js";

/** Instructions, webcam setting, ordered questions and assigned students (ExamDetailDto). */
export default function ExamOverviewTab({ detail, onChanged }) {
  return (
    <div className="stack">
      <section className="card">
        <div className="card-header">
          <h2>Instructions</h2>
          <span className="muted">
            Webcam recording: {detail.exam.requireCamera ? "Required" : "Not required"}
          </span>
        </div>
        {detail.description ? (
          <p className="pre-line">{detail.description}</p>
        ) : (
          <p className="muted">No instructions were added.</p>
        )}
      </section>

      <div className="grid-2">
        <section className="card">
          <div className="card-header">
            <h2>Questions ({detail.questions.length})</h2>
            <span className="muted">{detail.exam.totalMarks} marks</span>
          </div>
          <p className="small muted">{markingRulesText(detail.exam)}</p>
          <ol className="question-list">
            {detail.questions.map((question) => (
              <li key={question.questionId}>
                <div>{question.text}</div>
                <div className="row small muted">
                  {question.marks} marks
                  <Badge tone={DIFFICULTY_TONES[question.difficulty]}>{question.difficulty}</Badge>
                </div>
              </li>
            ))}
          </ol>
        </section>
        <AssignedStudents detail={detail} onChanged={onChanged} />
      </div>
    </div>
  );
}
