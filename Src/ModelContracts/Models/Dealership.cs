namespace ModelContracts.Models;

public class Dealership
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    /// <summary>IANA time zone, for example <c>Europe/London</c>. Opening hours are evaluated in this zone.</summary>
    public required string TimeZone { get; set; }

    /// <summary>Opening time, in the dealership's local time.</summary>
    public TimeOnly OpensAt { get; set; }

    /// <summary>Closing time, in the dealership's local time.</summary>
    public TimeOnly ClosesAt { get; set; }

    public ICollection<ServiceBay> ServiceBays { get; set; } = [];

    public ICollection<Technician> Technicians { get; set; } = [];

    public ICollection<ServiceType> ServiceTypes { get; set; } = [];
}
