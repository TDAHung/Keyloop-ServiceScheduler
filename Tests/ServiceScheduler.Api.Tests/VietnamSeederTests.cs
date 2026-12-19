using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Data.Seeders;

namespace ServiceScheduler.Api.Tests;

/// <summary>The Vietnam demo data: it loads into a real database, loads only once, and can be booked in its own
/// time zone.</summary>
[Collection(DatabaseCollection.Name)]
public class VietnamSeederTests(DatabaseFixture database)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly Guid Saigon = Id("000000840001");
    private static readonly Guid Hanoi = Id("000000840002");
    private static readonly Guid Maintenance5K = Id("0000008400a1");
    private static readonly Guid HanoiMaintenance5K = Id("0000008400e1");
    private static readonly Guid HanoiWheelAlignment = Id("0000008400e4");
    private static readonly Guid Lan = Id("0000008400c1");
    private static readonly Guid LanVf8 = Id("0000008400f1");
    private static readonly Guid LanVios = Id("0000008400f2");

    private readonly ApiTestClient _api = new(database.CreateClient());

    [Fact]
    public async Task Vietnam_Seed_Data_Is_Added_Only_Once()
    {
        await SeedAsync();
        await SeedAsync();

        await database.InScopeAsync(async services =>
        {
            var db = services.GetRequiredService<ServiceSchedulerDbContext>();
            var dealerships = new[] { Saigon, Hanoi };

            Assert.Equal(2, await db.Dealerships.CountAsync(d => dealerships.Contains(d.Id)));
            Assert.Equal(5, await db.ServiceBays.CountAsync(b => dealerships.Contains(b.DealershipId)));
            Assert.Equal(5, await db.Technicians.CountAsync(t => dealerships.Contains(t.DealershipId)));
            Assert.Equal(10, await db.ServiceTypes.CountAsync(s => dealerships.Contains(s.DealershipId)));
            Assert.Equal(5, await db.ServiceTypes.CountAsync(s => s.DealershipId == Hanoi));

            var vins = await db.Vehicles.Where(v => v.Vin.Contains("84000")).Select(v => v.Vin).ToListAsync();
            Assert.Equal(6, vins.Count);
            Assert.All(vins, vin => Assert.Equal(17, vin.Length));
        });
    }

    [Fact]
    public async Task A_Vietnam_Dealership_Is_Booked_In_Vietnam_Time()
    {
        await SeedAsync();
        // Sài Gòn opens at 07:30 local time, which is 00:30 UTC.
        var atOpening = LocalStart(daysAhead: 20, new TimeOnly(7, 30));
        var booked = await _api.BookAsync(NewRequest(Saigon, LanVf8, Maintenance5K, atOpening));
        var tooEarly = await _api.BookAsync(NewRequest(Saigon, LanVios, Maintenance5K, atOpening.AddMinutes(-15)));

        Assert.Equal(201, booked.Status);
        Assert.Equal("Asia/Ho_Chi_Minh", booked.Body.Data.Dealership.TimeZone);
        Assert.Equal(atOpening.UtcDateTime, booked.Body.Data.StartTime.UtcDateTime);
        Assert.Equal(TimeSpan.FromMinutes(30), booked.Body.Data.StartTime.UtcDateTime.TimeOfDay);
        Assert.Equal(422, tooEarly.Status);
        Assert.Equal(ApiResponseErrorCode.OutsideOpeningHours, tooEarly.ErrorCode);
    }

    [Fact]
    public async Task A_Service_Nobody_At_The_Dealership_Can_Do_Is_Refused()
    {
        await SeedAsync();
        var start = LocalStart(daysAhead: 21, new TimeOnly(9, 0));

        // Nobody in Hà Nội does wheel alignment.
        var result = await _api.BookAsync(NewRequest(Hanoi, LanVf8, HanoiWheelAlignment, start));

        Assert.Equal(422, result.Status);
        Assert.Equal(ApiResponseErrorCode.NoQualifiedTechnician, result.ErrorCode);
    }

    [Fact]
    public async Task Each_Vietnam_Dealership_Books_Only_Its_Own_Service_Types()
    {
        await SeedAsync();
        var start = LocalStart(daysAhead: 22, new TimeOnly(9, 0));

        // Both dealerships have a service with the code PERIODIC_5K, but each has its own row and ID.
        var otherDealershipsServiceType = await _api.BookAsync(NewRequest(Saigon, LanVf8, HanoiMaintenance5K, start));
        var ownServiceType = await _api.BookAsync(NewRequest(Saigon, LanVf8, Maintenance5K, start));

        Assert.Equal(422, otherDealershipsServiceType.Status);
        Assert.Equal(ApiResponseErrorCode.ReferenceNotFound, otherDealershipsServiceType.ErrorCode);
        Assert.Equal(201, ownServiceType.Status);
        Assert.Equal("PERIODIC_5K", ownServiceType.Body.Data.ServiceType.Code);
    }

    private Task SeedAsync()
        => database.InScopeAsync(services => VietnamSeeder.SeedAsync(services.GetRequiredService<ServiceSchedulerDbContext>()));

    private static CreateAppointmentRequest NewRequest(Guid dealershipId, Guid vehicleId, Guid serviceTypeId, DateTimeOffset start)
        => new()
        {
            DealershipId = dealershipId,
            CustomerId = Lan,
            VehicleId = vehicleId,
            ServiceTypeId = serviceTypeId,
            StartTime = start
        };

    /// <summary>A time on the clock in Vietnam, some days from now.</summary>
    private static DateTimeOffset LocalStart(int daysAhead, TimeOnly time)
        => new(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(daysAhead).ToDateTime(time), VietnamOffset);

    private static Guid Id(string lastGroup) => new($"0193f2a4-0000-7000-8000-{lastGroup}");
}
