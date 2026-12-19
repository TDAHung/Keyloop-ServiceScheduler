using Microsoft.EntityFrameworkCore;
using ServiceScheduler.Api.Settings;

namespace ServiceScheduler.Api.Data.Seeders;

public static class DatabaseInitializer
{
    /// <summary>Applies pending migrations and adds the demo data, but only when
    /// <c>Database:InitializeOnStartup</c> is true. It is off by default.</summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        if (!app.Services.GetRequiredService<DatabaseSettings>().InitializeOnStartup)
            return;

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ServiceSchedulerDbContext>();

        await db.Database.MigrateAsync();
        await DatabaseSeeder.SeedAsync(db);
        await VietnamSeeder.SeedAsync(db);
    }
}
