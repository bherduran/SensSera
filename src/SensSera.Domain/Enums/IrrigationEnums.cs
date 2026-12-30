namespace SensSera.Domain.Enums;

// Stored as integers like the other enums: only append new members, never reorder or remove.

/// <summary>Who decides when a zone is watered.</summary>
public enum ControlMode { Manual = 0, Rule = 1, Llm = 2 }

public enum DecisionSource { Llm = 0, Rule = 1, User = 2 }

public enum DecisionAction { Water = 0, Wait = 1, Alert = 2 }

/// <summary>What the server-side policy layer did with a decision.</summary>
public enum PolicyOutcome { Allowed = 0, Clamped = 1, Rejected = 2 }

public enum IrrigationCommandStatus { Pending = 0, Delivered = 1, Done = 2, RejectedByDevice = 3, Expired = 4 }

public enum IrrigationTrigger { Rule = 0, Llm = 1, Manual = 2 }

/// <summary>What the board did: ran the pump, or refused because of one of its own safety limits.</summary>
public enum IrrigationResult { Completed = 0, BlockedLowWater = 1, BlockedInterval = 2, BlockedDailyLimit = 3 }
