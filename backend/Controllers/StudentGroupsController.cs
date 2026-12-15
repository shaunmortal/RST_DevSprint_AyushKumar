using Invigilo.Api.Dtos;
using Invigilo.Api.Security;
using Invigilo.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Invigilo.Api.Controllers;

/// <summary>Student groups. Admins manage them; examiners read them to pick the students of an exam.</summary>
[ApiController]
[Route("api/student-groups")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class StudentGroupsController(StudentGroupService studentGroupService) : ControllerBase
{
    [HttpGet]
    public Task<List<StudentGroupDto>> List(CancellationToken cancellationToken) =>
        studentGroupService.ListAsync(cancellationToken);

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<StudentGroupDto>> Create(
        StudentGroupRequest request,
        CancellationToken cancellationToken
    )
    {
        var group = await studentGroupService.CreateAsync(request, cancellationToken);
        // No Location header: there is no GET /api/student-groups/{id}; clients read the list.
        return StatusCode(StatusCodes.Status201Created, group);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public Task<StudentGroupDto> Update(int id, StudentGroupRequest request, CancellationToken cancellationToken) =>
        studentGroupService.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await studentGroupService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
