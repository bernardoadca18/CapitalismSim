using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public sealed class FirstShiftSaveLoadTests
{
    [Fact]
    public void Restore_ConsumesPurchasedGoodsWithoutBuyingThemAgain()
    {
        var scenario = Phase3Scenario.CreateFirstShift(123456);
        var engine = scenario.Engine;
        var state = engine.State;
        var provisions = state.Provisions!;
        var householdId = Assert.Single(provisions.GetBalances()).HouseholdId;
        var worker = state.Population.GetPerson(Assert.Single(state.Population.GetHousehold(householdId)!.Members));
        var ledger = state.MoneyLedger;
        var market = state.BasicEconomy!;
        var seller = state.Companies.GetCompany(market.SellerId);
        Assert.NotNull(seller);
        string initialFingerprint = scenario.GetSummary().CanonicalFingerprint;

        Assert.False(provisions.TryPurchase(state, worker.Id));
        Assert.Equal(initialFingerprint, scenario.GetSummary().CanonicalFingerprint);

        var position = Assert.Single(state.Companies.GetAllPositionIds().Select(state.Companies.GetPosition),
            candidate => candidate.Compensation.PayIntervalDays == 1);
        engine.Commands.Dispatch(new HirePersonCommand
        {
            PersonId = worker.Id,
            JobPositionId = position.Id,
            StartDayIndex = 0,
        });
        scenario.AdvanceByDays(1);
        var contract = Assert.Single(state.Employment.GetActiveContractsForPerson(worker.Id));
        engine.Commands.Dispatch(new TerminateEmploymentCommand { ContractId = contract.Id, EndDayIndex = 1 });

        var wallet = ledger.GetBalance(worker.PersonalAccountId);
        var treasury = ledger.GetBalance(seller.TreasuryAccountId);
        var price = market.UnitPrice;
        var stock = market.AvailableStock;
        Assert.True(provisions.TryPurchase(state, worker.Id));
        Assert.Equal(wallet - price, ledger.GetBalance(worker.PersonalAccountId));
        Assert.Equal(treasury + price, ledger.GetBalance(seller.TreasuryAccountId));
        Assert.Equal(stock - 1, market.AvailableStock);

        var snapshot = SimulationSnapshotWriter.Capture(engine);
        Assert.Equal(11, snapshot.FormatVersion);
        var restored = Phase3Scenario.FromSnapshot(snapshot);
        Assert.Equal(1, restored.Engine.State.Provisions!.GetBalance(householdId)!.Available);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);

        restored.AdvanceByDays(1);
        scenario.AdvanceByDays(1);
        var consumed = restored.Engine.State.Provisions.GetBalance(householdId)!;
        Assert.Equal(0, consumed.Available);
        Assert.Equal(1, consumed.Consumed);
        Assert.Equal(market.UnitsSold, restored.Engine.State.BasicEconomy!.UnitsSold);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        Assert.True(restored.Engine.State.MoneyLedger.VerifySupplyAccounting());
    }

    [Fact]
    public void Restore_RejectsProvisionsWithoutAMatchingSaleOrHousehold()
    {
        var snapshot = SimulationSnapshotWriter.Capture(Phase3Scenario.CreateFirstShift(123456).Engine);
        var balance = Assert.Single(snapshot.Provisions!);

        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Provisions = [balance with { Purchased = 1 }],
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Provisions = [balance with { Consumed = 1 }],
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Provisions = [balance with { HouseholdId = long.MaxValue }],
        }));
    }
}
