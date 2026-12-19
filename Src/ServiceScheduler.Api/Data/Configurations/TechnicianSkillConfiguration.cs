using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServiceScheduler.Api.Models;

namespace ServiceScheduler.Api.Data.Configurations;

public class TechnicianSkillConfiguration : IEntityTypeConfiguration<TechnicianSkill>
{
    public void Configure(EntityTypeBuilder<TechnicianSkill> builder)
    {
        builder.HasKey(s => new { s.TechnicianId, s.ServiceTypeId });

        builder.HasOne(s => s.Technician)
            .WithMany(t => t.Skills)
            .HasForeignKey(s => s.TechnicianId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.ServiceType)
            .WithMany()
            .HasForeignKey(s => s.ServiceTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
