using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SensSera.Domain.Entities;
using SensSera.Domain.Enums;
using SensSera.Infrastructure.Persistence;

namespace SensSera.IntegrationTests;

/// <summary>
/// The zone and irrigation invariants live in Postgres (FK actions, unique indexes, check
/// constraints), so they are asserted against the real database rather than through EF InMemory.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ZoneSchemaTests(SensSeraApiFactory factory)
{
    private static readonly DateTime Start = new(2026, 12, 31, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task DeletingGreenhouse_RemovesItsZonesAndIrrigationHistory()
    {
        var seed = await SeedAsync();
        var zoneId = await AddZoneAsync(seed);
        await AddHistoryAsync(seed, zoneId);

        await using (var db = CreateDb())
            await db.Greenhouses.IgnoreQueryFilters().Where(g => g.Id == seed.GreenhouseId).ExecuteDeleteAsync();

        await using var check = CreateDb();
        (await check.Zones.IgnoreQueryFilters().AnyAsync(z => z.Id == zoneId)).Should().BeFalse();
        (await check.IrrigationDecisions.IgnoreQueryFilters().AnyAsync(d => d.ZoneId == zoneId)).Should().BeFalse();
        (await check.IrrigationCommands.IgnoreQueryFilters().AnyAsync(c => c.ZoneId == zoneId)).Should().BeFalse();
        (await check.IrrigationEvents.IgnoreQueryFilters().AnyAsync(e => e.ZoneId == zoneId)).Should().BeFalse();
        (await check.Devices.IgnoreQueryFilters().AnyAsync(d => d.Id == seed.SoilDeviceId)).Should().BeFalse();
        (await check.Nodes.IgnoreQueryFilters().AnyAsync(n => n.Id == seed.NodeId)).Should().BeFalse();
    }

    [Fact]
    public async Task DeletingZone_RemovesItsHistoryButKeepsTheSensorAndTheBoard()
    {
        var seed = await SeedAsync();
        var zoneId = await AddZoneAsync(seed);
        await AddHistoryAsync(seed, zoneId);

        await using (var db = CreateDb())
            await db.Zones.IgnoreQueryFilters().Where(z => z.Id == zoneId).ExecuteDeleteAsync();

        await using var check = CreateDb();
        (await check.IrrigationDecisions.IgnoreQueryFilters().AnyAsync(d => d.ZoneId == zoneId)).Should().BeFalse();
        (await check.IrrigationCommands.IgnoreQueryFilters().AnyAsync(c => c.ZoneId == zoneId)).Should().BeFalse();
        (await check.IrrigationEvents.IgnoreQueryFilters().AnyAsync(e => e.ZoneId == zoneId)).Should().BeFalse();
        (await check.Devices.IgnoreQueryFilters().AnyAsync(d => d.Id == seed.SoilDeviceId)).Should().BeTrue();
        (await check.Nodes.IgnoreQueryFilters().AnyAsync(n => n.Id == seed.NodeId)).Should().BeTrue();
    }

    [Fact]
    public async Task DeletingTheSoilSensorOfAZone_IsRejected()
    {
        var seed = await SeedAsync();
        await AddZoneAsync(seed);

        await using var db = CreateDb();
        var act = () => db.Devices.IgnoreQueryFilters().Where(d => d.Id == seed.SoilDeviceId).ExecuteDeleteAsync();

        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState
            .Should().Be(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact]
    public async Task DeletingTheBoardOfAZone_IsRejected()
    {
        // The soil sensor is standalone here, so only the zone holds the board.
        var seed = await SeedAsync();
        await AddZoneAsync(seed);

        await using var db = CreateDb();
        var act = () => db.Nodes.IgnoreQueryFilters().Where(n => n.Id == seed.NodeId).ExecuteDeleteAsync();

        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState
            .Should().Be(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact]
    public async Task TwoZonesOnTheSameRelay_AreRejected()
    {
        var seed = await SeedAsync();
        await AddZoneAsync(seed);
        var secondSoil = await AddSoilDeviceAsync(seed);

        var act = () => AddZoneAsync(seed with { SoilDeviceId = secondSoil }, z => z.Name = "Second pot");

        (await act.Should().ThrowAsync<DbUpdateException>()).WithInnerException<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task TwoZonesOnTheSameSoilSensor_AreRejected()
    {
        var seed = await SeedAsync();
        await AddZoneAsync(seed);

        var act = () => AddZoneAsync(seed, z => { z.Name = "Second pot"; z.PumpChannel = 2; });

        (await act.Should().ThrowAsync<DbUpdateException>()).WithInnerException<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [Theory]
    [InlineData(0, 30, 60, 8)]   // relay 0 does not exist
    [InlineData(5, 30, 60, 8)]   // the board has four relays
    [InlineData(1, 60, 30, 8)]   // band upside down
    [InlineData(1, 30, 101, 8)]  // above 100 %
    [InlineData(1, 30, 60, 0)]   // a pulse must be at least one second
    public async Task ZoneOutsideItsLimits_IsRejected(int pumpChannel, double min, double max, int maxPulseSeconds)
    {
        var seed = await SeedAsync();

        var act = () => AddZoneAsync(seed, z =>
        {
            z.PumpChannel = pumpChannel;
            z.MinMoisture = min;
            z.MaxMoisture = max;
            z.MaxPulseSeconds = maxPulseSeconds;
        });

        (await act.Should().ThrowAsync<DbUpdateException>()).WithInnerException<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task SameIrrigationEventReportedTwice_IsRejected()
    {
        var seed = await SeedAsync();
        var zoneId = await AddZoneAsync(seed);
        await AddEventAsync(seed, zoneId, null);

        var act = () => AddEventAsync(seed, zoneId, null);

        (await act.Should().ThrowAsync<DbUpdateException>()).WithInnerException<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    private AppDbContext CreateDb() =>
        factory.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    private sealed record Seed(Guid OrganizationId, Guid GreenhouseId, Guid NodeId, Guid SoilDeviceId);

    private async Task<Seed> SeedAsync()
    {
        var org = new Organization { Name = "Zone Org", Slug = $"zone-{Guid.NewGuid():N}" };
        var greenhouse = new Greenhouse { OrganizationId = org.Id, Name = "GH" };
        var node = new Node { OrganizationId = org.Id, GreenhouseId = greenhouse.Id, Name = "esp32-1", TokenHash = "hash" };

        await using (var db = CreateDb())
        {
            db.AddRange(org, greenhouse, node);
            await db.SaveChangesAsync();
        }

        var seed = new Seed(org.Id, greenhouse.Id, node.Id, Guid.Empty);
        return seed with { SoilDeviceId = await AddSoilDeviceAsync(seed) };
    }

    private async Task<Guid> AddSoilDeviceAsync(Seed seed)
    {
        var device = new Device
        {
            OrganizationId = seed.OrganizationId,
            GreenhouseId = seed.GreenhouseId,
            Name = "soil",
            Metric = MetricType.SoilMoisture,
            DeviceTokenHash = "hash",
        };
        await using var db = CreateDb();
        db.Devices.Add(device);
        await db.SaveChangesAsync();
        return device.Id;
    }

    private async Task<Guid> AddZoneAsync(Seed seed, Action<Zone>? change = null)
    {
        var zone = new Zone
        {
            OrganizationId = seed.OrganizationId,
            GreenhouseId = seed.GreenhouseId,
            Name = "Basil pot",
            SoilDeviceId = seed.SoilDeviceId,
            NodeId = seed.NodeId,
            PumpChannel = 1,
            PumpMlPerSecond = 20,
            MinMoisture = 30,
            MaxMoisture = 60,
            MaxPulseSeconds = 8,
            MinIntervalMinutes = 30,
            MaxDailyWaterings = 6,
            ControlMode = ControlMode.Rule,
        };
        change?.Invoke(zone);

        await using var db = CreateDb();
        db.Zones.Add(zone);
        await db.SaveChangesAsync();
        return zone.Id;
    }

    private async Task AddHistoryAsync(Seed seed, Guid zoneId)
    {
        var decision = new IrrigationDecision
        {
            OrganizationId = seed.OrganizationId,
            ZoneId = zoneId,
            Source = DecisionSource.Rule,
            Action = DecisionAction.Water,
            RequestedSeconds = 8,
            ApprovedSeconds = 8,
            Reason = "Moisture below the band",
            PolicyResult = PolicyOutcome.Allowed,
        };
        var command = new IrrigationCommand
        {
            OrganizationId = seed.OrganizationId,
            DecisionId = decision.Id,
            ZoneId = zoneId,
            NodeId = seed.NodeId,
            Seconds = 8,
            Status = IrrigationCommandStatus.Done,
            ExpiresAt = Start.AddMinutes(2),
        };

        await using (var db = CreateDb())
        {
            db.AddRange(decision, command);
            await db.SaveChangesAsync();
        }
        await AddEventAsync(seed, zoneId, command.Id);
    }

    private async Task AddEventAsync(Seed seed, Guid zoneId, Guid? commandId)
    {
        await using var db = CreateDb();
        db.IrrigationEvents.Add(new IrrigationEvent
        {
            OrganizationId = seed.OrganizationId,
            ZoneId = zoneId,
            CommandId = commandId,
            StartedAt = Start,
            DurationMs = 8000,
            WaterMl = 160,
            Trigger = IrrigationTrigger.Rule,
            Result = IrrigationResult.Completed,
            MoistureBefore = 25,
        });
        await db.SaveChangesAsync();
    }
}
