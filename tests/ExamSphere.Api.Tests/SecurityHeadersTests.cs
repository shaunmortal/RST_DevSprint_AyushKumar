using ExamSphere.Api.Security;

using Microsoft.AspNetCore.Http;

namespace ExamSphere.Api.Tests;

public class SecurityHeadersTests
{
    private const string StrictPolicy = "default-src 'none'; frame-ancestors 'none'";

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/student/attempts/7/answers")]
    public void Apply_AddsEveryHeaderAndTheStrictPolicy_ToApiResponses(string path)
    {
        var headers = ApplyTo(path);

        Assert.Equal("nosniff", headers.XContentTypeOptions);
        Assert.Equal("DENY", headers.XFrameOptions);
        Assert.Equal("no-referrer", headers["Referrer-Policy"]);
        Assert.Equal(StrictPolicy, headers.ContentSecurityPolicy);
    }

    [Theory]
    [InlineData("/swagger/index.html")] // Swagger UI needs its scripts and styles
    [InlineData("/health/ready")]
    [InlineData("/apidocs")] // only the /api segment, not every path starting with the same letters
    public void Apply_AddsTheBasicHeadersButNoPolicy_OutsideTheApi(string path)
    {
        var headers = ApplyTo(path);

        Assert.Equal("nosniff", headers.XContentTypeOptions);
        Assert.Equal("DENY", headers.XFrameOptions);
        Assert.Equal("no-referrer", headers["Referrer-Policy"]);
        Assert.False(headers.ContainsKey("Content-Security-Policy"));
    }

    private static IHeaderDictionary ApplyTo(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;

        SecurityHeaders.Apply(context);

        return context.Response.Headers;
    }
}
