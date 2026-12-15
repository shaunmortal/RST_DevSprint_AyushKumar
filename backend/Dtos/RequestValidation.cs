using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace ExamSphere.Api.Dtos;

/// <summary>
/// Checks a request record against its validation attributes outside model binding, for example for every row of
/// an uploaded file. The attributes are declared on the record's constructor parameters, where MVC reads them but
/// <see cref="Validator.TryValidateObject(object, ValidationContext, ICollection{ValidationResult}?, bool)"/> does
/// not, so they are read from there in the same way.
/// </summary>
public static class RequestValidation
{
    /// <summary>The messages MVC would return for the same request; empty when the request is valid.</summary>
    public static List<string> Errors(object request)
    {
        var type = request.GetType();
        var results = new List<ValidationResult>();
        foreach (var parameter in type.GetConstructors().Single().GetParameters())
        {
            var property = type.GetProperty(parameter.Name!)!;
            Validator.TryValidateValue(
                property.GetValue(request),
                new ValidationContext(request) { MemberName = property.Name },
                results,
                parameter.GetCustomAttributes<ValidationAttribute>()
            );
        }
        return results.ConvertAll(result => result.ErrorMessage ?? string.Empty);
    }
}
