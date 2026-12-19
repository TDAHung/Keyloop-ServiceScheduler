namespace ServiceScheduler.Api.Settings;

public static class DependencyInjection
{
    public static IServiceCollection AddConfigurations(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OpenTelemetrySetting>(configuration.GetSection(OpenTelemetrySetting.SectionName));

        return services;
    }
}
