using System.Globalization;
using System.Security.Claims;

using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Security;

public static class ClaimsPrincipalExtensions
{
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
