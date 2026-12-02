using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Finance;
using CapitalismSim.Simulation.Headless.Scenarios;
using Xunit;

namespace CapitalismSim.Simulation.Headless.Tests.Scenarios;

public class Phase7ScenarioTests
{
    [Fact]
    public void Savings_TransfersBetweenCustomerAccountsAndLeavesBankTreasuryUnchanged()
    {
        var scenario = Phase3Scenario.CreateWithBanking(123456);
        var state = scenario.Engine.State;
        var bank = state.Banking!;
        var savings = Assert.Single(bank.GetSavingsAccounts());
        var customer = state.Population.GetPerson(new PersonId(savings.OwnerId)).PersonalAccountId;
        var treasury = state.Companies.GetCompany(bank.BankId)!.TreasuryAccountId;
        var ledger = state.MoneyLedger;
        var treasuryBalance = ledger.GetBalance(treasury);
        var startingSavings = ledger.GetBalance(savings.AccountId);
        var balance = ledger.GetBalance(customer);
        var supply = ledger.GetTotalBalance();
        var amount = new Money(10000, ledger.Currency);

        bank.Deposit(state, savings.OwnerId, amount);
        Assert.Equal(balance - amount, ledger.GetBalance(customer));
        Assert.Equal(startingSavings + amount, ledger.GetBalance(savings.AccountId));
        Assert.Throws<InvalidOperationException>(() => bank.Withdraw(state, savings.OwnerId, startingSavings + amount * 2));
        bank.Withdraw(state, savings.OwnerId, amount);
        Assert.Equal(balance, ledger.GetBalance(customer));
        Assert.Equal(startingSavings, ledger.GetBalance(savings.AccountId));
        Assert.Equal(treasuryBalance, ledger.GetBalance(treasury));
        Assert.Equal(supply, ledger.GetTotalBalance());
    }

    [Fact]
    public void Mortgage_BillsInterestAndPrincipalAndReleasesTitleAfterTheLastPayment()
    {
        var scenario = Phase3Scenario.CreateWithBanking(123456);
        var state = scenario.Engine.State;
        var bank = state.Banking!;
        var market = state.RealEstateMarket!;
        var loan = Assert.Single(bank.GetLoans(), loan => !loan.CollateralId.IsNone);
        var property = state.Properties.GetProperty(loan.CollateralId)!;
        Assert.Equal(loan.BorrowerId, property.OwnerId);
        Assert.False(property.OccupantId.IsNone);
        Assert.True(state.Properties.IsPledged(property.Id));
        Assert.Equal(2, market.SalesCount);
        Assert.Equal(15750, loan.TotalInterest.MinorUnits);
        Assert.Throws<InvalidOperationException>(() => state.Properties.AssignOwner(
            property.Id, bank.BankId.EntityId, state.Population, state.Companies));

        scenario.AdvanceByDays(30);
        var first = bank.GetLoan(loan.Id)!;
        Assert.Equal(27563, first.Paid.MinorUnits);
        Assert.Equal(303187, first.PrincipalOutstanding.MinorUnits);
        Assert.True(first.InterestOutstanding.IsZero);
        Assert.True(first.Arrears.IsZero);
        Assert.True(state.Properties.IsPledged(property.Id));

        scenario.AdvanceByDays(330);
        Assert.True(bank.GetLoan(loan.Id)!.RemainingBalance.IsZero);
        Assert.False(state.Properties.IsPledged(property.Id));
        Assert.Equal(loan.BorrowerId, state.Properties.GetProperty(property.Id)!.OwnerId);
        Assert.Equal(property.Id, state.Properties.GetResidence(property.OccupantId));
        Assert.True(scenario.GetSummary().IntegrityValid);
    }

    [Fact]
    public void Mortgage_WithNoBankCash_PreservesListingLedgerAndEntityCursor()
    {
        var scenario = Phase3Scenario.CreateWithBanking(123456);
        var engine = scenario.Engine;
        var state = engine.State;
        var bank = state.Banking!;
        var market = state.RealEstateMarket!;
        var oldMortgage = Assert.Single(bank.GetLoans(), loan => !loan.CollateralId.IsNone);
        var property = Assert.Single(state.Properties.GetAllProperties(), property => property.Name == "Maple Flat");
        var ledger = state.MoneyLedger;
        var treasury = state.Companies.GetCompany(bank.BankId)!.TreasuryAccountId;
        ledger.ExternalDebit(treasury, ledger.GetBalance(treasury), MoneyFlowReason.TestFixture);
        market.ListForSale(state, property.Id, property.OwnerId, new Money(10000, ledger.Currency));
        var savings = Assert.Single(bank.GetSavingsAccounts());
        var savingsBalance = ledger.GetBalance(savings.AccountId);
        long cursor = engine.EntityIds.NextValue;

        Assert.Throws<InvalidOperationException>(() =>
            bank.FinancePurchase(engine, oldMortgage.BorrowerId, property.Id, new LoanTerms(500, 30, 12)));
        Assert.Equal(cursor, engine.EntityIds.NextValue);
        Assert.Equal(property, state.Properties.GetProperty(property.Id));
        Assert.False(state.Properties.IsPledged(property.Id));
        Assert.Equal(property.Id, Assert.Single(market.GetListings()).PropertyId);
        Assert.Equal(savingsBalance, ledger.GetBalance(savings.AccountId));
        Assert.Equal(2, bank.GetLoans().Count());
    }

    [Fact]
    public void LoanPayment_RecordsTheShortfallAndUsesLaterCashToReduceArrears()
    {
        var scenario = Phase3Scenario.CreateWithBanking(123456);
        var state = scenario.Engine.State;
        var bank = state.Banking!;
        var mortgage = Assert.Single(bank.GetLoans(), loan => !loan.CollateralId.IsNone);
        var borrower = state.Population.GetPerson(new PersonId(mortgage.BorrowerId));
        var employment = Assert.Single(state.Employment.GetActiveContractsForPerson(borrower.Id));
        state.Employment.TerminateContract(employment.Id, 0);
        var ledger = state.MoneyLedger;
        var personal = borrower.PersonalAccountId;
        ledger.ExternalDebit(personal, ledger.GetBalance(personal), MoneyFlowReason.TestFixture);

        scenario.AdvanceByDays(29);
        ledger.ExternalCredit(personal, new Money(1000, ledger.Currency), MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(1);
        var missed = bank.GetLoan(mortgage.Id)!;
        Assert.Equal(1000, missed.Paid.MinorUnits);
        Assert.Equal(26563, missed.Arrears.MinorUnits);
        Assert.Equal(0, ledger.GetBalance(personal).MinorUnits);
        Assert.True(state.Properties.IsPledged(mortgage.CollateralId));

        ledger.ExternalCredit(personal, new Money(5000, ledger.Currency), MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(1);
        Assert.Equal(21563, bank.GetLoan(mortgage.Id)!.Arrears.MinorUnits);
        Assert.Equal(50000, ledger.GetBalance(Assert.Single(bank.GetSavingsAccounts()).AccountId).MinorUnits);
        Assert.True(scenario.GetSummary().IntegrityValid);
    }
}
