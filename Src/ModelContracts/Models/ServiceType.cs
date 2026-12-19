namespace ModelContracts.Models;

/// <summary>A service one dealership offers. Each dealership has its own list, so two dealerships can use the same
/// code with a different name or duration.</summary>
public class ServiceType
{
    public Guid Id { get; set; }

    /// <summary>The dealership that offers this service. It can only be booked there.</summary>
    public Guid DealershipId { get; set; }

    /// <summary>Stable code, for example <c>OIL_CHANGE</c>. Unique within one dealership.</summary>
    public required string Code { get; set; }

    public required string Name { get; set; }

    /// <summary>How long the service takes. An appointment ends this many minutes after it starts.</summary>
    public int DurationMinutes { get; set; }

    public Dealership Dealership { get; set; } = null!;
}
