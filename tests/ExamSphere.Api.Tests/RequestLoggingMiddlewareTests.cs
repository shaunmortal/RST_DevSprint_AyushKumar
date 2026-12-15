using System.Security.Claims;

using ExamSphere.Api.Diagnostics;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ExamSphere.Api.Tests;

public class RequestLoggingMiddlewareTests
{
    private readonly RecordingLogger _logger = new();

    [Fact]
    public async Task InvokeAsync_LogsOneStructuredLine_WithStatusUserAndTraceId()
    {
        var context = NewContext("/api/users/42", userId: "7");

        await RunAsync(context, StatusCodes.Status404NotFound);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal("GET", entry["Method"]);
        Assert.Equal("/api/users/42", entry["Path"]?.ToString());
        Assert.Equal(404, entry["StatusCode"]);
        Assert.Equal("7", entry["UserId"]);
        // Without an Activity the trace id falls back to the request id, as in ProblemDetails.
        Assert.Equal(context.TraceIdentifier, entry["TraceId"]);
    }

    [Fact]
    public async Task InvokeAsync_LogsAnonymousRequests()
    {
        await RunAsync(NewContext("/api/auth/login", userId: null), StatusCodes.Status200OK);

        Assert.Equal("anonymous", Assert.Single(_logger.Entries)["UserId"]);
    }

    [Fact]
    public async Task InvokeAsync_SkipsHealthProbes()
    {
        await RunAsync(NewContext("/health/ready", userId: null), StatusCodes.Status200OK);

        Assert.Empty(_logger.Entries);
    }

    private Task RunAsync(HttpContext context, int statusCode)
    {
        var middleware = new RequestLoggingMiddleware(
            next =>
            {
                next.Response.StatusCode = statusCode;
                return Task.CompletedTask;
            },
            _logger
        );
        return middleware.InvokeAsync(context);
    }

    private static DefaultHttpContext NewContext(string path, string? userId)
    {
        var context = new DefaultHttpContext { TraceIdentifier = "request-1" };
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        if (userId is not null)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userId)], "test"));
        }
        return context;
    }

    /// <summary>Keeps the structured values of every log entry.</summary>
    private sealed class RecordingLogger : ILogger<RequestLoggingMiddleware>
    {
        public List<Dictionary<string, object?>> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            if (state is IEnumerable<KeyValuePair<string, object?>> values)
            {
                Entries.Add(values.ToDictionary(pair => pair.Key, pair => pair.Value));
            }
        }
    }
}
