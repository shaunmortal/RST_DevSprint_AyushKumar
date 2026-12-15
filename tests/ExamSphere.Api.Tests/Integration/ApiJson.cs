using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExamSphere.Api.Tests.Integration;

/// <summary>Reads API responses in the format the API writes them: camelCase, enums as text.</summary>
public static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Awaits the request and reads the body. An error fails the test and shows its ProblemDetails.</summary>
    public static async Task<T> ReadAsync<T>(this Task<HttpResponseMessage> request)
    {
        using var response = await request;
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<T>(Options);
        Assert.NotNull(body);
        return body;
    }
}
