using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Properties;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public sealed class ConstructionSaveLoadTests
{
    [Fact]
    public void PausedConstruction_RestoresTheParcelAndResumesWithANewCrewContract()
    {
        var scenario = OpenDeveloper();
        var engine = scenario.Engine;
        var state = engine.State;
        var construction = state.Construction!;
        var owner = construction.OwnerId;
        var lot = construction.FirstLotId;
        var market = state.RealEstateMarket!;
        var quote = new Money(10000, scenario.Currency);
        Assert.Equal(quote, market.Quote(state, quote));
        Assert.Equal(4, state.Properties.ResidentialCount);
        construction.BuyLot(engine, owner, lot);
        construction.BuyMaterials(engine, owner, 4);
        construction.StartSite(engine, owner, lot, ConstructionPlan.House);
        Assert.False(construction.HasCrew(state.Employment));
        Assert.Throws<InvalidOperationException>(() => market.ListForSale(state, lot, construction.CompanyId.EntityId, quote));
        Assert.Throws<InvalidOperationException>(() => state.Properties.AssignOwner(lot, owner.EntityId, state.Population, state.Companies));
        construction.HireCrew(engine, owner);
        scenario.AdvanceByDays(1);
        Assert.Equal(1, construction.Site!.Progress);
        Assert.Equal(2, construction.MaterialsUsed);
        var firstCrew = construction.Site.Crew;
        construction.ReleaseCrew(engine, owner);
        scenario.AdvanceByDays(1);
        Assert.Equal(1, construction.Site.Progress);

        var snapshot = SimulationSnapshotWriter.Capture(engine);
        Assert.Equal(14, snapshot.FormatVersion);
        var data = snapshot.Construction!;
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Construction = data with { Site = data.Site! with { Progress = 2 } },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Construction = data with { Materials = ConstructionState.TotalMaterials },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Construction = data with { Site = data.Site! with { PropertyId = -1 } },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with { FormatVersion = 13 }));

        var restored = Phase3Scenario.FromSnapshot(snapshot);
        var resumedEngine = restored.Engine;
        var resumedState = resumedEngine.State;
        var resumedConstruction = resumedState.Construction!;
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        Assert.Throws<InvalidOperationException>(() => resumedState.RealEstateMarket!.ListForSale(resumedState, lot, construction.CompanyId.EntityId, quote));
        Assert.False(resumedConstruction.HasCrew(resumedState.Employment));
        resumedConstruction.HireCrew(resumedEngine, owner);
        var secondCrew = resumedConstruction.Site!.Crew;
        Assert.NotEqual(firstCrew, secondCrew);
        restored.AdvanceByDays(1);

        var home = resumedState.Properties.GetProperty(lot)!;
        Assert.Equal(PropertyUse.Residential, home.Use);
        Assert.Equal(1, home.Improvements);
        Assert.Equal(5, resumedState.Properties.ResidentialCount);
        Assert.Equal(4, resumedConstruction.MaterialsUsed);
        Assert.Null(resumedConstruction.Site);
        Assert.Equal(3, resumedState.Employment.GetContract(secondCrew).EndDayIndex);

        resumedConstruction.RentHome(resumedEngine, owner, lot);
        Assert.False(resumedState.Properties.GetProperty(lot)!.OccupantId.IsNone);
        Assert.Throws<InvalidOperationException>(() => resumedConstruction.StartSite(resumedEngine, owner, lot, ConstructionPlan.Renovation));
        Assert.True(resumedState.MoneyLedger.VerifySupplyAccounting());
    }

    [Fact]
    public void MissingPayrollPreventsProgressAndUnfundedPurchasesLeaveStockUnchanged()
    {
        var scenario = OpenDeveloper();
        var engine = scenario.Engine;
        var state = engine.State;
        var construction = state.Construction!;
        var lot = construction.FirstLotId;
        var owner = construction.OwnerId;
        var ledger = state.MoneyLedger;
        var buyer = state.Companies.GetCompany(construction.CompanyId)!.TreasuryAccountId;
        var supplier = state.Companies.GetCompany(construction.SupplierId)!.TreasuryAccountId;
        var initialSupplierFunds = ledger.GetBalance(supplier);

        var start = scenario.GetSummary().CanonicalFingerprint;
        Assert.Throws<InvalidOperationException>(() => construction.BuyMaterials(engine, owner, construction.SupplierStock + 1));
        Assert.Equal(start, scenario.GetSummary().CanonicalFingerprint);
        construction.BuyMaterials(engine, owner, 2);
        Assert.Equal(4000, (ledger.GetBalance(supplier) - initialSupplierFunds).MinorUnits);
        construction.BuyLot(engine, owner, lot);
        construction.StartSite(engine, owner, lot, ConstructionPlan.House);
        construction.HireCrew(engine, owner);
        ledger.ExternalDebit(buyer, ledger.GetBalance(buyer), MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(1);
        Assert.Equal(0, construction.Site!.Progress);
        Assert.Equal(2, construction.Materials);
        Assert.Equal(ConstructionState.DailyWage, state.Employment.GetPayrollState(construction.Site.Crew)!.AccruedUnpaidWagesMinorUnits);

        construction.Invest(engine, owner);
        scenario.AdvanceByDays(1);
        Assert.Equal(1, construction.Site.Progress);
        Assert.Equal(0, construction.Materials);
        Assert.Equal(0, state.Employment.GetPayrollState(construction.Site.Crew)!.AccruedUnpaidWagesMinorUnits);
        Assert.True(ledger.VerifySupplyAccounting());
    }

    private static Phase3Scenario OpenDeveloper()
    {
        var scenario = Phase3Scenario.CreateWithConstruction(123456);
        var engine = scenario.Engine;
        var state = engine.State;
        var construction = state.Construction!;
        var wallet = state.Population.GetPerson(construction.OwnerId).PersonalAccountId;
        state.MoneyLedger.ExternalCredit(wallet, new Money(50000, scenario.Currency), MoneyFlowReason.TestFixture);
        construction.Found(engine, construction.OwnerId, "Horizonte");
        return scenario;
    }
}
