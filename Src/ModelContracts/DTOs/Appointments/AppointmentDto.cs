namespace ModelContracts.DTOs.Appointments;

/// <summary>An appointment as the API returns it. Times are in UTC; <see cref="EndTime"/> is exclusive.</summary>
public sealed record AppointmentDto
{
    public required Guid Id { get; init; }

    /// <summary><c>Confirmed</c> or <c>Cancelled</c>.</summary>
    public required string Status { get; init; }

    public required DateTimeOffset StartTime { get; init; }

    public required DateTimeOffset EndTime { get; init; }

    public required DealershipSummaryDto Dealership { get; init; }

    public required CustomerSummaryDto Customer { get; init; }

    public required VehicleSummaryDto Vehicle { get; init; }

    public required ServiceTypeSummaryDto ServiceType { get; init; }

    public required TechnicianSummaryDto Technician { get; init; }

    public required ServiceBaySummaryDto ServiceBay { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}

/// <param name="TimeZone">IANA time zone, for example <c>Europe/London</c>.</param>
public sealed record DealershipSummaryDto(Guid Id, string TimeZone);

public sealed record CustomerSummaryDto(Guid Id);

public sealed record VehicleSummaryDto(Guid Id, string Vin);

public sealed record ServiceTypeSummaryDto(Guid Id, string Code, int DurationMinutes);

public sealed record TechnicianSummaryDto(Guid Id, string Name);

public sealed record ServiceBaySummaryDto(Guid Id, string Name);
