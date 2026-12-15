using ExamSphere.Api.Dtos;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

/// <summary>Exam management for examiners (own exams) and admins (all exams).</summary>
[ApiController]
[Route("api/exams")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class ExamsController(ExamService examService) : ControllerBase
{
    [HttpGet]
    public Task<List<ExamSummaryDto>> List(CancellationToken cancellationToken) =>
        examService.ListAsync(User.GetCurrentUser(), cancellationToken);

    [HttpGet("{id:int}")]
    public Task<ExamDetailDto> Get(int id, CancellationToken cancellationToken) =>
        examService.GetAsync(id, User.GetCurrentUser(), cancellationToken);

    /// <summary>Active students that can be assigned to exams.</summary>
    [HttpGet("assignable-students")]
    public Task<List<StudentSummaryDto>> AssignableStudents(CancellationToken cancellationToken) =>
        examService.AssignableStudentsAsync(cancellationToken);

    /// <summary>Examiners create their own exams; an admin creates one for an active examiner (examinerId).</summary>
    [HttpPost]
    public async Task<ActionResult<ExamDetailDto>> Create(ExamRequest request, CancellationToken cancellationToken)
    {
        var exam = await examService.CreateAsync(request, User.GetCurrentUser(), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = exam.Exam.Id }, exam);
    }

    [HttpPut("{id:int}")]
    public Task<ExamDetailDto> Update(int id, ExamRequest request, CancellationToken cancellationToken) =>
        examService.UpdateAsync(id, request, User.GetCurrentUser(), cancellationToken);

    [HttpPut("{id:int}/students")]
    public Task<ExamDetailDto> AssignStudents(
        int id,
        AssignStudentsRequest request,
        CancellationToken cancellationToken
    ) => examService.AssignStudentsAsync(id, request, User.GetCurrentUser(), cancellationToken);

    [HttpPatch("{id:int}/publish")]
    public Task<ExamDetailDto> Publish(int id, PublishRequest request, CancellationToken cancellationToken) =>
        examService.SetPublishedAsync(id, request.IsPublished!.Value, User.GetCurrentUser(), cancellationToken);

    [HttpPatch("{id:int}/results-publish")]
    public Task<ExamDetailDto> PublishResults(int id, PublishRequest request, CancellationToken cancellationToken) =>
        examService.SetResultsPublishedAsync(id, request.IsPublished!.Value, User.GetCurrentUser(), cancellationToken);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await examService.DeleteAsync(id, User.GetCurrentUser(), cancellationToken);
        return NoContent();
    }
}
