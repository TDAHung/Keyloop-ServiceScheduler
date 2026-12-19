namespace ServiceScheduler.Api.Models;

public class Technician
{
    public Guid Id { get; set; }

    public Guid DealershipId { get; set; }

    public required string Name { get; set; }

    public bool IsActive { get; set; } = true;

    public Dealership Dealership { get; set; } = null!;

    /// <summary>The service types this technician is qualified for.</summary>
    public ICollection<TechnicianSkill> Skills { get; set; } = [];
}
