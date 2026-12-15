using System.Text;

using Microsoft.IdentityModel.Tokens;

namespace ExamSphere.Api.Security;

/// <summary>JWT settings. The signing secret comes from configuration (JWT_SECRET), never from code.</summary>
public sealed class JwtOptions
{
    public const string Issuer = "ExamSphere.Api";
    public const string Audience = "ExamSphere.Client";
    private const int MinimumSecretLength = 32;

    public required SymmetricSecurityKey SigningKey { get; init; }

    public TimeSpan Lifetime { get; init; } = TimeSpan.FromHours(8);

    public static JwtOptions FromConfiguration(IConfiguration configuration)
    {
        var secret = configuration["JWT_SECRET"];
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < MinimumSecretLength)
        {
            throw new InvalidOperationException(
                $"JWT_SECRET must be set and at least {MinimumSecretLength} characters long (see backend/.env.example)."
            );
        }

        // The .env.example files ship "<paste-a-random-secret-...>", which is long enough but public.
        if (secret.StartsWith('<') && secret.EndsWith('>'))
        {
            throw new InvalidOperationException(
                "JWT_SECRET is still the .env.example placeholder; generate one with: openssl rand -base64 48"
            );
        }

        return new JwtOptions { SigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)) };
    }
}
