using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServiceScheduler.Api.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class ServiceTypeConfiguration : IEntityTypeConfiguration<ServiceType>
{
    public void Configure(EntityTypeBuilder<ServiceType> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_service_types_duration_positive", "duration_minutes > 0"));

        builder.HasKey(s => s.Id);

        builder.HasIndex(s => s.Code).IsUnique();
    }
}
