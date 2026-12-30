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

        // A board cannot be deleted while a zone uses it (Zone -> Node is NO ACTION), and deleting
        // the zone removes its commands, so this link never has to cascade on its own.
        builder.HasOne(c => c.Node)
            .WithMany()
            .HasForeignKey(c => c.NodeId)
            .OnDelete(DeleteBehavior.NoAction);

        // A decision is turned into at most one command.
        builder.HasIndex(c => c.DecisionId).IsUnique();
        // The board asks "what is pending for me?" every 30 s.
        builder.HasIndex(c => new { c.NodeId, c.Status });

        builder.ToTable(t => t.HasCheckConstraint("CK_IrrigationCommands_Seconds", "\"Seconds\" > 0"));
    }
}
