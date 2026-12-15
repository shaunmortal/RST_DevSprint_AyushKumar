using Invigilo.Api.AiProctoring;
using Invigilo.Api.Configuration;
using Invigilo.Api.Controllers;
using Invigilo.Api.Data;
using Invigilo.Api.Diagnostics;
using Invigilo.Api.Errors;
using Invigilo.Api.Hubs;
using Invigilo.Api.Models;
using Invigilo.Api.Retention;
using Invigilo.Api.Security;
using Invigilo.Api.Services;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

EnvFile.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration["DATABASE_CONNECTION_STRING"];
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "DATABASE_CONNECTION_STRING is not set. Copy backend/.env.example to backend/.env and fill it in (see docs/HOW-TO-RUN.md)."
    );
}

var apiPort = builder.Configuration["API_PORT"];
if (!string.IsNullOrWhiteSpace(apiPort))
{
    if (!int.TryParse(apiPort, out var port) || port is < 1 or > 65535)
    {
        throw new InvalidOperationException($"API_PORT must be a number between 1 and 65535, got '{apiPort}'.");
    }
    builder.WebHost.UseUrls($"http://localhost:{port}");
}

// Only the React app may call the API from a browser.
var frontendOrigin = builder.Configuration["FRONTEND_ORIGIN"] ?? "http://localhost:5173";

// Data access, time and password hashing
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

// Security
builder.Services.AddInvigiloAuthentication(JwtOptions.FromConfiguration(builder.Configuration));
builder.Services.AddInvigiloRateLimits();
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy
            .WithOrigins(frontendOrigin)
            .AllowAnyHeader()
            .AllowAnyMethod()
            // Lets the React app read the file name of CSV downloads and the total of a paged list.
            .WithExposedHeaders(HeaderNames.ContentDisposition, TotalCountHeader.Name)
    )
);

// Business services
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<StudentGroupService>();
builder.Services.AddScoped<SubjectService>();
builder.Services.AddScoped<QuestionService>();
builder.Services.AddScoped<QuestionImportService>();
builder.Services.AddScoped<UserImportService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<ResultService>();
builder.Services.AddScoped<AttemptFinalizer>();
builder.Services.AddScoped<AttemptService>();
builder.Services.AddScoped<MonitoringService>();
builder.Services.AddScoped<CameraClipService>();
builder.Services.AddScoped<IdentityPhotoService>();
builder.Services.AddScoped<ExaminerActionService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddHostedService<AutoSubmitService>();
builder.Services.AddInvigiloRecordingRetention();
// Optional: on only when ANTHROPIC_API_KEY is configured.
builder.Services.AddInvigiloAiProctoring(builder.Configuration);

// Real-time live monitor
builder.Services.AddSignalR();
builder.Services.AddSingleton<MonitorNotifier>();

// API plumbing: centralized errors, enums as text (defined names only), Swagger
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers().AddEnumsAsNames();
builder.Services.AddInvigiloSwagger();
builder.Services.AddInvigiloHealthChecks();

var app = builder.Build();

app.UseSecurityHeaders();
// Outside the exception handler, so the line shows the final status code of errors too.
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
// Empty error responses (401, 403, unknown routes) also become ProblemDetails with a traceId.
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "Invigilo API");
    await DbSeeder.MigrateAndSeedAsync(app.Services);
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
// After authentication, so limits can be counted per logged-in user.
app.UseRateLimiter();

app.MapInvigiloHealthChecks();
app.MapControllers();
// A connection stays open after its JWT expires unless closed; the page then reconnects with a valid token.
app.MapHub<MonitorHub>(MonitorHub.Path, options => options.CloseOnAuthenticationExpiration = true);

await app.RunAsync();
