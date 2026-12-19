using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class TechnicianConfiguration : IEntityTypeConfiguration<Technician>
{
    public void Configure(EntityTypeBuilder<Technician> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).HasMaxLength(200);

        builder.HasAlternateKey(t => new { t.DealershipId, t.Id });

        builder.Property(t => t.IsActive).HasDefaultValue(true);

        builder.HasOne(t => t.Dealership)
            .WithMany(d => d.Technicians)
            .HasForeignKey(t => t.DealershipId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
