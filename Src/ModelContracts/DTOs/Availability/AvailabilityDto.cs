namespace ModelContracts.DTOs.Availability;

/// <summary>The free start times for one dealership, service type and dealership-local date. A guide only: a slot
/// shown here is not held and can be taken by another booking.</summary>
public sealed record AvailabilityDto
{
    /// <summary>The dealership that was asked about.</summary>
    public required Guid DealershipId { get; init; }

    /// <summary>The service type that was asked about.</summary>
    public required Guid ServiceTypeId { get; init; }

    /// <summary>The day that was asked about, in the dealership's own time zone.</summary>
    public required DateOnly Date { get; init; }

    /// <summary>IANA time zone of the dealership, for example <c>Europe/London</c>.</summary>
    public required string TimeZone { get; init; }

    /// <summary>How long the service takes, in minutes. Every slot is this long.</summary>
    public required int DurationMinutes { get; init; }

    /// <summary>The free start times, earliest first. Empty when the day has none.</summary>
    public required IReadOnlyList<AvailabilitySlotDto> Slots { get; init; }
}

/// <summary>A start time at which at least one bay and one qualified technician are free for the whole service.
/// Times are in UTC; <c>EndTime</c> is exclusive.</summary>
/// <param name="StartTime">When the service would start, in UTC.</param>
/// <param name="EndTime">When the service would end, in UTC.</param>
/// <param name="AvailableBays">How many service bays are free for the whole slot.</param>
/// <param name="AvailableTechnicians">How many qualified technicians are free for the whole slot.</param>
public sealed record AvailabilitySlotDto(
    DateTimeOffset StartTime, DateTimeOffset EndTime, int AvailableBays, int AvailableTechnicians);
