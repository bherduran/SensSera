using SensSera.Domain.Common;
using SensSera.Domain.Enums;

namespace SensSera.Domain.Entities;

/// <summary>
/// What the board reports after a watering attempt: the pump ran, or one of the board's own
/// safety limits blocked it. Append-only.
/// </summary>
public class IrrigationEvent : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid ZoneId { get; set; }
    // Null when the board watered on its own rule, without a server command.
    public Guid? CommandId { get; set; }
    public DateTime StartedAt { get; set; }
    public int DurationMs { get; set; }
    public double WaterMl { get; set; }
    public IrrigationTrigger Trigger { get; set; }
    public IrrigationResult Result { get; set; }
    // Null when the soil probe gave no reading at that moment (a manual watering still runs).
    public double? MoistureBefore { get; set; }
    public double? MoistureAfter { get; set; }
    public Zone Zone { get; set; } = null!;
    public IrrigationCommand? Command { get; set; }
}
