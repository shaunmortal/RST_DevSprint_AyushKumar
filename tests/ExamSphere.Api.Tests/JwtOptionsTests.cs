using ExamSphere.Api.Security;

using Microsoft.Extensions.Configuration;

namespace ExamSphere.Api.Tests;

public class JwtOptionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("too-short")]
    // The placeholder shipped in .env.example is long enough, but everyone who has seen the repo knows it.
    [InlineData("<paste-a-random-secret-of-at-least-32-characters>")]
    public void FromConfiguration_RefusesAMissingShortOrPlaceholderSecret(string? secret)
    {
        Assert.Throws<InvalidOperationException>(() => JwtOptions.FromConfiguration(WithSecret(secret)));
    }

    [Fact]
    public void FromConfiguration_AcceptsARandomSecret()
    {
        var options = JwtOptions.FromConfiguration(WithSecret("k3J9vQ2mX8pL5tR7wY1zN4bC6dF0gH2jS8aE5uI9oP3q"));

        Assert.NotNull(options.SigningKey);
    }

    private static IConfiguration WithSecret(string? secret) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["JWT_SECRET"] = secret })
            .Build();
}
