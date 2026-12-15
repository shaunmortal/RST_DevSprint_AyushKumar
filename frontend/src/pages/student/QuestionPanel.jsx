import { isAnswered } from "../../hooks/useAnswerSync.js";

// Question navigation grid and the current question with its answer options.

const optionLetter = (index) => String.fromCodePoint(65 + index); // 0 → "A"

export function QuestionNavigator({ questions, answers, currentIndex, onSelect }) {
  return (
    <nav aria-label="Questions">
      <h2 className="small muted nav-title">Questions</h2>
      <ol className="q-nav">
        {questions.map((question, index) => {
          const answered = isAnswered(answers[question.questionId]);
          const current = index === currentIndex;
          return (
            <li key={question.questionId}>
              <button
                type="button"
                className={`q-nav-btn${answered ? " answered" : ""}${current ? " current" : ""}`}
                aria-current={current ? "step" : undefined}
                aria-label={`Question ${index + 1}, ${answered ? "answered" : "not answered"}`}
                onClick={() => onSelect(index)}
              >
                {index + 1}
              </button>
            </li>
          );
        })}
      </ol>
      <ul className="q-legend small muted">
        <li>
          <span className="swatch answered" aria-hidden="true" />
          Answered
        </li>
        <li>
          <span className="swatch" aria-hidden="true" />
          Not answered
        </li>
        <li>
          <span className="swatch current" aria-hidden="true" />
          Current
        </li>
      </ul>
    </nav>
  );
}

export function QuestionView({
  question,
  index,
  total,
  selectedOptionId,
  disabled,
  onAnswer,
  onPrevious,
  onNext,
}) {
  const marksLabel = `${question.marks} ${question.marks === 1 ? "mark" : "marks"}`;

  return (
    <section className="card question-card">
      <fieldset className="question" disabled={disabled}>
        <legend>
          <span className="question-meta">
            Question {index + 1} of {total} · {marksLabel}
          </span>
          <span className="question-text">{question.text}</span>
        </legend>
        <div className="options">
          {question.options.map((option, optionIndex) => {
            const inputId = `question-${question.questionId}-option-${option.id}`;
            const checked = selectedOptionId === option.id;
            return (
              <label
                key={option.id}
                htmlFor={inputId}
                className={`option${checked ? " selected" : ""}`}
              >
                <input
                  id={inputId}
                  type="radio"
                  name={`question-${question.questionId}`}
                  checked={checked}
                  onChange={() => onAnswer(question.questionId, option.id)}
                />
                <span className="option-letter" aria-hidden="true">
                  {optionLetter(optionIndex)}
                </span>
                <span>{option.text}</span>
              </label>
            );
          })}
        </div>
      </fieldset>
      <div className="question-actions">
        <button type="button" className="btn" onClick={onPrevious} disabled={index === 0}>
          ← Previous
        </button>
        <button
          type="button"
          className="btn btn-ghost"
          onClick={() => onAnswer(question.questionId, null)}
          disabled={disabled || !isAnswered(selectedOptionId)}
        >
          Clear answer
        </button>
        <span className="spacer" />
        <button
          type="button"
          className="btn btn-primary"
          onClick={onNext}
          disabled={index === total - 1}
        >
          Next →
        </button>
      </div>
    </section>
  );
}
