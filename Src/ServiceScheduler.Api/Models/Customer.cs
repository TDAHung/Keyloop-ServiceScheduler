namespace ServiceScheduler.Api.Models;

public class Customer
{
    public Guid Id { get; set; }

    public required string FirstName { get; set; }

    public required string LastName { get; set; }

    public required string Email { get; set; }

    public string? Phone { get; set; }

    public ICollection<Vehicle> Vehicles { get; set; } = [];
}
