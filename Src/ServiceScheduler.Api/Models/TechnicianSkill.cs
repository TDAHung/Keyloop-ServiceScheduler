namespace ServiceScheduler.Api.Models;

/// <summary>Says that a technician is qualified for a service type.</summary>
public class TechnicianSkill
{
    public Guid TechnicianId { get; set; }

    public Guid ServiceTypeId { get; set; }

    public Technician Technician { get; set; } = null!;

    public ServiceType ServiceType { get; set; } = null!;
}
