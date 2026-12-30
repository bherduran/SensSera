using SensSera.Domain.Common;
using SensSera.Domain.Enums;

namespace SensSera.Domain.Entities;

/// <summary>
/// One pot: the soil sensor that measures it, the pump relay that waters it, the moisture band
/// to hold and the safety limits no decision may exceed.
/// </summary>
public class Zone : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid GreenhouseId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? PlantType { get; set; }
    public Guid SoilDeviceId { get; set; }
    // The board whose relay drives this zone's pump, and which relay (1-4) on it.
    public Guid NodeId { get; set; }
    public int PumpChannel { get; set; }
    // Measured once with a measuring cup; turns pump seconds into millilitres.
    public double PumpMlPerSecond { get; set; }
    public double MinMoisture { get; set; }
    public double MaxMoisture { get; set; }
    public int MaxPulseSeconds { get; set; }
    public int MinIntervalMinutes { get; set; }
    public int MaxDailyWaterings { get; set; }
    public ControlMode ControlMode { get; set; }
    public Greenhouse Greenhouse { get; set; } = null!;
    public Device SoilDevice { get; set; } = null!;
    public Node Node { get; set; } = null!;
}
