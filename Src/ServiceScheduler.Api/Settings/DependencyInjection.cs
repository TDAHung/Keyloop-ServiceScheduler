namespace ServiceScheduler.Api.Settings;

public static class DependencyInjection
{
    /// <summary>Composition root for ReportService — the whole DI graph and request pipeline.</summary>
    public static IServiceCollection AddConfigurations(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OpenTelemetrySetting>(configuration.GetSection(OpenTelemetrySetting.SectionName));

        return services;
    }
}
