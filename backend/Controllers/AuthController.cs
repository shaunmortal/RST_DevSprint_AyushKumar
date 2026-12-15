using ExamSphere.Api.Dtos;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService authService, UserService userService) : ControllerBase
{
    /// <summary>Log in with email and password. Returns a JWT to send as "Authorization: Bearer &lt;token&gt;".</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationSetup.LoginRateLimitPolicy)]
    public Task<LoginResponse> Login(LoginRequest request, CancellationToken cancellationToken) =>
        authService.LoginAsync(request, cancellationToken);

    /// <summary>The currently logged-in user.</summary>
    [HttpGet("me")]
    [Authorize]
    public Task<UserDto> Me(CancellationToken cancellationToken) =>
        userService.GetAsync(User.GetUserId(), cancellationToken);
}
