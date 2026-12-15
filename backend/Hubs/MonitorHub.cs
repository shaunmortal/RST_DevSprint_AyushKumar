using ExamSphere.Api.Data;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Hubs;

/// <summary>
/// Real-time channel of the live monitor at <see cref="Path"/>. An examiner (own exams) or an admin watches an exam
/// and receives <see cref="MonitorChanged"/>(examId); a student joins their own attempt and receives
/// <see cref="ExaminerWarning"/>(message) and <see cref="AttemptEnded"/>(reason). The examiner signal carries no
/// data: the page re-reads the monitor through the REST API, so authorization and data shaping stay in one place.
/// Pushes are sent by <see cref="MonitorNotifier"/>.
/// </summary>
[Authorize]
public sealed class MonitorHub(AppDbContext db, ExaminerActionService examinerActions) : Hub
{
    public const string Path = "/hubs/monitor";

    public const string MonitorChanged = nameof(MonitorChanged);
    public const string ExaminerWarning = nameof(ExaminerWarning);
    public const string AttemptEnded = nameof(AttemptEnded);

    public static string ExamGroup(int examId) => $"exam-{examId}";

    public static string AttemptGroup(int attemptId) => $"attempt-{attemptId}";

    /// <summary>Receive <see cref="MonitorChanged"/> for one exam the caller can see.</summary>
    [Authorize(Roles = AppRoles.AdminOrExaminer)]
    public async Task WatchExam(int examId)
    {
        var user = Context.User!.GetCurrentUser();
        var visible = await db
            .Examinations.VisibleTo(user)
            .AnyAsync(e => e.Id == examId, Context.ConnectionAborted);
        if (!visible)
        {
            throw new HubException($"Exam {examId} was not found.");
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, ExamGroup(examId), Context.ConnectionAborted);
    }

    /// <summary>
    /// Receive the examiner's warnings and early end for the caller's own attempt. An end the student missed (for
    /// example while this connection was down) is sent at once; the exam page ignores a repeated end.
    /// </summary>
    [Authorize(Roles = AppRoles.Student)]
    public async Task JoinAttempt(int attemptId)
    {
        var studentId = Context.User!.GetUserId();
        var isOwn = await db.ExamAttempts.AnyAsync(
            a => a.Id == attemptId && a.StudentId == studentId,
            Context.ConnectionAborted
        );
        if (!isOwn)
        {
            throw new HubException($"Attempt {attemptId} was not found.");
        }

        // Join before reading: an end committed after the read then still reaches this connection through the group.
        await Groups.AddToGroupAsync(Context.ConnectionId, AttemptGroup(attemptId), Context.ConnectionAborted);
        if (await examinerActions.EndReasonAsync(attemptId, Context.ConnectionAborted) is string reason)
        {
            await Clients.Caller.SendAsync(AttemptEnded, reason, Context.ConnectionAborted);
        }
    }
}
