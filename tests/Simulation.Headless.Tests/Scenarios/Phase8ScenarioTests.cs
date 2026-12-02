using CapitalismSim.Simulation.Headless.Scenarios;
using Xunit;

namespace CapitalismSim.Simulation.Headless.Tests.Scenarios;

public class Phase8ScenarioTests
{
    [Fact]
    public void EmployerLiquidityShock_ReducesPurchasesAndWorsensRentAndLoanArrears()
    {
        var control = Phase8Scenario.Create(123456, StressProfile.Local);
        var shocked = Phase8Scenario.Create(123456, StressProfile.Local);
        control.AdvanceByDays(29, applyLiquidityShock: false);
        shocked.AdvanceByDays(29);
        Assert.Equal(control.Engine.State.MoneyLedger.GetTotalBalance(), shocked.Engine.State.MoneyLedger.GetTotalBalance());

        control.AdvanceByDays(1, applyLiquidityShock: false);
        shocked.AdvanceByDays(1);
        var controlSummary = control.GetSummary();
        var stressedSummary = shocked.GetSummary();
        var baseline = control.Engine.State;
        var stressed = shocked.Engine.State;
        Assert.True(controlSummary.IntegrityValid);
        Assert.True(stressedSummary.IntegrityValid);
        Assert.True(stressedSummary.TotalUnpaidWages > controlSummary.TotalUnpaidWages);
        Assert.True(stressed.RealEstateMarket!.GetLeases().Sum(lease => lease.Arrears.MinorUnits)
            > baseline.RealEstateMarket!.GetLeases().Sum(lease => lease.Arrears.MinorUnits));
        Assert.True(stressed.Banking!.GetLoans().Sum(loan => loan.Arrears.MinorUnits)
            > baseline.Banking!.GetLoans().Sum(loan => loan.Arrears.MinorUnits));
        Assert.True(stressed.BasicEconomy!.UnitsSold < baseline.BasicEconomy!.UnitsSold);
        Assert.True(stressed.BasicEconomy.Revenue < baseline.BasicEconomy.Revenue);
    }

    [Fact]
    public void Rotation_UsesNormalEmploymentCommandsAndKeepsHistoricalContracts()
    {
        var scenario = Phase8Scenario.Create(123456, StressProfile.Local);
        scenario.AdvanceByDays(30);
        long nextId = scenario.Engine.EntityIds.NextValue;
        scenario.AdvanceByDays(1);

        var summary = scenario.GetSummary();
        Assert.Equal(12, summary.ActiveContracts);
        Assert.Equal(2, summary.TerminatedContracts);
        Assert.Equal(nextId + 2, scenario.Engine.EntityIds.NextValue);
        Assert.True(summary.IntegrityValid);
    }

    [Fact]
    public void PopulationProfile_KeepsAggregatePopulationSeparateFromDetailedHouseholds()
    {
        var scenario = Phase8Scenario.Create(123456, StressProfile.Population);
        scenario.AdvanceByDays(31);
        var summary = scenario.GetSummary();
        Assert.Equal(256, summary.DetailedPersons);
        Assert.Equal(256, summary.TotalHouseholds);
        Assert.Equal(10240000, summary.AggregatePopulation);
        Assert.Equal(1024, scenario.Engine.State.Population.GetAllCohortIds().Count());
        Assert.Equal(256, summary.ActiveContracts);
        Assert.Equal(32, summary.TerminatedContracts);
        Assert.True(summary.IntegrityValid);
    }
}
