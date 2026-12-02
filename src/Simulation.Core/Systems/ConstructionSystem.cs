using CapitalismSim.Simulation.Core.Scheduling;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Systems;

public sealed class ConstructionSystem : ISimulationSystem
{
    public SimulationSystemId Id { get; } = new("construction");

    public void Tick(in SimulationTickContext context)
    {
        long day = context.ScheduledInstant.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;
        context.State.Construction?.ProcessDay(context.State, day);
    }
}
