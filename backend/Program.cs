using ExamSphere.Api.Configuration;
using ExamSphere.Api.Data;

using Microsoft.EntityFrameworkCore;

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

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    await DbSeeder.MigrateAndSeedAsync(app.Services);
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseAuthorization();

app.MapControllers();

await app.RunAsync();
