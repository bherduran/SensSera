using SensSera.Domain.Common;
using SensSera.Domain.Enums;

namespace SensSera.Domain.Entities;

/// <summary>
/// One watering decision and what the policy layer did with it. Written for every decision,
/// including the ones that were rejected or chose to wait, so the history can be audited.
/// </summary>
public class IrrigationDecision : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid ZoneId { get; set; }
    public DecisionSource Source { get; set; }
    public DecisionAction Action { get; set; }
    public int RequestedSeconds { get; set; }
    public string Reason { get; set; } = string.Empty;
    public double? Confidence { get; set; }
    public PolicyOutcome PolicyResult { get; set; }
    public string? PolicyReason { get; set; }
    public int ApprovedSeconds { get; set; }
    public string? Model { get; set; }
    public int? LatencyMs { get; set; }
    public string? ToolCallsJson { get; set; }
    public Zone Zone { get; set; } = null!;
}
