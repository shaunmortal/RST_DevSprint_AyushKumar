using Invigilo.Api.Retention;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Invigilo.Api.Tests;

public class RecordingRetentionOptionsTests
{
    [Theory]
    [InlineData(null, 30)]
    [InlineData("0", 0)]
    [InlineData("90", 90)]
    public void Days_DefaultToThirty_AndCanBeConfigured(string? configured, int expected)
    {
        Assert.Equal(expected, Bind(configured).Days);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("3651")]
    public void DaysOutsideTheRange_AreRejectedWithTheKeyInTheMessage(string configured)
    {
        var exception = Assert.Throws<OptionsValidationException>(() => Bind(configured));

        Assert.Contains("RecordingRetention:Days must be between 0 and 3650.", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Binds and validates the options exactly as the API registers them.</summary>
    private static RecordingRetentionOptions Bind(string? days)
    {
        var settings = new Dictionary<string, string?>();
        if (days is not null)
        {
            settings["RecordingRetention:Days"] = days;
        }
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddInvigiloRecordingRetention()
            .BuildServiceProvider();
        return services.GetRequiredService<IOptions<RecordingRetentionOptions>>().Value;
    }
}
