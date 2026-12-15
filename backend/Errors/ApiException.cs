namespace ExamSphere.Api.Errors;

/// <summary>
/// An expected business error (not found, conflict, forbidden...). Services throw it and
/// <see cref="ApiExceptionHandler"/> turns it into a ProblemDetails response with the right status code.
/// </summary>
public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string message)
        : base(message) => StatusCode = statusCode;

    public ApiException() { }

    public ApiException(string message)
        : base(message) { }

    public ApiException(string message, Exception innerException)
        : base(message, innerException) { }

    public int StatusCode { get; } = StatusCodes.Status400BadRequest;

    public static ApiException BadRequest(string message) => new(StatusCodes.Status400BadRequest, message);

    public static ApiException Unauthorized(string message) => new(StatusCodes.Status401Unauthorized, message);

    public static ApiException Forbidden(string message) => new(StatusCodes.Status403Forbidden, message);

    public static ApiException NotFound(string message) => new(StatusCodes.Status404NotFound, message);

    public static ApiException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
}
