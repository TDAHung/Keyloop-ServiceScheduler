using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_appointments_time_range", "end_utc > start_utc");
            // An unknown row would not reserve its slot, so it must never be stored.
            t.HasCheckConstraint("ck_appointments_status_known", "status <> 'unknown'");
        });

        builder.HasKey(a => a.Id);

        builder.Property(a => a.CreatedAtUtc).HasDefaultValueSql("now()");

        builder.HasIndex(a => new { a.DealershipId, a.StartUtc }).HasDatabaseName("ix_appointments_dealership_start");

        builder.HasOne(a => a.Dealership)
            .WithMany()
            .HasForeignKey(a => a.DealershipId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Customer)
            .WithMany()
            .HasForeignKey(a => a.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Vehicle)
            .WithMany()
            .HasForeignKey(a => a.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.ServiceType)
            .WithMany()
            .HasForeignKey(a => new { a.DealershipId, a.ServiceTypeId })
            .HasPrincipalKey(s => new { s.DealershipId, s.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Technician)
            .WithMany()
            .HasForeignKey(a => new { a.DealershipId, a.TechnicianId })
            .HasPrincipalKey(t => new { t.DealershipId, t.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.ServiceBay)
            .WithMany()
            .HasForeignKey(a => new { a.DealershipId, a.ServiceBayId })
            .HasPrincipalKey(b => new { b.DealershipId, b.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
