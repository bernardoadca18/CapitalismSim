using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public class Phase8SaveLoadTests
{
    [Theory]
    [InlineData(28)]
    [InlineData(29)]
    [InlineData(30)]
    [InlineData(31)]
    [InlineData(61)]
    public void Restore_AtStressBoundaries_AppliesExternalInputsExactlyOnce(int splitDay)
    {
        const int totalDays = 125;
        var continuous = Phase8Scenario.Create(123456, StressProfile.Local);
        continuous.AdvanceByDays(totalDays);
        var split = Phase8Scenario.Create(123456, StressProfile.Local);
        split.AdvanceByDays(splitDay);
        var snapshot = SimulationSnapshotWriter.Capture(split.Engine);

        var restored = Phase8Scenario.FromSnapshot(snapshot);
        Assert.Equal(10, snapshot.FormatVersion);
        Assert.Equal(split.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        restored.AdvanceByDays(totalDays - splitDay);

        var actual = restored.GetSummary();
        Assert.True(actual.IntegrityValid);
        Assert.Equal(8, actual.TerminatedContracts);
        Assert.Equal(continuous.GetSummary().CanonicalFingerprint, actual.CanonicalFingerprint);
    }
}
