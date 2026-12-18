namespace ServiceScheduler.Api.Extensions;

public static class DependencyInjection
{
/// <summary>Composition root for ReportService — the whole DI graph and request pipeline.</summary>
    public static IServiceCollection AddServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOpenApi();

        return services;
    }
}
