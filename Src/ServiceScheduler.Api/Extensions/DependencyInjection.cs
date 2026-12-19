namespace ServiceScheduler.Api.Extensions;

public static class DependencyInjection
{

    public static IServiceCollection AddServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOpenApi();

        return services;
    }
}
