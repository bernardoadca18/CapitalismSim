using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Headless.Scenarios;
using Xunit;

namespace CapitalismSim.Simulation.Headless.Tests.Scenarios;

public class Phase4ScenarioTests
{
    [Fact]
    public void DailySales_ConsumeStockAndFundTheProducerWithoutDestroyingSaleProceeds()
    {
        var scenario = Phase3Scenario.CreateWithBasicEconomy(123456);
        var state = scenario.Engine.State;
        var economy = Assert.IsType<BasicEconomyState>(state.BasicEconomy);
        var initial = scenario.GetSummary();

        scenario.AdvanceByDays(1);

        var summary = scenario.GetSummary();
        Assert.Equal(718, economy.RemainingInputs);
        Assert.Equal(2, economy.UnitsSold);
        Assert.Equal(0, economy.AvailableStock);
        Assert.Equal(0, economy.UnmetDemand);
        Assert.Equal(5000, economy.Revenue.MinorUnits);
        Assert.Equal(initial.TotalCompanyTreasury + economy.Revenue, summary.TotalCompanyTreasury);
        Assert.Equal(initial.TotalExternalCredits, summary.TotalExternalCredits);
        Assert.Equal(9000, summary.TotalExternalDebits.MinorUnits); // Two households' housing and utilities.
        Assert.True(summary.IntegrityValid);
    }

    [Fact]
    public void Scarcity_ServesLowerHouseholdIdFirstAndRaisesNextDayPrice()
    {
        var scenario = Phase3Scenario.CreateWithBasicEconomy(123456, dailyProductionLimit: 1);
        var state = scenario.Engine.State;
        var households = state.Population.GetAllHouseholdIds().OrderBy(id => id.EntityId.Value).ToArray();

        scenario.AdvanceByDays(1);

        var economy = Assert.IsType<BasicEconomyState>(state.BasicEconomy);
        Assert.Equal(1, economy.UnitsSold);
        Assert.Equal(1, economy.UnmetDemand);
        Assert.Equal(2750, economy.UnitPrice.MinorUnits);
        Assert.Equal(0, state.Population.GetHouseholdNeedsState(households[0])!.CumulativeShortfall.MinorUnits);
        Assert.Equal(2500, state.Population.GetHouseholdNeedsState(households[1])!.CumulativeShortfall.MinorUnits);
        Assert.True(scenario.GetSummary().IntegrityValid);
    }

    [Fact]
    public void InsufficientFunds_LeavesUnsoldStockAndStartsNextDayAtLowerPriceWhenSupplyExceedsDemand()
    {
        var scenario = Phase3Scenario.CreateWithBasicEconomy(123456, dailyProductionLimit: 3);
        var state = scenario.Engine.State;
        var householdId = state.Population.GetAllHouseholdIds().MinBy(id => id.EntityId.Value);
        var account = state.Population.GetHousehold(householdId)!.AccountId;
        var ledger = state.MoneyLedger;
        ledger.ExternalDebit(account, ledger.GetBalance(account), MoneyFlowReason.TestFixture);

        scenario.AdvanceByDays(1);

        var economy = Assert.IsType<BasicEconomyState>(state.BasicEconomy);
        Assert.Equal(0, ledger.GetBalance(account).MinorUnits);
        Assert.Equal(1, economy.UnitsSold);
        Assert.Equal(1, economy.UnmetDemand);
        Assert.Equal(2, economy.AvailableStock);
        Assert.Equal(2500, economy.Revenue.MinorUnits);
        Assert.Equal(2250, economy.UnitPrice.MinorUnits);
        Assert.True(scenario.GetSummary().IntegrityValid);
    }

    [Fact]
    public void Payday_TopsUpSharedAccountsFromWagesAndCoversTheDaysNeeds()
    {
        var scenario = Phase3Scenario.CreateWithBasicEconomy(123456);
        scenario.AdvanceByDays(29);
        var state = scenario.Engine.State;
        var ledger = state.MoneyLedger;
        foreach (var householdId in state.Population.GetAllHouseholdIds())
        {
            var account = state.Population.GetHousehold(householdId)!.AccountId;
            ledger.ExternalDebit(account, ledger.GetBalance(account), MoneyFlowReason.TestFixture);
        }

        var before = scenario.GetSummary();
        scenario.AdvanceByDays(1);
        var after = scenario.GetSummary();

        Assert.Equal(before.TotalExternalCredits, after.TotalExternalCredits);
        Assert.Equal(0, after.TotalHouseholdSharedBalance.MinorUnits);
        Assert.Equal(836000, after.TotalPersonalBalance.MinorUnits); // 850000 in wages minus 14000 in contributions.
        Assert.Equal(60, state.BasicEconomy!.UnitsSold);
        Assert.Equal(0, state.BasicEconomy.UnmetDemand);
        Assert.True(after.IntegrityValid);
    }

    [Fact]
    public void NoActiveWorker_LeavesInputsUntouched()
    {
        var scenario = Phase3Scenario.CreateWithBasicEconomy(123456);
        var state = scenario.Engine.State;
        foreach (var contractId in state.Employment.GetAllContractIds().ToArray())
        {
            state.Employment.TerminateContract(contractId, 0);
        }

        scenario.AdvanceByDays(1);

        var economy = Assert.IsType<BasicEconomyState>(state.BasicEconomy);
        Assert.Equal(economy.InitialInputs, economy.RemainingInputs);
        Assert.Equal(0, economy.UnitsSold);
        Assert.Equal(2, economy.UnmetDemand);
    }

    [Fact]
    public void FullYear_UsesSalesToCoverPayrollAndRecordsShortageWhenInputsRunOut()
    {
        var scenario = Phase3Scenario.CreateWithBasicEconomy(123456);
        var before = scenario.GetSummary();
        scenario.AdvanceByDays(365);
        var after = scenario.GetSummary();
        var economy = scenario.Engine.State.BasicEconomy!;

        Assert.Equal(720, economy.UnitsSold);
        Assert.Equal(10, economy.UnmetDemand);
        Assert.Equal(0, economy.AvailableStock);
        Assert.Equal(0, economy.RemainingInputs);
        Assert.Equal(0, after.TotalUnpaidWages.MinorUnits);
        Assert.True(economy.Revenue > after.TotalCompanyTreasury);
        Assert.Equal(before.TotalExternalCredits, after.TotalExternalCredits);
        Assert.True(after.IntegrityValid);
    }
}
