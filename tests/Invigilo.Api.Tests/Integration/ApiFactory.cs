using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;

using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Security;
using Invigilo.Api.Services;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Npgsql;

namespace Invigilo.Api.Tests.Integration;

/// <summary>
/// Runs the real API in memory against a new PostgreSQL database that lives for one test run.
/// The Development environment applies the migrations and seeds the demo users, and the
/// database is dropped when the run ends.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Any PostgreSQL connection string; the database name in it is replaced by a new one.</summary>
    public const string ConnectionStringVariable = "TEST_DATABASE_CONNECTION_STRING";

    private const string DatabaseNamePrefix = "invigilo_it_";
    private const int JwtSecretBytes = 48;

    private readonly string? _connectionString = TestDatabaseConnectionString();
    private readonly Dictionary<string, LoggedInUser> _usersByEmail = [];

    /// <summary>The value of <see cref="ConnectionStringVariable"/>, or null when it is not set.</summary>
    public static string? BaseConnectionString
    {
        get
        {
            var value = Environment.GetEnvironmentVariable(ConnectionStringVariable);
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
    }

    public TestClock Clock { get; } = new();

    /// <summary>
    /// Logs a user in once per run and reuses the client, so the password is hashed only once.
    /// </summary>
    public async Task<LoggedInUser> LoginAsync(string email, string password)
    {
        if (_usersByEmail.TryGetValue(email, out var user))
        {
            return user;
        }

        var client = CreateClient();
        var login = await client
            .PostAsJsonAsync("api/auth/login", new LoginRequest(email, password))
            .ReadAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return _usersByEmail[email] = new LoggedInUser(login.User.Id, client);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        // Program.cs reads these before the host is built, so they go in as host settings. Settings
        // win over user secrets and .env, so a test run never touches the developer's own database.
        builder.UseSetting("DATABASE_CONNECTION_STRING", _connectionString);
        builder.UseSetting("JWT_SECRET", Convert.ToBase64String(RandomNumberGenerator.GetBytes(JwtSecretBytes)));
        // Every test logs in from the same in-memory address; the login limit is not tested here.
        builder.UseSetting($"{RateLimitOptions.SectionName}:{nameof(RateLimitOptions.LoginPerMinute)}", "1000");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            // JwtBearer checks token lifetimes on the real clock, so tokens are issued on it as well.
            services.Replace(
                ServiceDescriptor.Singleton(provider => new TokenService(
                    provider.GetRequiredService<JwtOptions>(),
                    TimeProvider.System
                ))
            );
        });
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            // Also when stopping the API throws, so a failed run does not leave its database behind.
            if (_connectionString is not null)
            {
                var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connectionString).Options;
                await using var db = new AppDbContext(options);
                await db.Database.EnsureDeletedAsync();
            }
        }
    }

    private static string? TestDatabaseConnectionString() =>
        BaseConnectionString is { } baseConnectionString
            ? new NpgsqlConnectionStringBuilder(baseConnectionString)
            {
                Database = DatabaseNamePrefix + Guid.NewGuid().ToString("N"),
            }.ConnectionString
            : null;
}

/// <summary>A logged-in user: their id and a client that sends their token.</summary>
public sealed record LoggedInUser(int Id, HttpClient Client);

/// <summary>
/// All integration tests share one API and database. A collection runs its tests one at a time,
/// which they need because they share the clock.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "API";
}
