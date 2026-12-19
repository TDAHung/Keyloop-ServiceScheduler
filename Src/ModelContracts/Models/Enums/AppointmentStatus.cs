namespace ServiceScheduler.Api.Models.Enums;

/// <summary>Stored as the PostgreSQL enum <c>appointment_status</c>.</summary>
public enum AppointmentStatus
{
    /// <summary>The status was never set. The database refuses to store it.</summary>
    Unknown = 0,

    /// <summary>Booked. Holds its bay, technician and vehicle for the time slot.</summary>
    Confirmed = 1,

    /// <summary>Kept for history. No longer holds the slot.</summary>
    Cancelled = 2
}
