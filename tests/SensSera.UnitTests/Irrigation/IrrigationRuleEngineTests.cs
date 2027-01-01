using FluentAssertions;
using SensSera.Application.Irrigation;
using SensSera.Domain.Enums;

namespace SensSera.UnitTests.Irrigation;

public class IrrigationRuleEngineTests
{
    private static readonly DateTime Now = new(2027, 1, 5, 12, 0, 0, DateTimeKind.Utc);

    private static readonly ZoneLimits Limits = new(
        MinMoisture: 35, MaxMoisture: 60, MaxPulseSeconds: 8, MinIntervalMinutes: 30, MaxDailyWaterings: 6);

    private static SoilReading Fresh(double moisture) => new(moisture, Now.AddMinutes(-1));

    [Fact]
    public void BelowTheMinimum_WatersForTheMaxPulse()
    {
        var decision = IrrigationRuleEngine.Decide(Limits, Fresh(34.9), lastWateringAt: null, Now);

        decision.Action.Should().Be(DecisionAction.Water);
        decision.RequestedSeconds.Should().Be(8);
        decision.Reason.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(35)]
    [InlineData(50)]
    [InlineData(90)]
    public void AtOrAboveTheMinimum_Waits(double moisture)
    {
        var decision = IrrigationRuleEngine.Decide(Limits, Fresh(moisture), lastWateringAt: null, Now);

        decision.Action.Should().Be(DecisionAction.Wait);
        decision.RequestedSeconds.Should().Be(0);
    }

    [Theory]
    // Water needs ten minutes to spread before the probe tells the truth (§8.2).
    [InlineData(1, DecisionAction.Wait)]
    [InlineData(9, DecisionAction.Wait)]
    [InlineData(10, DecisionAction.Water)]
    [InlineData(40, DecisionAction.Water)]
    public void StillDryAfterWatering_WaitsOutTheSoakTimeFirst(int minutesSinceWatering, DecisionAction expected)
    {
        var decision = IrrigationRuleEngine.Decide(Limits, Fresh(20), Now.AddMinutes(-minutesSinceWatering), Now);

        decision.Action.Should().Be(expected);
    }

    [Fact]
    public void NoSoilReading_RaisesAnAlertInsteadOfWatering()
    {
        var decision = IrrigationRuleEngine.Decide(Limits, soil: null, lastWateringAt: null, Now);

        decision.Action.Should().Be(DecisionAction.Alert);
        decision.RequestedSeconds.Should().Be(0);
    }

    [Fact]
    public void StaleSoilReading_RaisesAnAlertEvenIfItWasDry()
    {
        // A probe that went silent six minutes ago says nothing about the pot now.
        var stale = new SoilReading(10, Now.AddMinutes(-6));

        var decision = IrrigationRuleEngine.Decide(Limits, stale, lastWateringAt: null, Now);

        decision.Action.Should().Be(DecisionAction.Alert);
        decision.RequestedSeconds.Should().Be(0);
    }

    [Fact]
    public void ADryPotDecision_PassesThePolicyWhenNothingElseIsInTheWay()
    {
        // The two layers must agree on the ordinary case, or Rule mode would never water.
        var soil = Fresh(20);
        var decision = IrrigationRuleEngine.Decide(Limits, soil, lastWateringAt: null, Now);

        var verdict = IrrigationPolicy.Evaluate(decision.Action, decision.RequestedSeconds, Limits,
            new PolicyContext(Now, soil, ReservoirHasWater: true, LastWateringAt: null,
                WateringsInLast24Hours: 0, CommandPendingForZone: false, PumpBusyOnBoard: false));

        verdict.Outcome.Should().Be(PolicyOutcome.Allowed);
        verdict.ApprovedSeconds.Should().Be(8);
    }
}
