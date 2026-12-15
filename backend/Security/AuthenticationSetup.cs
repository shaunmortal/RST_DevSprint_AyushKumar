using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;

using ExamSphere.Api.Data;
using ExamSphere.Api.Hubs;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.Tokens;

namespace ExamSphere.Api.Security;

public static class AuthenticationSetup
{
    public const string LoginRateLimitPolicy = "login";
    public const string CameraClipRateLimitPolicy = "camera-clips";
    public const string ExaminerActionRateLimitPolicy = "examiner-actions";
    private const int LoginAttemptsPerMinute = 10;
    private const string HubAccessTokenParameter = "access_token";

    // Warnings and early ends from the live monitor: plenty for a busy exam hall, too few to flood a student.
    private const int ExaminerActionsPerMinute = 20;

    // A clip ends about every 30 seconds; the headroom lets clips queued while offline catch up.
    private const int CameraClipsPerMinute = 12;

    /// <summary>
    /// JWT bearer authentication (also for the live monitor hub), role authorization, a brute-force limit on login,
    /// an upload limit and a limit on the examiner's warnings and early ends.
    /// </summary>
    public static IServiceCollection AddExamSphereAuthentication(this IServiceCollection services, JwtOptions jwt)
    {
        services.AddSingleton(jwt);
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep claim names exactly as issued ("sub", "role") instead of legacy SOAP URIs.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = JwtOptions.Issuer,
                    ValidAudience = JwtOptions.Audience,
                    IssuerSigningKey = jwt.SigningKey,
                    NameClaimType = AppClaims.Name,
                    RoleClaimType = AppClaims.Role,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ReadHubTokenFromQuery,
                    OnTokenValidated = RejectInactiveOrChangedUsersAsync,
                };
            });
        services.AddAuthorization();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(
                LoginRateLimitPolicy,
                context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = LoginAttemptsPerMinute,
                            Window = TimeSpan.FromMinutes(1),
                        }
                    )
            );
            limiter.AddPolicy(CameraClipRateLimitPolicy, context => PerUserPerMinute(context, CameraClipsPerMinute));
            limiter.AddPolicy(
                ExaminerActionRateLimitPolicy,
                context => PerUserPerMinute(context, ExaminerActionsPerMinute)
            );
        });

        return services;
    }

    private static RateLimitPartition<string> PerUserPerMinute(HttpContext context, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(AppClaims.UserId) ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1) }
        );

    /// <summary>
    /// Browsers cannot send headers with a WebSocket, so the SignalR client passes the JWT as ?access_token=.
    /// Accepted on the live monitor hub only: anywhere else a token in a URL would just end up in logs.
    /// </summary>
    private static Task ReadHubTokenFromQuery(MessageReceivedContext context)
    {
        var token = context.Request.Query[HubAccessTokenParameter];
        if (!StringValues.IsNullOrEmpty(token) && context.Request.Path.StartsWithSegments(MonitorHub.Path))
        {
            context.Token = token;
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// A JWT stays valid until it expires, so also check the database on every request:
    /// deactivated users, and users whose role was changed, are rejected immediately.
    /// </summary>
    private static async Task RejectInactiveOrChangedUsersAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var tokenRole = principal?.FindFirstValue(AppClaims.Role);
        if (!int.TryParse(principal?.FindFirstValue(AppClaims.UserId), CultureInfo.InvariantCulture, out var userId))
        {
            context.Fail("The access token does not contain a valid user id.");
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var user = await db
            .Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.IsActive, u.Role })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (user is null || !user.IsActive || user.Role.ToString() != tokenRole)
        {
            context.Fail("This account is inactive or its role has changed. Please log in again.");
        }
    }
}
