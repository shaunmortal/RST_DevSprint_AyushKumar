using System.ComponentModel.DataAnnotations;

namespace Invigilo.Api.Dtos;

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(128)] string Password
);

public sealed record ChangePasswordRequest(
    [Required, MaxLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword
);

/// <summary>The answer to a login and to a password change, which both start a session.</summary>
public sealed record LoginResponse(string Token, DateTime ExpiresAtUtc, UserDto User);
