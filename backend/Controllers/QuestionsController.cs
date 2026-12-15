using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Security;
using Invigilo.Api.Services;
using Invigilo.Api.Services.Csv;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Invigilo.Api.Controllers;

/// <summary>
/// Question bank. Examiners manage their own questions; admins can view all questions.
/// Students have no access: correct answers stay server-side.
/// </summary>
[ApiController]
[Route("api/questions")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class QuestionsController(QuestionService questionService, QuestionImportService importService)
    : ControllerBase
{
    private const long MaxImportBytes = 1024 * 1024;

    /// <summary>
    /// Questions visible to the caller. examinerId keeps one examiner's questions, so an admin creating an
    /// exam for that examiner sees only their bank; examiners only ever see their own questions.
    /// </summary>
    [HttpGet]
    public async Task<List<QuestionDto>> List(
        [FromQuery] int? subjectId,
        [FromQuery] Difficulty? difficulty,
        [FromQuery] string? search,
        [FromQuery] int? examinerId,
        [FromQuery] PageRequest paging,
        CancellationToken cancellationToken
    ) =>
        Response.WithTotalCount(
            await questionService.ListAsync(
                User.GetCurrentUser(),
                subjectId,
                difficulty,
                search,
                examinerId,
                paging,
                cancellationToken
            )
        );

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

    /// <summary>
    /// Adds the questions of a CSV file (up to 1 MB, columns as in the template) to your question bank. Every row is
    /// checked first: if any row is invalid, nothing is imported and the problems are listed by line in rowErrors.
    /// </summary>
    [HttpPost("import")]
    [Authorize(Roles = AppRoles.Examiner)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImportBytes)]
    public async Task<ActionResult<QuestionImportResponse>> Import(IFormFile file, CancellationToken cancellationToken)
    {
        var result = await importService.ImportAsync(file, User.GetCurrentUser(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    /// <summary>An empty import file: a CSV with only the column headings.</summary>
    [HttpGet("import/template")]
    [Authorize(Roles = AppRoles.Examiner)]
    public FileContentResult ImportTemplate() =>
        File(QuestionImportService.Template(), CsvWriter.ContentType, "questions-import-template.csv");
}
