using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class ServiceTypeConfiguration : IEntityTypeConfiguration<ServiceType>
{
    public void Configure(EntityTypeBuilder<ServiceType> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_service_types_duration_positive", "duration_minutes > 0"));

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Code).HasMaxLength(50);
        builder.Property(s => s.Name).HasMaxLength(100);

        // Lets an appointment point at (dealership, service type) together, so the database refuses a service type
        // of another dealership.
        builder.HasAlternateKey(s => new { s.DealershipId, s.Id });

        builder.HasIndex(s => new { s.DealershipId, s.Code }).IsUnique();

        builder.HasOne(s => s.Dealership)
            .WithMany(d => d.ServiceTypes)
            .HasForeignKey(s => s.DealershipId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
