using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

public class User
{
    public int Id { get; set; }

    [MaxLength(120)]
    public required string FullName { get; set; }

    /// <summary>Stored lower-case so login is case-insensitive.</summary>
    [MaxLength(256)]
    public required string Email { get; set; }

    /// <summary>ASP.NET Core PasswordHasher output (PBKDF2, salted). Never the plain password.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    /// <summary>Deactivated users cannot log in. Users are never hard-deleted so history stays intact.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
}
