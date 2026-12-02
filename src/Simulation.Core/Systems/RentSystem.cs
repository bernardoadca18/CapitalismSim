using CapitalismSim.Simulation.Core.Scheduling;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Systems;

public sealed class RentSystem : ISimulationSystem
{
    public SimulationSystemId Id { get; } = new("rent");

    public void Tick(in SimulationTickContext context) => context.State.RealEstateMarket?.ProcessDay(
        context.State, context.ScheduledInstant.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds);
}
