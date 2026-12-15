namespace Invigilo.Api.Retention;

public static class RecordingRetentionSetup
{
    public static IServiceCollection AddInvigiloRecordingRetention(this IServiceCollection services)
    {
        services
            .AddOptions<RecordingRetentionOptions>()
            .BindConfiguration(RecordingRetentionOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<RecordingCleaner>();
        services.AddHostedService<RecordingRetentionService>();
        return services;
    }
}
