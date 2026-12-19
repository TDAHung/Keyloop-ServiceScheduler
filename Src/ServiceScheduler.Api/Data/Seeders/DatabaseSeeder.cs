using Microsoft.EntityFrameworkCore;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Data.Seeders;

/// <summary>Demo data for local runs. The IDs are fixed and match the examples in docs/api/openapi.yaml, so the
/// example request in Swagger UI works as it is.</summary>
public static class DatabaseSeeder
{
    public static async Task SeedAsync(ServiceSchedulerDbContext db, CancellationToken cancellationToken = default)
    {
        // Seed once. On later starts the data is already there.
        if (await db.Dealerships.AnyAsync(cancellationToken))
            return;

        var dealership = new Dealership
        {
            Id = Id("000000000001"),
            Name = "North London Service Centre",
            TimeZone = "Europe/London",
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(17, 30)
        };

        var oilChange = new ServiceType { Id = Id("0000000000a1"), DealershipId = dealership.Id, Code = "OIL_CHANGE", Name = "Oil change", DurationMinutes = 30 };
        var majorService = new ServiceType { Id = Id("0000000000a2"), DealershipId = dealership.Id, Code = "MAJOR_SERVICE", Name = "Major service", DurationMinutes = 90 };
        var mot = new ServiceType { Id = Id("0000000000a3"), DealershipId = dealership.Id, Code = "MOT", Name = "MOT test", DurationMinutes = 45 };

        var bay1 = new ServiceBay { Id = Id("0000000000d1"), DealershipId = dealership.Id, Name = "Bay 1" };
        var bay2 = new ServiceBay { Id = Id("0000000000d2"), DealershipId = dealership.Id, Name = "Bay 2" };

        // Two bays but only one technician for a major service: an easy way to see "no qualified technician free".
        var alex = new Technician
        {
            Id = Id("0000000000b7"),
            DealershipId = dealership.Id,
            Name = "Alex Morgan",
            Skills =
            {
                new TechnicianSkill { ServiceTypeId = oilChange.Id },
                new TechnicianSkill { ServiceTypeId = majorService.Id },
                new TechnicianSkill { ServiceTypeId = mot.Id }
            }
        };
        var priya = new Technician
        {
            Id = Id("0000000000b8"),
            DealershipId = dealership.Id,
            Name = "Priya Shah",
            Skills =
            {
                new TechnicianSkill { ServiceTypeId = oilChange.Id },
                new TechnicianSkill { ServiceTypeId = mot.Id }
            }
        };

        var sam = new Customer { Id = Id("0000000000c1"), FirstName = "Sam", LastName = "Taylor", Email = "sam.taylor@example.com" };
        var jordan = new Customer { Id = Id("0000000000c2"), FirstName = "Jordan", LastName = "Lee", Email = "jordan.lee@example.com" };

        var golf = new Vehicle { Id = Id("0000000000f1"), CustomerId = sam.Id, Vin = "WVWZZZ1JZXW000001", Make = "Volkswagen", Model = "Golf", Year = 2021 };
        var focus = new Vehicle { Id = Id("0000000000f2"), CustomerId = sam.Id, Vin = "WF0XXXGCDXK000002", Make = "Ford", Model = "Focus", Year = 2019 };
        var clio = new Vehicle { Id = Id("0000000000f3"), CustomerId = jordan.Id, Vin = "VF1RFB00X60000003", Make = "Renault", Model = "Clio", Year = 2022 };

        db.AddRange(dealership, oilChange, majorService, mot, bay1, bay2, alex, priya, sam, jordan, golf, focus, clio);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static Guid Id(string lastGroup) => new($"0193f2a4-0000-7000-8000-{lastGroup}");
}
