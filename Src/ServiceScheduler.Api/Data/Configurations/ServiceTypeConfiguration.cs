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

        builder.HasIndex(s => s.Code).IsUnique();
    }
}
