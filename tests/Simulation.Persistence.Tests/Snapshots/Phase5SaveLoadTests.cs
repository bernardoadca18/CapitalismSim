using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public class Phase5SaveLoadTests
{
    [Fact]
    public void Restore_KeepsPropertyIdentityTitleAndOccupancyAfterChanges()
    {
        var scenario = Phase3Scenario.CreateWithProperties(123456);
        scenario.AdvanceByDays(173);
        var engine = scenario.Engine;
        var state = engine.State;
        var company = Assert.Single(state.Companies.GetAllCompanyIds());
        var properties = state.Properties;
        var home = Assert.Single(properties.GetAllProperties(), property => property.OwnerId != company.EntityId);
        var vacant = Assert.Single(properties.GetAllProperties(), property => property.OccupantId.IsNone);
        properties.AssignOwner(home.Id, company.EntityId, state.Population, state.Companies);
        properties.MoveIn(home.OccupantId, vacant.Id, state.Population);
        var snapshot = SimulationSnapshotWriter.Capture(engine);

        var restored = Phase3Scenario.FromSnapshot(snapshot);
        var restoredProperties = restored.Engine.State.Properties;
        Assert.Equal(8, snapshot.FormatVersion);
        Assert.Equal(engine.EntityIds.NextValue, restored.Engine.EntityIds.NextValue);
        Assert.Equal(home with { OwnerId = company.EntityId, OccupantId = default }, restoredProperties.GetProperty(home.Id));
        Assert.Equal(vacant with { OccupantId = home.OccupantId }, restoredProperties.GetProperty(vacant.Id));
        Assert.Equal(vacant.Id, restoredProperties.GetResidence(home.OccupantId));
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);

        scenario.AdvanceByDays(192);
        restored.AdvanceByDays(192);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        Assert.True(restored.GetSummary().IntegrityValid);
    }

    [Fact]
    public void Restore_RejectsInvalidReferencesDuplicateOccupancyAndIdCollisions()
    {
        var scenario = Phase3Scenario.CreateWithProperties(123456);
        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        var properties = snapshot.Properties!;
        var first = properties[0];
        var second = properties[1];
        var third = properties[2];
        long personId = snapshot.Population!.Individuals[0].PersonId;

        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Properties = [first with { OwnerId = long.MaxValue }, second, third],
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Properties = [first with { OccupantHouseholdId = long.MaxValue }, second, third],
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Properties = [first, second, third with { OccupantHouseholdId = first.OccupantHouseholdId }],
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Properties = [first with { PropertyId = personId }, second, third],
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Kernel = snapshot.Kernel with { NextEntityId = third.PropertyId },
        }));
    }
}
