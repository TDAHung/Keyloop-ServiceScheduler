using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ModelContracts.DTOs.Availability;
using ServiceScheduler.Api.Helpers;

namespace ServiceScheduler.Api.Tests;

/// <summary>What the business metrics count for each kind of result. Each test has its own meter, so tests that
/// run at the same time do not see each other's measurements.</summary>
public sealed class SchedulerMetricsTests : IDisposable
{
    private static readonly Guid DealershipId = Guid.NewGuid();
    private static readonly TimeSpan Elapsed = TimeSpan.FromMilliseconds(250);

    private readonly ServiceProvider _services = new ServiceCollection().AddMetrics().BuildServiceProvider();
    private readonly MeterListener _listener = new();
    private readonly List<Measurement> _measurements = [];
    private readonly SchedulerMetrics _metrics;

    public SchedulerMetricsTests()
    {
        var meterFactory = _services.GetRequiredService<IMeterFactory>();

        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory))
                listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Add(instrument, value, tags));
        _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Add(instrument, value, tags));
        _listener.Start();

        _metrics = new SchedulerMetrics(meterFactory);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _services.Dispose();
    }

    [Fact]
    public void A_Created_Booking_Is_Counted_By_Dealership_And_Service_Type()
    {
        _metrics.RecordBooking(Created(), hasIdempotencyKey: false, Elapsed);

        var created = Assert.Single(Named("scheduler.bookings.created"));
        Assert.Equal(1, created.Value);
        Assert.Equal(DealershipId.ToString(), created.Tags["dealership_id"]);
        Assert.Equal("MAJOR_SERVICE", created.Tags["service_type"]);

        var duration = Assert.Single(Named("scheduler.booking.duration"));
        Assert.Equal(0.25, duration.Value);
        Assert.Equal("created", duration.Tags["outcome"]);

        Assert.Empty(Named("scheduler.bookings.conflicts"));
        Assert.Empty(Named("scheduler.idempotency.outcomes"));
    }

    [Theory]
    [InlineData(ApiResponseErrorCode.NoBayAvailable, "no_bay")]
    [InlineData(ApiResponseErrorCode.NoQualifiedTechnicianAvailable, "no_technician")]
    [InlineData(ApiResponseErrorCode.VehicleAlreadyBooked, "vehicle_booked")]
    [InlineData(ApiResponseErrorCode.SlotContended, "slot_contended")]
    public void A_Conflict_Is_Counted_By_Reason(ApiResponseErrorCode code, string reason)
    {
        _metrics.RecordBooking(Failed(code), hasIdempotencyKey: true, Elapsed);

        Assert.Equal(reason, Assert.Single(Named("scheduler.bookings.conflicts")).Tags["reason"]);
        Assert.Equal("conflict", Assert.Single(Named("scheduler.booking.duration")).Tags["outcome"]);
        Assert.Empty(Named("scheduler.bookings.created"));
        Assert.Empty(Named("scheduler.idempotency.outcomes"));
    }

    [Theory]
    [InlineData(ApiResponseErrorCode.ValidationFailed, "rejected")]
    [InlineData(ApiResponseErrorCode.StartTimeInPast, "rejected")]
    [InlineData(ApiResponseErrorCode.RequestCancelled, "cancelled")]
    [InlineData(ApiResponseErrorCode.DatabaseUnavailable, "error")]
    [InlineData(ApiResponseErrorCode.ExceptionError, "error")]
    public void A_Failed_Booking_That_Is_Not_A_Conflict_Only_Records_Its_Duration(ApiResponseErrorCode code, string outcome)
    {
        _metrics.RecordBooking(Failed(code), hasIdempotencyKey: true, Elapsed);

        Assert.Equal(outcome, Assert.Single(Named("scheduler.booking.duration")).Tags["outcome"]);
        Assert.Single(_measurements);
    }

    [Fact]
    public void Idempotency_Outcomes_Are_Counted_Only_When_A_Key_Was_Sent()
    {
        var replayed = ServiceResponse<AppointmentDto>.SetSuccess(Appointment(), ApiResponseSuccessCode.Replayed);

        _metrics.RecordBooking(Created(), hasIdempotencyKey: true, Elapsed);
        _metrics.RecordBooking(replayed, hasIdempotencyKey: true, Elapsed);
        _metrics.RecordBooking(Failed(ApiResponseErrorCode.IdempotencyKeyReused), hasIdempotencyKey: true, Elapsed);
        _metrics.RecordBooking(Failed(ApiResponseErrorCode.IdempotencyKeyInProgress), hasIdempotencyKey: true, Elapsed);

        Assert.Equal(
            ["new", "replayed", "mismatched", "in_progress"],
            Named("scheduler.idempotency.outcomes").Select(m => m.Tags["outcome"]));

        // A replay returns an appointment that was already counted when it was first booked.
        Assert.Single(Named("scheduler.bookings.created"));
        Assert.Equal(
            ["created", "replayed", "rejected", "conflict"],
            Named("scheduler.booking.duration").Select(m => m.Tags["outcome"]));
    }

    [Fact]
    public void Each_Retry_Is_Counted()
    {
        _metrics.RecordBookingRetry();
        _metrics.RecordBookingRetry();

        Assert.Equal(2, Named("scheduler.bookings.retries").Sum(m => m.Value));
    }

    [Fact]
    public void Availability_Duration_Is_Recorded_By_Outcome()
    {
        var availability = new AvailabilityDto
        {
            DealershipId = DealershipId,
            ServiceTypeId = Guid.NewGuid(),
            Date = new DateOnly(2027, 1, 11),
            TimeZone = "Europe/London",
            DurationMinutes = 30,
            Slots = []
        };

        _metrics.RecordAvailability(ServiceResponse<AvailabilityDto>.SetSuccess(availability), Elapsed);
        _metrics.RecordAvailability(
            ServiceResponse<AvailabilityDto>.SetSuccess(availability, ApiResponseSuccessCode.SuccessNoRecords), Elapsed);
        _metrics.RecordAvailability(
            ServiceResponse<AvailabilityDto>.SetError(ApiResponseErrorCode.ReferenceNotFound), Elapsed);

        Assert.Equal(
            ["found", "no_slots", "rejected"],
            Named("scheduler.availability.duration").Select(m => m.Tags["outcome"]));
    }

    private static ServiceResponse<AppointmentDto> Created()
        => ServiceResponse<AppointmentDto>.SetSuccess(Appointment(), ApiResponseSuccessCode.Created);

    private static ServiceResponse<AppointmentDto> Failed(ApiResponseErrorCode code)
        => ServiceResponse<AppointmentDto>.SetError(code);

    private static AppointmentDto Appointment() => new()
    {
        Id = Guid.NewGuid(),
        Status = "Confirmed",
        StartTime = new DateTimeOffset(2027, 1, 11, 9, 0, 0, TimeSpan.Zero),
        EndTime = new DateTimeOffset(2027, 1, 11, 10, 30, 0, TimeSpan.Zero),
        Dealership = new DealershipSummaryDto(DealershipId, "Europe/London"),
        Customer = new CustomerSummaryDto(Guid.NewGuid()),
        Vehicle = new VehicleSummaryDto(Guid.NewGuid(), "WVWZZZ1JZXW000001"),
        ServiceType = new ServiceTypeSummaryDto(Guid.NewGuid(), "MAJOR_SERVICE", 90),
        Technician = new TechnicianSummaryDto(Guid.NewGuid(), "Alex Morgan"),
        ServiceBay = new ServiceBaySummaryDto(Guid.NewGuid(), "Bay 1"),
        CreatedAt = new DateTimeOffset(2026, 12, 19, 9, 0, 0, TimeSpan.Zero)
    };

    private IEnumerable<Measurement> Named(string instrument) => _measurements.Where(m => m.Instrument == instrument);

    private void Add<T>(Instrument instrument, T value, ReadOnlySpan<KeyValuePair<string, object?>> tags) where T : struct
    {
        var copy = new Dictionary<string, object?>();
        foreach (var tag in tags)
            copy[tag.Key] = tag.Value;

        _measurements.Add(new Measurement(instrument.Name, Convert.ToDouble(value), copy));
    }

    private sealed record Measurement(string Instrument, double Value, IReadOnlyDictionary<string, object?> Tags);
}
