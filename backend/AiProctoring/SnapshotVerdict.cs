using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExamSphere.Api.AiProctoring;

/// <summary>How sure the AI is of what it reports.</summary>
public enum AiConfidence
{
    Low,
    Medium,
    High,
}

/// <summary>
/// What the AI saw in one webcam snapshot: its structured answer, read with <see cref="Parse"/>. The JSON uses
/// snake_case names ("phone_visible") and must match <see cref="Schema"/> exactly.
/// </summary>
public sealed record SnapshotVerdict(
    bool PhoneVisible,
    bool OtherPerson,
    bool NoPerson,
    bool LookingAway,
    bool NotesOrBook,
    bool Headphones,
    bool OtherScreen,
    bool ImageUnclear,
    AiConfidence Confidence,
    string Summary
)
{
    /// <summary>
    /// The JSON schema of the answer, sent as the structured output format so the reply always parses.
    /// The descriptions tell the model what each field means.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, JsonElement> Schema =
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
            """
            {
              "type": "object",
              "properties": {
                "phone_visible": { "type": "boolean", "description": "A mobile phone is visible." },
                "other_person": { "type": "boolean", "description": "Someone besides the student is visible." },
                "no_person": { "type": "boolean", "description": "No person is visible." },
                "looking_away": { "type": "boolean", "description": "The student clearly looks away from the screen." },
                "notes_or_book": { "type": "boolean", "description": "Notes, a book or printed pages are in view." },
                "headphones": { "type": "boolean", "description": "The student wears headphones or earbuds." },
                "other_screen": { "type": "boolean", "description": "Another monitor, laptop or tablet is visible." },
                "image_unclear": { "type": "boolean", "description": "Too dark, blurred or covered to judge." },
                "confidence": {
                  "type": "string",
                  "enum": ["low", "medium", "high"],
                  "description": "How sure you are about what you report."
                },
                "summary": {
                  "type": "string",
                  "description": "One plain sentence for the examiner about what is visible, at most 200 characters."
                }
              },
              "required": [
                "phone_visible", "other_person", "no_person", "looking_away", "notes_or_book",
                "headphones", "other_screen", "image_unclear", "confidence", "summary"
              ],
              "additionalProperties": false
            }
            """
        )!;

    // Strict on purpose: an answer with a missing, null or unknown field is an error, never a silent default.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>The model that gave the verdict: a refusal fallback can answer instead of the configured one.</summary>
    [JsonIgnore]
    public string Model { get; init; } = "";

    /// <summary>Reads the model's answer; throws <see cref="JsonException"/> if it does not match the schema.</summary>
    public static SnapshotVerdict Parse(string json) =>
        JsonSerializer.Deserialize<SnapshotVerdict>(json, JsonOptions)
        ?? throw new JsonException("The AI answer was null instead of a verdict.");
}
