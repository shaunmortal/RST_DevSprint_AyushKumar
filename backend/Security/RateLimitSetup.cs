using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;

using Invigilo.Api.AiProctoring;
using Invigilo.Api.Errors;

using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Invigilo.Api.Security;

/// <summary>
/// Per-minute request limits from <see cref="RateLimitOptions"/>: per client IP for login, per user for password
/// changes, per student for the endpoints an exam page calls again and again, per examiner for warnings and early
/// ends. The AI snapshot limit
/// follows <see cref="AiProctoringOptions.MaxSnapshotsPerMinute"/> instead. A refused request gets 429
/// ProblemDetails with Retry-After.
/// </summary>
public static class RateLimitSetup
{
    public const string LoginPolicy = "login";
    public const string PasswordChangesPolicy = "password-changes";
    public const string CameraClipsPolicy = "camera-clips";
    public const string AnswerSavesPolicy = "answer-saves";
    public const string ActivityEventsPolicy = "activity-events";
    public const string ExaminerActionsPolicy = "examiner-actions";
    public const string AiSnapshotsPolicy = "ai-snapshots";

    private const string RejectedMessage = "Too many requests. Please wait a minute and try again.";
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddInvigiloRateLimits(this IServiceCollection services)
    {
        services
            .AddOptions<RateLimitOptions>()
            .BindConfiguration(RateLimitOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddRateLimiter(static limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = static (context, _) => WriteRejectionAsync(context);
        });
        // A separate step so the policies get the bound and validated limits.
        services
            .AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitOptions>, AiProctoringOptions>(
                static (limiter, limits, aiProctoring) => AddPolicies(limiter, limits.Value, aiProctoring)
            );
        return services;
    }

    private static void AddPolicies(
        RateLimiterOptions limiter,
        RateLimitOptions limits,
        AiProctoringOptions aiProctoring
    )
    {
        limiter.AddPolicy(LoginPolicy, context => PerMinute(ClientIp(context), limits.LoginPerMinute));
        limiter.AddPolicy(
            PasswordChangesPolicy,
            context => PerMinute(UserId(context), limits.PasswordChangesPerMinute)
        );
        limiter.AddPolicy(CameraClipsPolicy, context => PerMinute(UserId(context), limits.CameraClipsPerMinute));
        limiter.AddPolicy(AnswerSavesPolicy, context => PerMinute(UserId(context), limits.AnswerSavesPerMinute));
        limiter.AddPolicy(
            ActivityEventsPolicy,
            context => PerMinute(UserId(context), limits.ActivityEventsPerMinute)
        );
        limiter.AddPolicy(
            ExaminerActionsPolicy,
            context => PerMinute(UserId(context), limits.ExaminerActionsPerMinute)
        );
        limiter.AddPolicy(
            AiSnapshotsPolicy,
            context => PerMinute(UserId(context), aiProctoring.MaxSnapshotsPerMinute)
        );
    }

    private static RateLimitPartition<string> PerMinute(string partitionKey, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = Window }
        );

    private static string ClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // The per-user endpoints require a login, and the limiter runs after authentication.
    private static string UserId(HttpContext context) =>
        context.User.FindFirstValue(AppClaims.UserId) ?? "anonymous";

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds)
                .ToString(CultureInfo.InvariantCulture);
        }
        await context
            .HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteErrorAsync(context.HttpContext, StatusCodes.Status429TooManyRequests, RejectedMessage);
    }
}
