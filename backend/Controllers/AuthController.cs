using Invigilo.Api.Dtos;
using Invigilo.Api.Security;
using Invigilo.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Invigilo.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService authService, UserService userService) : ControllerBase
{
    /// <summary>Log in with email and password. Returns a JWT to send as "Authorization: Bearer &lt;token&gt;".</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSetup.LoginPolicy)]
    public Task<LoginResponse> Login(LoginRequest request, CancellationToken cancellationToken) =>
        authService.LoginAsync(request, cancellationToken);

    /// <summary>
    /// Change your own password. Ends every session of this account; the response holds a new token for this one.
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting(RateLimitSetup.PasswordChangesPolicy)]
    public Task<LoginResponse> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        authService.ChangePasswordAsync(User.GetUserId(), request, cancellationToken);

    /// <summary>The currently logged-in user.</summary>
    [HttpGet("me")]
    [Authorize]
    public Task<UserDto> Me(CancellationToken cancellationToken) =>
        userService.GetAsync(User.GetUserId(), cancellationToken);
}
