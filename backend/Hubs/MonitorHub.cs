using ExamSphere.Api.Data;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Hubs;

/// <summary>
/// Real-time channel of the live monitor at <see cref="Path"/>. An examiner (own exams) or an admin watches an exam
/// and receives <see cref="MonitorChanged"/>(examId). The signal carries no data: the page re-reads the monitor
/// through the REST API, so authorization and data shaping stay in one place. Pushes are sent by
/// <see cref="MonitorNotifier"/>.
/// </summary>
[Authorize]
public sealed class MonitorHub(AppDbContext db) : Hub
{
    public const string Path = "/hubs/monitor";

    public const string MonitorChanged = nameof(MonitorChanged);

    public static string ExamGroup(int examId) => $"exam-{examId}";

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
}
