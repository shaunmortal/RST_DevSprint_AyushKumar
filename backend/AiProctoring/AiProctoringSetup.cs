using System.Threading.Channels;

using Anthropic;

namespace ExamSphere.Api.AiProctoring;

public static class AiProctoringSetup
{
    /// <summary>
    /// The optional AI webcam review: its settings (checked here, at startup), the snapshot queue and, only when it
    /// is on, the Anthropic client and the worker that reviews the queue. The upload limit is in RateLimitSetup.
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
