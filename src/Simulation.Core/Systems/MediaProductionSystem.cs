using CapitalismSim.Simulation.Core.Scheduling;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Systems;

public sealed class MediaProductionSystem : ISimulationSystem
{
    public SimulationSystemId Id { get; } = new("media-production");

    public void Tick(in SimulationTickContext context)
    {
        long day = context.ScheduledInstant.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;
        context.State.Media?.AdvanceProduction(context.State.Employment, day);
    }
}
