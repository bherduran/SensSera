using SensSera.Domain.Common;
using SensSera.Domain.Enums;

namespace SensSera.Domain.Entities;

/// <summary>
/// An approved decision waiting for the board to pick it up. A command the board does not fetch
/// before <see cref="ExpiresAt"/> is dropped, so a board that comes back online hours later does
/// not water on stale information.
/// </summary>
public class IrrigationCommand : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid DecisionId { get; set; }
    public Guid ZoneId { get; set; }
    public Guid NodeId { get; set; }
    public int Seconds { get; set; }
    public IrrigationCommandStatus Status { get; set; }
    public DateTime ExpiresAt { get; set; }
    public IrrigationDecision Decision { get; set; } = null!;
    public Zone Zone { get; set; } = null!;
    public Node Node { get; set; } = null!;
}
