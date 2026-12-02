using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Finance;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Persistence.Snapshots;

public sealed record SecuritiesSnapshotDto(long InvestorId, long IssuerId, long FirstMortgageId, long SecondMortgageId,
    long PoolAccountId, long ProtectionAccountId, int Shares, int SeniorUnits, int JuniorUnits, bool HasProtection, PoolSettlement? Settlement);

internal static class SecuritiesSnapshot
{
    internal static SecuritiesSnapshotDto Capture(SecuritiesMarket market) => new(market.Investor.EntityId.Value,
        market.Issuer.EntityId.Value, market.FirstMortgage.Value, market.SecondMortgage.Value, market.PoolAccount.EntityId.Value,
        market.ProtectionAccount.EntityId.Value, market.Shares, market.SeniorUnits, market.JuniorUnits, market.HasProtection, market.Settlement);

    internal static SecuritiesMarket? Read(SimulationSnapshotDto snapshot, BankingState? bank)
    {
        if (snapshot.Securities is not { } data)
        {
            return null;
        }

        if (bank is null || snapshot.Population is not { } population || snapshot.Companies is not { } companies
            || snapshot.MoneyLedger is not { } ledger || data.FirstMortgageId <= 0 || data.SecondMortgageId <= 0
            || data.FirstMortgageId == data.SecondMortgageId || data.PoolAccountId <= 0 || data.ProtectionAccountId <= 0
            || data.PoolAccountId == data.ProtectionAccountId || data.IssuerId == bank.BankId.EntityId.Value
            || !ValidUnits(data.Shares) || !ValidUnits(data.SeniorUnits) || !ValidUnits(data.JuniorUnits)
            || !population.Individuals.Any(person => person.PersonId == data.InvestorId && person.PersonalAccountId > 0)
            || !companies.Companies.Any(company => company.CompanyId == data.IssuerId))
        {
            throw new SnapshotFormatException("Invalid securities participants, references or quantities.");
        }

        var firstId = new EntityId(data.FirstMortgageId);
        var secondId = new EntityId(data.SecondMortgageId);
        long bankId = bank.BankId.EntityId.Value;
        long treasury = companies.Companies.Single(company => company.CompanyId == bankId).TreasuryAccountId;
        var pool = ledger.Accounts.FirstOrDefault(account => account.AccountId == data.PoolAccountId);
        var protection = ledger.Accounts.FirstOrDefault(account => account.AccountId == data.ProtectionAccountId);
        if (bank.GetLoan(firstId) is not { CollateralId.IsNone: false } first || bank.GetLoan(secondId) is not { CollateralId.IsNone: false } second
            || pool?.OwnerId != bankId || protection?.OwnerId != bankId || pool.AccountId == treasury || protection.AccountId == treasury
            || bank.GetSavingsAccounts().Any(account => account.AccountId.EntityId.Value == pool.AccountId || account.AccountId.EntityId.Value == protection.AccountId)
            || first.TotalDue.MinorUnits > long.MaxValue - second.TotalDue.MinorUnits)
        {
            throw new SnapshotFormatException("The pool requires two mortgages and dedicated bank accounts.");
        }

        long maturity = Math.Max(SecuritiesMarket.LastPaymentDay(first), SecuritiesMarket.LastPaymentDay(second)) + SecuritiesMarket.GraceDays;
        long secondsPerDay = SimulationDuration.FromDays(1).TotalSeconds;
        long day = snapshot.Kernel.CurrentInstantSeconds / secondsPerDay;
        var market = new SecuritiesMarket(new PersonId(new EntityId(data.InvestorId)), new CompanyId(new EntityId(data.IssuerId)),
            firstId, secondId, new AccountId(new EntityId(pool.AccountId)), new AccountId(new EntityId(protection.AccountId)), maturity,
            first.TotalDue.MinorUnits + second.TotalDue.MinorUnits);

        long collected = first.Paid.MinorUnits + second.Paid.MinorUnits;
        if (maturity > long.MaxValue / secondsPerDay || (day >= maturity) != (data.Settlement is not null)
            || (data.Settlement is null && (pool.BalanceMinorUnits != collected
                || protection.BalanceMinorUnits != (data.HasProtection ? SecuritiesMarket.ProtectionLimit : 0))))
        {
            throw new SnapshotFormatException("The pool cash or collateral disagrees with the clock and the loans.");
        }

        if (data.Settlement is { } settled && (pool.BalanceMinorUnits != 0 || protection.BalanceMinorUnits != 0
            || settled.SeniorPaid < 0 || settled.SeniorPaid > market.SeniorFace || settled.SeniorPaid > collected
            || settled.JuniorPaid < 0 || settled.JuniorPaid > market.JuniorFace || settled.JuniorPaid > collected - settled.SeniorPaid
            || (settled.JuniorPaid != 0 && settled.SeniorPaid != market.SeniorFace)
            || settled.InvestorPaid != SecuritiesMarket.PayoutFor(settled.SeniorPaid, data.SeniorUnits)
                + SecuritiesMarket.PayoutFor(settled.JuniorPaid, data.JuniorUnits)
            || settled.ProtectionPaid != (data.HasProtection ? Math.Min(SecuritiesMarket.ProtectionLimit, market.JuniorFace - settled.JuniorPaid) : 0)))
        {
            throw new SnapshotFormatException("The pool settlement violates payout priority or coverage.");
        }

        market.Restore(data.Shares, data.SeniorUnits, data.JuniorUnits, data.HasProtection, data.Settlement);
        return market;
    }

    private static bool ValidUnits(int count) => count is >= 0 and <= SecuritiesMarket.UnitsPerIssue;
}
