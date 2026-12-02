using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public sealed class ProfessionSaveLoadTests
{
    [Fact]
    public void ReadyShift_PaysOnceAfterRestore_AndUnfinishedShiftDoesNotEarnArrears()
    {
        var scenario = Phase3Scenario.CreateWithProfessions(123456);
        var state = scenario.Engine.State;
        var work = state.Professions!;
        var contract = Hire(scenario, work.WarehouseId, 0);
        var wallet = state.Population.GetPerson(work.WorkerId).PersonalAccountId;
        long initialHeld = state.BasicEconomy!.UnitsAwaitingDelivery;

        Assert.Throws<InvalidOperationException>(() => work.Finish(state, contract));
        scenario.AdvanceByDays(1);
        Assert.True(state.MoneyLedger.GetBalance(wallet).IsZero);
        Assert.Equal(0, state.Employment.GetPayrollState(contract)!.AccruedUnpaidWagesMinorUnits);
        Assert.True(state.Employment.GetContract(contract).IsActive);

        work.Collect(state, contract);
        Assert.Equal(3, work.Finish(state, contract));
        Assert.Throws<InvalidOperationException>(() => work.Finish(state, contract));
        Assert.Equal(initialHeld + 3, state.BasicEconomy.UnitsAwaitingDelivery);
        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        Assert.Equal(12, snapshot.FormatVersion);
        var restored = Phase3Scenario.FromSnapshot(snapshot);

        scenario.AdvanceByDays(2);
        restored.AdvanceByDays(2);
        var restoredState = restored.Engine.State;
        Assert.Equal(2, restoredState.Employment.GetContract(contract).EndDayIndex);
        Assert.Null(restoredState.Professions!.GetProgress(restoredState.Employment));
        Assert.Equal(17000, restoredState.MoneyLedger.GetBalance(wallet).MinorUnits);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        Assert.True(restoredState.MoneyLedger.VerifySupplyAccounting());
    }

    [Fact]
    public void CourierCargo_RemainsReservedOnLoad_AndReturnsOnCancellation()
    {
        var scenario = Phase3Scenario.CreateWithProfessions(123456);
        var state = scenario.Engine.State;
        var work = state.Professions!;
        var contract = Hire(scenario, work.CourierId, 0);
        var economy = state.BasicEconomy!;
        Assert.Equal(0, economy.AvailableStock);
        work.Collect(state, contract);
        Assert.Equal(0, economy.AvailableStock);
        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        var section = snapshot.Professions!;
        var progress = section.Progress!;
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Professions = section with { Progress = progress with { CargoUnits = 4 } },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Professions = section with { UnitsAwaitingDelivery = economy.UnitsProduced + 1 },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Professions = section with { Progress = progress with { Stage = (int)WorkStage.CarryingInputs, CargoUnits = 0 } },
        }));

        var restored = Phase3Scenario.FromSnapshot(snapshot);
        var restoredState = restored.Engine.State;
        Assert.Equal(3, restoredState.Professions!.GetProgress(restoredState.Employment)!.CargoUnits);
        restored.Engine.Commands.Dispatch(new TerminateEmploymentCommand { ContractId = contract, EndDayIndex = 0 });
        Assert.Null(restoredState.Professions.GetProgress(restoredState.Employment));
        Assert.Equal(3, restoredState.BasicEconomy!.UnitsAwaitingDelivery);
        Assert.Equal(0, restoredState.BasicEconomy.AvailableStock);

        var next = Hire(restored, work.CourierId, 0);
        restoredState.Professions.Collect(restoredState, next);
        Assert.Equal(3, restoredState.Professions.Finish(restoredState, next));
        Assert.Equal(0, restoredState.BasicEconomy.UnitsAwaitingDelivery);
        Assert.Equal(3, restoredState.BasicEconomy.AvailableStock);
    }

    private static EmploymentContractId Hire(Phase3Scenario scenario, JobPositionId position, long startDay)
    {
        var engine = scenario.Engine;
        var worker = engine.State.Professions!.WorkerId;
        engine.Commands.Dispatch(new HirePersonCommand { PersonId = worker, JobPositionId = position, StartDayIndex = startDay });
        return Assert.Single(engine.State.Employment.GetActiveContractsForPerson(worker)).Id;
    }
}
