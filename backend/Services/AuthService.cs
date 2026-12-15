using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;
using Invigilo.Api.Models;
using Invigilo.Api.Security;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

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

        return StartSession(user);
    }

    /// <summary>
    /// Changes the user's own password. Tokens carry a stamp of the password (<see cref="PasswordStamp"/>), so every
    /// session of the account ends, and this one continues with the new token.
    /// </summary>
    public async Task<LoginResponse> ChangePasswordAsync(
        int userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken
    )
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, cancellationToken);
        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
        if (verification == PasswordVerificationResult.Failed)
        {
            // 400, not 401: the session is valid, only the typed password is wrong.
            throw ApiException.BadRequest("The current password is not correct.");
        }
        if (request.NewPassword == request.CurrentPassword)
        {
            throw ApiException.BadRequest("The new password must be different from the current one.");
        }

        var checkedHash = user.PasswordHash;
        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);

        // Replaces only the hash that was checked above: if an administrator reset the password in the meantime,
        // someone who knows just the old one must not undo that.
        var updated = await db
            .Users.Where(u => u.Id == userId && u.PasswordHash == checkedHash)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.PasswordHash, user.PasswordHash), cancellationToken);
        if (updated == 0)
        {
            throw ApiException.Conflict("The password was changed in the meantime. Please log in again.");
        }

        return StartSession(user);
    }

    private LoginResponse StartSession(User user)
    {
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
