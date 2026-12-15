using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class AuthService(AppDbContext db, IPasswordHasher<User> passwordHasher, TokenService tokenService)
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = UserService.NormalizeEmail(request.Email);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Same message for an unknown email and a wrong password, so accounts cannot be discovered.
        if (
            user is null
            || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password)
                == PasswordVerificationResult.Failed
        )
        {
            throw ApiException.Unauthorized("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw ApiException.Forbidden("This account has been deactivated. Please contact the administrator.");
        }

        var (token, expiresAtUtc) = tokenService.CreateToken(user);
        return new LoginResponse(token, expiresAtUtc, UserDto.From(user));
    }
}
