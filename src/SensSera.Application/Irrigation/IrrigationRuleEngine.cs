using System.Globalization;
using SensSera.Domain.Enums;

namespace SensSera.Application.Irrigation;

/// <summary>
/// The threshold rule (PRD §8.2): water a pot that is below its minimum, then leave it alone
/// while the water spreads. It is the fallback when the LLM cannot decide and the baseline the
/// LLM is compared against. It only proposes; <see cref="IrrigationPolicy"/> still has the last word.
/// </summary>
public static class IrrigationRuleEngine
{
    /// <summary>After a watering the probe reads low until the water has spread through the soil.</summary>
    public static readonly TimeSpan SoakTime = TimeSpan.FromMinutes(10);

    public static RuleDecision Decide(
        ZoneLimits limits, SoilReading? soil, DateTime? lastWateringAt, DateTime nowUtc)
    {
        if (soil is null || !soil.IsFreshAt(nowUtc))
            return new RuleDecision(DecisionAction.Alert, 0,
                $"No soil reading from the last {Heartbeat.OfflineAfter.TotalMinutes:0} minutes; check the sensor.");

        if (lastWateringAt is { } last && nowUtc - last < SoakTime)
            return new RuleDecision(DecisionAction.Wait, 0,
                $"Watered less than {SoakTime.TotalMinutes:0} minutes ago; letting the water soak in.");

        var moisture = soil.Moisture.ToString("0.#", CultureInfo.InvariantCulture);
        var minimum = limits.MinMoisture.ToString("0.#", CultureInfo.InvariantCulture);

        return soil.Moisture < limits.MinMoisture
            ? new RuleDecision(DecisionAction.Water, limits.MaxPulseSeconds,
                $"Soil moisture {moisture} % is below the {minimum} % minimum.")
            : new RuleDecision(DecisionAction.Wait, 0,
                $"Soil moisture {moisture} % is at or above the {minimum} % minimum.");
    }
}
