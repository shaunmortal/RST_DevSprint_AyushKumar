namespace ExamSphere.Api.AiProctoring;

/// <summary>
/// Settings of the optional AI webcam review, from the "AiProctoring" configuration section. It is on when
/// ANTHROPIC_API_KEY is configured, unless AiProctoring:Enabled says otherwise. Checked once at startup, so a bad
/// value stops the API with a clear message instead of failing on every snapshot. The key itself is not kept here.
/// </summary>
public sealed class AiProctoringOptions
{
    public const string SectionName = "AiProctoring";
    public const string ApiKeySetting = "ANTHROPIC_API_KEY";

    public const int MinSnapshotIntervalSeconds = 10;
    public const int MaxSnapshotIntervalSeconds = 300;
    public const int MaxConcurrentRequestsLimit = 32;

    // Each queued snapshot can hold up to 150 KB of memory, so 1000 is at most about 150 MB.
    public const int MaxQueueCapacity = 1000;
    public const int MinRequestTimeoutSeconds = 5;
    public const int MaxRequestTimeoutSeconds = 300;

    private const int SecondsPerMinute = 60;

    // Headroom over the configured rate, so a page reload that restarts the browser's timer is not refused.
    private const int RateLimitHeadroom = 2;

    /// <summary>The request (adaptive thinking, effort, structured output) is written for these models.</summary>
    public static readonly IReadOnlyList<string> SupportedModels =
    [
        "claude-opus-5-5",
        "claude-sonnet-5-5",
        "claude-haiku-5-5",
    ];

    /// <summary>Defaults to whether ANTHROPIC_API_KEY is set.</summary>
    public bool Enabled { get; init; }

    /// <summary>One of <see cref="SupportedModels"/>.</summary>
    public string Model { get; init; } = "claude-opus-5-5";

    /// <summary>How often the exam screen sends a snapshot.</summary>
    public int SnapshotIntervalSeconds { get; init; } = 30;

    /// <summary>The most AI calls in flight at once, so a full exam hall cannot exceed the API's rate limits.</summary>
    public int MaxConcurrentRequests { get; init; } = 4;

    /// <summary>Snapshots waiting for a free call. When it is full, new snapshots are refused with 503.</summary>
    public int QueueCapacity { get; init; } = 100;

    /// <summary>How long one AI call may take before its snapshot is skipped.</summary>
    public int RequestTimeoutSeconds { get; init; } = 30;

    /// <summary>Uploads one student may make per minute: the configured rate, with headroom.</summary>
    public int MaxSnapshotsPerMinute =>
        RateLimitHeadroom * (int)Math.Ceiling((double)SecondsPerMinute / SnapshotIntervalSeconds);

    /// <summary>The interval the exam screen sends snapshots at, or null when the attempt gets no AI review.</summary>
    public int? SnapshotIntervalFor(bool requireCamera) => Enabled && requireCamera ? SnapshotIntervalSeconds : null;

    public static AiProctoringOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var hasApiKey = !string.IsNullOrWhiteSpace(configuration[ApiKeySetting]);
        var defaults = new AiProctoringOptions();
        var options = new AiProctoringOptions
        {
            Enabled = section.GetValue(nameof(Enabled), hasApiKey),
            Model = section[nameof(Model)] ?? defaults.Model,
            SnapshotIntervalSeconds = section.GetValue(
                nameof(SnapshotIntervalSeconds),
                defaults.SnapshotIntervalSeconds
            ),
            MaxConcurrentRequests = section.GetValue(nameof(MaxConcurrentRequests), defaults.MaxConcurrentRequests),
            QueueCapacity = section.GetValue(nameof(QueueCapacity), defaults.QueueCapacity),
            RequestTimeoutSeconds = section.GetValue(nameof(RequestTimeoutSeconds), defaults.RequestTimeoutSeconds),
        };
        options.Validate(hasApiKey);
        return options;
    }

    private void Validate(bool hasApiKey)
    {
        if (Enabled && !hasApiKey)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(Enabled)} is true but {ApiKeySetting} is not set (see backend/.env.example)."
            );
        }
        if (!SupportedModels.Contains(Model))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(Model)} must be one of {string.Join(", ", SupportedModels)}, got '{Model}'."
            );
        }
        RequireRange(
            nameof(SnapshotIntervalSeconds),
            SnapshotIntervalSeconds,
            MinSnapshotIntervalSeconds,
            MaxSnapshotIntervalSeconds
        );
        RequireRange(nameof(MaxConcurrentRequests), MaxConcurrentRequests, 1, MaxConcurrentRequestsLimit);
        RequireRange(nameof(QueueCapacity), QueueCapacity, 1, MaxQueueCapacity);
        RequireRange(
            nameof(RequestTimeoutSeconds),
            RequestTimeoutSeconds,
            MinRequestTimeoutSeconds,
            MaxRequestTimeoutSeconds
        );
    }

    private static void RequireRange(string name, int value, int min, int max)
    {
        if (value < min || value > max)
        {
            throw new InvalidOperationException($"{SectionName}:{name} must be between {min} and {max}, got {value}.");
        }
    }
}
