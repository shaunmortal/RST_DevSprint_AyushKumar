using System.ComponentModel.DataAnnotations;

using Invigilo.Api.Models;

namespace Invigilo.Api.Dtos;

/// <summary>Public view of a user. The password hash is never included.</summary>
public sealed record UserDto(int Id, string FullName, string Email, UserRole Role, bool IsActive, DateTime CreatedAtUtc)
{
    public static UserDto From(User user) =>
        new(user.Id, user.FullName, user.Email, user.Role, user.IsActive, user.CreatedAtUtc);
}

public sealed record CreateUserRequest(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required(ErrorMessage = "Role must be Admin, Examiner or Student.")] UserRole? Role
);

public sealed record UpdateUserRequest(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required] UserRole? Role,
    [StringLength(128, MinimumLength = 8)] string? NewPassword
);

public sealed record UpdateUserStatusRequest([Required] bool? IsActive);
