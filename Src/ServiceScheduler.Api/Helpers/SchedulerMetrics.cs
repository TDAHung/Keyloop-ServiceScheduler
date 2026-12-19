using System.Diagnostics.Metrics;
using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ModelContracts.DTOs.Availability;

namespace ServiceScheduler.Api.Helpers;

/// <summary>The business metrics of the scheduler: what happened to each booking and how long it took. The services
/// hand over the finished result and this class decides what to count, so no counting logic sits in a service.
/// Labels only use values from a small fixed set, plus the dealership and the service type code; IDs of
/// appointments, customers and vehicles are never used as labels.</summary>
public sealed class SchedulerMetrics
{
    public const string MeterName = "ServiceScheduler";

    /// <summary>Bucket limits for the duration histograms, in seconds (5 ms to 10 s). Without them the SDK uses
    /// limits meant for milliseconds, and every request would fall into one bucket.</summary>
    private static readonly InstrumentAdvice<double> DurationBuckets = new()
    {
        HistogramBucketBoundaries = [0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5, 5, 7.5, 10]
    };

    private readonly Counter<long> _bookingsCreated;
    private readonly Counter<long> _bookingConflicts;
    private readonly Counter<long> _bookingRetries;
    private readonly Counter<long> _idempotencyOutcomes;
    private readonly Histogram<double> _bookingDuration;
    private readonly Histogram<double> _availabilityDuration;

    public SchedulerMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _bookingsCreated = meter.CreateCounter<long>(
            "scheduler.bookings.created", description: "Appointments booked, by dealership and service type.");
        _bookingConflicts = meter.CreateCounter<long>(
            "scheduler.bookings.conflicts", description: "Bookings refused because the time was not available, by reason.");
        _bookingRetries = meter.CreateCounter<long>(
            "scheduler.bookings.retries", description: "Times a booking tried again after another booking took its bay, technician or vehicle.");
        _idempotencyOutcomes = meter.CreateCounter<long>(
            "scheduler.idempotency.outcomes", description: "What happened to requests that sent an Idempotency-Key, by outcome.");
        _bookingDuration = meter.CreateHistogram<double>(
            "scheduler.booking.duration", unit: "s", description: "How long a booking request took, by outcome.", advice: DurationBuckets);
        _availabilityDuration = meter.CreateHistogram<double>(
            "scheduler.availability.duration", unit: "s", description: "How long an availability request took, by outcome.", advice: DurationBuckets);
    }

    /// <summary>Records one finished booking request: its duration, and a booking, a conflict or an idempotency
    /// outcome when the result is one of those.</summary>
    public void RecordBooking(ServiceResponse<AppointmentDto> result, bool hasIdempotencyKey, TimeSpan elapsed)
    {
        var replayed = result is { Success: true, SuccessCode: ApiResponseSuccessCode.Replayed };

        _bookingDuration.Record(
            elapsed.TotalSeconds,
            new KeyValuePair<string, object?>("outcome", replayed ? "replayed" : result.Success ? "created" : FailureOutcome(result.HttpStatusCode)));

        if (result.Success && !replayed)
        {
            _bookingsCreated.Add(
                1,
                new KeyValuePair<string, object?>("dealership_id", result.Data.Dealership.Id.ToString()),
                new KeyValuePair<string, object?>("service_type", result.Data.ServiceType.Code));
        }

        if (!result.Success && ConflictReason(result.ErrorCode) is { } reason)
            _bookingConflicts.Add(1, new KeyValuePair<string, object?>("reason", reason));

        if (hasIdempotencyKey && IdempotencyOutcome(result, replayed) is { } outcome)
            _idempotencyOutcomes.Add(1, new KeyValuePair<string, object?>("outcome", outcome));
    }

    /// <summary>Records that a booking had to look again for a free bay and technician.</summary>
    public void RecordBookingRetry() => _bookingRetries.Add(1);

    /// <summary>Records one finished availability request.</summary>
    public void RecordAvailability(ServiceResponse<AvailabilityDto> result, TimeSpan elapsed)
    {
        var outcome = !result.Success
            ? FailureOutcome(result.HttpStatusCode)
            : result.SuccessCode == ApiResponseSuccessCode.SuccessNoRecords ? "no_slots" : "found";

        _availabilityDuration.Record(elapsed.TotalSeconds, new KeyValuePair<string, object?>("outcome", outcome));
    }

    private static string FailureOutcome(int httpStatusCode) => httpStatusCode switch
    {
        409 => "conflict",
        499 => "cancelled",
        >= 400 and < 500 => "rejected",
        _ => "error"
    };

    private static string? ConflictReason(ApiResponseErrorCode code) => code switch
    {
        ApiResponseErrorCode.NoBayAvailable => "no_bay",
        ApiResponseErrorCode.NoQualifiedTechnicianAvailable => "no_technician",
        ApiResponseErrorCode.VehicleAlreadyBooked => "vehicle_booked",
        ApiResponseErrorCode.SlotContended => "slot_contended",
        _ => null
    };

    private static string? IdempotencyOutcome(ServiceResponse<AppointmentDto> result, bool replayed)
    {
        if (replayed)
            return "replayed";

        if (result.Success)
            return "new";

        return result.ErrorCode switch
        {
            ApiResponseErrorCode.IdempotencyKeyReused => "mismatched",
            ApiResponseErrorCode.IdempotencyKeyInProgress => "in_progress",
            _ => null
        };
    }
}
