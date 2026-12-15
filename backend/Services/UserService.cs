using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;
using Invigilo.Api.Models;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

/// <summary>User management for administrators. Users are deactivated, never deleted.</summary>
public sealed class UserService(AppDbContext db, IPasswordHasher<User> passwordHasher, TimeProvider clock)
{
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public async Task<PagedList<UserDto>> ListAsync(
        UserRole? role,
        string? search,
        PageRequest paging,
        CancellationToken cancellationToken
    )
    {
        var query = db.Users.AsNoTracking();
        if (role is not null)
        {
            query = query.Where(u => u.Role == role);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern) || EF.Functions.ILike(u.Email, pattern));
        }

        var users = await query
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FullName)
            .ThenBy(u => u.Id)
            .ToPagedListAsync(paging, cancellationToken);
        return users.ConvertAll(UserDto.From);
    }

    public async Task<UserDto> GetAsync(int id, CancellationToken cancellationToken) =>
        UserDto.From(await FindAsync(id, cancellationToken));

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        await EnsureEmailIsFreeAsync(email, exceptUserId: null, cancellationToken);

        var user = NewUser(request, passwordHasher, clock.GetUtcNow().UtcDateTime);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return UserDto.From(user);
    }

    public async Task<UserDto> UpdateAsync(
        int id,
        UpdateUserRequest request,
        int currentUserId,
        CancellationToken cancellationToken
    )
    {
        if (id == currentUserId && request.Role != UserRole.Admin)
        {
            throw ApiException.BadRequest("You cannot remove your own administrator role.");
        }

        var user = await FindAsync(id, cancellationToken);
        var email = NormalizeEmail(request.Email);
        await EnsureEmailIsFreeAsync(email, id, cancellationToken);

        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.Role = request.Role!.Value;
        if (!string.IsNullOrEmpty(request.NewPassword))
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        }

        await db.SaveChangesAsync(cancellationToken);
        return UserDto.From(user);
    }

    public async Task<UserDto> SetActiveAsync(
        int id,
        bool isActive,
        int currentUserId,
        CancellationToken cancellationToken
    )
    {
        if (id == currentUserId && !isActive)
        {
            throw ApiException.BadRequest("You cannot deactivate your own account.");
        }

        var user = await FindAsync(id, cancellationToken);
        user.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return UserDto.From(user);
    }

    /// <summary>The account for a valid request, with its password hashed. Saving it is up to the caller.</summary>
    public static User NewUser(CreateUserRequest request, IPasswordHasher<User> passwordHasher, DateTime createdAtUtc)
    {
        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = NormalizeEmail(request.Email),
            Role = request.Role!.Value,
            CreatedAtUtc = createdAtUtc,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        return user;
    }

    private async Task<User> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
        ?? throw ApiException.NotFound($"User {id} was not found.");

    private async Task EnsureEmailIsFreeAsync(string email, int? exceptUserId, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(u => u.Email == email && u.Id != exceptUserId, cancellationToken))
        {
            throw ApiException.Conflict($"Another user already uses {email}.");
        }
    }
}
