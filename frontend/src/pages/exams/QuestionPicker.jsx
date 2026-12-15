import { Badge, ErrorAlert, Loading } from "../../components/ui.jsx";
import { DIFFICULTY_TONES } from "./labels.js";

/**
 * Checkbox list of one question bank's questions for the chosen subject (`questions` is a useApi
 * result). `prompt` is shown instead while something still has to be chosen first, `emptyText` when
 * there are no questions. Ticked questions keep the order in which they were ticked: that is the
 * order students see.
 */
export default function QuestionPicker({ prompt, emptyText, questions, selectedIds, onChange }) {
  if (prompt) {
    return <p className="muted">{prompt}</p>;
  }
  if (questions.loading) {
    return <Loading label="Loading questions..." />;
  }
  if (questions.error) {
    return <ErrorAlert error={questions.error} />;
  }
  if (questions.data.length === 0) {
    return <p className="muted">{emptyText}</p>;
  }

  function toggle(id) {
    onChange(
      selectedIds.includes(id) ? selectedIds.filter((value) => value !== id) : [...selectedIds, id],
    );
  }

  return (
    <div className="checkbox-list">
      {questions.data.map((question) => {
        const position = selectedIds.indexOf(question.id);
        return (
          <label key={question.id} className="checkbox-item">
            <input type="checkbox" checked={position >= 0} onChange={() => toggle(question.id)} />
            <span className="spacer">
              {position >= 0 && <strong>#{position + 1} </strong>}
              {question.text}
            </span>
            <span className="muted small">{question.marks} marks</span>
            <Badge tone={DIFFICULTY_TONES[question.difficulty]}>{question.difficulty}</Badge>
          </label>
        );
      })}
    </div>
  );
}
