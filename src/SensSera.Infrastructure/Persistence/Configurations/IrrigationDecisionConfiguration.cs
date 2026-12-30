using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SensSera.Domain.Entities;

namespace SensSera.Infrastructure.Persistence.Configurations;

public class IrrigationDecisionConfiguration : IEntityTypeConfiguration<IrrigationDecision>
{
    public void Configure(EntityTypeBuilder<IrrigationDecision> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Reason).IsRequired().HasMaxLength(1000);
        builder.Property(d => d.PolicyReason).HasMaxLength(300);
        builder.Property(d => d.Model).HasMaxLength(100);

        builder.HasOne(d => d.Zone)
            .WithMany()
            .HasForeignKey(d => d.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);

        // The history page and the policy checks both read a zone's newest decisions first.
        builder.HasIndex(d => new { d.ZoneId, d.CreatedAt }).IsDescending(false, true);

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_IrrigationDecisions_Seconds", "\"RequestedSeconds\" >= 0 AND \"ApprovedSeconds\" >= 0"));
    }
}
