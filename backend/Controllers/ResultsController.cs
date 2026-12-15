using Invigilo.Api.Dtos;
using Invigilo.Api.Security;
using Invigilo.Api.Services;
using Invigilo.Api.Services.Csv;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Invigilo.Api.Controllers;

/// <summary>Results for staff: examiners see their own exams' results, admins see all.</summary>
[ApiController]
[Route("api/results")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class ResultsController(ResultService resultService) : ControllerBase
{
    [HttpGet]
    public async Task<List<ResultDto>> List(
        [FromQuery] int? examId,
        [FromQuery] PageRequest paging,
        CancellationToken cancellationToken
    ) =>
        Response.WithTotalCount(
            await resultService.ForStaffAsync(User.GetCurrentUser(), examId, paging, cancellationToken)
        );

    /// <summary>Results of one exam as a CSV file for spreadsheets: one row per submitted attempt.</summary>
    [HttpGet("export")]
    public async Task<FileContentResult> Export(
        [FromQuery, BindRequired] int examId,
        CancellationToken cancellationToken
    )
    {
        var results = await resultService.ForStaffAsync(
            User.GetCurrentUser(),
            examId,
            PageRequest.WholeList,
            cancellationToken
        );
        return File(CsvExports.Results(results.Items), CsvWriter.ContentType, $"exam-{examId}-results.csv");
    }
}
