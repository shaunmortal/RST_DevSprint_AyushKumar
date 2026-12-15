using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Security;
using Invigilo.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Invigilo.Api.Controllers;

/// <summary>User management. Administrators only.</summary>
[ApiController]
[Route("api/users")]
[Authorize(Roles = AppRoles.Admin)]
public sealed class UsersController(UserService userService) : ControllerBase
{
    [HttpGet]
    public async Task<List<UserDto>> List(
        [FromQuery] UserRole? role,
        [FromQuery] string? search,
        [FromQuery] PageRequest paging,
        CancellationToken cancellationToken
    ) => Response.WithTotalCount(await userService.ListAsync(role, search, paging, cancellationToken));

    [HttpGet("{id:int}")]
    public Task<UserDto> Get(int id, CancellationToken cancellationToken) =>
        userService.GetAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await userService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = user.Id }, user);
    }

    [HttpPut("{id:int}")]
    public Task<UserDto> Update(int id, UpdateUserRequest request, CancellationToken cancellationToken) =>
        userService.UpdateAsync(id, request, User.GetUserId(), cancellationToken);

    /// <summary>Activate or deactivate an account. Deactivated users are logged out on their next request.</summary>
    [HttpPatch("{id:int}/status")]
    public Task<UserDto> SetStatus(int id, UpdateUserStatusRequest request, CancellationToken cancellationToken) =>
        userService.SetActiveAsync(id, request.IsActive!.Value, User.GetUserId(), cancellationToken);
}
