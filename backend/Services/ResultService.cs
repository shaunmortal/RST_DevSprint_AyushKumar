using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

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

    public async Task<List<ResultDto>> ForStaffAsync(
        CurrentUser user,
        int? examId,
        CancellationToken cancellationToken
    )
    {
        var results = db.ExamResults.AsQueryable();
        if (user.Role != UserRole.Admin)
        {
            results = results.Where(r => r.Attempt.Examination.CreatedById == user.Id);
        }
        if (examId is not null)
        {
            var examVisible = await db.Examinations.AnyAsync(
                e => e.Id == examId && (user.Role == UserRole.Admin || e.CreatedById == user.Id),
                cancellationToken
            );
            if (!examVisible)
            {
                throw ApiException.NotFound($"Exam {examId} was not found.");
            }
            results = results.Where(r => r.Attempt.ExaminationId == examId);
        }

        return await Project(results).ToListAsync(cancellationToken);
    }

    public Task<ResultDto?> ForAttemptAsync(int attemptId, CancellationToken cancellationToken) =>
        Project(db.ExamResults.Where(r => r.AttemptId == attemptId)).FirstOrDefaultAsync(cancellationToken);

    private static IQueryable<ResultDto> Project(IQueryable<ExamResult> results) =>
        results
            .AsNoTracking()
            .OrderByDescending(r => r.Attempt.SubmittedAtUtc)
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
