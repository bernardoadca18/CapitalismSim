using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Scheduling;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Systems;

/// <summary>Registers the economic schedule and commands used by simulation hosts.</summary>
public static class EconomicRuntime
{
    public static (HouseholdNeedsSystem Needs, PayrollSystem Payroll) RegisterDailySystems(SimulationEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var state = engine.State;
        var daily = new SchedulingPolicy(SimulationInstant.Epoch, SimulationDuration.FromDays(1));
        var needs = new HouseholdNeedsSystem(state.MoneyLedger.Currency);
        var payroll = new PayrollSystem();
        if (state.BasicEconomy is null && state.RealEstateMarket is null && state.Banking is null && state.Media is null)
        {
            engine.Scheduler.Register(needs, daily);
            engine.Scheduler.Register(payroll, daily);
            return (needs, payroll);
        }

        engine.Scheduler.Register(payroll, daily);
        if (state.Media is not null)
        {
            engine.Scheduler.Register(new MediaProductionSystem(), daily);
        }

        if (state.Construction is not null)
        {
            engine.Scheduler.Register(new ConstructionSystem(), daily);
        }
        if (state.Banking is not null)
        {
            engine.Scheduler.Register(new DebtServiceSystem(), daily);
        }

        if (state.RealEstateMarket is not null)
        {
            engine.Scheduler.Register(new RentSystem(), daily);
        }

        if (state.BasicEconomy is not null)
        {
            engine.Scheduler.Register(new BasicProductionSystem(), daily);
        }

        engine.Scheduler.Register(needs, daily);
        return (needs, payroll);
    }

    public static void RegisterEmploymentCommands(SimulationEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var state = engine.State;
        engine.Commands.RegisterHandler(new HirePersonCommandHandler(
            state.Population, state.Companies, state.Employment, state.MoneyLedger, engine.EntityIds));
        engine.Commands.RegisterHandler(new TerminateEmploymentCommandHandler(state.Employment));
    }
}
