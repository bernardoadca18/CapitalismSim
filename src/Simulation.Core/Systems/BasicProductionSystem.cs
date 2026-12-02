using CapitalismSim.Simulation.Core.Scheduling;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Systems;

/// <summary>Turns available inputs into stock when the producer has an active employee.</summary>
public sealed class BasicProductionSystem : ISimulationSystem
{
    public SimulationSystemId Id { get; } = new("basic-production");

    public void Tick(in SimulationTickContext context)
    {
        var economy = context.State.BasicEconomy;
        var professions = context.State.Professions;
        long day = context.ScheduledInstant.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;
        if (economy is not null && economy.RemainingInputs > 0
            && context.State.Employment.GetActiveContractsForCompany(economy.SellerId)
                .Any(contract => contract.StartDayIndex <= day && professions?.IsPlayableShift(contract) != true))
        {
            economy.Produce();
        }
    }
}
