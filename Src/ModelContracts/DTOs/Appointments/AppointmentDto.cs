namespace ModelContracts.DTOs.Appointments;

/// <summary>An appointment as the API returns it. Times are in UTC; <c>EndTime</c> is exclusive.</summary>
public sealed record AppointmentDto
{
    /// <summary>The appointment's ID.</summary>
    public required Guid Id { get; init; }

    /// <summary><c>Confirmed</c> or <c>Cancelled</c>. A confirmed appointment holds its bay, technician and
    /// vehicle; a cancelled one does not.</summary>
    public required string Status { get; init; }

    /// <summary>When the service starts, in UTC.</summary>
    public required DateTimeOffset StartTime { get; init; }

    /// <summary>When the service ends, in UTC: the start time plus the service type's duration. The bay and the
    /// technician are free again from this moment.</summary>
    public required DateTimeOffset EndTime { get; init; }

    /// <summary>The dealership where the service is done.</summary>
    public required DealershipSummaryDto Dealership { get; init; }

    /// <summary>The customer who owns the vehicle.</summary>
    public required CustomerSummaryDto Customer { get; init; }

    /// <summary>The vehicle being serviced.</summary>
    public required VehicleSummaryDto Vehicle { get; init; }

    /// <summary>The service being done.</summary>
    public required ServiceTypeSummaryDto ServiceType { get; init; }

    /// <summary>The technician the server assigned.</summary>
    public required TechnicianSummaryDto Technician { get; init; }

    /// <summary>The service bay the server assigned.</summary>
    public required ServiceBaySummaryDto ServiceBay { get; init; }

    /// <summary>When the appointment was booked, in UTC.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The dealership of an appointment.</summary>
/// <param name="Id">The dealership's ID.</param>
/// <param name="TimeZone">IANA time zone, for example <c>Europe/London</c>.</param>
public sealed record DealershipSummaryDto(Guid Id, string TimeZone);

/// <summary>The customer of an appointment.</summary>
/// <param name="Id">The customer's ID.</param>
public sealed record CustomerSummaryDto(Guid Id);

/// <summary>The vehicle of an appointment.</summary>
/// <param name="Id">The vehicle's ID.</param>
/// <param name="Vin">The 17-character vehicle identification number.</param>
public sealed record VehicleSummaryDto(Guid Id, string Vin);

/// <summary>The service type of an appointment.</summary>
/// <param name="Id">The service type's ID.</param>
/// <param name="Code">Short code of the service, for example <c>MAJOR_SERVICE</c>.</param>
/// <param name="DurationMinutes">How long the service takes, in minutes.</param>
public sealed record ServiceTypeSummaryDto(Guid Id, string Code, int DurationMinutes);

/// <summary>The technician assigned to an appointment.</summary>
/// <param name="Id">The technician's ID.</param>
/// <param name="Name">The technician's name.</param>
public sealed record TechnicianSummaryDto(Guid Id, string Name);

/// <summary>The service bay assigned to an appointment.</summary>
/// <param name="Id">The service bay's ID.</param>
/// <param name="Name">The bay's name, for example <c>Bay 1</c>.</param>
public sealed record ServiceBaySummaryDto(Guid Id, string Name);
