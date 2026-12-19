using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ModelContracts.Models;
using ServiceScheduler.Api.Helpers;

namespace ServiceScheduler.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class AvailabilityEndpointTests(DatabaseFixture database)
{
    // The seeded dealership: the endpoint takes a date in its time zone, not in UTC.
    private static readonly Dealership London = new()
    {
        Name = "North",
        TimeZone = "Europe/London",
        OpensAt = new TimeOnly(8, 0),
        ClosesAt = new TimeOnly(18, 0)
    };

    private readonly ApiTestClient _api = new(database.CreateClient());

    [Fact]
    public async Task An_Empty_Day_Lists_Every_Start_Time_Inside_Opening_Hours()
    {
        var seed = await database.SeedAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(14));
        var (opens, closes) = SchedulingRules.OpeningWindow(London, date);

        var result = await _api.GetAvailabilityAsync(Query(seed, date));

        Assert.Equal(200, result.Status);
        Assert.Equal((int)ApiResponseSuccessCode.Success, result.Body.Code);

        var availability = result.Body.Data;
        Assert.Equal(seed.DealershipId, availability.DealershipId);
        Assert.Equal(seed.ServiceTypeId, availability.ServiceTypeId);
        Assert.Equal(date, availability.Date);
        Assert.Equal("Europe/London", availability.TimeZone);
        Assert.Equal(60, availability.DurationMinutes);

        // Ten opening hours, a 60-minute service, a start every 15 minutes: 08:00 to 17:00 local.
        Assert.Equal(37, availability.Slots.Count);
        Assert.Equal(opens, availability.Slots[0].StartTime);
        Assert.Equal(closes, availability.Slots[^1].EndTime);
        Assert.All(availability.Slots, slot => Assert.Equal((2, 2), (slot.AvailableBays, slot.AvailableTechnicians)));
        Assert.Contains($"\"Date\":\"{date:yyyy-MM-dd}\"", result.Json);
    }

    [Fact]
    public async Task Booked_Times_Show_Fewer_Resources_And_Disappear_When_Nothing_Is_Left()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();
        var date = SchedulingRules.LocalDate(London, start);

        await _api.BookAsync(NewRequest(seed, start, seed.VehicleA));
        var oneBooked = (await _api.GetAvailabilityAsync(Query(seed, date))).Body.Data;

        await _api.BookAsync(NewRequest(seed, start, seed.VehicleB));
        var bothBooked = (await _api.GetAvailabilityAsync(Query(seed, date))).Body.Data;

        var slot = Assert.Single(oneBooked.Slots, s => s.StartTime == start);
        Assert.Equal((1, 1), (slot.AvailableBays, slot.AvailableTechnicians));

        // Any start from 45 minutes before to 45 minutes after would overlap the two bookings.
        Assert.DoesNotContain(bothBooked.Slots, s => s.StartTime > start.AddMinutes(-60) && s.StartTime < start.AddMinutes(60));
        Assert.Contains(bothBooked.Slots, s => s.StartTime == start.AddMinutes(-60));
        Assert.Contains(bothBooked.Slots, s => s.StartTime == start.AddMinutes(60));
        Assert.Equal(37 - 7, bothBooked.Slots.Count);
    }

    [Fact]
    public async Task A_Day_With_Nothing_To_Book_Returns_An_Empty_List_With_Code_1()
    {
        var seed = await database.SeedAsync();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-1));

        var result = await _api.GetAvailabilityAsync(Query(seed, yesterday));

        Assert.Equal(200, result.Status);
        Assert.True(result.Body.Success);
        Assert.Equal((int)ApiResponseSuccessCode.SuccessNoRecords, result.Body.Code);
        Assert.Empty(result.Body.Data.Slots);
    }

    [Fact]
    public async Task Unknown_References_Return_422_And_Unreadable_Input_Returns_400()
    {
        var seed = await database.SeedAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(14));

        var unknownDealership = await _api.GetAvailabilityAsync(
            $"DealershipId={Guid.NewGuid()}&ServiceTypeId={seed.ServiceTypeId}&Date={date:yyyy-MM-dd}");
        var serviceTypeOfAnotherDealership = await _api.GetAvailabilityAsync(
            $"DealershipId={seed.DealershipId}&ServiceTypeId={seed.ServiceTypeElsewhere}&Date={date:yyyy-MM-dd}");
        var missingDate = await _api.GetAvailabilityAsync(
            $"DealershipId={seed.DealershipId}&ServiceTypeId={seed.ServiceTypeId}");
        var badDate = await _api.GetAvailabilityAsync(
            $"DealershipId={seed.DealershipId}&ServiceTypeId={seed.ServiceTypeId}&Date=next-monday");

        Assert.Equal(422, unknownDealership.Status);
        Assert.Equal(ApiResponseErrorCode.ReferenceNotFound, unknownDealership.ErrorCode);

        Assert.Equal(422, serviceTypeOfAnotherDealership.Status);
        Assert.Equal(ApiResponseErrorCode.ReferenceNotFound, serviceTypeOfAnotherDealership.ErrorCode);

        Assert.Equal(400, missingDate.Status);
        Assert.Equal(ApiResponseErrorCode.ValidationFailed, missingDate.ErrorCode);
        Assert.Equal("Date: Date is required.", missingDate.Body.DetailMessage);

        Assert.Equal(400, badDate.Status);
        Assert.Equal(ApiResponseErrorCode.ValidationFailed, badDate.ErrorCode);
        Assert.StartsWith("Date:", badDate.Body.DetailMessage);
    }

    private static string Query(SeedData seed, DateOnly date)
        => $"DealershipId={seed.DealershipId}&ServiceTypeId={seed.ServiceTypeId}&Date={date:yyyy-MM-dd}";

    private static CreateAppointmentRequest NewRequest(SeedData seed, DateTimeOffset start, Guid vehicleId)
        => new()
        {
            DealershipId = seed.DealershipId,
            CustomerId = seed.CustomerId,
            VehicleId = vehicleId,
            ServiceTypeId = seed.ServiceTypeId,
            StartTime = start
        };
}
