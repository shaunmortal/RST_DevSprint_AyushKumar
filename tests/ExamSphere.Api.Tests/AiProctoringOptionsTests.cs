using ExamSphere.Api.AiProctoring;

using Microsoft.Extensions.Configuration;

namespace ExamSphere.Api.Tests;

public class AiProctoringOptionsTests
{
    private const string FakeKey = "test-key-not-real";

    [Fact]
    public void FromConfiguration_IsOff_WithoutAnApiKey()
    {
        var options = AiProctoringOptions.FromConfiguration(Configuration());

        Assert.False(options.Enabled);
        Assert.Null(options.SnapshotIntervalFor(requireCamera: true));
    }

    [Fact]
    public void FromConfiguration_IsOnWithDefaults_WhenTheApiKeyIsSet()
    {
        var options = AiProctoringOptions.FromConfiguration(Configuration(("ANTHROPIC_API_KEY", FakeKey)));

        Assert.True(options.Enabled);
        Assert.Equal("claude-opus-5-5", options.Model);
        Assert.Equal(30, options.SnapshotIntervalSeconds);
        Assert.Equal(4, options.MaxConcurrentRequests);
        Assert.Equal(100, options.QueueCapacity);
        Assert.Equal(30, options.RequestTimeoutSeconds);
    }

    [Fact]
    public void FromConfiguration_CanBeSwitchedOff_WithAKeySet()
    {
        var options = AiProctoringOptions.FromConfiguration(
            Configuration(("ANTHROPIC_API_KEY", FakeKey), ("AiProctoring:Enabled", "false"))
        );

        Assert.False(options.Enabled);
    }

    [Fact]
    public void FromConfiguration_Throws_WhenEnabledWithoutAKey()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            AiProctoringOptions.FromConfiguration(Configuration(("AiProctoring:Enabled", "true")))
        );

        Assert.Contains("ANTHROPIC_API_KEY", error.Message);
    }

    [Theory]
    [InlineData("claude-opus-5-5")]
    [InlineData("claude-sonnet-5-5")]
    [InlineData("claude-haiku-5-5")]
    public void FromConfiguration_AcceptsTheSupportedModels(string model)
    {
        var options = AiProctoringOptions.FromConfiguration(
            Configuration(("ANTHROPIC_API_KEY", FakeKey), ("AiProctoring:Model", model))
        );

        Assert.Equal(model, options.Model);
    }

    [Fact]
    public void FromConfiguration_Throws_ForAnUnsupportedModel()
    {
        Assert.Throws<InvalidOperationException>(() =>
            AiProctoringOptions.FromConfiguration(
                Configuration(("ANTHROPIC_API_KEY", FakeKey), ("AiProctoring:Model", "gpt-4o"))
            )
        );
    }

    [Theory]
    [InlineData("SnapshotIntervalSeconds", "10")]
    [InlineData("SnapshotIntervalSeconds", "300")]
    [InlineData("MaxConcurrentRequests", "1")]
    [InlineData("QueueCapacity", "1000")]
    [InlineData("RequestTimeoutSeconds", "5")]
    public void FromConfiguration_AcceptsValuesAtTheEdgesOfTheirRange(string setting, string value)
    {
        var exception = Record.Exception(() =>
            AiProctoringOptions.FromConfiguration(
                Configuration(("ANTHROPIC_API_KEY", FakeKey), ($"AiProctoring:{setting}", value))
            )
        );

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("SnapshotIntervalSeconds", "9")]
    [InlineData("SnapshotIntervalSeconds", "301")]
    [InlineData("MaxConcurrentRequests", "0")]
    [InlineData("QueueCapacity", "1001")]
    [InlineData("RequestTimeoutSeconds", "4")]
    public void FromConfiguration_Throws_ForValuesOutsideTheirRange(string setting, string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            AiProctoringOptions.FromConfiguration(
                Configuration(("ANTHROPIC_API_KEY", FakeKey), ($"AiProctoring:{setting}", value))
            )
        );

        Assert.Contains(setting, error.Message);
    }

    [Fact]
    public void FromConfiguration_IsCheckedEvenWhenOff()
    {
        Assert.Throws<InvalidOperationException>(() =>
            AiProctoringOptions.FromConfiguration(Configuration(("AiProctoring:SnapshotIntervalSeconds", "1")))
        );
    }

    [Theory]
    [InlineData(30, 4)] // two snapshots a minute, with headroom for a page reload
    [InlineData(10, 12)]
    [InlineData(45, 4)]
    [InlineData(300, 2)]
    public void MaxSnapshotsPerMinute_DoublesTheConfiguredRate(int intervalSeconds, int expected)
    {
        var options = new AiProctoringOptions { SnapshotIntervalSeconds = intervalSeconds };

        Assert.Equal(expected, options.MaxSnapshotsPerMinute);
    }

    [Theory]
    [InlineData(true, true, 30)]
    [InlineData(true, false, null)]
    [InlineData(false, true, null)]
    public void SnapshotIntervalFor_IsSetOnlyForCameraExams_WhenOn(bool enabled, bool requireCamera, int? expected)
    {
        var options = new AiProctoringOptions { Enabled = enabled };

        Assert.Equal(expected, options.SnapshotIntervalFor(requireCamera));
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => KeyValuePair.Create(s.Key, (string?)s.Value)))
            .Build();
}
