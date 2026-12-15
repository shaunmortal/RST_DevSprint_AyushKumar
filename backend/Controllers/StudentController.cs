using ExamSphere.Api.Dtos;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

/// <summary>Endpoints for the logged-in student: assigned exams, attempts, answers and own results.</summary>
[ApiController]
[Route("api/student")]
[Authorize(Roles = AppRoles.Student)]
public sealed class StudentController(AttemptService attemptService, ResultService resultService) : ControllerBase
{
    [HttpGet("exams")]
    public Task<List<StudentExamDto>> Exams(CancellationToken cancellationToken) =>
        attemptService.ListAsync(User.GetUserId(), cancellationToken);

    /// <summary>Starts the exam, or resumes the attempt already in progress (e.g. after a page refresh).</summary>
    [HttpPost("exams/{examId:int}/attempt")]
    public Task<AttemptDto> StartOrResume(int examId, CancellationToken cancellationToken) =>
        attemptService.StartOrResumeAsync(examId, User.GetUserId(), cancellationToken);

    /// <summary>Saves or changes answers. Send selectedOptionId = null to clear an answer.</summary>
    [HttpPut("attempts/{attemptId:int}/answers")]
    public Task<SaveAnswersResponse> SaveAnswers(
        int attemptId,
        SaveAnswersRequest request,
        CancellationToken cancellationToken
    ) => attemptService.SaveAnswersAsync(attemptId, User.GetUserId(), request, cancellationToken);

    [HttpPost("attempts/{attemptId:int}/submit")]
    public Task<SubmitResponse> Submit(int attemptId, CancellationToken cancellationToken) =>
        attemptService.SubmitAsync(attemptId, User.GetUserId(), cancellationToken);

    /// <summary>The student's own results, for exams whose results are published.</summary>
    [HttpGet("results")]
    public Task<List<ResultDto>> Results(CancellationToken cancellationToken) =>
        resultService.ForStudentAsync(User.GetUserId(), cancellationToken);
}
