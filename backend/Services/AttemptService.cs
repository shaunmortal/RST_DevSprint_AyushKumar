using Invigilo.Api.AiProctoring;
using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;
using Invigilo.Api.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

namespace Invigilo.Api.Services;

/// <summary>
/// The student side of an exam: list assigned exams, start or resume, save answers, submit.
/// Every time check uses the server clock. Each change locks the attempt row first, so it
/// cannot overlap with the auto-submit service or an examiner ending the attempt.
/// Committed changes are signaled to the live monitor.
/// </summary>
public sealed class AttemptService(
    AppDbContext db,
    AttemptFinalizer finalizer,
    ResultService results,
    AiProctoringOptions aiProctoring,
    ExaminerActionService examinerActions,
    MonitorNotifier notifier,
    TimeProvider clock
)
{
    private const string AlreadySubmittedMessage = "You have already submitted this exam.";
    private const string TimeOverMessage = "Time is over. Your exam was submitted automatically.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<List<StudentExamDto>> ListAsync(int studentId, CancellationToken cancellationToken)
    {
        var rows = await db
            .ExamAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Examination.IsPublished)
            .OrderBy(a => a.Examination.StartAtUtc)
            .Select(a => new
            {
                Exam = a.Examination,
                SubjectName = a.Examination.Subject.Name,
                QuestionCount = a.Examination.Questions.Count,
                Attempt = db
                    .ExamAttempts.Where(t => t.ExaminationId == a.ExaminationId && t.StudentId == studentId)
                    .Select(t => new { t.Id, t.Status, t.DeadlineUtc })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var now = Now;
        return rows.ConvertAll(row => new StudentExamDto(
            row.Exam.Id,
            row.Exam.Title,
            row.Exam.Description,
            row.SubjectName,
            ExamSchedule.StatusAt(row.Exam.StartAtUtc, row.Exam.EndAtUtc, now),
            row.Exam.StartAtUtc,
            row.Exam.EndAtUtc,
            row.Exam.DurationMinutes,
            row.Exam.RequireCamera,
            aiProctoring.SnapshotIntervalFor(row.Exam.RequireCamera),
            row.Exam.TotalMarks,
            row.Exam.PassingMarks,
            row.Exam.WrongAnswerPenalty,
            row.Exam.UnansweredPenalty,
            row.QuestionCount,
            row.Attempt?.Id,
            row.Attempt?.Status,
            row.Attempt?.DeadlineUtc,
            row.Exam.ResultsPublished
        ));
    }

    /// <summary>Starts the attempt, or resumes it after a refresh. Only one attempt per student per exam.</summary>
    public async Task<AttemptDto> StartOrResumeAsync(int examId, int studentId, CancellationToken cancellationToken)
    {
        try
        {
            return await StartOrResumeOnceAsync(examId, studentId, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two tabs started at once and the unique (exam, student) index refused the second insert. The
            // other start has committed its attempt by then, so a second pass finds it and resumes it.
            db.ChangeTracker.Clear();
            return await StartOrResumeOnceAsync(examId, studentId, cancellationToken);
        }
    }

    private async Task<AttemptDto> StartOrResumeOnceAsync(
        int examId,
        int studentId,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Shared lock on the exam row from the window check to the insert. Starts do not block each
        // other; an examiner change (FOR UPDATE, see ExamService.LockExamAsync) waits for it.
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Examinations\" WHERE \"Id\" = {examId} FOR SHARE",
            cancellationToken
        );
        var exam =
            await db
                .Examinations.AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.Id == examId && e.IsPublished && e.Assignments.Any(a => a.StudentId == studentId),
                    cancellationToken
                ) ?? throw ApiException.NotFound($"Exam {examId} was not found.");

        var existingId = await db
            .ExamAttempts.Where(a => a.ExaminationId == examId && a.StudentId == studentId)
            .Select(a => (int?)a.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existingId is int attemptId)
        {
            await LockOpenAttemptAsync(attemptId, studentId, transaction, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return await BuildAttemptDtoAsync(attemptId, cancellationToken);
        }

        var now = Now;
        switch (ExamSchedule.StatusAt(exam.StartAtUtc, exam.EndAtUtc, now))
        {
            case ExamStatus.Upcoming:
                throw ApiException.Forbidden("This exam has not started yet.");
            case ExamStatus.Completed:
                throw ApiException.Forbidden("This exam has ended. It can no longer be started.");
        }

        var attempt = new ExamAttempt
        {
            ExaminationId = examId,
            StudentId = studentId,
            StartedAtUtc = now,
            DeadlineUtc = ExamSchedule.AttemptDeadline(now, exam.EndAtUtc, exam.DurationMinutes),
            Status = AttemptStatus.InProgress,
            ShuffleSeed = AttemptShuffle.NewSeed(),
        };
        db.ExamAttempts.Add(attempt);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        notifier.ExamChanged(examId);
        return await BuildAttemptDtoAsync(attempt.Id, cancellationToken);
    }

    public async Task<SaveAnswersResponse> SaveAnswersAsync(
        int attemptId,
        int studentId,
        SaveAnswersRequest request,
        CancellationToken cancellationToken
    )
    {
        // Model validation does not look inside the list, so refuse a null item before taking any lock.
        if (request.Answers.Any(a => a is null))
        {
            throw ApiException.BadRequest("Each answer must be an object with a questionId.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var attempt = await LockOpenAttemptAsync(attemptId, studentId, transaction, cancellationToken);
        await ValidateAnswersAsync(attempt.ExaminationId, request.Answers, cancellationToken);

        var saved = await db
            .StudentAnswers.Where(a => a.AttemptId == attemptId)
            .ToDictionaryAsync(a => a.QuestionId, cancellationToken);
        // The deadline was checked under the row lock a moment ago; never stamp a save after it.
        var now = Now;
        if (now > attempt.DeadlineUtc)
        {
            now = attempt.DeadlineUtc;
        }
        foreach (var item in request.Answers)
        {
            if (!saved.TryGetValue(item.QuestionId, out var answer))
            {
                answer = new StudentAnswer { AttemptId = attemptId, QuestionId = item.QuestionId };
                db.StudentAnswers.Add(answer);
            }
            if (item.ChangesAnswer)
            {
                answer.SelectedOptionId = item.SelectedOptionId;
            }
            answer.MarkedForReview = item.MarkedForReview ?? answer.MarkedForReview;
            answer.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        notifier.AttemptUpdated(attempt.ExaminationId, attemptId);
        return new SaveAnswersResponse(request.Answers.Count, now, attempt.DeadlineUtc);
    }

    /// <summary>Manual submit. A submit that arrives after the deadline is recorded as auto-submitted.</summary>
    public async Task<SubmitResponse> SubmitAsync(int attemptId, int studentId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var attempt = await LockAsync(attemptId, studentId, cancellationToken);
        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw ApiException.Conflict(await ClosedMessageAsync(attempt, cancellationToken));
        }

        var status = Now >= attempt.DeadlineUtc ? AttemptStatus.AutoSubmitted : AttemptStatus.Submitted;
        await finalizer.FinalizeAsync(attempt, status, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        notifier.ExamChanged(attempt.ExaminationId);

        var resultsPublished = await db
            .Examinations.Where(e => e.Id == attempt.ExaminationId)
            .Select(e => e.ResultsPublished)
            .FirstAsync(cancellationToken);
        var result = resultsPublished ? await results.ForAttemptAsync(attemptId, cancellationToken) : null;
        return new SubmitResponse(attempt.Status, attempt.SubmittedAtUtc!.Value, result);
    }

    private async Task<ExamAttempt> LockAsync(int attemptId, int studentId, CancellationToken cancellationToken)
    {
        var attempt = await finalizer.LockAsync(attemptId, cancellationToken);
        // Another student's attempt is reported as "not found" so its existence is not revealed.
        return attempt is not null && attempt.StudentId == studentId
            ? attempt
            : throw ApiException.NotFound($"Attempt {attemptId} was not found.");
    }

    /// <summary>
    /// Locks the attempt and checks that it can still be changed. If its deadline has passed it is
    /// finalized right away (the background service may not have run yet) and the request is refused.
    /// </summary>
    private async Task<ExamAttempt> LockOpenAttemptAsync(
        int attemptId,
        int studentId,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken
    )
    {
        var attempt = await LockAsync(attemptId, studentId, cancellationToken);
        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw ApiException.Conflict(await ClosedMessageAsync(attempt, cancellationToken));
        }
        if (Now >= attempt.DeadlineUtc)
        {
            await finalizer.FinalizeAsync(attempt, AttemptStatus.AutoSubmitted, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            notifier.ExamChanged(attempt.ExaminationId);
            throw ApiException.Conflict(TimeOverMessage);
        }
        return attempt;
    }

    /// <summary>Why a finished attempt cannot be changed, with the examiner's reason if they ended it.</summary>
    private async Task<string> ClosedMessageAsync(ExamAttempt attempt, CancellationToken cancellationToken) =>
        attempt.Status switch
        {
            AttemptStatus.EndedByExaminer => ExaminerActionRules.EndedMessage(
                await examinerActions.EndReasonAsync(attempt.Id, cancellationToken)
            ),
            AttemptStatus.AutoSubmitted => TimeOverMessage,
            _ => AlreadySubmittedMessage,
        };

    private async Task ValidateAnswersAsync(
        int examId,
        IReadOnlyList<AnswerItem> answers,
        CancellationToken cancellationToken
    )
    {
        if (answers.Select(a => a.QuestionId).Distinct().Count() != answers.Count)
        {
            throw ApiException.BadRequest("Each question can appear only once in a save request.");
        }

        var optionsByQuestion = await db
            .ExamQuestions.Where(eq => eq.ExaminationId == examId)
            .Select(eq => new { eq.QuestionId, OptionIds = eq.Question.Options.Select(o => o.Id).ToList() })
            .ToDictionaryAsync(x => x.QuestionId, x => x.OptionIds, cancellationToken);
        foreach (var answer in answers)
        {
            if (!answer.ChangesAnswer && answer.MarkedForReview is null)
            {
                throw ApiException.BadRequest(
                    $"Send selectedOptionId, markedForReview or both for question {answer.QuestionId}."
                );
            }
            if (!optionsByQuestion.TryGetValue(answer.QuestionId, out var optionIds))
            {
                throw ApiException.BadRequest($"Question {answer.QuestionId} is not part of this exam.");
            }
            if (answer.SelectedOptionId is int optionId && !optionIds.Contains(optionId))
            {
                throw ApiException.BadRequest($"Option {optionId} does not belong to question {answer.QuestionId}.");
            }
        }
    }

    private async Task<AttemptDto> BuildAttemptDtoAsync(int attemptId, CancellationToken cancellationToken)
    {
        var attempt = await db
            .ExamAttempts.AsNoTracking()
            .Include(a => a.Examination)
            .Include(a => a.Answers)
            .FirstAsync(a => a.Id == attemptId, cancellationToken);
        var saved = attempt.Answers.ToDictionary(a => a.QuestionId);

        var questions = await db
            .ExamQuestions.AsNoTracking()
            .Where(eq => eq.ExaminationId == attempt.ExaminationId)
            .OrderBy(eq => eq.DisplayOrder)
            .Select(eq => new
            {
                eq.QuestionId,
                eq.Question.Text,
                eq.Question.Marks,
                Options = eq
                    .Question.Options.OrderBy(o => o.DisplayOrder)
                    .Select(o => new AttemptOptionDto(o.Id, o.Text))
                    .ToList(),
            })
            .ToListAsync(cancellationToken);
        // Staff views keep the examiner's order; only this student's copy is reordered.
        var exam = attempt.Examination;
        var identityPhotosTaken = await db.IdentityPhotos.AnyAsync(p => p.AttemptId == attemptId, cancellationToken);
        var paper = exam.ShuffleQuestions ? AttemptShuffle.Questions(questions, attempt.ShuffleSeed) : questions;

        return new AttemptDto(
            attempt.Id,
            attempt.ExaminationId,
            exam.Title,
            exam.Description,
            attempt.Status,
            attempt.StartedAtUtc,
            attempt.DeadlineUtc,
            Now,
            exam.RequireCamera,
            aiProctoring.SnapshotIntervalFor(exam.RequireCamera),
            identityPhotosTaken,
            exam.WrongAnswerPenalty,
            exam.UnansweredPenalty,
            paper
                .Select((q, index) =>
                {
                    var answer = saved.GetValueOrDefault(q.QuestionId);
                    var options = exam.ShuffleOptions
                        ? AttemptShuffle.Options(q.Options, attempt.ShuffleSeed, q.QuestionId)
                        : q.Options;
                    return new AttemptQuestionDto(
                        q.QuestionId,
                        index + 1,
                        q.Text,
                        q.Marks,
                        options,
                        answer?.SelectedOptionId,
                        answer?.MarkedForReview ?? false
                    );
                })
                .ToList()
        );
    }
}
