using System.Collections.ObjectModel;

namespace ExamSphere.Api.Errors;

/// <summary>
/// An expected business error (not found, conflict, forbidden...). Services throw it and
/// <see cref="ApiExceptionHandler"/> turns it into a ProblemDetails response with the right status code.
/// </summary>
public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string message, IReadOnlyDictionary<string, object?>? extensions = null)
        : base(message)
    {
        StatusCode = statusCode;
        Extensions = extensions ?? ReadOnlyDictionary<string, object?>.Empty;
    }

    public ApiException() { }

    public ApiException(string message)
        : base(message) { }

    public ApiException(string message, Exception innerException)
        : base(message, innerException) { }

    public int StatusCode { get; } = StatusCodes.Status400BadRequest;

    /// <summary>Extra members of the ProblemDetails response, for example the invalid rows of an import.</summary>
    public IReadOnlyDictionary<string, object?> Extensions { get; } = ReadOnlyDictionary<string, object?>.Empty;

    public static ApiException BadRequest(string message, IReadOnlyDictionary<string, object?>? extensions = null) =>
        new(StatusCodes.Status400BadRequest, message, extensions);

    public static ApiException Unauthorized(string message) => new(StatusCodes.Status401Unauthorized, message);

    public static ApiException Forbidden(string message) => new(StatusCodes.Status403Forbidden, message);

    public static ApiException NotFound(string message) => new(StatusCodes.Status404NotFound, message);

    public static ApiException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
}
