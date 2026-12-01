using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public class Phase4SaveLoadTests
{
    [Theory]
    [InlineData(29, 31)]
    [InlineData(360, 365)]
    public void Restore_PreservesMarketStateAndResumeFingerprint(int splitDay, int finalDay)
    {
        var continuous = Phase3Scenario.CreateWithBasicEconomy(123456);
        continuous.AdvanceByDays(finalDay);

        var split = Phase3Scenario.CreateWithBasicEconomy(123456);
        split.AdvanceByDays(splitDay);
        var snapshot = SimulationSnapshotWriter.Capture(split.Engine);

        var restored = Phase3Scenario.FromSnapshot(snapshot);
        Assert.Equal(SimulationSnapshotWriter.CurrentFormatVersion, snapshot.FormatVersion);
        Assert.Equal(snapshot.BasicEconomy, SimulationSnapshotWriter.Capture(restored.Engine).BasicEconomy);
        Assert.Equal(split.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);

        restored.AdvanceByDays(finalDay - splitDay);
        Assert.Equal(continuous.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        Assert.True(restored.GetSummary().IntegrityValid);
    }

    [Fact]
    public void Restore_RejectsSalesExceedingProductionAndAnUnknownSeller()
    {
        var scenario = Phase3Scenario.CreateWithBasicEconomy(123456);
        scenario.AdvanceByDays(1);
        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        var economy = Assert.IsType<BasicEconomySnapshotDto>(snapshot.BasicEconomy);

        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            BasicEconomy = economy with { UnitsSold = economy.UnitsProduced + 1 },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            BasicEconomy = economy with { SellerId = long.MaxValue },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with { BasicEconomy = null }));
    }
}
