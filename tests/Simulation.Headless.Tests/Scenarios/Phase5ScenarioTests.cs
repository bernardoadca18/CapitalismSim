using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Headless.Scenarios;
using Xunit;

namespace CapitalismSim.Simulation.Headless.Tests.Scenarios;

public class Phase5ScenarioTests
{
    [Fact]
    public void Occupancy_RejectsAnOccupiedDestinationAndMovesOnlyIntoVacantUnits()
    {
        var scenario = Phase3Scenario.CreateWithProperties(123456);
        var state = scenario.Engine.State;
        var properties = state.Properties;
        var occupied = properties.GetAllProperties().Where(property => !property.OccupantId.IsNone).ToArray();
        Assert.Equal(2, occupied.Length);
        var originalHome = occupied[0];
        var blocked = occupied[1];
        var vacant = Assert.Single(properties.GetAllProperties(), property => property.OccupantId.IsNone);

        Assert.Throws<InvalidOperationException>(() => properties.MoveIn(originalHome.OccupantId, blocked.Id, state.Population));
        Assert.Throws<InvalidOperationException>(() =>
            properties.MoveIn(new HouseholdId(new EntityId(long.MaxValue)), vacant.Id, state.Population));
        Assert.Equal(originalHome.Id, properties.GetResidence(originalHome.OccupantId));
        Assert.Equal(blocked.Id, properties.GetResidence(blocked.OccupantId));
        Assert.Equal(vacant, properties.GetProperty(vacant.Id));

        properties.MoveIn(originalHome.OccupantId, vacant.Id, state.Population);
        properties.MoveIn(originalHome.OccupantId, vacant.Id, state.Population);
        Assert.Equal(vacant.Id, properties.GetResidence(originalHome.OccupantId));
        Assert.Equal(vacant with { OccupantId = originalHome.OccupantId }, properties.GetProperty(vacant.Id));
        Assert.Equal(originalHome with { OccupantId = HouseholdId.None }, properties.GetProperty(originalHome.Id));
        Assert.Equal(2, properties.OccupiedCount);

        properties.Vacate(vacant.Id);
        Assert.True(properties.GetResidence(originalHome.OccupantId).IsNone);
        Assert.Equal(vacant, properties.GetProperty(vacant.Id));
        Assert.Equal(1, properties.OccupiedCount);
        Assert.True(scenario.GetSummary().IntegrityValid);
    }

    [Fact]
    public void TitleAssignment_ValidatesBeforeChangingTitleAndPreservesOccupancyAndBalances()
    {
        var scenario = Phase3Scenario.CreateWithProperties(123456);
        var state = scenario.Engine.State;
        var company = Assert.Single(state.Companies.GetAllCompanyIds());
        var property = Assert.Single(state.Properties.GetAllProperties(), property => property.OwnerId != company.EntityId);
        var household = state.Population.GetHousehold(property.OccupantId)!;
        var originalBalance = state.MoneyLedger.GetBalance(household.AccountId);
        var originalTreasury = state.MoneyLedger.GetBalance(state.Companies.GetCompany(company)!.TreasuryAccountId);
        long originalCursor = scenario.Engine.EntityIds.NextValue;

        Assert.Throws<InvalidOperationException>(() =>
            state.Properties.Register(scenario.Engine.EntityIds, "Invalid", household.Id.EntityId, state.Population, state.Companies));
        Assert.Throws<InvalidOperationException>(() =>
            state.Properties.AssignOwner(property.Id, household.AccountId.EntityId, state.Population, state.Companies));
        Assert.Equal(originalCursor, scenario.Engine.EntityIds.NextValue);
        Assert.Equal(property, state.Properties.GetProperty(property.Id));

        state.Properties.AssignOwner(property.Id, company.EntityId, state.Population, state.Companies);
        Assert.Equal(property with { OwnerId = company.EntityId }, state.Properties.GetProperty(property.Id));
        Assert.Equal(property.Id, state.Properties.GetResidence(property.OccupantId));
        Assert.Equal(originalBalance, state.MoneyLedger.GetBalance(household.AccountId));
        Assert.Equal(originalTreasury, state.MoneyLedger.GetBalance(state.Companies.GetCompany(company)!.TreasuryAccountId));
        Assert.True(scenario.GetSummary().IntegrityValid);
    }
}
