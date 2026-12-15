// The current question as on a computer-based test (CBT) screen, with the CBT action bar.

const optionLetter = (index) => String.fromCodePoint(65 + index); // 0 → "A"

/** Marks for a correct answer, and the negative marking when the exam has any. */
function MarkingScheme({ marks, wrongAnswerPenalty, unansweredPenalty }) {
  return (
    <dl className="cbt-marking">
      <div>
        <dt>Marks</dt>
        <dd>+{marks}</dd>
      </div>
      {wrongAnswerPenalty > 0 && (
        <div className="negative">
          <dt>Wrong answer</dt>
          <dd>−{wrongAnswerPenalty}</dd>
        </div>
      )}
      {unansweredPenalty > 0 && (
        <div className="negative">
          <dt>Not answered</dt>
          <dd>−{unansweredPenalty}</dd>
        </div>
      )}
    </dl>
  );
}

/**
 * `number` is the question's position on this student's paper. Answers are saved as soon as they
 * are chosen; the "& Next" buttons set the review mark and move on.
 */
export function QuestionView({
  question,
  number,
  wrongAnswerPenalty,
  unansweredPenalty,
  selectedOptionId,
  disabled,
  onAnswer,
  onClear,
  onPrevious,
  onMarkAndNext,
  onSaveAndNext,
}) {
  return (
    <section className="cbt-question" aria-labelledby="cbt-question-number">
      <div className="cbt-question-header">
        <h2 id="cbt-question-number">Question No. {number}</h2>
        <MarkingScheme
          marks={question.marks}
          wrongAnswerPenalty={wrongAnswerPenalty}
          unansweredPenalty={unansweredPenalty}
        />
      </div>
      <fieldset className="cbt-question-body" disabled={disabled}>
        <legend className="cbt-question-text">{question.text}</legend>
        <div className="cbt-options">
          {question.options.map((option, optionIndex) => {
            const inputId = `question-${question.questionId}-option-${option.id}`;
            return (
              <label key={option.id} htmlFor={inputId} className="cbt-option">
                <input
                  id={inputId}
                  type="radio"
                  name={`question-${question.questionId}`}
                  checked={selectedOptionId === option.id}
                  onChange={() => onAnswer(question.questionId, option.id)}
                />
                <span className="cbt-option-letter" aria-hidden="true">
                  {optionLetter(optionIndex)}.
                </span>
                <span>{option.text}</span>
              </label>
            );
          })}
        </div>
      </fieldset>
      <div className="cbt-actions">
        <button
          type="button"
          className="btn cbt-btn-review"
          onClick={onMarkAndNext}
          disabled={disabled}
        >
          Mark for Review &amp; Next
        </button>
        <button type="button" className="btn" onClick={onClear} disabled={disabled}>
          Clear Response
        </button>
        <span className="spacer" />
        <button type="button" className="btn" onClick={onPrevious} disabled={number === 1}>
          Previous
        </button>
        <button
          type="button"
          className="btn cbt-btn-save"
          onClick={onSaveAndNext}
          disabled={disabled}
        >
          Save &amp; Next
        </button>
      </div>
    </section>
  );
}
