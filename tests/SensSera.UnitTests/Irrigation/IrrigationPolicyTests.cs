using FluentAssertions;
using SensSera.Application.Irrigation;
using SensSera.Domain.Enums;

namespace SensSera.UnitTests.Irrigation;

public class IrrigationPolicyTests
{
    private static readonly DateTime Now = new(2027, 1, 5, 12, 0, 0, DateTimeKind.Utc);

    // The PRD defaults (§8.3): 8 s pulse, 30 min apart, 6 a day, band 35–60 %.
    private static readonly ZoneLimits Limits = new(
        MinMoisture: 35, MaxMoisture: 60, MaxPulseSeconds: 8, MinIntervalMinutes: 30, MaxDailyWaterings: 6);

    // A dry pot with a fresh reading, a full reservoir and nothing else going on: every limit is met.
    private static readonly PolicyContext Clear = new(
        NowUtc: Now,
        Soil: new SoilReading(30, Now.AddMinutes(-1)),
        ReservoirHasWater: true,
        LastWateringAt: null,
        WateringsInLast24Hours: 0,
        CommandPendingForZone: false,
        PumpBusyOnBoard: false);

    private static PolicyVerdict Water(int seconds, PolicyContext context) =>
        IrrigationPolicy.Evaluate(DecisionAction.Water, seconds, Limits, context);

    [Fact]
    public void Water_WithinEveryLimit_IsAllowedForTheRequestedSeconds()
    {
        var verdict = Water(5, Clear);

        verdict.Outcome.Should().Be(PolicyOutcome.Allowed);
        verdict.ApprovedSeconds.Should().Be(5);
        verdict.Rule.Should().BeNull();
        verdict.Reason.Should().BeNull();
    }

    [Fact]
    public void Water_ExactlyTheMaxPulse_IsAllowedNotClamped()
    {
        var verdict = Water(8, Clear);

        verdict.Outcome.Should().Be(PolicyOutcome.Allowed);
        verdict.ApprovedSeconds.Should().Be(8);
    }

    [Fact]
    public void Water_LongerThanTheMaxPulse_IsClampedToIt()
    {
        var verdict = Water(60, Clear);

        verdict.Outcome.Should().Be(PolicyOutcome.Clamped);
        verdict.ApprovedSeconds.Should().Be(8);
        verdict.Rule.Should().Be(PolicyRule.PulseLength);
        verdict.Reason.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Water_WithoutAPositiveDuration_IsRejected(int seconds)
    {
        var verdict = Water(seconds, Clear);

        verdict.Outcome.Should().Be(PolicyOutcome.Rejected);
        verdict.ApprovedSeconds.Should().Be(0);
        verdict.Rule.Should().Be(PolicyRule.NoDuration);
    }

    [Fact]
    public void Water_WithAnEmptyReservoir_IsRejected()
    {
        var verdict = Water(5, Clear with { ReservoirHasWater = false });

        verdict.Outcome.Should().Be(PolicyOutcome.Rejected);
        verdict.ApprovedSeconds.Should().Be(0);
        verdict.Rule.Should().Be(PolicyRule.ReservoirEmpty);
    }

    [Fact]
    public void Water_WhenTheReservoirLevelIsUnknown_IsRejected()
    {
        var verdict = Water(5, Clear with { ReservoirHasWater = null });

        verdict.Outcome.Should().Be(PolicyOutcome.Rejected);
        verdict.Rule.Should().Be(PolicyRule.ReservoirUnknown);
    }

    [Fact]
    public void Water_WithNoSoilReading_IsRejected()
    {
        var verdict = Water(5, Clear with { Soil = null });

        verdict.Outcome.Should().Be(PolicyOutcome.Rejected);
        verdict.Rule.Should().Be(PolicyRule.NoFreshSoilReading);
    }

    [Theory]
    // The sensor counts as offline after 5 minutes of silence (Heartbeat.OfflineAfter).
    [InlineData(5, PolicyOutcome.Allowed)]
    [InlineData(6, PolicyOutcome.Rejected)]
    public void Water_NeedsASoilReadingFromTheLastFiveMinutes(int ageMinutes, PolicyOutcome expected)
    {
        var verdict = Water(5, Clear with { Soil = new SoilReading(30, Now.AddMinutes(-ageMinutes)) });

        verdict.Outcome.Should().Be(expected);
        if (expected == PolicyOutcome.Rejected)
            verdict.Rule.Should().Be(PolicyRule.NoFreshSoilReading);
    }

    [Theory]
    [InlineData(59.9, PolicyOutcome.Allowed)]
    [InlineData(60, PolicyOutcome.Rejected)]
    [InlineData(75, PolicyOutcome.Rejected)]
    public void Water_IsOnlyAllowedBelowTheMaxMoisture(double moisture, PolicyOutcome expected)
    {
        var verdict = Water(5, Clear with { Soil = new SoilReading(moisture, Now.AddMinutes(-1)) });

        verdict.Outcome.Should().Be(expected);
        if (expected == PolicyOutcome.Rejected)
            verdict.Rule.Should().Be(PolicyRule.MoistureAtMax);
    }

    [Fact]
    public void Water_InsideTheBandButAboveTheMinimum_IsAllowed()
    {
        // Whether to water inside the band is the decision layer's call (an LLM may water ahead
        // of a hot afternoon); the policy only stops watering at the top of the band.
        var verdict = Water(5, Clear with { Soil = new SoilReading(45, Now.AddMinutes(-1)) });

        verdict.Outcome.Should().Be(PolicyOutcome.Allowed);
    }

    [Theory]
    [InlineData(29, PolicyOutcome.Rejected)]
    [InlineData(30, PolicyOutcome.Allowed)]
    [InlineData(45, PolicyOutcome.Allowed)]
    public void Water_NeedsTheMinIntervalSinceTheLastWatering(int minutesAgo, PolicyOutcome expected)
    {
        var verdict = Water(5, Clear with { LastWateringAt = Now.AddMinutes(-minutesAgo), WateringsInLast24Hours = 1 });

        verdict.Outcome.Should().Be(expected);
        if (expected == PolicyOutcome.Rejected)
            verdict.Rule.Should().Be(PolicyRule.MinInterval);
    }

    [Theory]
    [InlineData(5, PolicyOutcome.Allowed)]
    [InlineData(6, PolicyOutcome.Rejected)]
    [InlineData(7, PolicyOutcome.Rejected)]
    public void Water_StopsAtTheDailyLimit(int wateringsSoFar, PolicyOutcome expected)
    {
        var verdict = Water(5, Clear with { LastWateringAt = Now.AddHours(-2), WateringsInLast24Hours = wateringsSoFar });

        verdict.Outcome.Should().Be(expected);
        if (expected == PolicyOutcome.Rejected)
            verdict.Rule.Should().Be(PolicyRule.DailyLimit);
    }

    [Fact]
    public void Water_WhileACommandForTheZoneIsStillOpen_IsRejected()
    {
        var verdict = Water(5, Clear with { CommandPendingForZone = true });

        verdict.Outcome.Should().Be(PolicyOutcome.Rejected);
        verdict.Rule.Should().Be(PolicyRule.CommandPending);
    }

    [Fact]
    public void Water_WhileAnotherPumpOnTheBoardIsBusy_IsRejected()
    {
        var verdict = Water(5, Clear with { PumpBusyOnBoard = true });

        verdict.Outcome.Should().Be(PolicyOutcome.Rejected);
        verdict.Rule.Should().Be(PolicyRule.PumpBusy);
    }

    [Fact]
    public void Water_ThatBreaksALimitAndIsTooLong_IsRejectedNotClamped()
    {
        var verdict = Water(60, Clear with { ReservoirHasWater = false });

        verdict.Outcome.Should().Be(PolicyOutcome.Rejected);
        verdict.ApprovedSeconds.Should().Be(0);
    }

    [Fact]
    public void Water_WithSeveralBrokenLimits_ReportsTheEmptyReservoirFirst()
    {
        // The empty reservoir is the one the user has to act on, so it wins over the rest.
        var verdict = Water(5, Clear with
        {
            ReservoirHasWater = false,
            Soil = new SoilReading(80, Now.AddMinutes(-1)),
            LastWateringAt = Now.AddMinutes(-1),
            WateringsInLast24Hours = 9,
        });

        verdict.Rule.Should().Be(PolicyRule.ReservoirEmpty);
    }

    [Theory]
    [InlineData(DecisionAction.Wait)]
    [InlineData(DecisionAction.Alert)]
    public void NotWatering_IsAlwaysAllowedAndApprovesNoSeconds(DecisionAction action)
    {
        // Nothing to police: these never run a pump, whatever state the pot is in.
        var blocked = Clear with { ReservoirHasWater = false, Soil = null, PumpBusyOnBoard = true };

        var verdict = IrrigationPolicy.Evaluate(action, 12, Limits, blocked);

        verdict.Outcome.Should().Be(PolicyOutcome.Allowed);
        verdict.ApprovedSeconds.Should().Be(0);
        verdict.Rule.Should().BeNull();
    }

    [Fact]
    public void RejectionReasons_FitTheDecisionColumn()
    {
        // IrrigationDecision.PolicyReason is 300 characters wide.
        var contexts = new[]
        {
            Clear with { ReservoirHasWater = false },
            Clear with { ReservoirHasWater = null },
            Clear with { Soil = null },
            Clear with { Soil = new SoilReading(99.123456, Now.AddMinutes(-1)) },
            Clear with { CommandPendingForZone = true },
            Clear with { PumpBusyOnBoard = true },
            Clear with { LastWateringAt = Now.AddMinutes(-1) },
            Clear with { WateringsInLast24Hours = int.MaxValue },
        };

        foreach (var context in contexts)
        {
            var reason = Water(int.MaxValue, context).Reason;
            reason.Should().NotBeNullOrWhiteSpace();
            reason!.Length.Should().BeLessThanOrEqualTo(300);
        }
    }
}
