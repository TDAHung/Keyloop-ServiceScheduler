namespace ModelContracts.DTOs.Appointments;

/// <summary>Body of <c>POST /api/appointments</c>. The client sends only the start time: the server picks the bay
/// and the technician and works out the end time from the service type's duration.</summary>
public sealed record CreateAppointmentRequest
{
    /// <summary>The dealership where the service is done.</summary>
    public Guid DealershipId { get; init; }

    /// <summary>The customer who owns the vehicle.</summary>
    public Guid CustomerId { get; init; }

    /// <summary>The vehicle to service. It must belong to the customer in <c>CustomerId</c>.</summary>
    public Guid VehicleId { get; init; }

    /// <summary>The service to do. Its duration decides the end time.</summary>
    public Guid ServiceTypeId { get; init; }

    /// <summary>When the service starts. ISO 8601 with an explicit offset (<c>Z</c> or <c>+07:00</c>), for example
    /// <c>2027-01-11T09:00:00Z</c>. A value without an offset is rejected.</summary>
    public DateTimeOffset StartTime { get; init; }
}
