namespace ServiceScheduler.Api.Models;

/// <summary>The stored result of a booking request that carried an <c>Idempotency-Key</c>, so a retry gets the same
/// answer instead of a second appointment.</summary>
public class IdempotencyRecord
{
    /// <summary>The <c>Idempotency-Key</c> header value.</summary>
    public required string Key { get; set; }

    /// <summary>SHA-256 of the request body, to detect a key reused with a different request.</summary>
    public required byte[] RequestHash { get; set; }

    public Guid? AppointmentId { get; set; }

    public int ResponseStatus { get; set; }

    /// <summary>The response body as JSON.</summary>
    public required string ResponseBody { get; set; }

    /// <summary>Set by the database when the row is inserted.</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset ExpiresAtUtc { get; set; }

    public Appointment? Appointment { get; set; }
}
