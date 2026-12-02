using CapitalismSim.Simulation.Core.Scheduling;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Systems;

public sealed class DebtServiceSystem : ISimulationSystem
{
    public SimulationSystemId Id { get; } = new("debt-service");

    public void Tick(in SimulationTickContext context) => context.State.Banking?.ProcessDay(
        context.State, context.ScheduledInstant.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds);
}
