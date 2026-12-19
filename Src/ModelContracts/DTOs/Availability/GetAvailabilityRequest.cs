namespace ModelContracts.DTOs.Availability;

/// <summary>Query string of <c>GET /api/availability</c>.</summary>
public sealed record GetAvailabilityRequest
{
    /// <summary>The dealership to look at.</summary>
    public Guid DealershipId { get; init; }

    /// <summary>The service to book. Its duration decides how long each slot must be free.</summary>
    public Guid ServiceTypeId { get; init; }

    /// <summary>Calendar date in the dealership's own time zone, written as <c>YYYY-MM-DD</c>, for example
    /// <c>2027-01-11</c>.</summary>
    public DateOnly? Date { get; init; }
}
