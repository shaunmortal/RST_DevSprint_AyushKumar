using System.Text.Json;
using System.Text.Json.Nodes;

using ExamSphere.Api.AiProctoring;

namespace ExamSphere.Api.Tests;

public class SnapshotVerdictTests
{
    private const string FlaggedAnswer = """
        {
          "phone_visible": true,
          "other_person": false,
          "no_person": false,
          "looking_away": true,
          "notes_or_book": false,
          "headphones": false,
          "other_screen": false,
          "image_unclear": false,
          "confidence": "high",
          "summary": "A phone is in the student's hand."
        }
        """;

    [Fact]
    public void Parse_ReadsSnakeCaseFieldsAndConfidence()
    {
        var verdict = SnapshotVerdict.Parse(FlaggedAnswer);

        Assert.True(verdict.PhoneVisible);
        Assert.True(verdict.LookingAway);
        Assert.False(verdict.OtherPerson);
        Assert.Equal(AiConfidence.High, verdict.Confidence);
        Assert.Equal("A phone is in the student's hand.", verdict.Summary);
    }

    [Fact]
    public void Parse_RejectsAnAnswerWithAMissingField()
    {
        var answer = AnswerWith(json => json.Remove("summary"));

        Assert.ThrowsAny<JsonException>(() => SnapshotVerdict.Parse(answer));
    }

    [Fact]
    public void Parse_RejectsANullField()
    {
        var answer = AnswerWith(json => json["summary"] = null);

        Assert.ThrowsAny<JsonException>(() => SnapshotVerdict.Parse(answer));
    }

    [Fact]
    public void Parse_RejectsAnUnknownField()
    {
        var answer = AnswerWith(json => json["grade"] = "A");

        Assert.ThrowsAny<JsonException>(() => SnapshotVerdict.Parse(answer));
    }

    [Theory]
    [InlineData("\"certain\"")]
    [InlineData("2")]
    public void Parse_RejectsAConfidenceOutsideTheEnum(string confidence)
    {
        var answer = AnswerWith(json => json["confidence"] = JsonNode.Parse(confidence));

        Assert.ThrowsAny<JsonException>(() => SnapshotVerdict.Parse(answer));
    }

    [Fact]
    public void Schema_RequiresExactlyTheFieldsOfTheVerdict()
    {
        var parameters = typeof(SnapshotVerdict).GetConstructors().Single().GetParameters();
        var expected = parameters.Select(p => JsonNamingPolicy.SnakeCaseLower.ConvertName(p.Name!)).Order();

        var required = SnapshotVerdict.Schema["required"].EnumerateArray().Select(e => e.GetString()!).Order();
        var properties = SnapshotVerdict.Schema["properties"].EnumerateObject().Select(p => p.Name).Order();

        Assert.Equal(expected, required);
        Assert.Equal(expected, properties);
        Assert.False(SnapshotVerdict.Schema["additionalProperties"].GetBoolean());
    }

    [Fact]
    public void Schema_ConfidenceValues_AreAllParsed()
    {
        var values = SnapshotVerdict.Schema["properties"].GetProperty("confidence").GetProperty("enum");

        var parsed = values
            .EnumerateArray()
            .Select(value => SnapshotVerdict.Parse(AnswerWith(json => json["confidence"] = value.GetString())))
            .Select(verdict => verdict.Confidence);

        Assert.Equal([AiConfidence.Low, AiConfidence.Medium, AiConfidence.High], parsed);
    }

    private static string AnswerWith(Action<JsonObject> change)
    {
        var json = JsonNode.Parse(FlaggedAnswer)!.AsObject();
        change(json);
        return json.ToJsonString();
    }
}
