using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Models;
using Testcontainers.PostgreSql;

using ApiEntryPoint = ServiceScheduler.Api.Middlewares.TraceIdResponseHeaderMiddleware;

namespace ServiceScheduler.Api.Tests;

/// <summary>Starts a real PostgreSQL in Docker, points the API's own service registration at it and applies the
/// migrations. Tests resolve repositories from the same DI container the running API uses.</summary>
public sealed class DatabaseFixture : WebApplicationFactory<ApiEntryPoint>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    // The connection string name the API reads in Data/DependencyInjection.cs.
    private const string ConnectionStringKey = "ConnectionStrings:ServiceSchedulerConnectionString";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
        => builder.UseSetting(ConnectionStringKey, _postgres.GetConnectionString());

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await InScopeAsync(services => services.GetRequiredService<ServiceSchedulerDbContext>().Database.MigrateAsync());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Runs <paramref name="work"/> in its own DI scope, so each step gets a fresh DbContext,
    /// as each HTTP request does.</summary>
    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    /// <inheritdoc cref="InScopeAsync{T}"/>
    public async Task InScopeAsync(Func<IServiceProvider, Task> work)
    {
        await using var scope = Services.CreateAsyncScope();
        await work(scope.ServiceProvider);
    }

    /// <summary>Creates a dealership with its own bays, technicians, customer and vehicles, so tests do not
    /// affect each other.</summary>
    public async Task<SeedData> SeedAsync()
    {
        var unique = Guid.NewGuid().ToString("N").ToUpperInvariant();

        var serviceType = new ServiceType { Id = Guid.NewGuid(), Code = $"OIL_{unique}", Name = "Oil change", DurationMinutes = 60 };
        var otherServiceType = new ServiceType { Id = Guid.NewGuid(), Code = $"MOT_{unique}", Name = "MOT", DurationMinutes = 45 };

        var dealership = NewDealership("North");
        var otherDealership = NewDealership("South");

        var bayA = new ServiceBay { Id = Guid.NewGuid(), DealershipId = dealership.Id, Name = "Bay A" };
        var bayB = new ServiceBay { Id = Guid.NewGuid(), DealershipId = dealership.Id, Name = "Bay B" };
        var closedBay = new ServiceBay { Id = Guid.NewGuid(), DealershipId = dealership.Id, Name = "Bay C", IsActive = false };

        var technicianA = NewTechnician(dealership, "Alex", serviceType);
        var technicianB = NewTechnician(dealership, "Billie", serviceType);
        var unqualified = NewTechnician(dealership, "Casey", otherServiceType);
        var inactive = NewTechnician(dealership, "Drew", serviceType);
        inactive.IsActive = false;
        var elsewhere = NewTechnician(otherDealership, "Eden", serviceType);

        var customer = new Customer
        {
            Id = Guid.NewGuid(), FirstName = "Sam", LastName = "Taylor", Email = $"sam.{unique}@example.com"
        };
        var vehicleA = NewVehicle(customer, $"A{unique[..16]}");
        var vehicleB = NewVehicle(customer, $"B{unique[..16]}");

        await InScopeAsync(async services =>
        {
            var db = services.GetRequiredService<ServiceSchedulerDbContext>();
            db.AddRange(serviceType, otherServiceType, dealership, otherDealership, bayA, bayB, closedBay);
            db.AddRange(technicianA, technicianB, unqualified, inactive, elsewhere, customer, vehicleA, vehicleB);
            await db.SaveChangesAsync();
        });

        return new SeedData(
            dealership.Id, serviceType.Id, customer.Id,
            bayA.Id, bayB.Id, closedBay.Id,
            technicianA.Id, technicianB.Id, unqualified.Id, inactive.Id, elsewhere.Id,
            vehicleA.Id, vehicleB.Id);
    }

    private static Dealership NewDealership(string name) => new()
    {
        Id = Guid.NewGuid(), Name = name, TimeZone = "Europe/London", OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(18, 0)
    };

    private static Technician NewTechnician(Dealership dealership, string name, ServiceType skill)
    {
        var technician = new Technician { Id = Guid.NewGuid(), DealershipId = dealership.Id, Name = name };
        technician.Skills.Add(new TechnicianSkill { TechnicianId = technician.Id, ServiceTypeId = skill.Id });
        return technician;
    }

    private static Vehicle NewVehicle(Customer customer, string vin) => new()
    {
        Id = Guid.NewGuid(), CustomerId = customer.Id, Vin = vin, Make = "Ford", Model = "Focus", Year = 2022
    };
}

public sealed record SeedData(
    Guid DealershipId, Guid ServiceTypeId, Guid CustomerId,
    Guid BayA, Guid BayB, Guid ClosedBay,
    Guid TechnicianA, Guid TechnicianB, Guid UnqualifiedTechnician, Guid InactiveTechnician, Guid TechnicianElsewhere,
    Guid VehicleA, Guid VehicleB);
