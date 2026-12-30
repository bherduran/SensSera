using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SensSera.Domain.Entities;

namespace SensSera.Infrastructure.Persistence.Configurations;

public class ZoneConfiguration : IEntityTypeConfiguration<Zone>
{
    public void Configure(EntityTypeBuilder<Zone> builder)
    {
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Name).IsRequired().HasMaxLength(200);
        builder.Property(z => z.PlantType).HasMaxLength(100);

        builder.HasOne(z => z.Greenhouse)
            .WithMany(g => g.Zones)
            .HasForeignKey(z => z.GreenhouseId)
            .OnDelete(DeleteBehavior.Cascade);

        // NO ACTION on both, for the same reason as Device -> Node: a greenhouse delete cascades to
        // the zone, its sensor and its board in one statement and passes the end-of-statement
        // check, while deleting only the sensor or the board of a live zone fails. A zone left
        // pointing at nothing could never be watered safely.
        builder.HasOne(z => z.SoilDevice)
            .WithMany()
            .HasForeignKey(z => z.SoilDeviceId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(z => z.Node)
            .WithMany()
            .HasForeignKey(z => z.NodeId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(z => new { z.GreenhouseId, z.Name }).IsUnique();
        // One zone per soil sensor, and one zone per relay: two zones sharing a relay would
        // water the wrong pot.
        builder.HasIndex(z => z.SoilDeviceId).IsUnique();
        builder.HasIndex(z => new { z.NodeId, z.PumpChannel }).IsUnique();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Zones_PumpChannel", "\"PumpChannel\" BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_Zones_MoistureBand",
                "\"MinMoisture\" >= 0 AND \"MaxMoisture\" <= 100 AND \"MinMoisture\" < \"MaxMoisture\"");
            t.HasCheckConstraint("CK_Zones_Limits",
                "\"MaxPulseSeconds\" > 0 AND \"MinIntervalMinutes\" >= 0 AND \"MaxDailyWaterings\" > 0 AND \"PumpMlPerSecond\" >= 0");
        });
    }
}
