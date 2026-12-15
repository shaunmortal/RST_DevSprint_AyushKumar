using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;
using Invigilo.Api.Models;
using Invigilo.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

/// <summary>
/// Result visibility: students see their own results only after they are published,
/// examiners see results of their own exams, admins see all results.
/// </summary>
public sealed class ResultService(AppDbContext db)
{
    public Task<List<ResultDto>> ForStudentAsync(int studentId, CancellationToken cancellationToken) =>
        Project(
                db.ExamResults.Where(r =>
                    r.Attempt.StudentId == studentId && r.Attempt.Examination.ResultsPublished
                )
            )
            .ToListAsync(cancellationToken);

    public async Task<PagedList<ResultDto>> ForStaffAsync(
        CurrentUser user,
        int? examId,
        PageRequest paging,
        CancellationToken cancellationToken
    )
    {
        var visibleExamIds = db.Examinations.VisibleTo(user).Select(e => e.Id);
        var results = db.ExamResults.Where(r => visibleExamIds.Contains(r.Attempt.ExaminationId));
        if (examId is not null)
        {
            var examVisible = await db.Examinations.VisibleTo(user).AnyAsync(e => e.Id == examId, cancellationToken);
            if (!examVisible)
            {
                throw ApiException.NotFound($"Exam {examId} was not found.");
            }
            results = results.Where(r => r.Attempt.ExaminationId == examId);
        }

        return await Project(results).ToPagedListAsync(paging, cancellationToken);
    }

    public Task<ResultDto?> ForAttemptAsync(int attemptId, CancellationToken cancellationToken) =>
        Project(db.ExamResults.Where(r => r.AttemptId == attemptId)).FirstOrDefaultAsync(cancellationToken);

    private static IQueryable<ResultDto> Project(IQueryable<ExamResult> results) =>
        results
            .AsNoTracking()
            .OrderByDescending(r => r.Attempt.SubmittedAtUtc)
            // Attempts that were auto-submitted at the end of an exam share their submit time.
            .ThenByDescending(r => r.AttemptId)
            .Select(r => new ResultDto(
                r.AttemptId,
                r.Attempt.ExaminationId,
                r.Attempt.Examination.Title,
                r.Attempt.StudentId,
                r.Attempt.Student.FullName,
                r.Attempt.Student.Email,
                r.Attempt.Status,
                r.Attempt.StartedAtUtc,
                r.Attempt.SubmittedAtUtc,
                r.TotalMarks,
                r.Attempt.Examination.PassingMarks,
                r.ObtainedMarks,
                r.Percentage,
                r.IsPassed,
                r.CorrectCount,
                r.WrongCount,
                r.UnansweredCount
            ));
}
