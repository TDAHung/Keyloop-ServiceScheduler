using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServiceScheduler.Api.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class DealershipConfiguration : IEntityTypeConfiguration<Dealership>
{
    public void Configure(EntityTypeBuilder<Dealership> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_dealerships_opening_hours", "closes_at > opens_at"));

        builder.HasKey(d => d.Id);
    }
}
