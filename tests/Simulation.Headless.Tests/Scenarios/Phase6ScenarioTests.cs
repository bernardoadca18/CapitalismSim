using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Headless.Scenarios;
using Xunit;

namespace CapitalismSim.Simulation.Headless.Tests.Scenarios;

public class Phase6ScenarioTests
{
    [Fact]
    public void Buy_ChangesTitleAndBothBalancesOnlyAfterValidPayment()
    {
        var scenario = Phase3Scenario.CreateWithRealEstateMarket(123456);
        var state = scenario.Engine.State;
        var market = state.RealEstateMarket!;
        var listing = Assert.Single(market.GetListings());
        var listedProperty = state.Properties.GetProperty(listing.PropertyId)!;
        var lease = Assert.Single(market.GetLeases());
        var buyerId = Assert.Single(state.Population.GetHousehold(lease.HouseholdId)!.Members);
        var buyer = state.Population.GetPerson(buyerId).PersonalAccountId;
        var seller = state.Companies.GetCompany(new CompanyId(listedProperty.OwnerId))!.TreasuryAccountId;
        var ledger = state.MoneyLedger;
        var sellerBalance = ledger.GetBalance(seller);

        Assert.Throws<InvalidOperationException>(() => market.Buy(state, listedProperty.Id, buyerId.EntityId));
        Assert.Equal(listing, Assert.Single(market.GetListings()));
        Assert.Equal(listedProperty, state.Properties.GetProperty(listedProperty.Id));
        Assert.Equal(sellerBalance, ledger.GetBalance(seller));
        Assert.Equal(0, ledger.GetBalance(buyer).MinorUnits);

        ledger.ExternalCredit(buyer, listing.Price, MoneyFlowReason.TestFixture);
        var supply = ledger.GetTotalBalance();
        market.Buy(state, listedProperty.Id, buyerId.EntityId);

        Assert.Empty(market.GetListings());
        Assert.Equal(2, market.SalesCount);
        Assert.Equal(listedProperty with { OwnerId = buyerId.EntityId }, state.Properties.GetProperty(listedProperty.Id));
        Assert.Equal(sellerBalance + listing.Price, ledger.GetBalance(seller));
        Assert.Equal(0, ledger.GetBalance(buyer).MinorUnits);
        Assert.Equal(supply, ledger.GetTotalBalance());
        Assert.Throws<InvalidOperationException>(() => market.Buy(state, listedProperty.Id, buyerId.EntityId));
    }

    [Fact]
    public void Occupancy_IsProtectedByTheLeaseAndReplacesTheHousingDebit()
    {
        var scenario = Phase3Scenario.CreateWithRealEstateMarket(123456);
        var state = scenario.Engine.State;
        var market = state.RealEstateMarket!;
        var lease = Assert.Single(market.GetLeases());
        var listedUnit = Assert.Single(market.GetListings()).PropertyId;

        Assert.Throws<InvalidOperationException>(() => state.Properties.Vacate(lease.PropertyId));
        Assert.Throws<InvalidOperationException>(() => state.Properties.MoveIn(lease.HouseholdId, listedUnit, state.Population));
        Assert.Throws<InvalidOperationException>(() =>
            state.Properties.AssignOwner(lease.PropertyId, lease.LandlordId, state.Population, state.Companies));
        scenario.AdvanceByDays(1);
        Assert.Equal(1000, state.MoneyLedger.TotalExternalDebits.MinorUnits); // Utilities only.
        Assert.Equal(0, state.Population.GetHouseholdNeedsState(lease.HouseholdId)!.CumulativeShortfall.MinorUnits);
        Assert.Equal(0, market.GetLease(lease.Id)!.Paid.MinorUnits);

        scenario.AdvanceByDays(28);
        var tenant = state.Population.GetHousehold(lease.HouseholdId)!;
        var ledger = state.MoneyLedger;
        ledger.ExternalDebit(tenant.AccountId, ledger.GetBalance(tenant.AccountId), MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(1);
        var paid = market.GetLease(lease.Id)!;
        Assert.Equal(lease.Rent, paid.Paid);
        Assert.True(paid.Arrears.IsZero);
        Assert.Equal(60, paid.NextDueDay);
        Assert.Equal(lease.PropertyId, state.Properties.GetResidence(lease.HouseholdId));
    }

    [Fact]
    public void Rent_AcceptsPartialPaymentAndRetainsTheDebtAfterExpiry()
    {
        var scenario = Phase3Scenario.CreateWithRealEstateMarket(123456);
        var state = scenario.Engine.State;
        var market = state.RealEstateMarket!;
        var lease = Assert.Single(market.GetLeases());
        var tenant = state.Population.GetHousehold(lease.HouseholdId)!;
        var personId = Assert.Single(tenant.Members);
        var employment = Assert.Single(state.Employment.GetActiveContractsForPerson(personId));
        state.Employment.TerminateContract(employment.Id, 0);
        scenario.AdvanceByDays(29);

        var ledger = state.MoneyLedger;
        ledger.ExternalDebit(tenant.AccountId, ledger.GetBalance(tenant.AccountId), MoneyFlowReason.TestFixture);
        var partial = new Money(1000, ledger.Currency);
        ledger.ExternalCredit(tenant.AccountId, partial, MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(1);
        var afterPayment = market.GetLease(lease.Id)!;
        Assert.Equal(partial, afterPayment.Paid);
        Assert.Equal(lease.Rent - partial, afterPayment.Arrears);
        Assert.Equal(lease.PropertyId, state.Properties.GetResidence(lease.HouseholdId));

        scenario.AdvanceByDays(330);
        var expired = market.GetLease(lease.Id)!;
        Assert.False(expired.IsActive);
        Assert.Equal(lease.Rent * 12 - partial, expired.Arrears);
        Assert.True(state.Properties.GetResidence(lease.HouseholdId).IsNone);
        Assert.True(state.Properties.GetProperty(lease.PropertyId)!.OccupantId.IsNone);

        var company = state.Companies.GetCompany(new CompanyId(lease.LandlordId))!;
        var beforeRepayment = ledger.GetBalance(company.TreasuryAccountId);
        var economy = state.BasicEconomy!;
        var beforeSales = economy.Revenue;
        ledger.ExternalCredit(tenant.AccountId, expired.Arrears, MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(1);
        Assert.Equal(lease.Rent * 12, market.GetLease(lease.Id)!.Paid);
        Assert.True(market.GetLease(lease.Id)!.Arrears.IsZero);
        var sameDaySales = economy.Revenue - beforeSales;
        Assert.Equal(beforeRepayment + expired.Arrears + sameDaySales, ledger.GetBalance(company.TreasuryAccountId));
        Assert.True(scenario.GetSummary().IntegrityValid);
    }
}
