namespace ModelContracts.DTOs.Availability;

/// <summary>Query string of <c>GET /api/availability</c>.</summary>
public sealed record GetAvailabilityRequest
{
    public Guid DealershipId { get; init; }

    public Guid ServiceTypeId { get; init; }

    /// <summary>Calendar date in the dealership's own time zone (<c>YYYY-MM-DD</c>).</summary>
    public DateOnly? Date { get; init; }
}
