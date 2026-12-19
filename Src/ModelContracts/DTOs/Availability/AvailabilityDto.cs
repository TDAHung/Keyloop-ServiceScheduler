namespace ModelContracts.DTOs.Availability;

/// <summary>The free start times for one dealership, service type and dealership-local date. A guide only: a slot
/// shown here is not held and can be taken by another booking.</summary>
public sealed record AvailabilityDto
{
    public required Guid DealershipId { get; init; }

    public required Guid ServiceTypeId { get; init; }

    public required DateOnly Date { get; init; }

    /// <summary>IANA time zone of the dealership.</summary>
    public required string TimeZone { get; init; }

    public required int DurationMinutes { get; init; }

    public required IReadOnlyList<AvailabilitySlotDto> Slots { get; init; }
}

/// <summary>A start time at which at least one bay and one qualified technician are free for the whole service.
/// Times are in UTC; <paramref name="EndTime"/> is exclusive.</summary>
public sealed record AvailabilitySlotDto(
    DateTimeOffset StartTime, DateTimeOffset EndTime, int AvailableBays, int AvailableTechnicians);
