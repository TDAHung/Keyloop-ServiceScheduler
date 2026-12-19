using Microsoft.EntityFrameworkCore;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Data.Seeders;

/// <summary>Demo data for Vietnam: two dealerships, each with its own bays, technicians and five service types, and
/// four customers with their vehicles. It is added next to the data of <see cref="DatabaseSeeder"/> and does not depend on
/// it. The IDs are fixed, and all of them end in a group that starts with <c>00000084</c>. People, emails, phone
/// numbers and VINs are made up.</summary>
public static class VietnamSeeder
{
    /// <summary>Vietnam has one time zone and no daylight saving: opening hours are always UTC+7.</summary>
    private const string VietnamTimeZone = "Asia/Ho_Chi_Minh";

    public static async Task SeedAsync(ServiceSchedulerDbContext db, CancellationToken cancellationToken = default)
    {
        var saigon = new Dealership
        {
            Id = Id("000000840001"),
            Name = "Trung tâm Dịch vụ Ô tô Sài Gòn - Quận 7",
            TimeZone = VietnamTimeZone,
            OpensAt = new TimeOnly(7, 30),
            ClosesAt = new TimeOnly(17, 30)
        };
        var hanoi = new Dealership
        {
            Id = Id("000000840002"),
            Name = "Trung tâm Dịch vụ Ô tô Hà Nội - Cầu Giấy",
            TimeZone = VietnamTimeZone,
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(17, 0)
        };

        // Seed once. On later starts the data is already there.
        if (await db.Dealerships.AnyAsync(d => d.Id == saigon.Id, cancellationToken))
            return;

        // A service type belongs to one dealership, so each dealership has its own five: IDs ending a1 to a5 belong
        // to the first dealership and e1 to e5 to the second. The codes are the same on purpose; a code only has to
        // be unique within one dealership.
        var saigon5K = NewServiceType("0000008400a1", saigon, "PERIODIC_5K", "Bảo dưỡng định kỳ 5.000 km", 45);
        var saigon40K = NewServiceType("0000008400a2", saigon, "PERIODIC_40K", "Bảo dưỡng định kỳ 40.000 km", 120);
        var saigonAirConditioning = NewServiceType("0000008400a3", saigon, "AC_CLEANING", "Vệ sinh điều hòa", 60);
        var saigonWheelAlignment = NewServiceType("0000008400a4", saigon, "WHEEL_ALIGNMENT", "Cân chỉnh thước lái", 45);
        var saigonPreInspection = NewServiceType("0000008400a5", saigon, "PRE_INSPECTION", "Kiểm tra trước đăng kiểm", 30);

        var hanoi5K = NewServiceType("0000008400e1", hanoi, "PERIODIC_5K", "Bảo dưỡng định kỳ 5.000 km", 45);
        var hanoi40K = NewServiceType("0000008400e2", hanoi, "PERIODIC_40K", "Bảo dưỡng định kỳ 40.000 km", 120);
        var hanoiAirConditioning = NewServiceType("0000008400e3", hanoi, "AC_CLEANING", "Vệ sinh điều hòa", 60);
        var hanoiWheelAlignment = NewServiceType("0000008400e4", hanoi, "WHEEL_ALIGNMENT", "Cân chỉnh thước lái", 45);
        var hanoiPreInspection = NewServiceType("0000008400e5", hanoi, "PRE_INSPECTION", "Kiểm tra trước đăng kiểm", 30);

        var saigonBay1 = new ServiceBay { Id = Id("0000008400d1"), DealershipId = saigon.Id, Name = "Khoang 1" };
        var saigonBay2 = new ServiceBay { Id = Id("0000008400d2"), DealershipId = saigon.Id, Name = "Khoang 2", IsActive = false };
        var saigonBay3 = new ServiceBay { Id = Id("0000008400d3"), DealershipId = saigon.Id, Name = "Khoang 3" };
        var hanoiBayA = new ServiceBay { Id = Id("0000008400d4"), DealershipId = hanoi.Id, Name = "Khoang A", IsActive = false };
        var hanoiBayB = new ServiceBay { Id = Id("0000008400d5"), DealershipId = hanoi.Id, Name = "Khoang B" };

        // Each dealership has several bays but only one technician for the 40.000 km service: an easy way to see
        // "no qualified technician free". The second dealership offers wheel alignment but has nobody
        // who can do it, so that booking is always refused there.
        var hung = NewTechnician("0000008400b1", saigon, "Nguyễn Văn Hùng", true, saigon5K, saigon40K, saigonAirConditioning, saigonWheelAlignment, saigonPreInspection);
        var khoa = NewTechnician("0000008400b2", saigon, "Trần Minh Khoa", true, saigon5K, saigonAirConditioning, saigonPreInspection);
        var bao = NewTechnician("0000008400b3", saigon, "Lê Quốc Bảo", true, saigon5K, saigonWheelAlignment, saigonPreInspection);
        var ducAnh = NewTechnician("0000008400b4", hanoi, "Phạm Đức Anh", false, hanoi5K, hanoi40K, hanoiAirConditioning, hanoiPreInspection);
        var mai = NewTechnician("0000008400b5", hanoi, "Vũ Thị Mai", false, hanoi5K, hanoiAirConditioning, hanoiPreInspection);

        // In a Vietnamese name the family name comes first: "Nguyễn Thị Lan" is stored as last name "Nguyễn Thị"
        // and first name "Lan".
        var lan = new Customer { Id = Id("0000008400c1"), FirstName = "Lan", LastName = "Nguyễn Thị", Email = "lan.nguyen@example.com", Phone = "+84901234567" };
        var minh = new Customer { Id = Id("0000008400c2"), FirstName = "Minh", LastName = "Trần Quang", Email = "minh.tran@example.com", Phone = "+84912345678" };
        var huong = new Customer { Id = Id("0000008400c3"), FirstName = "Hương", LastName = "Lê Thu", Email = "huong.le@example.com", Phone = "+84933456789" };
        var tuan = new Customer { Id = Id("0000008400c4"), FirstName = "Tuấn", LastName = "Phạm Anh", Email = "tuan.pham@example.com", Phone = "+84984567890" };

        var vf8 = new Vehicle { Id = Id("0000008400f1"), CustomerId = lan.Id, Vin = "RLLV8A4B5PH840001", Make = "VinFast", Model = "VF 8", Year = 2023 };
        var vios = new Vehicle { Id = Id("0000008400f2"), CustomerId = lan.Id, Vin = "RL4BT9F36M4840002", Make = "Toyota", Model = "Vios", Year = 2021 };
        var accent = new Vehicle { Id = Id("0000008400f3"), CustomerId = minh.Id, Vin = "RLUCN41BANU840003", Make = "Hyundai", Model = "Accent", Year = 2022 };
        var xpander = new Vehicle { Id = Id("0000008400f4"), CustomerId = huong.Id, Vin = "MMBXNA03ANH840004", Make = "Mitsubishi", Model = "Xpander", Year = 2022 };
        var ranger = new Vehicle { Id = Id("0000008400f5"), CustomerId = tuan.Id, Vin = "MNCLMFF80LW840005", Make = "Ford", Model = "Ranger", Year = 2020 };
        var city = new Vehicle { Id = Id("0000008400f6"), CustomerId = tuan.Id, Vin = "RLHGM6660MY840006", Make = "Honda", Model = "City", Year = 2021 };

        db.AddRange(saigon, hanoi);
        db.AddRange(saigon5K, saigon40K, saigonAirConditioning, saigonWheelAlignment, saigonPreInspection);
        db.AddRange(hanoi5K, hanoi40K, hanoiAirConditioning, hanoiWheelAlignment, hanoiPreInspection);
        db.AddRange(saigonBay1, saigonBay2, saigonBay3, hanoiBayA, hanoiBayB);
        db.AddRange(hung, khoa, bao, ducAnh, mai);
        db.AddRange(lan, minh, huong, tuan);
        db.AddRange(vf8, vios, accent, xpander, ranger, city);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static ServiceType NewServiceType(string lastGroup, Dealership dealership, string code, string name, int durationMinutes)
        => new() { Id = Id(lastGroup), DealershipId = dealership.Id, Code = code, Name = name, DurationMinutes = durationMinutes };

    private static Technician NewTechnician(string lastGroup, Dealership dealership, string name, bool isActive, params ServiceType[] skills)
        => new()
        {
            Id = Id(lastGroup),
            DealershipId = dealership.Id,
            Name = name,
            IsActive = isActive,
            Skills = [.. skills.Select(serviceType => new TechnicianSkill { ServiceTypeId = serviceType.Id })]
        };

    private static Guid Id(string lastGroup) => new($"0193f2a4-0000-7000-8000-{lastGroup}");
}
