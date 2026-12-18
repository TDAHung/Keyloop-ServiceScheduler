using System.ComponentModel;

namespace ModelContracts.Common;

/// <summary>Result codes returned when a request succeeds.</summary>
public enum ApiResponseSuccessCode
{
    [Description("Request completed successfully.")]
    Success = 0,

    [Description("No matching records were found.")]
    SuccessNoRecords = 1,

    [Description("Resource created successfully.")]
    Created = 2,

    [Description("Resource updated successfully.")]
    Updated = 3,

    [Description("Resource deleted successfully.")]
    Deleted = 4,

    /// <summary>A retried <c>POST</c> with the same <c>Idempotency-Key</c> and body: the original booking is returned.</summary>
    [Description("Appointment already booked by an earlier identical request.")]
    Replayed = 5
}

/// <summary>
/// Result codes returned when a request fails. Grouped by 100s so ranges stay readable, and each range maps to one HTTP
/// status (see <see cref="ApiResponseCodeExtensions.ToHttpStatusCode(ApiResponseErrorCode)"/>):
/// 1000s general · 1100s database · 1200s per module · 1300s booking conflicts (409) · 1400s booking rules (422).
/// </summary>
public enum ApiResponseErrorCode
{
    // --- general ---

    [Description("An unknown error occurred.")]
    UnknownError = 1000,

    [Description("An unhandled exception occurred.")]
    ExceptionError = 1001,

    [Description("The request was not valid.")]
    ValidationFailed = 1002,

    [Description("The requested resource was not found.")]
    NotFound = 1003,

    [Description("The resource already exists.")]
    Conflict = 1004,

    [Description("Authentication failed.")]
    Unauthorized = 1005,

    [Description("You do not have permission to perform this action.")]
    Forbidden = 1006,

    [Description("The request was cancelled before it completed.")]
    RequestCancelled = 1007,

    [Description("This endpoint is not available in this release.")]
    NotImplemented = 1008,

    [Description("The request took too long and was stopped.")]
    RequestTimedOut = 1009,

    // --- database (PostgreSQL) ---

    [Description("A database error occurred.")]
    DatabaseError = 1100,

    [Description("A connection to PostgreSQL could not be established.")]
    DatabaseUnavailable = 1101,

    [Description("Saving changes to the database failed.")]
    DatabaseUpdateFailed = 1102,

    // --- per module, mirroring the service that produced the failure ---

    [Description("The appointment request failed.")]
    AppointmentFailed = 1200,

    [Description("The availability request failed.")]
    AvailabilityFailed = 1201,

    // --- booking conflicts: the slot is taken right now, a different time may work (HTTP 409) ---

    [Description("No service bay is free for the requested time.")]
    NoBayAvailable = 1300,

    [Description("No qualified technician is free for the requested time.")]
    NoQualifiedTechnicianAvailable = 1301,

    [Description("This vehicle already has an appointment at the requested time.")]
    VehicleAlreadyBooked = 1302,

    [Description("The slot was taken by other bookings while this one was being made. Please try again.")]
    SlotContended = 1303,

    [Description("A request with this Idempotency-Key is still being processed.")]
    IdempotencyKeyInProgress = 1304,

    // --- booking rules: the request can never succeed as sent (HTTP 422) ---

    [Description("The request breaks a booking rule.")]
    BusinessRuleViolated = 1400,

    [Description("A referenced dealership, customer, vehicle or service type does not exist or is inactive.")]
    ReferenceNotFound = 1401,

    [Description("The vehicle does not belong to the customer.")]
    VehicleNotOwnedByCustomer = 1402,

    [Description("No technician at this dealership is qualified for the service type.")]
    NoQualifiedTechnician = 1403,

    [Description("The start time is in the past.")]
    StartTimeInPast = 1404,

    [Description("The start time is more than 90 days ahead.")]
    StartTimeTooFarAhead = 1405,

    [Description("The start time must be on a 15-minute boundary.")]
    StartTimeOffGrid = 1406,

    [Description("The appointment does not fit within the dealership's opening hours.")]
    OutsideOpeningHours = 1407,

    [Description("This Idempotency-Key was already used for a different request.")]
    IdempotencyKeyReused = 1408
}

/// <summary>Which service raised the failure, used to pick a module-specific error code.</summary>
public enum ApiModule
{
    Common = 0,
    Appointment = 1,
    Availability = 2
}
