using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SensSera.Domain.Entities;

namespace SensSera.Infrastructure.Persistence.Configurations;

public class IrrigationCommandConfiguration : IEntityTypeConfiguration<IrrigationCommand>
{
    public void Configure(EntityTypeBuilder<IrrigationCommand> builder)
    {
        builder.HasKey(c => c.Id);

        builder.HasOne(c => c.Decision)
            .WithMany()
            .HasForeignKey(c => c.DecisionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Zone)
            .WithMany()
            .HasForeignKey(c => c.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);

        // CASCADE, not NO ACTION like Zone -> Node. A greenhouse delete removes its boards and its
        // zones in the first round of cascades, and the commands only in the second (through the
        // zone). Postgres runs the NO ACTION check for the deleted board before that second round,
        // while the commands still exist, so the whole delete failed with a foreign key error.
        // A board alone still cannot be deleted from under a live zone: Zone -> Node blocks that.
        builder.HasOne(c => c.Node)
            .WithMany()
            .HasForeignKey(c => c.NodeId)
            .OnDelete(DeleteBehavior.Cascade);

        // A decision is turned into at most one command.
        builder.HasIndex(c => c.DecisionId).IsUnique();
        // The board asks "what is pending for me?" every 30 s.
        builder.HasIndex(c => new { c.NodeId, c.Status });

        builder.ToTable(t => t.HasCheckConstraint("CK_IrrigationCommands_Seconds", "\"Seconds\" > 0"));
    }
}
