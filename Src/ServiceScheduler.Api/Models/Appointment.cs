using ServiceScheduler.Api.Models.Enums;

namespace ServiceScheduler.Api.Models;

/// <summary>A booking. While <see cref="AppointmentStatus.Confirmed"/>, it holds its bay, technician and vehicle
/// for the half-open interval [<see cref="StartUtc"/>, <see cref="EndUtc"/>).</summary>
public class Appointment
{
    public Guid Id { get; set; }

    public Guid DealershipId { get; set; }

    public Guid CustomerId { get; set; }

    public Guid VehicleId { get; set; }

    public Guid ServiceTypeId { get; set; }

    public Guid TechnicianId { get; set; }

    public Guid ServiceBayId { get; set; }

    public DateTimeOffset StartUtc { get; set; }

    public DateTimeOffset EndUtc { get; set; }

    public AppointmentStatus Status { get; set; }

    /// <summary>Set by the database when the row is inserted.</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }

    public Dealership Dealership { get; set; } = null!;

    public Customer Customer { get; set; } = null!;

    public Vehicle Vehicle { get; set; } = null!;

    public ServiceType ServiceType { get; set; } = null!;

    public Technician Technician { get; set; } = null!;

    public ServiceBay ServiceBay { get; set; } = null!;
}
