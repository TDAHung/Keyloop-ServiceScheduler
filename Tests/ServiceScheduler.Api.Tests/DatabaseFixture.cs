using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContracts.Models;
using ServiceScheduler.Api.Data;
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

        var dealership = NewDealership("North");
        var otherDealership = NewDealership("South");

        // A service type belongs to one dealership. The last one is offered by the other dealership only.
        var serviceType = new ServiceType { Id = Guid.NewGuid(), DealershipId = dealership.Id, Code = $"OIL_{unique}", Name = "Oil change", DurationMinutes = 60 };
        var otherServiceType = new ServiceType { Id = Guid.NewGuid(), DealershipId = dealership.Id, Code = $"MOT_{unique}", Name = "MOT", DurationMinutes = 45 };
        var unstaffedServiceType = new ServiceType { Id = Guid.NewGuid(), DealershipId = dealership.Id, Code = $"TYRE_{unique}", Name = "Tyres", DurationMinutes = 30 };
        var serviceTypeElsewhere = new ServiceType { Id = Guid.NewGuid(), DealershipId = otherDealership.Id, Code = $"OIL_{unique}", Name = "Oil change", DurationMinutes = 60 };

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
            Id = Guid.NewGuid(),
            FirstName = "Sam",
            LastName = "Taylor",
            Email = $"sam.{unique}@example.com"
        };
        var vehicleA = NewVehicle(customer, $"A{unique[..16]}");
        var vehicleB = NewVehicle(customer, $"B{unique[..16]}");
        var vehicleC = NewVehicle(customer, $"C{unique[..16]}");

        var otherCustomer = new Customer
        {
            Id = Guid.NewGuid(),
            FirstName = "Robin",
            LastName = "Shaw",
            Email = $"robin.{unique}@example.com"
        };
        var otherCustomerVehicle = NewVehicle(otherCustomer, $"D{unique[..16]}");

        await InScopeAsync(async services =>
        {
            var db = services.GetRequiredService<ServiceSchedulerDbContext>();
            db.AddRange(serviceType, otherServiceType, unstaffedServiceType, dealership, otherDealership, bayA, bayB, closedBay);
            db.AddRange(technicianA, technicianB, unqualified, inactive, elsewhere, customer, vehicleA, vehicleB, vehicleC);
            db.AddRange(otherCustomer, otherCustomerVehicle, serviceTypeElsewhere);
            await db.SaveChangesAsync();
        });

        return new SeedData(
            dealership.Id, serviceType.Id, customer.Id,
            bayA.Id, bayB.Id, closedBay.Id,
            technicianA.Id, technicianB.Id, unqualified.Id, inactive.Id, elsewhere.Id,
            vehicleA.Id, vehicleB.Id, vehicleC.Id,
            otherServiceType.Id, unstaffedServiceType.Id, otherCustomerVehicle.Id,
            otherDealership.Id, serviceTypeElsewhere.Id);
    }

    /// <summary>Adds more vehicles for a customer, for tests that need many bookings of the same slot.</summary>
    public async Task<List<Guid>> AddVehiclesAsync(Guid customerId, int count)
    {
        var vehicles = Enumerable.Range(0, count)
            .Select(_ => new Vehicle
            {
                Id = Guid.NewGuid(),
                CustomerId = customerId,
                Vin = Guid.NewGuid().ToString("N")[..17].ToUpperInvariant(),
                Make = "Ford",
                Model = "Focus",
                Year = 2022
            })
            .ToList();

        await InScopeAsync(async services =>
        {
            var db = services.GetRequiredService<ServiceSchedulerDbContext>();
            db.AddRange(vehicles);
            await db.SaveChangesAsync();
        });

        return vehicles.Select(v => v.Id).ToList();
    }

    private static Dealership NewDealership(string name) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        TimeZone = "Europe/London",
        OpensAt = new TimeOnly(8, 0),
        ClosesAt = new TimeOnly(18, 0)
    };

    private static Technician NewTechnician(Dealership dealership, string name, ServiceType skill)
    {
        var technician = new Technician { Id = Guid.NewGuid(), DealershipId = dealership.Id, Name = name };
        technician.Skills.Add(new TechnicianSkill { TechnicianId = technician.Id, ServiceTypeId = skill.Id });
        return technician;
    }

    private static Vehicle NewVehicle(Customer customer, string vin) => new()
    {
        Id = Guid.NewGuid(),
        CustomerId = customer.Id,
        Vin = vin,
        Make = "Ford",
        Model = "Focus",
        Year = 2022
    };
}

public sealed record SeedData(
    Guid DealershipId, Guid ServiceTypeId, Guid CustomerId,
    Guid BayA, Guid BayB, Guid ClosedBay,
    Guid TechnicianA, Guid TechnicianB, Guid UnqualifiedTechnician, Guid InactiveTechnician, Guid TechnicianElsewhere,
    Guid VehicleA, Guid VehicleB, Guid VehicleC,
    Guid OneTechnicianServiceTypeId, Guid UnstaffedServiceTypeId, Guid OtherCustomerVehicle,
    Guid OtherDealershipId, Guid ServiceTypeElsewhere);

/// <summary>Test classes in this collection share one PostgreSQL container. Each test seeds its own dealership,
/// so they do not affect each other.</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
