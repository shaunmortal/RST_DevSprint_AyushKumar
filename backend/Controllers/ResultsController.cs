using ExamSphere.Api.Dtos;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Csv;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ExamSphere.Api.Controllers;

/// <summary>Results for staff: examiners see their own exams' results, admins see all.</summary>
[ApiController]
[Route("api/results")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class ResultsController(ResultService resultService) : ControllerBase
{
    [HttpGet]
    public Task<List<ResultDto>> List([FromQuery] int? examId, CancellationToken cancellationToken) =>
        resultService.ForStaffAsync(User.GetCurrentUser(), examId, cancellationToken);

    /// <summary>Results of one exam as a CSV file for spreadsheets: one row per submitted attempt.</summary>
    [HttpGet("export")]
    public async Task<FileContentResult> Export(
        [FromQuery, BindRequired] int examId,
        CancellationToken cancellationToken
    )
    {
        var results = await resultService.ForStaffAsync(User.GetCurrentUser(), examId, cancellationToken);
        return File(CsvExports.Results(results), CsvWriter.ContentType, $"exam-{examId}-results.csv");
    }
}
