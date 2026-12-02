namespace CapitalismSim.Simulation.Core.Entities;

/// <summary>Identifies a property independently of its owner and occupancy.</summary>
public readonly record struct PropertyId(EntityId EntityId)
{
    public bool IsNone => EntityId.IsNone;
}
