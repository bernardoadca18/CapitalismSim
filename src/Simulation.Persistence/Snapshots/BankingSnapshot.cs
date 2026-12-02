using System.Text.Json.Serialization;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Finance;
using CapitalismSim.Simulation.Core.Properties;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Persistence.Snapshots;

public sealed record BankingSnapshotDto
{
    public required long BankId { get; init; }
    public required IReadOnlyList<SavingsAccountSnapshotDto> Savings { get; init; }
    public required IReadOnlyList<LoanSnapshotDto> Loans { get; init; }
}

public sealed record SavingsAccountSnapshotDto(
    [property: JsonRequired] long OwnerId,
    [property: JsonRequired] long AccountId);

public sealed record LoanSnapshotDto(
    [property: JsonRequired] long Id,
    [property: JsonRequired] long BorrowerId,
    [property: JsonRequired] long CollateralId,
    [property: JsonRequired] long PrincipalMinorUnits,
    [property: JsonRequired] int InterestBasisPoints,
    [property: JsonRequired] long StartDay,
    [property: JsonRequired] int IntervalDays,
    [property: JsonRequired] int Installments,
    [property: JsonRequired] int BilledInstallments,
    [property: JsonRequired] long PaidMinorUnits);

internal static class BankingSnapshot
{
    internal static BankingSnapshotDto Capture(BankingState bank) => new()
    {
        BankId = bank.BankId.EntityId.Value,
        Savings = bank.GetSavingsAccounts().OrderBy(account => account.OwnerId.Value)
            .Select(account => new SavingsAccountSnapshotDto(account.OwnerId.Value, account.AccountId.EntityId.Value))
            .ToArray(),
        Loans = bank.GetLoans().OrderBy(loan => loan.Id.Value)
            .Select(loan => new LoanSnapshotDto(
                loan.Id.Value, loan.BorrowerId.Value, loan.CollateralId.EntityId.Value, loan.Principal.MinorUnits,
                loan.Terms.InterestBasisPoints, loan.StartDay, loan.Terms.IntervalDays, loan.Terms.Installments,
                loan.BilledInstallments, loan.Paid.MinorUnits))
            .ToArray(),
    };

    internal static BankingState? Read(
        SimulationSnapshotDto snapshot, PropertiesState properties, RealEstateMarketState? market)
    {
        if (snapshot.Banking is not { } data)
        {
            return null;
        }

        if (data.Savings is null || data.Loans is null || snapshot.MoneyLedger is null
            || snapshot.Companies is null || !snapshot.Companies.Companies.Any(company => company.CompanyId == data.BankId))
        {
            throw new SnapshotFormatException("Banking requires a valid bank company, ledger, and account and loan collections.");
        }

        var accounts = snapshot.MoneyLedger.Accounts.ToDictionary(account => account.AccountId);
        var settlementAccounts = snapshot.Companies.Companies.ToDictionary(company => company.CompanyId, company => company.TreasuryAccountId);
        if (snapshot.Population is { } population)
        {
            foreach (var person in population.Individuals.Where(person => person.PersonalAccountId != 0))
            {
                settlementAccounts.Add(person.PersonId, person.PersonalAccountId);
            }
        }

        var reservedAccounts = settlementAccounts.Values.ToHashSet();
        if (snapshot.Population is not null)
        {
            reservedAccounts.UnionWith(snapshot.Population.Households.Select(household => household.AccountId));
        }

        var bank = new BankingState(new CompanyId(new EntityId(data.BankId)));
        var depositors = new HashSet<long>();
        foreach (var account in data.Savings)
        {
            if (account is null || account.OwnerId == data.BankId || !settlementAccounts.ContainsKey(account.OwnerId)
                || !accounts.TryGetValue(account.AccountId, out var stored) || stored.OwnerId != account.OwnerId
                || !reservedAccounts.Add(account.AccountId) || !depositors.Add(account.OwnerId))
            {
                throw new SnapshotFormatException("Invalid savings account owner, ledger link, or duplicated account.");
            }

            bank.RestoreSavings(new SavingsAccount(new EntityId(account.OwnerId), new AccountId(new EntityId(account.AccountId))));
        }

        long day = snapshot.Kernel.CurrentInstantSeconds / SimulationDuration.FromDays(1).TotalSeconds;
        var currency = new CurrencyCode(snapshot.MoneyLedger.Currency);
        var listedForSale = market?.GetListings().Where(listing => !listing.IsRental).Select(listing => listing.PropertyId).ToHashSet();
        foreach (var entry in data.Loans)
        {
            if (entry.BorrowerId == data.BankId || !settlementAccounts.ContainsKey(entry.BorrowerId) || entry.StartDay > day
                || entry.CollateralId < 0)
            {
                throw new SnapshotFormatException($"Loan {entry.Id} has an invalid borrower, start day, or collateral ID.");
            }

            var loan = ReadLoan(entry, currency, day);
            if (!loan.CollateralId.IsNone)
            {
                var collateral = properties.GetProperty(loan.CollateralId);
                if (collateral is null)
                {
                    throw new SnapshotFormatException($"Mortgage {entry.Id} refers to a missing property.");
                }

                if (!loan.RemainingBalance.IsZero)
                {
                    if (collateral.OwnerId != loan.BorrowerId || properties.IsPledged(collateral.Id)
                        || listedForSale?.Contains(collateral.Id) == true)
                    {
                        throw new SnapshotFormatException($"Mortgage {entry.Id} has conflicting collateral.");
                    }

                    properties.Pledge(collateral.Id);
                }
            }

            bank.RestoreLoan(loan);
        }

        return bank;
    }

    private static LoanAgreement ReadLoan(LoanSnapshotDto entry, CurrencyCode currency, long day)
    {
        try
        {
            var terms = new LoanTerms(entry.InterestBasisPoints, entry.IntervalDays, entry.Installments);
            var loan = LoanAgreement.Open(
                new EntityId(entry.Id), new EntityId(entry.BorrowerId), new PropertyId(new EntityId(entry.CollateralId)),
                new Money(entry.PrincipalMinorUnits, currency), terms, entry.StartDay);
            long billed = Math.Min(terms.Installments, (day - entry.StartDay) / terms.IntervalDays);
            if (entry.BilledInstallments != billed || entry.PaidMinorUnits < 0)
            {
                throw new SnapshotFormatException($"Loan {entry.Id} has an invalid schedule or repayment.");
            }

            loan = loan with { BilledInstallments = entry.BilledInstallments, Paid = new Money(entry.PaidMinorUnits, currency) };
            if (loan.Arrears.MinorUnits < 0)
            {
                throw new SnapshotFormatException($"Loan {entry.Id} has payments exceeding the amount billed.");
            }

            return loan;
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        {
            throw new SnapshotFormatException($"Loan {entry.Id} has invalid terms.", ex);
        }
    }
}
