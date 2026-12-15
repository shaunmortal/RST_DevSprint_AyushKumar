using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Dtos;

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(128)] string Password
);

public sealed record LoginResponse(string Token, DateTime ExpiresAtUtc, UserDto User);
