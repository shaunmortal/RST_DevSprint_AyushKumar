using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class AuthService(AppDbContext db, IPasswordHasher<User> passwordHasher, TokenService tokenService)
{
    /// <summary>
    /// Stand-in account for an unknown email. Its password hash is checked like a real one, so an unknown
    /// email takes as long to refuse as a wrong password and response times do not reveal which emails exist.
    /// </summary>
    private static readonly User UnknownUser = CreateUnknownUser();

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = UserService.NormalizeEmail(request.Email);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Same message and the same work for an unknown email and a wrong password, so accounts cannot be discovered.
        var checkedUser = user ?? UnknownUser;
        var verification = passwordHasher.VerifyHashedPassword(checkedUser, checkedUser.PasswordHash, request.Password);
        if (user is null || verification == PasswordVerificationResult.Failed)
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

    /// <summary>Hashed with the default settings, like every real account, so checking it costs the same.</summary>
    private static User CreateUnknownUser()
    {
        var user = new User { FullName = "Unknown", Email = "unknown@invalid" };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Guid.NewGuid().ToString());
        return user;
    }
}
