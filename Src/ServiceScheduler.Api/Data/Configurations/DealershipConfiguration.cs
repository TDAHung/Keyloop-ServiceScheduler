using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class DealershipConfiguration : IEntityTypeConfiguration<Dealership>
{
    public void Configure(EntityTypeBuilder<Dealership> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_dealerships_opening_hours", "closes_at > opens_at"));

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Name).HasMaxLength(200);
        // IANA time zone IDs such as "America/Argentina/Buenos_Aires" are well under 64 characters.
        builder.Property(d => d.TimeZone).HasMaxLength(64);
    }
}
