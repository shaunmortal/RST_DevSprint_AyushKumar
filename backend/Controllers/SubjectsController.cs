using ExamSphere.Api.Dtos;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

/// <summary>Subjects. Admins and examiners can view and edit; only admins can delete.</summary>
[ApiController]
[Route("api/subjects")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class SubjectsController(SubjectService subjectService) : ControllerBase
{
    [HttpGet]
    public Task<List<SubjectDto>> List(CancellationToken cancellationToken) =>
        subjectService.ListAsync(cancellationToken);

    [HttpPost]
    public async Task<ActionResult<SubjectDto>> Create(SubjectRequest request, CancellationToken cancellationToken)
    {
        var subject = await subjectService.CreateAsync(request, cancellationToken);
        // No Location header: there is no GET /api/subjects/{id}; clients read the list.
        return StatusCode(StatusCodes.Status201Created, subject);
    }

    [HttpPut("{id:int}")]
    public Task<SubjectDto> Update(int id, SubjectRequest request, CancellationToken cancellationToken) =>
        subjectService.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await subjectService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
