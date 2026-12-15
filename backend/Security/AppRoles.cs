using Invigilo.Api.Models;

namespace Invigilo.Api.Security;

/// <summary>Role names for [Authorize(Roles = ...)], taken from <see cref="UserRole"/> so they cannot drift.</summary>
public static class AppRoles
{
    public const string Admin = nameof(UserRole.Admin);
    public const string Examiner = nameof(UserRole.Examiner);
    public const string Student = nameof(UserRole.Student);
    public const string AdminOrExaminer = Admin + "," + Examiner;
}

/// <summary>Claim names inside Invigilo JWTs.</summary>
public static class AppClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
    public const string PasswordStamp = "pwd_stamp";
}
