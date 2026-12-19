using Microsoft.EntityFrameworkCore;
using ServiceScheduler.Api.Models.Enums;

namespace ServiceScheduler.Api.Data;

public static class DependencyInjection
{
    private const string ConnectionStringName = "ServiceSchedulerConnectionString";

    public static void AddDatabase(this IServiceCollection services, IConfiguration configuration)
        => services.AddDbContext<ServiceSchedulerDbContext>(options => options
            .UseNpgsql(
                configuration.GetConnectionString(ConnectionStringName),
                npgsql => npgsql.MapEnum<AppointmentStatus>("appointment_status"))
            .UseSnakeCaseNamingConvention());
}
