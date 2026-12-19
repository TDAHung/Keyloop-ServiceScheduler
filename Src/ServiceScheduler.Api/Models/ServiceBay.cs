namespace ServiceScheduler.Api.Models;

public class ServiceBay
{
    public Guid Id { get; set; }

    public Guid DealershipId { get; set; }

    public required string Name { get; set; }

    public bool IsActive { get; set; } = true;

    public Dealership Dealership { get; set; } = null!;
}
