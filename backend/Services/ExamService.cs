using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;
using Invigilo.Api.Models;
using Invigilo.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

/// <summary>
/// Exam creation, scheduling, student assignment and publishing. Examiners manage their own exams;
/// admins can see and manage every exam, and create exams for an examiner. Once a student has started,
/// the exam can no longer be edited.
/// </summary>
public sealed class ExamService(AppDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<List<ExamSummaryDto>> ListAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        var rows = await SummaryRows(db.Examinations.VisibleTo(user)).ToListAsync(cancellationToken);
        return rows.ConvertAll(row => row.ToDto(Now));
    }

    public async Task<ExamDetailDto> GetAsync(int id, CurrentUser user, CancellationToken cancellationToken)
    {
        var row =
            await SummaryRows(db.Examinations.VisibleTo(user).Where(e => e.Id == id)).FirstOrDefaultAsync(cancellationToken)
            ?? throw ApiException.NotFound($"Exam {id} was not found.");

        var questions = await db
            .ExamQuestions.Where(eq => eq.ExaminationId == id)
            .OrderBy(eq => eq.DisplayOrder)
            .Select(eq => new ExamQuestionDto(
                eq.QuestionId,
                eq.Question.Text,
                eq.Question.Marks,
                eq.Question.Difficulty,
                eq.DisplayOrder
            ))
            .ToListAsync(cancellationToken);
        var students = await db
            .ExamAssignments.Where(a => a.ExaminationId == id)
            .OrderBy(a => a.Student.FullName)
            .Select(a => new StudentSummaryDto(a.StudentId, a.Student.FullName, a.Student.Email))
            .ToListAsync(cancellationToken);

        return new ExamDetailDto(row.ToDto(Now), row.Exam.Description, row.Exam.SubjectId, questions, students);
    }

    /// <summary>An examiner creates their own exam; an admin creates one for the examiner named in the request.</summary>
    public async Task<ExamDetailDto> CreateAsync(ExamRequest request, CurrentUser user, CancellationToken cancellationToken)
    {
        var exam = new Examination
        {
            Title = request.Title,
            CreatedById = await OwnerOfNewExamAsync(request.ExaminerId, user, cancellationToken),
            CreatedAtUtc = Now,
        };
        await ApplyRequestAsync(exam, request, cancellationToken);

        db.Examinations.Add(exam);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(exam.Id, user, cancellationToken);
    }

    public async Task<ExamDetailDto> UpdateAsync(
        int id,
        ExamRequest request,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockExamAsync(id, cancellationToken);
        var exam = await FindTrackedAsync(id, user, cancellationToken);
        if (request.ExaminerId is int examinerId && examinerId != exam.CreatedById)
        {
            throw ApiException.BadRequest("The examiner of an existing exam cannot be changed.");
        }
        await EnsureNoAttemptsAsync(id, "edited", cancellationToken);
        await ApplyRequestAsync(exam, request, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, user, cancellationToken);
    }

    /// <summary>Students can be added at any time; a student who already started cannot be removed.</summary>
    public async Task<ExamDetailDto> AssignStudentsAsync(
        int id,
        AssignStudentsRequest request,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockExamAsync(id, cancellationToken);
        var exam = await FindTrackedAsync(id, user, cancellationToken);
        await SyncAssignmentsAsync(exam, request.StudentIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, user, cancellationToken);
    }

    public async Task<ExamDetailDto> SetPublishedAsync(
        int id,
        bool isPublished,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockExamAsync(id, cancellationToken);
        var exam = await FindTrackedAsync(id, user, cancellationToken);
        if (!isPublished)
        {
            await EnsureNoAttemptsAsync(id, "unpublished", cancellationToken);
        }
        else if (exam.Assignments.Count == 0)
        {
            throw ApiException.BadRequest("Assign at least one student before publishing the exam.");
        }
        else if (exam.EndAtUtc <= Now)
        {
            throw ApiException.BadRequest("This exam has already ended. Change its end time before publishing it.");
        }

        exam.IsPublished = isPublished;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, user, cancellationToken);
    }

    /// <summary>Students only see their marks after results are published.</summary>
    public async Task<ExamDetailDto> SetResultsPublishedAsync(
        int id,
        bool published,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        var exam = await FindTrackedAsync(id, user, cancellationToken);
        exam.ResultsPublished = published;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, user, cancellationToken);
    }

    public async Task DeleteAsync(int id, CurrentUser user, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockExamAsync(id, cancellationToken);
        var exam = await FindTrackedAsync(id, user, cancellationToken);
        await EnsureNoAttemptsAsync(id, "deleted", cancellationToken);
        db.Examinations.Remove(exam);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<List<StudentSummaryDto>> AssignableStudentsAsync(CancellationToken cancellationToken) =>
        db
            .Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Student && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new StudentSummaryDto(u.Id, u.FullName, u.Email))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Every exam belongs to an examiner, because its questions come from that examiner's question bank.
    /// Examiners own the exams they create; an admin must name the active examiner the exam is for.
    /// </summary>
    private async Task<int> OwnerOfNewExamAsync(int? examinerId, CurrentUser user, CancellationToken cancellationToken)
    {
        if (user.Role != UserRole.Admin)
        {
            return examinerId is null || examinerId == user.Id
                ? user.Id
                : throw ApiException.Forbidden("Examiners can only create exams for themselves.");
        }
        if (examinerId is null)
        {
            throw ApiException.BadRequest("Choose the examiner who will own this exam.");
        }

        var isActiveExaminer = await db.Users.AnyAsync(
            u => u.Id == examinerId && u.Role == UserRole.Examiner && u.IsActive,
            cancellationToken
        );
        return isActiveExaminer
            ? examinerId.Value
            : throw ApiException.BadRequest($"User {examinerId} is not an active examiner.");
    }

    private async Task<Examination> FindTrackedAsync(int id, CurrentUser user, CancellationToken cancellationToken) =>
        await db
            .Examinations.VisibleTo(user)
            .Include(e => e.Questions)
            .Include(e => e.Assignments)
            // One query for both lists would return every question once per assigned student.
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
        ?? throw ApiException.NotFound($"Exam {id} was not found.");

    /// <summary>
    /// Call inside a transaction, before loading the exam. The exam row is locked (FOR UPDATE) until the
    /// caller commits: a student start holds FOR SHARE on the same row from its window check to its insert,
    /// so a change waits for starts in progress and then sees their attempts, and a start that arrives
    /// during an edit reads the new window. A student can never keep a deadline from the old window.
    /// Loading after the lock also means a change never works from a copy another change replaced meanwhile.
    /// </summary>
    private async Task LockExamAsync(int examId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Examinations\" WHERE \"Id\" = {examId} FOR UPDATE",
            cancellationToken
        );

    /// <summary>Call after <see cref="LockExamAsync"/>, so the attempts of starts in progress are visible.</summary>
    private async Task EnsureNoAttemptsAsync(int examId, string action, CancellationToken cancellationToken)
    {
        if (await db.ExamAttempts.AnyAsync(a => a.ExaminationId == examId, cancellationToken))
        {
            throw ApiException.Conflict($"Students have already started this exam, so it cannot be {action}.");
        }
    }

    /// <summary>Validates the request and copies it onto the exam (fields, questions, total marks, students).</summary>
    private async Task ApplyRequestAsync(Examination exam, ExamRequest request, CancellationToken cancellationToken)
    {
        var (startUtc, endUtc) = ValidateSchedule(request);
        if (!await db.Subjects.AnyAsync(s => s.Id == request.SubjectId, cancellationToken))
        {
            throw ApiException.BadRequest($"Subject {request.SubjectId} does not exist.");
        }

        // Questions must come from the exam owner's own question bank.
        var questions = await LoadQuestionsAsync(request, exam.CreatedById, cancellationToken);
        var totalMarks = questions.Sum(q => q.Marks);
        if (request.PassingMarks > totalMarks)
        {
            throw ApiException.BadRequest(
                $"Passing marks ({request.PassingMarks}) cannot be more than total marks ({totalMarks})."
            );
        }

        exam.Title = request.Title.Trim();
        exam.Description = request.Description?.Trim();
        exam.SubjectId = request.SubjectId;
        exam.StartAtUtc = startUtc;
        exam.EndAtUtc = endUtc;
        exam.DurationMinutes = request.DurationMinutes;
        exam.RequireCamera = request.RequireCamera;
        exam.ShuffleQuestions = request.ShuffleQuestions;
        exam.ShuffleOptions = request.ShuffleOptions;
        exam.PassingMarks = request.PassingMarks;
        exam.WrongAnswerPenalty = request.WrongAnswerPenalty;
        exam.UnansweredPenalty = request.UnansweredPenalty;
        exam.TotalMarks = totalMarks;
        SyncQuestions(exam, questions);
        await SyncAssignmentsAsync(exam, request.StudentIds ?? [], cancellationToken);

        if (request.IsPublished && exam.Assignments.Count == 0)
        {
            throw ApiException.BadRequest("Assign at least one student before publishing the exam.");
        }
        exam.IsPublished = request.IsPublished;
    }

    private (DateTime StartUtc, DateTime EndUtc) ValidateSchedule(ExamRequest request)
    {
        var startUtc = request.StartAt!.Value.UtcDateTime;
        var endUtc = request.EndAt!.Value.UtcDateTime;
        if (endUtc <= startUtc)
        {
            throw ApiException.BadRequest("The end time must be after the start time.");
        }
        if (endUtc <= Now)
        {
            throw ApiException.BadRequest("The end time must be in the future.");
        }
        if (request.DurationMinutes is int minutes && minutes > (endUtc - startUtc).TotalMinutes)
        {
            throw ApiException.BadRequest("The duration cannot be longer than the time between start and end.");
        }
        return (startUtc, endUtc);
    }

    private async Task<List<Question>> LoadQuestionsAsync(
        ExamRequest request,
        int ownerId,
        CancellationToken cancellationToken
    )
    {
        var ids = request.QuestionIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            throw ApiException.BadRequest("Select at least one question.");
        }
        if (ids.Count != request.QuestionIds.Count)
        {
            throw ApiException.BadRequest("Each question can only be added once.");
        }

        var questions = await db
            .Questions.Where(q => ids.Contains(q.Id) && q.CreatedById == ownerId)
            .ToListAsync(cancellationToken);
        if (questions.Count != ids.Count)
        {
            throw ApiException.BadRequest("Some questions do not exist in the exam owner's question bank.");
        }
        if (questions.Any(q => q.SubjectId != request.SubjectId))
        {
            throw ApiException.BadRequest("All questions must belong to the exam's subject.");
        }

        // Keep the order chosen by the examiner.
        return ids.ConvertAll(id => questions.First(q => q.Id == id));
    }

    private static void SyncQuestions(Examination exam, List<Question> questions)
    {
        var wantedIds = questions.ConvertAll(q => q.Id);
        foreach (var removed in exam.Questions.Where(eq => !wantedIds.Contains(eq.QuestionId)).ToList())
        {
            exam.Questions.Remove(removed);
        }

        for (var index = 0; index < questions.Count; index++)
        {
            var existing = exam.Questions.FirstOrDefault(eq => eq.QuestionId == questions[index].Id);
            if (existing is null)
            {
                exam.Questions.Add(new ExamQuestion { QuestionId = questions[index].Id, DisplayOrder = index + 1 });
            }
            else
            {
                existing.DisplayOrder = index + 1;
            }
        }
    }

    private async Task SyncAssignmentsAsync(
        Examination exam,
        IReadOnlyList<int> studentIds,
        CancellationToken cancellationToken
    )
    {
        var wantedIds = studentIds.Distinct().ToList();
        // Only new students must be active; one already assigned may have been deactivated since starting.
        var addedIds = wantedIds.Except(exam.Assignments.Select(a => a.StudentId)).ToList();
        var validCount = await db.Users.CountAsync(
            u => addedIds.Contains(u.Id) && u.Role == UserRole.Student && u.IsActive,
            cancellationToken
        );
        if (validCount != addedIds.Count)
        {
            throw ApiException.BadRequest("Only active students can be assigned to an exam.");
        }

        var removedIds = exam
            .Assignments.Where(a => !wantedIds.Contains(a.StudentId))
            .Select(a => a.StudentId)
            .ToList();
        if (
            removedIds.Count > 0
            && await db.ExamAttempts.AnyAsync(
                a => a.ExaminationId == exam.Id && removedIds.Contains(a.StudentId),
                cancellationToken
            )
        )
        {
            throw ApiException.Conflict("A student who has already started this exam cannot be removed from it.");
        }

        exam.Assignments.RemoveAll(a => removedIds.Contains(a.StudentId));
        foreach (var studentId in addedIds)
        {
            exam.Assignments.Add(new ExamAssignment { StudentId = studentId, AssignedAtUtc = Now });
        }
    }

    private IQueryable<SummaryRow> SummaryRows(IQueryable<Examination> exams) =>
        exams
            .AsNoTracking()
            .OrderByDescending(e => e.StartAtUtc)
            .Select(e => new SummaryRow(
                e,
                e.Subject.Name,
                e.CreatedBy.FullName,
                e.Questions.Count,
                e.Assignments.Count,
                db.ExamAttempts.Count(a => a.ExaminationId == e.Id)
            ));

    private sealed record SummaryRow(
        Examination Exam,
        string SubjectName,
        string CreatedByName,
        int QuestionCount,
        int AssignedCount,
        int AttemptCount
    )
    {
        public ExamSummaryDto ToDto(DateTime nowUtc) =>
            new(
                Exam.Id,
                Exam.Title,
                SubjectName,
                ExamSchedule.StatusAt(Exam.StartAtUtc, Exam.EndAtUtc, nowUtc),
                Exam.IsPublished,
                Exam.ResultsPublished,
                Exam.StartAtUtc,
                Exam.EndAtUtc,
                Exam.DurationMinutes,
                Exam.RequireCamera,
                Exam.ShuffleQuestions,
                Exam.ShuffleOptions,
                Exam.TotalMarks,
                Exam.PassingMarks,
                Exam.WrongAnswerPenalty,
                Exam.UnansweredPenalty,
                QuestionCount,
                AssignedCount,
                AttemptCount,
                Exam.CreatedById,
                CreatedByName
            );
    }
}
