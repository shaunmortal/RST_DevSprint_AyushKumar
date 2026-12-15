using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ExamSphere.Api.Configuration;

/// <summary>
/// Enums travel as their names ("TabHidden"), and a request may only use a value the enum defines. A value
/// without a name, such as 999, would otherwise be stored and break every page that reads it back.
/// </summary>
public static class EnumSetup
{
    /// <summary>JSON enums as names, plus a model validation check that each value is defined.</summary>
    public static IMvcBuilder AddEnumsAsNames(this IMvcBuilder mvc) =>
        mvc.AddMvcOptions(options => options.ModelMetadataDetailsProviders.Add(new DefinedEnumValidationProvider()))
            .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));

    /// <summary>Enums are written and read as names; a number such as "eventType": 999 is refused.</summary>
    public static void ConfigureJson(JsonSerializerOptions options) =>
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
}

/// <summary>
/// Puts [EnumDataType] on every enum a request can carry, so only defined values pass model validation (400).
/// The JSON converter still turns a list of names such as "Cut, PaperTampered" into one number with no name.
/// </summary>
public sealed class DefinedEnumValidationProvider : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        var type = Nullable.GetUnderlyingType(context.Key.ModelType) ?? context.Key.ModelType;
        if (type.IsEnum)
        {
            context.ValidationMetadata.ValidatorMetadata.Add(
                new EnumDataTypeAttribute(type)
                {
                    ErrorMessage = $"{{0}} must be one of: {string.Join(", ", Enum.GetNames(type))}.",
                }
            );
        }
    }
}
