using System.Threading.Channels;

using Anthropic;

using ExamSphere.Api.Security;

namespace ExamSphere.Api.AiProctoring;

public static class AiProctoringSetup
{
    public const string SnapshotRateLimitPolicy = "ai-snapshots";

    /// <summary>
    /// The optional AI webcam review: its settings (checked here, at startup), the snapshot queue, an upload limit
    /// and, only when it is on, the Anthropic client and the worker that reviews the queue.
    /// </summary>
    public static IServiceCollection AddExamSphereAiProctoring(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var options = AiProctoringOptions.FromConfiguration(configuration);
        services.AddSingleton(options);
        // Bounded, so a slow or unreachable AI service costs a fixed amount of memory, never more.
        services.AddSingleton(
            Channel.CreateBounded<SnapshotJob>(new BoundedChannelOptions(options.QueueCapacity) { SingleReader = true })
        );
        services.AddScoped<AiSnapshotService>();
        services.AddRateLimiter(limiter =>
            limiter.AddPolicy(
                SnapshotRateLimitPolicy,
                context => AuthenticationSetup.PerUserPerMinute(context, options.MaxSnapshotsPerMinute)
            )
        );

        if (options.Enabled)
        {
            services.AddSingleton(_ => new AnthropicClient
            {
                ApiKey = configuration[AiProctoringOptions.ApiKeySetting],
            });
            services.AddSingleton<ISnapshotClassifier, ClaudeSnapshotClassifier>();
            services.AddHostedService<AiSnapshotWorker>();
        }
        return services;
    }
}
