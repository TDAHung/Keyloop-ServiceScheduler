using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContracts.Models;
using Npgsql;
using ServiceScheduler.Api.Models.Enums;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Tests;

/// <summary>Runs the repositories and the migration against a real PostgreSQL, because the double-booking
/// protection lives in database constraints.</summary>
public class RepositoryTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTimeOffset NineOClock = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Appointment_Is_Saved_And_Read_Back_With_Its_Status()
    {
        var seed = await database.SeedAsync();

        var saved = await SaveAsync(NewAppointment(seed, NineOClock));
        var loaded = await database.InScopeAsync(services =>
            services.GetRequiredService<IAppointmentRepository>().GetByIdAsync(saved.Id));

        Assert.NotNull(loaded);
        Assert.Equal(7, saved.Id.Version);
        Assert.Equal(AppointmentStatus.Confirmed, loaded.Status);
        Assert.Equal(NineOClock, loaded.StartUtc);
        Assert.Equal(NineOClock.AddHours(1), loaded.EndUtc);
        Assert.NotEqual(default, loaded.CreatedAtUtc);
    }

    [Theory]
    [InlineData("bay", "ex_appointments_bay_overlap")]
    [InlineData("technician", "ex_appointments_technician_overlap")]
    [InlineData("vehicle", "ex_appointments_vehicle_overlap")]
    public async Task Overlapping_Confirmed_Appointment_Is_Rejected_By_The_Database(string shared, string constraint)
    {
        var seed = await database.SeedAsync();
        await SaveAsync(NewAppointment(seed, NineOClock));

        // The second appointment overlaps by 30 minutes and shares exactly one resource with the first.
        var second = NewAppointment(seed, NineOClock.AddMinutes(30));
        second.ServiceBayId = shared == "bay" ? seed.BayA : seed.BayB;
        second.TechnicianId = shared == "technician" ? seed.TechnicianA : seed.TechnicianB;
        second.VehicleId = shared == "vehicle" ? seed.VehicleA : seed.VehicleB;

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(second));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, postgres.SqlState);
        Assert.Equal(constraint, postgres.ConstraintName);
    }

    [Fact]
    public async Task Back_To_Back_Appointments_Are_Allowed()
    {
        var seed = await database.SeedAsync();

        await SaveAsync(NewAppointment(seed, NineOClock));
        await SaveAsync(NewAppointment(seed, NineOClock.AddHours(1)));

        var count = await database.InScopeAsync(services =>
            services.GetRequiredService<IAppointmentRepository>().CountAsync(a => a.DealershipId == seed.DealershipId));
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task Cancelled_Appointment_Does_Not_Hold_Its_Slot()
    {
        var seed = await database.SeedAsync();
        var cancelled = NewAppointment(seed, NineOClock);
        cancelled.Status = AppointmentStatus.Cancelled;

        await SaveAsync(cancelled);
        await SaveAsync(NewAppointment(seed, NineOClock));

        var confirmed = await database.InScopeAsync(services => services.GetRequiredService<IAppointmentRepository>()
            .GetConfirmedOverlappingAsync(seed.DealershipId, NineOClock, NineOClock.AddHours(1)));
        Assert.Single(confirmed);
    }

    [Fact]
    public async Task Unknown_Status_Is_Rejected_By_The_Database()
    {
        var seed = await database.SeedAsync();
        var appointment = NewAppointment(seed, NineOClock);
        appointment.Status = AppointmentStatus.Unknown;

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(appointment));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, postgres.SqlState);
        Assert.Equal("ck_appointments_status_known", postgres.ConstraintName);
    }

    [Fact]
    public async Task Technician_From_Another_Dealership_Is_Rejected_By_The_Database()
    {
        var seed = await database.SeedAsync();
        var appointment = NewAppointment(seed, NineOClock);
        appointment.TechnicianId = seed.TechnicianElsewhere;

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(appointment));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
        Assert.Equal("fk_appointments_technicians_dealership_id_technician_id", postgres.ConstraintName);
    }

    [Fact]
    public async Task Service_Type_From_Another_Dealership_Is_Rejected_By_The_Database()
    {
        var seed = await database.SeedAsync();
        var appointment = NewAppointment(seed, NineOClock);
        appointment.ServiceTypeId = seed.ServiceTypeElsewhere;

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(appointment));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
        Assert.Equal("fk_appointments_service_types_dealership_id_service_type_id", postgres.ConstraintName);
    }

    [Fact]
    public async Task Service_Type_Code_Is_Unique_Within_A_Dealership_But_Not_Across_Dealerships()
    {
        var seed = await database.SeedAsync();
        var code = $"CODE_{Guid.NewGuid():N}";

        // Two dealerships can each have a service type with the same code.
        await AddServiceTypeAsync(seed.DealershipId, code);
        await AddServiceTypeAsync(seed.OtherDealershipId, code);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => AddServiceTypeAsync(seed.DealershipId, code));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("ix_service_types_dealership_id_code", postgres.ConstraintName);
    }

    [Fact]
    public async Task Qualified_Technicians_Are_Active_Skilled_And_At_The_Dealership()
    {
        var seed = await database.SeedAsync();

        var technicians = await database.InScopeAsync(services => services.GetRequiredService<ITechnicianRepository>()
            .GetQualifiedAsync(seed.DealershipId, seed.ServiceTypeId));

        Assert.Equal([seed.TechnicianA, seed.TechnicianB], technicians.Select(t => t.Id));
    }

    [Fact]
    public async Task Active_Bays_Exclude_Bays_That_Are_Out_Of_Use()
    {
        var seed = await database.SeedAsync();

        var bays = await database.InScopeAsync(services => services.GetRequiredService<IServiceBayRepository>()
            .GetActiveAsync(seed.DealershipId));

        Assert.Equal([seed.BayA, seed.BayB], bays.Select(b => b.Id));
    }

    [Fact]
    public async Task Overlap_Query_Uses_A_Half_Open_Window_And_Accepts_Any_Offset()
    {
        var seed = await database.SeedAsync();
        var appointment = await SaveAsync(NewAppointment(seed, NineOClock));

        // 10:00 +01:00 is 09:00 UTC, the same instant the appointment starts.
        var tenOClockPlusOne = new DateTimeOffset(2027, 3, 1, 10, 0, 0, TimeSpan.FromHours(1));

        var during = await OverlappingAsync(tenOClockPlusOne, tenOClockPlusOne.AddMinutes(15));
        var endingAtItsStart = await OverlappingAsync(NineOClock.AddHours(-1), NineOClock);
        var startingAtItsEnd = await OverlappingAsync(NineOClock.AddHours(1), NineOClock.AddHours(2));

        Assert.Equal(appointment.Id, Assert.Single(during).Id);
        Assert.Empty(endingAtItsStart);
        Assert.Empty(startingAtItsEnd);

        Task<List<Appointment>> OverlappingAsync(DateTimeOffset from, DateTimeOffset to)
            => database.InScopeAsync(services => services.GetRequiredService<IAppointmentRepository>()
                .GetConfirmedOverlappingAsync(seed.DealershipId, from, to));
    }

    [Fact]
    public async Task Vehicle_Is_Booked_Only_While_A_Confirmed_Appointment_Overlaps()
    {
        var seed = await database.SeedAsync();
        await SaveAsync(NewAppointment(seed, NineOClock));

        Assert.True(await IsBookedAsync(seed.VehicleA, NineOClock.AddMinutes(30)));
        Assert.False(await IsBookedAsync(seed.VehicleA, NineOClock.AddHours(1)));
        Assert.False(await IsBookedAsync(seed.VehicleB, NineOClock.AddMinutes(30)));

        Task<bool> IsBookedAsync(Guid vehicleId, DateTimeOffset from)
            => database.InScopeAsync(services => services.GetRequiredService<IAppointmentRepository>()
                .IsVehicleBookedAsync(vehicleId, from, from.AddHours(1)));
    }

    [Fact]
    public async Task Expired_Idempotency_Records_Are_Deleted_And_Live_Ones_Are_Kept()
    {
        var now = DateTimeOffset.UtcNow;
        var expired = NewIdempotencyRecord(now.AddMinutes(-1));
        var live = NewIdempotencyRecord(now.AddHours(1));

        await database.InScopeAsync(async services =>
        {
            var repository = services.GetRequiredService<IIdempotencyRecordRepository>();
            await repository.AddAsync(expired);
            await repository.AddAsync(live);
            await repository.SaveChangesAsync();
        });

        var remaining = await database.InScopeAsync(async services =>
        {
            var repository = services.GetRequiredService<IIdempotencyRecordRepository>();
            await repository.DeleteExpiredAsync(now);
            return await repository.SelectAsync(r => r.Key, r => r.Key == expired.Key || r.Key == live.Key);
        });

        Assert.Equal([live.Key], remaining);
    }

    private Task AddServiceTypeAsync(Guid dealershipId, string code)
        => database.InScopeAsync(async services =>
        {
            var repository = services.GetRequiredService<IServiceTypeRepository>();
            await repository.AddAsync(new ServiceType
            {
                Id = Guid.NewGuid(), DealershipId = dealershipId, Code = code, Name = "Test", DurationMinutes = 30
            });
            await repository.SaveChangesAsync();
        });

    private Task<Appointment> SaveAsync(Appointment appointment)
        => database.InScopeAsync(async services =>
        {
            var repository = services.GetRequiredService<IAppointmentRepository>();
            await repository.AddAsync(appointment);
            await repository.SaveChangesAsync();
            return appointment;
        });

    /// <summary>A confirmed one-hour appointment for vehicle A in bay A with technician A.</summary>
    private static Appointment NewAppointment(SeedData seed, DateTimeOffset start) => new()
    {
        DealershipId = seed.DealershipId,
        CustomerId = seed.CustomerId,
        VehicleId = seed.VehicleA,
        ServiceTypeId = seed.ServiceTypeId,
        TechnicianId = seed.TechnicianA,
        ServiceBayId = seed.BayA,
        StartUtc = start,
        EndUtc = start.AddHours(1),
        Status = AppointmentStatus.Confirmed
    };

    private static IdempotencyRecord NewIdempotencyRecord(DateTimeOffset expiresAt) => new()
    {
        Key = Guid.NewGuid().ToString("N"),
        RequestHash = new byte[32],
        ResponseStatus = 201,
        ResponseBody = """{"Success":true}""",
        ExpiresAtUtc = expiresAt
    };
}
