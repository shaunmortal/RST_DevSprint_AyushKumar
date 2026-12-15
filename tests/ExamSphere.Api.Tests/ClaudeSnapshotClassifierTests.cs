using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Anthropic;

using ExamSphere.Api.AiProctoring;

using Microsoft.Extensions.Logging.Abstractions;

namespace ExamSphere.Api.Tests;

// Runs the real classifier against canned Messages API responses: no API key or network needed.
public class ClaudeSnapshotClassifierTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

    private const string PhoneVerdict = """
        {"phone_visible": true, "other_person": false, "no_person": false, "looking_away": false,
         "notes_or_book": false, "headphones": false, "other_screen": false, "image_unclear": false,
         "confidence": "high", "summary": "A phone is on the desk."}
        """;

    [Fact]
    public async Task ClassifyAsync_SendsTheJpegWithTheVerdictSchema()
    {
        var api = new StubMessagesApi(HttpStatusCode.OK, Message("end_turn"));

        await Classifier(api).ClassifyAsync(Jpeg, CancellationToken.None);

        var request = api.LastRequest!;
        var image = request["messages"]![0]!["content"]![0]!["source"]!;
        Assert.Equal("image/jpeg", (string?)image["media_type"]);
        Assert.Equal(Convert.ToBase64String(Jpeg), (string?)image["data"]);
        Assert.Equal("low", (string?)request["output_config"]!["effort"]);
        Assert.True(
            JsonNode.DeepEquals(
                JsonSerializer.SerializeToNode(SnapshotVerdict.Schema),
                request["output_config"]!["format"]!["schema"]
            )
        );
    }

    [Fact]
    public async Task ClassifyAsync_ReadsTheVerdict_NamingTheModelThatAnswered()
    {
        // After a refusal, the server-side fallback answers and the response names that model.
        var api = new StubMessagesApi(HttpStatusCode.OK, Message("end_turn", answeredBy: "claude-opus-4-8"));

        var verdict = await Classifier(api).ClassifyAsync(Jpeg, CancellationToken.None);

        Assert.NotNull(verdict);
        Assert.True(verdict.PhoneVisible);
        Assert.Equal(AiConfidence.High, verdict.Confidence);
        Assert.Equal("claude-opus-4-8", verdict.Model);
    }

    [Theory]
    [InlineData("max_tokens")]
    [InlineData("refusal")]
    public async Task ClassifyAsync_GivesNoVerdict_ForACutOffOrRefusedAnswer(string stopReason)
    {
        var api = new StubMessagesApi(HttpStatusCode.OK, Message(stopReason));

        Assert.Null(await Classifier(api).ClassifyAsync(Jpeg, CancellationToken.None));
    }

    [Fact]
    public async Task ClassifyAsync_StopsCallingTheApi_OnceTheKeyIsRejected()
    {
        var api = new StubMessagesApi(
            HttpStatusCode.Unauthorized,
            """{"type": "error", "error": {"type": "authentication_error", "message": "invalid x-api-key"}}"""
        );
        var classifier = Classifier(api);

        Assert.Null(await classifier.ClassifyAsync(Jpeg, CancellationToken.None));
        Assert.Null(await classifier.ClassifyAsync(Jpeg, CancellationToken.None));

        Assert.Equal(1, api.Calls);
    }

    private static ClaudeSnapshotClassifier Classifier(StubMessagesApi api) =>
        new(
            new AnthropicClient
            {
                ApiKey = "test-key-not-real",
                BaseUrl = "http://anthropic.test",
                HttpClient = new HttpClient(api),
                MaxRetries = 0,
            },
            new AiProctoringOptions(),
            NullLogger<ClaudeSnapshotClassifier>.Instance
        );

    // A structured output answer: a thinking block, then the verdict as the JSON text.
    private static string Message(string stopReason, string answeredBy = "claude-opus-5-5") =>
        new JsonObject
        {
            ["id"] = "msg_test",
            ["type"] = "message",
            ["role"] = "assistant",
            ["model"] = answeredBy,
            ["content"] = new JsonArray(
                new JsonObject
                {
                    ["type"] = "thinking",
                    ["thinking"] = "",
                    ["signature"] = "test",
                },
                new JsonObject { ["type"] = "text", ["text"] = PhoneVerdict }
            ),
            ["stop_reason"] = stopReason,
            ["stop_sequence"] = null,
            ["usage"] = new JsonObject { ["input_tokens"] = 1200, ["output_tokens"] = 80 },
        }.ToJsonString();

    private sealed class StubMessagesApi(HttpStatusCode status, string responseBody) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public JsonNode? LastRequest { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Calls++;
            LastRequest = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
            };
        }
    }
}
