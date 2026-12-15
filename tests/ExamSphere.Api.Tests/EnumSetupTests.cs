using System.ComponentModel.DataAnnotations;
using System.Text.Json;

using ExamSphere.Api.Configuration;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ExamSphere.Api.Tests;

public class EnumSetupTests
{
    // The API's JSON settings: ASP.NET Core's web defaults plus EnumSetup.
    private static readonly JsonSerializerOptions ApiJson = CreateApiJsonOptions();

    [Fact]
    public void EventTypeName_IsAccepted()
    {
        var request = JsonSerializer.Deserialize<ActivityRequest>("""{ "eventType": "TabHidden" }""", ApiJson);

        Assert.Equal(ActivityType.TabHidden, request!.EventType);
    }

    [Theory]
    [InlineData("""{ "eventType": 999 }""")]
    [InlineData("""{ "eventType": 0 }""")]
    [InlineData("""{ "eventType": "999" }""")]
    [InlineData("""{ "eventType": "Teleport" }""")]
    public void NumericOrUnknownEventType_IsRejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ActivityRequest>(json, ApiJson));

    [Fact]
    public void CombinedEventTypeNames_FailModelValidation()
    {
        // The JSON converter turns this list into 13, a value with no name.
        var combined = JsonSerializer
            .Deserialize<ActivityRequest>("""{ "eventType": "Cut, PaperTampered" }""", ApiJson)!
            .EventType;
        var validator = EnumValidatorFor(typeof(ActivityRequest), nameof(ActivityRequest.EventType));

        Assert.False(validator.IsValid(combined));
        Assert.True(validator.IsValid(ActivityType.Cut));
    }

    private static EnumDataTypeAttribute EnumValidatorFor(Type model, string propertyName)
    {
        var property = model.GetProperty(propertyName)!;
        var context = new ValidationMetadataProviderContext(
            ModelMetadataIdentity.ForProperty(property, property.PropertyType, model),
            ModelAttributes.GetAttributesForProperty(model, property)
        );

        new DefinedEnumValidationProvider().CreateValidationMetadata(context);

        return Assert.Single(context.ValidationMetadata.ValidatorMetadata.OfType<EnumDataTypeAttribute>());
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        EnumSetup.ConfigureJson(options);
        return options;
    }
}
