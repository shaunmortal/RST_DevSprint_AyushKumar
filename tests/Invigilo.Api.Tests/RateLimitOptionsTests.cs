using Invigilo.Api.Security;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Invigilo.Api.Tests;

public class RateLimitOptionsTests
{
    [Fact]
    public void Defaults_ApplyWhenTheSectionIsMissing()
    {
        var limits = Bind([]);

        Assert.Equal(10, limits.LoginPerMinute);
        Assert.Equal(5, limits.PasswordChangesPerMinute);
        Assert.Equal(12, limits.CameraClipsPerMinute);
        Assert.Equal(120, limits.AnswerSavesPerMinute);
        Assert.Equal(60, limits.ActivityEventsPerMinute);
        Assert.Equal(20, limits.ExaminerActionsPerMinute);
    }

    [Fact]
    public void Configuration_OverridesOneLimit_AndKeepsTheOtherDefaults()
    {
        var limits = Bind(new() { ["RateLimits:LoginPerMinute"] = "500" });

        Assert.Equal(500, limits.LoginPerMinute);
        Assert.Equal(120, limits.AnswerSavesPerMinute);
    }

    [Theory]
    [InlineData("RateLimits:LoginPerMinute", "0")]
    [InlineData("RateLimits:PasswordChangesPerMinute", "0")]
    [InlineData("RateLimits:CameraClipsPerMinute", "-1")]
    [InlineData("RateLimits:AnswerSavesPerMinute", "0")]
    [InlineData("RateLimits:ActivityEventsPerMinute", "-60")]
    [InlineData("RateLimits:ExaminerActionsPerMinute", "0")]
    public void ZeroOrNegativeLimit_IsRejectedWithTheKeyInTheMessage(string key, string value)
    {
        var exception = Assert.Throws<OptionsValidationException>(() => Bind(new() { [key] = value }));

        Assert.Contains($"{key} must be a positive number.", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Binds and validates the options exactly as the API registers them.</summary>
    private static RateLimitOptions Bind(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddInvigiloRateLimits()
            .BuildServiceProvider();
        return services.GetRequiredService<IOptions<RateLimitOptions>>().Value;
    }
}
