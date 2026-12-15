using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

/// <summary>
/// Question bank. Examiners manage their own questions; admins can view all questions.
/// Students have no access: correct answers stay server-side.
/// </summary>
[ApiController]
[Route("api/questions")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class QuestionsController(QuestionService questionService) : ControllerBase
{
    /// <summary>
    /// Questions visible to the caller. examinerId keeps one examiner's questions, so an admin creating an
    /// exam for that examiner sees only their bank; examiners only ever see their own questions.
    /// </summary>
    [HttpGet]
    public Task<List<QuestionDto>> List(
        [FromQuery] int? subjectId,
        [FromQuery] Difficulty? difficulty,
        [FromQuery] string? search,
        [FromQuery] int? examinerId,
        CancellationToken cancellationToken
    ) => questionService.ListAsync(User.GetCurrentUser(), subjectId, difficulty, search, examinerId, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<QuestionDto> Get(int id, CancellationToken cancellationToken) =>
        questionService.GetAsync(id, User.GetCurrentUser(), cancellationToken);

    [HttpPost]
    [Authorize(Roles = AppRoles.Examiner)]
    public async Task<ActionResult<QuestionDto>> Create(QuestionRequest request, CancellationToken cancellationToken)
    {
        var question = await questionService.CreateAsync(request, User.GetCurrentUser(), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = question.Id }, question);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Examiner)]
    public Task<QuestionDto> Update(int id, QuestionRequest request, CancellationToken cancellationToken) =>
        questionService.UpdateAsync(id, request, User.GetCurrentUser(), cancellationToken);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Examiner)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await questionService.DeleteAsync(id, User.GetCurrentUser(), cancellationToken);
        return NoContent();
    }
}
