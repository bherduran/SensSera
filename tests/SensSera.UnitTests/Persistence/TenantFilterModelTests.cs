using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SensSera.Application.Interfaces;
using SensSera.Domain.Entities;
using SensSera.Infrastructure.Persistence;

namespace SensSera.UnitTests.Persistence;

public class TenantFilterModelTests
{
    private sealed class FixedTenant(Guid? organizationId) : ITenantContext
    {
        public Guid? OrganizationId { get; } = organizationId;
    }

    private static AppDbContext CreateContext(string database, Guid? organizationId) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(database).Options,
            new FixedTenant(organizationId));

    // A new tenant-owned entity without a filter would be readable across organizations, and
    // nothing else would fail. This catches it at the model level, before any endpoint exists.
    [Fact]
    public void EveryEntityWithAnOrganizationId_HasATenantQueryFilter()
    {
        using var db = CreateContext(Guid.NewGuid().ToString(), null);

        var unfiltered = db.Model.GetEntityTypes()
            .Where(t => t.FindProperty("OrganizationId") is not null)
            .Where(t => t.GetDeclaredQueryFilters().Count == 0)
            .Select(t => t.ClrType.Name)
            .ToList();

        unfiltered.Should().BeEmpty();
    }

    [Fact]
    public async Task IrrigationRows_AreOnlyVisibleToTheirOwnOrganization()
    {
        var database = Guid.NewGuid().ToString();
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();

        await using (var seed = CreateContext(database, null))
        {
            foreach (var org in new[] { orgA, orgB })
            {
                var zone = new Zone { OrganizationId = org, Name = "Pot" };
                var decision = new IrrigationDecision { OrganizationId = org, ZoneId = zone.Id, Reason = "dry" };
                var command = new IrrigationCommand
                {
                    OrganizationId = org, ZoneId = zone.Id, DecisionId = decision.Id, Seconds = 5,
                };
                var irrigation = new IrrigationEvent { OrganizationId = org, ZoneId = zone.Id, CommandId = command.Id };
                seed.AddRange(zone, decision, command, irrigation);
            }
            await seed.SaveChangesAsync();
        }

        await using var db = CreateContext(database, orgA);

        (await db.Zones.Select(z => z.OrganizationId).ToListAsync()).Should().Equal(orgA);
        (await db.IrrigationDecisions.Select(d => d.OrganizationId).ToListAsync()).Should().Equal(orgA);
        (await db.IrrigationCommands.Select(c => c.OrganizationId).ToListAsync()).Should().Equal(orgA);
        (await db.IrrigationEvents.Select(e => e.OrganizationId).ToListAsync()).Should().Equal(orgA);
    }

    [Fact]
    public async Task IrrigationRows_AreHiddenWhenThereIsNoTenant()
    {
        var database = Guid.NewGuid().ToString();
        await using (var seed = CreateContext(database, null))
        {
            seed.Add(new Zone { OrganizationId = Guid.NewGuid(), Name = "Pot" });
            await seed.SaveChangesAsync();
        }

        await using var db = CreateContext(database, null);

        (await db.Zones.CountAsync()).Should().Be(0);
        (await db.Zones.IgnoreQueryFilters().CountAsync()).Should().Be(1);
    }
}
