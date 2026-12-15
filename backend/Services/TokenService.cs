using System.Globalization;
using System.Security.Claims;

using Invigilo.Api.Models;
using Invigilo.Api.Security;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Invigilo.Api.Services;

/// <summary>Issues signed JWT access tokens carrying the user's id, email, name, role and password stamp.</summary>
public sealed class TokenService(JwtOptions options, TimeProvider clock)
{
    private readonly JsonWebTokenHandler _handler = new();

    public (string Token, DateTime ExpiresAtUtc) CreateToken(User user)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expiresAt = now.Add(options.Lifetime);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = JwtOptions.Issuer,
            Audience = JwtOptions.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
                [
                    new Claim(AppClaims.UserId, user.Id.ToString(CultureInfo.InvariantCulture)),
                    new Claim(AppClaims.Email, user.Email),
                    new Claim(AppClaims.Name, user.FullName),
                    new Claim(AppClaims.Role, user.Role.ToString()),
                    new Claim(AppClaims.PasswordStamp, PasswordStamp.Of(user.PasswordHash)),
                ]
            ),
            SigningCredentials = new SigningCredentials(options.SigningKey, SecurityAlgorithms.HmacSha256),
        };

        return (_handler.CreateToken(descriptor), expiresAt);
    }
}
