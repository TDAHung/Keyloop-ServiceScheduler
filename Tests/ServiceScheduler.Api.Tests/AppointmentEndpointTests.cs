using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ServiceScheduler.Api.Models.Enums;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Tests;

/// <summary>The booking endpoints end to end: HTTP → controller → service → PostgreSQL.</summary>
[Collection(DatabaseCollection.Name)]
public class AppointmentEndpointTests(DatabaseFixture database)
{
    private readonly ApiTestClient _api = new(database.CreateClient());

    [Fact]
    public async Task Booking_Returns_201_With_The_Appointment_And_Its_Location()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();

        var result = await _api.BookAsync(NewRequest(seed, start));

        Assert.Equal(201, result.Status);
        Assert.True(result.Body.Success);
        Assert.Equal((int)ApiResponseSuccessCode.Created, result.Body.Code);
        Assert.Equal("Resource created successfully.", result.Body.Message);

        var appointment = result.Body.Data;
        Assert.Equal($"/api/appointments/{appointment.Id}", result.Location);
        Assert.Equal("Confirmed", appointment.Status);
        Assert.Equal(start, appointment.StartTime);
        // The end time comes from the service type (60 minutes), not from the client.
        Assert.Equal(start.AddMinutes(60), appointment.EndTime);
        Assert.Equal(seed.DealershipId, appointment.Dealership.Id);
        Assert.Equal("Europe/London", appointment.Dealership.TimeZone);
        Assert.Equal(seed.CustomerId, appointment.Customer.Id);
        Assert.Equal(seed.VehicleA, appointment.Vehicle.Id);
        Assert.Equal(seed.ServiceTypeId, appointment.ServiceType.Id);
        Assert.Contains(appointment.ServiceBay.Id, new[] { seed.BayA, seed.BayB });
        Assert.Contains(appointment.Technician.Id, new[] { seed.TechnicianA, seed.TechnicianB });
        // Times are written in UTC with a Z, and names are PascalCase.
        Assert.Contains($"\"StartTime\":\"{start.UtcDateTime:yyyy-MM-ddTHH:mm:ss}Z\"", result.Json);
    }

    [Fact]
    public async Task Booked_Appointment_Can_Be_Read_Back()
    {
        var seed = await database.SeedAsync();
        var booked = (await _api.BookAsync(NewRequest(seed, TestTimes.FutureStart()))).Body.Data;

        var result = await _api.GetAppointmentAsync(booked.Id.ToString());

        Assert.Equal(200, result.Status);
        Assert.Equal((int)ApiResponseSuccessCode.Success, result.Body.Code);
        Assert.Equal(booked, result.Body.Data);
    }

    [Fact]
    public async Task Unknown_Appointment_Returns_404_And_A_Malformed_Id_Returns_400()
    {
        var unknownId = Guid.NewGuid();

        var unknown = await _api.GetAppointmentAsync(unknownId.ToString());
        var malformed = await _api.GetAppointmentAsync("not-a-guid");

        Assert.Equal(404, unknown.Status);
        Assert.Equal(ApiResponseErrorCode.NotFound, unknown.ErrorCode);
        Assert.Equal($"Appointment {unknownId} does not exist.", unknown.Body.DetailMessage);
        Assert.Null(unknown.Body.Data);

        Assert.Equal(400, malformed.Status);
        Assert.Equal(ApiResponseErrorCode.ValidationFailed, malformed.ErrorCode);
    }

    [Fact]
    public async Task Each_Booking_Of_A_Slot_Gets_Its_Own_Bay_And_Technician_Until_None_Are_Left()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();

        var first = await _api.BookAsync(NewRequest(seed, start, seed.VehicleA));
        var second = await _api.BookAsync(NewRequest(seed, start.AddMinutes(30), seed.VehicleB));
        var third = await _api.BookAsync(NewRequest(seed, start.AddMinutes(45), seed.VehicleC));

        Assert.Equal(201, first.Status);
        Assert.Equal(201, second.Status);
        Assert.NotEqual(first.Body.Data.ServiceBay.Id, second.Body.Data.ServiceBay.Id);
        Assert.NotEqual(first.Body.Data.Technician.Id, second.Body.Data.Technician.Id);

        // Two bays and two qualified technicians: the third overlapping booking has nowhere to go.
        Assert.Equal(409, third.Status);
        Assert.False(third.Body.Success);
        Assert.Equal(ApiResponseErrorCode.NoBayAvailable, third.ErrorCode);
        Assert.Equal("No service bay is free for the requested time.", third.Body.Message);
        Assert.Null(third.Body.Data);
    }

    [Fact]
    public async Task A_Free_Bay_Is_Not_Enough_Without_A_Free_Qualified_Technician()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();

        // Only one technician is qualified for this service type; both bays are free.
        var first = await _api.BookAsync(NewRequest(seed, start, seed.VehicleA, seed.OneTechnicianServiceTypeId));
        var second = await _api.BookAsync(NewRequest(seed, start.AddMinutes(15), seed.VehicleB, seed.OneTechnicianServiceTypeId));

        Assert.Equal(201, first.Status);
        Assert.Equal(seed.UnqualifiedTechnician, first.Body.Data.Technician.Id);
        Assert.Equal(409, second.Status);
        Assert.Equal(ApiResponseErrorCode.NoQualifiedTechnicianAvailable, second.ErrorCode);
    }

    [Fact]
    public async Task The_Same_Vehicle_Cannot_Be_Booked_Twice_For_Overlapping_Times()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();
        await _api.BookAsync(NewRequest(seed, start));

        var overlapping = await _api.BookAsync(NewRequest(seed, start.AddMinutes(30)));
        var backToBack = await _api.BookAsync(NewRequest(seed, start.AddMinutes(60)));

        Assert.Equal(409, overlapping.Status);
        Assert.Equal(ApiResponseErrorCode.VehicleAlreadyBooked, overlapping.ErrorCode);
        // The first appointment has ended by then.
        Assert.Equal(201, backToBack.Status);
    }

    [Fact]
    public async Task Work_Is_Spread_To_The_Technician_With_The_Lightest_Day()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();

        var morning = await _api.BookAsync(NewRequest(seed, start, seed.VehicleA));
        var later = await _api.BookAsync(NewRequest(seed, start.AddHours(2), seed.VehicleB));

        // Both technicians are free for the later slot, but one already has an hour booked that day.
        Assert.Equal(201, later.Status);
        Assert.NotEqual(morning.Body.Data.Technician.Id, later.Body.Data.Technician.Id);
    }

    [Fact]
    public async Task A_Broken_Booking_Rule_Returns_422_With_Its_Code()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();

        await AssertRuleAsync(ApiResponseErrorCode.StartTimeInPast, NewRequest(seed, TestTimes.FutureStart(daysAhead: -1)));
        await AssertRuleAsync(ApiResponseErrorCode.StartTimeTooFarAhead, NewRequest(seed, TestTimes.FutureStart(daysAhead: 100)));
        await AssertRuleAsync(ApiResponseErrorCode.StartTimeOffGrid, NewRequest(seed, start.AddMinutes(10)));
        await AssertRuleAsync(ApiResponseErrorCode.OutsideOpeningHours, NewRequest(seed, TestTimes.FutureStart(hourUtc: 3)));
        await AssertRuleAsync(ApiResponseErrorCode.OutsideOpeningHours, NewRequest(seed, TestTimes.FutureStart(hourUtc: 17, minute: 30)));
        await AssertRuleAsync(ApiResponseErrorCode.ReferenceNotFound, NewRequest(seed, start) with { DealershipId = Guid.NewGuid() });
        await AssertRuleAsync(ApiResponseErrorCode.ReferenceNotFound, NewRequest(seed, start) with { VehicleId = Guid.NewGuid() });
        // A service type of another dealership does not exist at this one.
        await AssertRuleAsync(ApiResponseErrorCode.ReferenceNotFound, NewRequest(seed, start, seed.VehicleA, seed.ServiceTypeElsewhere));
        await AssertRuleAsync(ApiResponseErrorCode.VehicleNotOwnedByCustomer, NewRequest(seed, start, seed.OtherCustomerVehicle));
        await AssertRuleAsync(ApiResponseErrorCode.NoQualifiedTechnician, NewRequest(seed, start, seed.VehicleA, seed.UnstaffedServiceTypeId));

        Assert.Equal(0, await CountAppointmentsAsync(seed));

        async Task AssertRuleAsync(ApiResponseErrorCode expected, CreateAppointmentRequest request)
        {
            var result = await _api.BookAsync(request);

            Assert.Equal(expected, result.ErrorCode);
            Assert.Equal(422, result.Status);
            Assert.False(result.Body.Success);
            Assert.NotEmpty(result.Body.DetailMessage);
        }
    }

    [Fact]
    public async Task Input_That_Cannot_Be_Read_Returns_400_Naming_The_Field()
    {
        var seed = await database.SeedAsync();
        var valid = NewRequest(seed, TestTimes.FutureStart());

        var noOffset = await _api.BookAsync(Json(valid, startTime: "2027-01-11T09:00:00"));
        var notAGuid = await _api.BookAsync(Json(valid, startTime: "2027-01-11T09:00:00Z").Replace(valid.VehicleId.ToString(), "abc"));
        var missingField = await _api.BookAsync(valid with { VehicleId = Guid.Empty });
        var notJson = await _api.BookAsync("{ this is not json");

        Assert.All([noOffset, notAGuid, missingField, notJson], result =>
        {
            Assert.Equal(400, result.Status);
            Assert.Equal(ApiResponseErrorCode.ValidationFailed, result.ErrorCode);
            Assert.Equal("The request was not valid.", result.Body.Message);
        });
        Assert.StartsWith("StartTime: The time must be ISO 8601 with a UTC offset", noOffset.Body.DetailMessage);
        Assert.Equal("VehicleId: The value is not valid.", notAGuid.Body.DetailMessage);
        Assert.StartsWith("Body:", notJson.Body.DetailMessage);
        Assert.Equal("VehicleId: VehicleId is required.", missingField.Body.DetailMessage);

        static string Json(CreateAppointmentRequest request, string startTime)
            => $$"""
                 { "DealershipId": "{{request.DealershipId}}", "CustomerId": "{{request.CustomerId}}",
                   "VehicleId": "{{request.VehicleId}}", "ServiceTypeId": "{{request.ServiceTypeId}}",
                   "StartTime": "{{startTime}}" }
                 """;
    }

    [Fact]
    public async Task A_Start_Time_With_Another_Offset_Is_Stored_As_The_Same_Instant()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();

        var result = await _api.BookAsync(NewRequest(seed, start.ToOffset(TimeSpan.FromHours(7))));

        Assert.Equal(201, result.Status);
        Assert.Equal(start, result.Body.Data.StartTime);
        Assert.Equal(TimeSpan.Zero, result.Body.Data.StartTime.Offset);
    }

    [Fact]
    public async Task A_Retry_With_The_Same_Idempotency_Key_Returns_The_Original_Appointment()
    {
        var seed = await database.SeedAsync();
        var request = NewRequest(seed, TestTimes.FutureStart());
        var key = Guid.NewGuid().ToString();

        var first = await _api.BookAsync(request, key);
        var retry = await _api.BookAsync(request, key);

        Assert.Equal(201, first.Status);
        Assert.Equal((int)ApiResponseSuccessCode.Created, first.Body.Code);
        Assert.Null(first.IdempotentReplayed);

        Assert.Equal(201, retry.Status);
        Assert.Equal((int)ApiResponseSuccessCode.Replayed, retry.Body.Code);
        Assert.Equal("true", retry.IdempotentReplayed);
        Assert.Equal(first.Body.Data, retry.Body.Data);
        Assert.Equal(first.Location, retry.Location);
        Assert.Equal(1, await CountAppointmentsAsync(seed));
    }

    [Fact]
    public async Task An_Idempotency_Key_Cannot_Be_Reused_For_A_Different_Request()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();
        var key = Guid.NewGuid().ToString();
        await _api.BookAsync(NewRequest(seed, start, seed.VehicleA), key);

        var different = await _api.BookAsync(NewRequest(seed, start, seed.VehicleB), key);
        var tooLong = await _api.BookAsync(NewRequest(seed, start, seed.VehicleB), new string('k', 65));

        Assert.Equal(422, different.Status);
        Assert.Equal(ApiResponseErrorCode.IdempotencyKeyReused, different.ErrorCode);
        Assert.Equal(400, tooLong.Status);
        Assert.Equal(ApiResponseErrorCode.ValidationFailed, tooLong.ErrorCode);
        Assert.Equal(1, await CountAppointmentsAsync(seed));
    }

    [Fact]
    public async Task A_Failed_Booking_Does_Not_Use_Up_Its_Idempotency_Key()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();
        var key = Guid.NewGuid().ToString();
        var blocker = await _api.BookAsync(NewRequest(seed, start, seed.VehicleA));

        // The vehicle is already booked, so this fails. Nothing is stored under the key.
        var failed = await _api.BookAsync(NewRequest(seed, start, seed.VehicleA), key);
        // The same key works for a request that can succeed, because only successful bookings are remembered.
        var later = await _api.BookAsync(NewRequest(seed, start.AddHours(2), seed.VehicleA), key);

        Assert.Equal(201, blocker.Status);
        Assert.Equal(ApiResponseErrorCode.VehicleAlreadyBooked, failed.ErrorCode);
        Assert.Equal(201, later.Status);
        Assert.Equal((int)ApiResponseSuccessCode.Created, later.Body.Code);
    }

    [Fact]
    public async Task Concurrent_Bookings_Of_One_Slot_Never_Double_Book_A_Bay_Or_Technician()
    {
        var seed = await database.SeedAsync();
        var start = TestTimes.FutureStart();
        var vehicles = await database.AddVehiclesAsync(seed.CustomerId, 8);

        // Eight customers ask for the same slot at the same moment. There are two bays and two qualified technicians.
        var results = await Task.WhenAll(vehicles.Select(vehicle =>
            new ApiTestClient(database.CreateClient()).BookAsync(NewRequest(seed, start, vehicle))));

        var booked = results.Where(r => r.Status == 201).Select(r => r.Body.Data).ToList();
        var refused = results.Where(r => r.Status != 201).ToList();

        Assert.Equal(2, booked.Count);
        Assert.Equal(2, booked.Select(a => a.ServiceBay.Id).Distinct().Count());
        Assert.Equal(2, booked.Select(a => a.Technician.Id).Distinct().Count());
        Assert.Equal(6, refused.Count);
        Assert.All(refused, r =>
        {
            Assert.Equal(409, r.Status);
            Assert.Contains(r.ErrorCode, new[]
            {
                ApiResponseErrorCode.NoBayAvailable,
                ApiResponseErrorCode.NoQualifiedTechnicianAvailable,
                ApiResponseErrorCode.SlotContended
            });
        });
        Assert.Equal(2, await CountAppointmentsAsync(seed));
    }

    [Fact]
    public async Task Concurrent_Retries_With_One_Idempotency_Key_Create_One_Appointment()
    {
        var seed = await database.SeedAsync();
        var request = NewRequest(seed, TestTimes.FutureStart());
        var key = Guid.NewGuid().ToString();

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            new ApiTestClient(database.CreateClient()).BookAsync(request, key)));

        Assert.All(results, r => Assert.Equal(201, r.Status));
        Assert.Single(results, r => r.Body.Code == (int)ApiResponseSuccessCode.Created);
        Assert.Equal(5, results.Count(r => r.Body.Code == (int)ApiResponseSuccessCode.Replayed));
        Assert.Single(results.Select(r => r.Body.Data.Id).Distinct());
        Assert.Equal(1, await CountAppointmentsAsync(seed));
    }

    [Fact]
    public async Task OpenApi_Document_Describes_The_Endpoints_With_The_Contract_Names()
    {
        using var document = JsonDocument.Parse(await database.CreateClient().GetStringAsync("/openapi/v1.json"));
        var paths = document.RootElement.GetProperty("paths");
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.True(paths.GetProperty("/api/appointments").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/appointments/{Id}").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/availability").TryGetProperty("get", out _));

        var request = schemas.GetProperty(nameof(CreateAppointmentRequest)).GetProperty("properties");
        Assert.Equal(
            ["DealershipId", "CustomerId", "VehicleId", "ServiceTypeId", "StartTime"],
            request.EnumerateObject().Select(property => property.Name));
        Assert.Equal("string", request.GetProperty("StartTime").GetProperty("type").GetString());
        Assert.Equal("date-time", request.GetProperty("StartTime").GetProperty("format").GetString());
    }

    private static CreateAppointmentRequest NewRequest(
        SeedData seed, DateTimeOffset start, Guid? vehicleId = null, Guid? serviceTypeId = null)
        => new()
        {
            DealershipId = seed.DealershipId,
            CustomerId = seed.CustomerId,
            VehicleId = vehicleId ?? seed.VehicleA,
            ServiceTypeId = serviceTypeId ?? seed.ServiceTypeId,
            StartTime = start
        };

    private Task<int> CountAppointmentsAsync(SeedData seed)
        => database.InScopeAsync(services => services.GetRequiredService<IAppointmentRepository>()
            .CountAsync(a => a.DealershipId == seed.DealershipId && a.Status == AppointmentStatus.Confirmed));
}
