using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.HasKey(v => v.Id);

        builder.Property(v => v.Vin).HasMaxLength(17);
        builder.Property(v => v.Make).HasMaxLength(50);
        builder.Property(v => v.Model).HasMaxLength(50);
        builder.HasIndex(v => v.Vin).IsUnique();

        builder.HasOne(v => v.Customer)
            .WithMany(c => c.Vehicles)
            .HasForeignKey(v => v.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
