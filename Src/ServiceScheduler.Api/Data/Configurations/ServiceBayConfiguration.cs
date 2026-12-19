using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServiceScheduler.Api.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class ServiceBayConfiguration : IEntityTypeConfiguration<ServiceBay>
{
    public void Configure(EntityTypeBuilder<ServiceBay> builder)
    {
        builder.HasKey(b => b.Id);

        builder.HasAlternateKey(b => new { b.DealershipId, b.Id });

        builder.Property(b => b.IsActive).HasDefaultValue(true);

        builder.HasOne(b => b.Dealership)
            .WithMany(d => d.ServiceBays)
            .HasForeignKey(b => b.DealershipId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
