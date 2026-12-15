using ExamSphere.Api.Data;
using ExamSphere.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// Closes an in-progress attempt and stores its result. Used by manual submit, by the
/// auto-submit background service, when a request arrives after the deadline and when an
/// examiner ends the attempt early.
/// Callers lock the attempt row first (inside a transaction), so saving an answer,
/// submitting and auto-submitting the same attempt can never overlap. The xmin row
/// version and the unique result index are a second safety net against double results.
/// </summary>
public sealed class AttemptFinalizer(AppDbContext db, TimeProvider clock)
{
    /// <summary>
    /// Loads the attempt with a row lock (SELECT ... FOR UPDATE). Call inside a transaction.
    /// xmin is listed explicitly because SELECT * does not return PostgreSQL system columns.
    /// </summary>
    public Task<ExamAttempt?> LockAsync(int attemptId, CancellationToken cancellationToken) =>
        db
            .ExamAttempts.FromSql($"SELECT a.*, a.xmin FROM \"ExamAttempts\" AS a WHERE a.\"Id\" = {attemptId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ExamResult> FinalizeAsync(
        ExamAttempt attempt,
        AttemptStatus finalStatus,
        CancellationToken cancellationToken
    )
    {
        var questions = await db
            .ExamQuestions.Where(eq => eq.ExaminationId == attempt.ExaminationId)
            .Select(eq => new ScoringQuestion(
                eq.QuestionId,
                eq.Question.Marks,
                eq.Question.Options.Where(o => o.IsCorrect).Select(o => o.Id).First()
            ))
            .ToListAsync(cancellationToken);
        var savedAnswers = await db
            .StudentAnswers.AsNoTracking()
            .Where(a => a.AttemptId == attempt.Id)
            .ToListAsync(cancellationToken);
        var exam = await db
            .Examinations.Where(e => e.Id == attempt.ExaminationId)
            .Select(e => new
            {
                e.PassingMarks,
                Rules = new MarkingRules(e.WrongAnswerPenalty, e.UnansweredPenalty),
            })
            .FirstAsync(cancellationToken);

        var score = Scoring.Evaluate(questions, Scoring.SelectedOptions(savedAnswers), exam.PassingMarks, exam.Rules);
        var now = clock.GetUtcNow().UtcDateTime;

        attempt.Status = finalStatus;
        // An automatic submission happened at the deadline, even if it was processed a few seconds later.
        // A manual submit accepted just before the deadline is never stamped after it either.
        attempt.SubmittedAtUtc =
            finalStatus == AttemptStatus.AutoSubmitted || now > attempt.DeadlineUtc ? attempt.DeadlineUtc : now;

        var result = new ExamResult
        {
            AttemptId = attempt.Id,
            TotalMarks = score.TotalMarks,
            ObtainedMarks = score.ObtainedMarks,
            Percentage = score.Percentage,
            IsPassed = score.IsPassed,
            CorrectCount = score.CorrectCount,
            WrongCount = score.WrongCount,
            UnansweredCount = score.UnansweredCount,
            EvaluatedAtUtc = now,
        };
        db.ExamResults.Add(result);
        await db.SaveChangesAsync(cancellationToken);
        return result;
    }
}
