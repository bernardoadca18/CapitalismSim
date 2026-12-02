using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Finance;

/// <summary>Fixed simple interest over the full term, in basis points.</summary>
public readonly record struct LoanTerms(int InterestBasisPoints, int IntervalDays, int Installments);

public sealed record LoanAgreement(
    EntityId Id, EntityId BorrowerId, PropertyId CollateralId, Money Principal,
    LoanTerms Terms, long StartDay, int BilledInstallments, Money Paid)
{
    public Money TotalInterest
    {
        get
        {
            long principal = Principal.MinorUnits;
            long interest = principal / 10000 * Terms.InterestBasisPoints
                + principal % 10000 * Terms.InterestBasisPoints / 10000;
            return new Money(interest, Principal.Currency);
        }
    }

    public Money TotalDue => Principal + TotalInterest;
    public Money RemainingBalance => TotalDue - Paid;
    public Money InterestOutstanding => Paid >= TotalInterest ? Money.Zero(Principal.Currency) : TotalInterest - Paid;
    public Money PrincipalOutstanding => RemainingBalance - InterestOutstanding;
    public Money Arrears => AmountBilled - Paid;
    public long? NextDueDay => BilledInstallments == Terms.Installments
        ? null
        : StartDay + ((long)BilledInstallments + 1) * Terms.IntervalDays;

    private Money AmountBilled
    {
        get
        {
            long total = TotalDue.MinorUnits;
            long amount = total / Terms.Installments * BilledInstallments
                + Math.Min(total % Terms.Installments, BilledInstallments);
            return new Money(amount, Principal.Currency);
        }
    }

    internal static LoanAgreement Open(
        EntityId id, EntityId borrower, PropertyId collateral, Money principal, LoanTerms terms, long startDay)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(principal.MinorUnits);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terms.IntervalDays);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terms.Installments);
        ArgumentOutOfRangeException.ThrowIfNegative(startDay);
        if (terms.InterestBasisPoints is < 0 or > 10000)
        {
            throw new ArgumentOutOfRangeException(nameof(terms), "Interest must be from 0 to 10,000 basis points.");
        }

        long latestDay = long.MaxValue / SimulationDuration.FromDays(1).TotalSeconds;
        if ((long)terms.IntervalDays * terms.Installments > latestDay - startDay)
        {
            throw new ArgumentOutOfRangeException(nameof(terms), "The loan term exceeds the simulation clock.");
        }

        var loan = new LoanAgreement(id, borrower, collateral, principal, terms, startDay, 0, Money.Zero(principal.Currency));
        if (loan.TotalDue.MinorUnits < terms.Installments)
        {
            throw new ArgumentOutOfRangeException(nameof(terms), "Every installment must be at least one minor unit.");
        }

        return loan;
    }
}
