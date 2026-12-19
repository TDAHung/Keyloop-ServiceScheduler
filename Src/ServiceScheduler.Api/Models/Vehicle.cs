namespace ServiceScheduler.Api.Models;

public class Vehicle
{
    public Guid Id { get; set; }

    public Guid CustomerId { get; set; }

    public required string Vin { get; set; }

    public required string Make { get; set; }

    public required string Model { get; set; }

    public int Year { get; set; }

    public Customer Customer { get; set; } = null!;
}
