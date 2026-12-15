import { AiReviewNotice, CameraPreview, FaceCheckStatus, MicrophoneStatus } from "./Proctoring.jsx";
import {
  countStates,
  paletteLabel,
  QUESTION_STATES,
  STATE_LABELS,
  SUMMARY_ORDER,
} from "./questionStatus.js";

// The right-hand panel of the CBT screen and the exam summary shown before submitting.

function Legend({ counts }) {
  return (
    <div>
      <ul className="cbt-legend">
        {QUESTION_STATES.map((state) => (
          <li key={state}>
            <span className={`cbt-box cbt-${state}`}>{counts[state]}</span>
            {STATE_LABELS[state]}
          </li>
        ))}
      </ul>
      <p className="cbt-rule">Answered and marked for review questions are evaluated.</p>
    </div>
  );
}

function Palette({ questions, states, currentIndex, onSelect }) {
  return (
    <nav aria-labelledby="cbt-palette-title">
      <h2 id="cbt-palette-title" className="cbt-panel-title">
        Question Palette
      </h2>
      <ol className="cbt-palette">
        {questions.map((question, index) => {
          const current = index === currentIndex;
          return (
            <li key={question.questionId}>
              <button
                type="button"
                className={`cbt-box cbt-${states[index]}${current ? " current" : ""}`}
                aria-current={current ? "step" : undefined}
                aria-label={paletteLabel(index + 1, states[index])}
                onClick={() => onSelect(index)}
              >
                {index + 1}
              </button>
            </li>
          );
        })}
      </ol>
    </nav>
  );
}

function ExamHelp({ instructions }) {
  return (
    <details className="cbt-help">
      <summary>Instructions</summary>
      {instructions && <p className="cbt-exam-instructions">{instructions}</p>}
      <ul>
        <li>
          Your answer is saved as soon as you choose it. Save &amp; Next moves on; Mark for Review
          &amp; Next also marks the question so you can come back to it.
        </li>
        <li>A question that is only marked for review, without an answer, is not answered.</li>
        <li>
          Leaving the exam window blurs the paper until you return. Tab switches, focus loss,
          full-screen exits and copy/paste attempts are recorded for your examiner to review.
        </li>
        <li>
          If the internet drops, keep this tab open: your answers wait on this device and are sent
          when the connection returns.
        </li>
      </ul>
    </details>
  );
}

/**
 * The candidate's camera and microphone status (on camera exams, in place of a photo, with the AI
 * review notice when `aiReviewSeconds` is set), the legend with counts, the numbered palette, the
 * instructions and the Submit button. `states[i]` belongs to `questions[i]`.
 */
export function QuestionPalette({
  questions,
  states,
  currentIndex,
  onSelect,
  cameraStream,
  faceCheck,
  voice,
  aiReviewSeconds,
  instructions,
  submitDisabled,
  onSubmit,
}) {
  return (
    <aside className="cbt-panel">
      {cameraStream && (
        <div className="cbt-camera">
          <CameraPreview stream={cameraStream} />
          <div className="cbt-camera-status">
            {faceCheck && <FaceCheckStatus status={faceCheck} />}
            {voice && <MicrophoneStatus voice={voice} />}
          </div>
          {aiReviewSeconds && <AiReviewNotice seconds={aiReviewSeconds} />}
        </div>
      )}
      <Legend counts={countStates(states)} />
      <Palette
        questions={questions}
        states={states}
        currentIndex={currentIndex}
        onSelect={onSelect}
      />
      <ExamHelp instructions={instructions} />
      <button
        type="button"
        className="btn btn-primary cbt-submit"
        onClick={onSubmit}
        disabled={submitDisabled}
      >
        Submit
      </button>
    </aside>
  );
}

/** Total questions and the count in each state, as CBT portals show before the final submit. */
export function ExamSummaryTable({ states }) {
  const counts = countStates(states);
  return (
    <table className="table cbt-summary">
      <caption>Exam summary</caption>
      <tbody>
        <tr>
          <th scope="row">Total questions</th>
          <td>{states.length}</td>
        </tr>
        {SUMMARY_ORDER.map((state) => (
          <tr key={state}>
            <th scope="row">{STATE_LABELS[state]}</th>
            <td>{counts[state]}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
