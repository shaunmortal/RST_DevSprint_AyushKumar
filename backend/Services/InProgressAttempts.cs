using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>An attempt that is in progress, with what monitoring needs to know about its exam.</summary>
public sealed record InProgressAttempt(bool RequireCamera);

/// <summary>Single place for the rule "students add monitoring data to their own attempt, while it runs".</summary>
public static class InProgressAttempts
{
    /// <summary>
    /// The student's own attempt while it is in progress. Another student's attempt is reported as not found (404),
    /// and after the deadline the attempt is closed (409) even if the auto-submit tick has not run yet.
    /// </summary>
    public static async Task<InProgressAttempt> FindInProgressAsync(
        this IQueryable<ExamAttempt> attempts,
        int attemptId,
        int studentId,
        DateTime nowUtc,
        CancellationToken cancellationToken
    )
    {
        var attempt =
            await attempts
                .AsNoTracking()
                .Where(a => a.Id == attemptId && a.StudentId == studentId)
                .Select(a => new
                {
                    a.Status,
                    a.DeadlineUtc,
                    a.Examination.RequireCamera,
                })
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw ApiException.NotFound($"Attempt {attemptId} was not found.");
        if (attempt.Status != AttemptStatus.InProgress || nowUtc >= attempt.DeadlineUtc)
        {
            throw ApiException.Conflict("This attempt is no longer in progress.");
        }
        return new InProgressAttempt(attempt.RequireCamera);
    }
}
