using Microsoft.Extensions.Options;

namespace ServiceScheduler.Api.Settings;

public static class DependencyInjection
{
    public static IServiceCollection AddSettings(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OpenTelemetrySetting>(configuration.GetSection(OpenTelemetrySetting.SectionName));
        services.Configure<DatabaseSettings>(configuration.GetSection(DatabaseSettings.SectionName));

        services.AddSingleton(provider => provider.GetRequiredService<IOptions<DatabaseSettings>>().Value);
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<OpenTelemetrySetting>>().Value);

        return services;
    }
}
