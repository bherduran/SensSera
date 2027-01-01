using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SensSera.Domain.Entities;

namespace SensSera.Infrastructure.Persistence.Configurations;

public class IrrigationEventConfiguration : IEntityTypeConfiguration<IrrigationEvent>
{
    public void Configure(EntityTypeBuilder<IrrigationEvent> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasOne(e => e.Zone)
            .WithMany()
            .HasForeignKey(e => e.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Command)
            .WithMany()
            .HasForeignKey(e => e.CommandId)
            .OnDelete(DeleteBehavior.SetNull);

        // Unique so a board that resends an event after a lost response cannot double-count
        // water; one pump cannot start twice in the same instant. Also serves "newest first".
        builder.HasIndex(e => new { e.ZoneId, e.StartedAt }).IsUnique().IsDescending(false, true);

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_IrrigationEvents_Amounts", "\"DurationMs\" >= 0 AND \"WaterMl\" >= 0"));
    }
}
