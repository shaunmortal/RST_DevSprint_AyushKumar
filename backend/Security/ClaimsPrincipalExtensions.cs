using System.Globalization;
using System.Security.Claims;

using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Security;

/// <summary>The authenticated caller (id and role), taken from the validated JWT.</summary>
public readonly record struct CurrentUser(int Id, UserRole Role);

public static class ClaimsPrincipalExtensions
{
    public static CurrentUser GetCurrentUser(this ClaimsPrincipal principal) =>
        new(principal.GetUserId(), principal.GetRole());

    /// <summary>The logged-in user's id, read from the validated JWT (never from the request body).</summary>
    public static int GetUserId(this ClaimsPrincipal principal) =>
        int.TryParse(principal.FindFirstValue(AppClaims.UserId), CultureInfo.InvariantCulture, out var id)
            ? id
            : throw ApiException.Unauthorized("The access token does not contain a valid user id.");

    public static UserRole GetRole(this ClaimsPrincipal principal) =>
        Enum.TryParse<UserRole>(principal.FindFirstValue(AppClaims.Role), out var role)
            ? role
            : throw ApiException.Unauthorized("The access token does not contain a valid role.");
}
