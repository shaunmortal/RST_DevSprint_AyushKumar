using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using Npgsql;

namespace ExamSphere.Api.Tests;

public class ApiExceptionHandlerTests
{
    private static readonly PostgresException NullCharacterError = new(
        "invalid byte sequence for encoding \"UTF8\": 0x00",
        "ERROR",
        "ERROR",
        PostgresErrorCodes.CharacterNotInRepertoire
    );

    [Fact]
    public async Task ApiException_KeepsItsStatusMessageAndExtensions()
    {
        CsvLineError[] rowErrors = [new(3, "Subject \"Physics\" does not exist.")];
        var exception = ApiException.BadRequest(
            "Nothing was imported.",
            new Dictionary<string, object?> { ["rowErrors"] = rowErrors }
        );

        var (status, problem) = await HandleAsync(exception);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("Nothing was imported.", problem.Detail);
        Assert.Same(rowErrors, problem.Extensions["rowErrors"]);
    }

    [Fact]
    public async Task NullCharacterInAQuery_IsABadRequest()
    {
        var (status, problem) = await HandleAsync(NullCharacterError);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("Text cannot contain a null character.", problem.Detail);
    }

    [Fact]
    public async Task NullCharacterInASave_IsABadRequest()
    {
        var (status, problem) = await HandleAsync(new DbUpdateException("Save failed.", NullCharacterError));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("Text cannot contain a null character.", problem.Detail);
    }

    [Fact]
    public async Task UnexpectedError_IsAGeneric500WithoutInternals()
    {
        var (status, problem) = await HandleAsync(new InvalidOperationException("Connection string is wrong."));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Equal("Something went wrong on the server. Please try again.", problem.Detail);
        Assert.Empty(problem.Extensions);
    }

    private static async Task<(int Status, ProblemDetails Problem)> HandleAsync(Exception exception)
    {
        var problems = new CapturingProblemDetailsService();
        var handler = new ApiExceptionHandler(problems, NullLogger<ApiExceptionHandler>.Instance);
        var context = new DefaultHttpContext();

        await handler.TryHandleAsync(context, exception, CancellationToken.None);

        return (context.Response.StatusCode, problems.Written!);
    }

    private sealed class CapturingProblemDetailsService : IProblemDetailsService
    {
        public ProblemDetails? Written { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            Written = context.ProblemDetails;
            return ValueTask.CompletedTask;
        }
    }
}
