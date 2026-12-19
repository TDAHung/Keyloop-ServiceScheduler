namespace ModelContracts.DTOs.Appointments;

/// <summary>Body of <c>POST /api/appointments</c>. The client sends only the start time: the server picks the bay
/// and the technician and works out the end time from the service type's duration.</summary>
public sealed record CreateAppointmentRequest
{
    public Guid DealershipId { get; init; }

    public Guid CustomerId { get; init; }

    /// <summary>Must belong to <see cref="CustomerId"/>.</summary>
    public Guid VehicleId { get; init; }

    public Guid ServiceTypeId { get; init; }

    /// <summary>ISO 8601 with an explicit offset (<c>Z</c> or <c>+07:00</c>).</summary>
    public DateTimeOffset StartTime { get; init; }
}
