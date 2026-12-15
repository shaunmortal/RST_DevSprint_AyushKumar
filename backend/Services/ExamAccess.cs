using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>Single place for the rule "admins see every exam, examiners see only the exams they created".</summary>
public static class ExamAccess
{
    public static IQueryable<Examination> VisibleTo(this IQueryable<Examination> exams, CurrentUser user) =>
        user.Role == UserRole.Admin ? exams : exams.Where(e => e.CreatedById == user.Id);

    /// <summary>Whether the attempt exists and belongs to an exam the user can see.</summary>
    public static Task<bool> IsAttemptVisibleAsync(
        this AppDbContext db,
        int attemptId,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        var visibleExamIds = db.Examinations.VisibleTo(user).Select(e => e.Id);
        return db.ExamAttempts.AnyAsync(
            a => a.Id == attemptId && visibleExamIds.Contains(a.ExaminationId),
            cancellationToken
        );
    }
}
