using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public class Phase6SaveLoadTests
{
    [Theory]
    [InlineData(29)]
    [InlineData(359)]
    [InlineData(360)]
    public void Restore_PreservesTheRentScheduleOccupancyAndOffers(int splitDay)
    {
        var continuous = Phase3Scenario.CreateWithRealEstateMarket(123456);
        continuous.AdvanceByDays(365);
        var split = Phase3Scenario.CreateWithRealEstateMarket(123456);
        split.AdvanceByDays(splitDay);
        var snapshot = SimulationSnapshotWriter.Capture(split.Engine);

        var restored = Phase3Scenario.FromSnapshot(snapshot);
        Assert.Equal(9, snapshot.FormatVersion);
        Assert.Equal(split.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        var market = restored.Engine.State.RealEstateMarket!;
        var listing = Assert.Single(market.GetListings());
        Assert.Throws<InvalidOperationException>(() => restored.Engine.State.Properties.Vacate(listing.PropertyId));
        Assert.Equal(splitDay < 360, Assert.Single(market.GetLeases()).IsActive);
        restored.AdvanceByDays(365 - splitDay);
        Assert.Equal(continuous.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        Assert.True(restored.GetSummary().IntegrityValid);
    }

    [Fact]
    public void Restore_ResumesWithUnpaidRentAndAnOccupiedUnit()
    {
        var scenario = Phase3Scenario.CreateWithRealEstateMarket(123456);
        var state = scenario.Engine.State;
        var lease = Assert.Single(state.RealEstateMarket!.GetLeases());
        var tenant = state.Population.GetHousehold(lease.HouseholdId)!;
        var worker = Assert.Single(tenant.Members);
        var contract = Assert.Single(state.Employment.GetActiveContractsForPerson(worker));
        state.Employment.TerminateContract(contract.Id, 0);
        var ledger = state.MoneyLedger;
        ledger.ExternalDebit(tenant.AccountId, ledger.GetBalance(tenant.AccountId), MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(30);

        var restored = Phase3Scenario.FromSnapshot(SimulationSnapshotWriter.Capture(scenario.Engine));
        var restoredState = restored.Engine.State;
        Assert.Equal(lease.Rent, restoredState.RealEstateMarket!.GetLease(lease.Id)!.Arrears);
        Assert.Equal(lease.PropertyId, restoredState.Properties.GetResidence(lease.HouseholdId));
        Assert.Throws<InvalidOperationException>(() => restoredState.Properties.Vacate(lease.PropertyId));

        restored.AdvanceByDays(30);
        scenario.AdvanceByDays(30);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        Assert.Equal(lease.Rent * 2, restoredState.RealEstateMarket.GetLease(lease.Id)!.Arrears);
    }

    [Fact]
    public void Restore_RejectsInconsistentRentDatesPaymentsAndOccupancy()
    {
        var scenario = Phase3Scenario.CreateWithRealEstateMarket(123456);
        scenario.AdvanceByDays(30);
        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        var market = snapshot.RealEstateMarket!;
        var lease = Assert.Single(market.Leases);

        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            RealEstateMarket = market with { Leases = [lease with { NextDueDay = 30 }] },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            RealEstateMarket = market with { Leases = [lease with { ArrearsMinorUnits = 1 }] },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Properties = snapshot.Properties!.Select(property => property.PropertyId == lease.PropertyId
                ? property with { OccupantHouseholdId = 0 }
                : property).ToArray(),
        }));
    }
}
