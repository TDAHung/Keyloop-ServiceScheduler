namespace ServiceScheduler.Api.Models.Enums;

/// <summary>What happened when a booking was written to the database. The losing side of a race is an expected
/// outcome, so it is reported as a value and not thrown.</summary>
public enum BookingSaveResult
{
    Saved = 0,

    /// <summary>Another confirmed appointment already holds the bay for an overlapping time.</summary>
    BayTaken = 1,

    /// <summary>Another confirmed appointment already holds the technician for an overlapping time.</summary>
    TechnicianTaken = 2,

    /// <summary>The vehicle already has a confirmed appointment for an overlapping time.</summary>
    VehicleTaken = 3,

    /// <summary>A booking with the same <c>Idempotency-Key</c> was committed first.</summary>
    IdempotencyKeyTaken = 4,

    /// <summary>A booking with the same <c>Idempotency-Key</c> was still running when the wait limit was reached.</summary>
    IdempotencyKeyInProgress = 5,

    /// <summary>A competing booking for the same bay, technician or vehicle was still running when the wait limit
    /// was reached.</summary>
    LockTimedOut = 6,

    /// <summary>PostgreSQL stopped this booking to break a deadlock with a competing one. Nothing was saved.</summary>
    Deadlocked = 7
}
