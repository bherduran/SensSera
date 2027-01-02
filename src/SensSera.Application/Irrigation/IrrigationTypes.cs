using SensSera.Domain.Enums;

namespace SensSera.Application.Irrigation;

/// <summary>The moisture band and safety limits of one zone, detached from the entity.</summary>
public sealed record ZoneLimits(
    double MinMoisture,
    double MaxMoisture,
    int MaxPulseSeconds,
    int MinIntervalMinutes,
    int MaxDailyWaterings);

/// <summary>The latest soil moisture of a zone (percent) and when the board measured it.</summary>
public sealed record SoilReading(double Moisture, DateTime RecordedAt)
{
    /// <summary>
    /// A reading older than the offline limit says nothing about the pot now: the probe or the
    /// board has gone silent, and watering on it would be watering blind.
    /// </summary>
    public bool IsFreshAt(DateTime nowUtc) => nowUtc - RecordedAt <= Heartbeat.OfflineAfter;
}

/// <summary>Everything the policy needs to know about a zone at the moment of a decision.</summary>
/// <param name="Soil">Latest soil reading, or null when the zone has none.</param>
/// <param name="ReservoirHasWater">Float switch state; null when no level has been reported.</param>
/// <param name="LastWateringAt">Start of the last watering that actually ran.</param>
/// <param name="WateringsInLast24Hours">Completed waterings in the rolling 24 hours before now.</param>
/// <param name="CommandPendingForZone">A command for this zone is waiting for the board or running.</param>
/// <param name="PumpBusyOnBoard">Another zone on the same board has a command waiting or running.</param>
public sealed record PolicyContext(
    DateTime NowUtc,
    SoilReading? Soil,
    bool? ReservoirHasWater,
    DateTime? LastWateringAt,
    int WateringsInLast24Hours,
    bool CommandPendingForZone,
    bool PumpBusyOnBoard);

/// <summary>The limit a verdict was clamped or rejected on.</summary>
public enum PolicyRule
{
    PulseLength,
    NoDuration,
    ReservoirEmpty,
    ReservoirUnknown,
    NoFreshSoilReading,
    MoistureAtMax,
    CommandPending,
    PumpBusy,
    MinInterval,
    DailyLimit,
}

/// <summary>What the policy did with a decision. <paramref name="Rule"/> and
/// <paramref name="Reason"/> are null when it was allowed as asked.</summary>
public sealed record PolicyVerdict(PolicyOutcome Outcome, int ApprovedSeconds, PolicyRule? Rule, string? Reason);

/// <summary>What the rule engine wants to do with a zone.</summary>
public sealed record RuleDecision(DecisionAction Action, int RequestedSeconds, string Reason);
