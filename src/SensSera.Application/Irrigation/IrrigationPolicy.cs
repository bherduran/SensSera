using System.Globalization;
using SensSera.Domain.Enums;

namespace SensSera.Application.Irrigation;

/// <summary>
/// The server-side safety layer (PRD §8.1): every decision to water, whoever made it, is checked
/// against the zone's limits before it can become a command. A decision that is only too long is
/// shortened; one that breaks any other limit is rejected. The board applies the same limits again.
/// </summary>
public static class IrrigationPolicy
{
    public static PolicyVerdict Evaluate(
        DecisionAction action, int requestedSeconds, ZoneLimits limits, PolicyContext context)
    {
        // Waiting and alerting never run a pump, so there is nothing to police.
        if (action != DecisionAction.Water)
            return new PolicyVerdict(PolicyOutcome.Allowed, 0, null, null);

        if (Violation(requestedSeconds, limits, context) is { } broken)
            return new PolicyVerdict(PolicyOutcome.Rejected, 0, broken.Rule, broken.Reason);

        if (requestedSeconds > limits.MaxPulseSeconds)
            return new PolicyVerdict(PolicyOutcome.Clamped, limits.MaxPulseSeconds, PolicyRule.PulseLength,
                $"Asked for {requestedSeconds} s; shortened to the {limits.MaxPulseSeconds} s limit.");

        return new PolicyVerdict(PolicyOutcome.Allowed, requestedSeconds, null, null);
    }

    // The first broken limit, in the order a person would want to hear about them: what they
    // have to fix by hand (water, sensor) before what clears up on its own (timers).
    private static (PolicyRule Rule, string Reason)? Violation(
        int requestedSeconds, ZoneLimits limits, PolicyContext context)
    {
        if (requestedSeconds <= 0)
            return (PolicyRule.NoDuration, "A watering needs a duration above zero seconds.");

        if (context.ReservoirHasWater is null)
            return (PolicyRule.ReservoirUnknown, "The reservoir level is unknown.");
        if (context.ReservoirHasWater is false)
            return (PolicyRule.ReservoirEmpty, "The reservoir is empty.");

        if (context.Soil is not { } soil || !soil.IsFreshAt(context.NowUtc))
            return (PolicyRule.NoFreshSoilReading,
                $"No soil reading from the last {Heartbeat.OfflineAfter.TotalMinutes:0} minutes.");
        if (soil.Moisture >= limits.MaxMoisture)
            return (PolicyRule.MoistureAtMax,
                $"Soil moisture {Percent(soil.Moisture)} is at or above the {Percent(limits.MaxMoisture)} maximum.");

        if (context.CommandPendingForZone)
            return (PolicyRule.CommandPending, "A watering for this zone is already on its way to the board.");
        if (context.PumpBusyOnBoard)
            return (PolicyRule.PumpBusy, "Another pump on the same board is busy; one pump runs at a time.");

        if (context.LastWateringAt is { } last
            && context.NowUtc - last < TimeSpan.FromMinutes(limits.MinIntervalMinutes))
            return (PolicyRule.MinInterval,
                $"Last watering was less than {limits.MinIntervalMinutes} minutes ago.");
        if (context.WateringsInLast24Hours >= limits.MaxDailyWaterings)
            return (PolicyRule.DailyLimit,
                $"The limit of {limits.MaxDailyWaterings} waterings in 24 hours is reached.");

        return null;
    }

    private static string Percent(double value) => value.ToString("0.#", CultureInfo.InvariantCulture) + " %";
}
