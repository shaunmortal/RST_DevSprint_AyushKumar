using System.Text.Json;

using ExamSphere.Api.Configuration;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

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
    // Read as flags, each list would pass as another event: Cut | Paste is Paste, Copy | Cut is CameraOff and
    // Cut | PaperTampered is PhoneDetected.
    [InlineData("""{ "eventType": "Cut, Paste" }""")]
    [InlineData("""{ "eventType": "Copy, Cut" }""")]
    [InlineData("""{ "eventType": "Cut, PaperTampered" }""")]
    public void NumericUnknownOrCombinedEventType_IsRejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ActivityRequest>(json, ApiJson));

    [Fact]
    public void EnumValuesAndDictionaryKeys_AreWrittenAsNames()
    {
        var response = new
        {
            EventType = ActivityType.Paste,
            EventCounts = new Dictionary<ActivityType, int> { [ActivityType.Cut] = 2 },
        };

        var json = JsonSerializer.Serialize(response, ApiJson);

        Assert.Equal("""{"eventType":"Paste","eventCounts":{"Cut":2}}""", json);
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        EnumSetup.ConfigureJson(options);
        return options;
    }
}
