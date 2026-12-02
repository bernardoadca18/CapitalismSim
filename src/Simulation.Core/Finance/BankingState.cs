using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Finance;

public readonly record struct SavingsAccount(EntityId OwnerId, AccountId AccountId);

/// <summary>One bank lends from its company treasury and holds customer savings in separate ledger accounts.</summary>
public sealed class BankingState
{
    private readonly Dictionary<EntityId, SavingsAccount> _savings = new();
    private readonly Dictionary<EntityId, LoanAgreement> _loans = new();

    internal BankingState(CompanyId bankId)
    {
        BankId = bankId;
    }

    public CompanyId BankId { get; }
    public IEnumerable<SavingsAccount> GetSavingsAccounts() => _savings.Values;
    public IEnumerable<LoanAgreement> GetLoans() => _loans.Values;
    public LoanAgreement? GetLoan(EntityId id) => _loans.GetValueOrDefault(id);

    public AccountId OpenSavings(SimulationEngine engine, EntityId owner)
    {
        var state = engine.State;
        _ = CustomerAccount(state, owner);
        if (_savings.ContainsKey(owner))
        {
            throw new InvalidOperationException($"Customer {owner.Value} already has a savings account.");
        }

        var accountId = new AccountId(engine.EntityIds.Allocate());
        state.MoneyLedger.CreateAccount(accountId, owner);
        _savings.Add(owner, new SavingsAccount(owner, accountId));
        return accountId;
    }

    public void Deposit(SimulationState state, EntityId owner, Money amount)
    {
        var from = CustomerAccount(state, owner);
        var savings = RequireSavings(state, owner);
        RequirePositiveAmount(state.MoneyLedger, amount);
        state.MoneyLedger.Transfer(from, savings, amount);
    }

    public void Withdraw(SimulationState state, EntityId owner, Money amount)
    {
        var to = CustomerAccount(state, owner);
        var savings = RequireSavings(state, owner);
        RequirePositiveAmount(state.MoneyLedger, amount);
        state.MoneyLedger.Transfer(savings, to, amount);
    }

    public EntityId Borrow(SimulationEngine engine, EntityId borrower, Money principal, LoanTerms terms)
    {
        var state = engine.State;
        var account = CustomerAccount(state, borrower);
        var treasury = SettlementAccounts.ForOwner(state, BankId.EntityId);
        var loan = PrepareLoan(engine, borrower, default, principal, terms);
        state.MoneyLedger.Transfer(treasury, account, principal);
        return RecordLoan(engine, loan);
    }

    /// <summary>Finances the full asking price and pays the seller directly. The borrower holds the pledged title.</summary>
    public EntityId FinancePurchase(SimulationEngine engine, EntityId buyer, PropertyId propertyId, LoanTerms terms)
    {
        var state = engine.State;
        var market = state.RealEstateMarket ?? throw new InvalidOperationException("A mortgage requires a real estate market.");
        _ = CustomerAccount(state, buyer);
        var loan = PrepareLoan(engine, buyer, propertyId, market.GetAskingPrice(propertyId), terms);
        market.SettleSale(state, propertyId, buyer, BankId.EntityId);
        state.Properties.Pledge(propertyId);
        return RecordLoan(engine, loan);
    }

    private static LoanAgreement PrepareLoan(
        SimulationEngine engine, EntityId borrower, PropertyId collateral, Money principal, LoanTerms terms)
    {
        RequirePositiveAmount(engine.State.MoneyLedger, principal);
        long nextId = engine.EntityIds.NextValue;
        if (nextId == long.MaxValue)
        {
            throw new InvalidOperationException("No entity IDs remain for new loans.");
        }

        long day = engine.Clock.Current.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;
        return LoanAgreement.Open(new EntityId(nextId), borrower, collateral, principal, terms, day);
    }

    private EntityId RecordLoan(SimulationEngine engine, LoanAgreement loan)
    {
        engine.EntityIds.Allocate();
        _loans.Add(loan.Id, loan);
        return loan.Id;
    }

    internal void ProcessDay(SimulationState state, long day)
    {
        var ledger = state.MoneyLedger;
        foreach (var loan in _loans.Values.Where(loan => !loan.RemainingBalance.IsZero).OrderBy(loan => loan.Id.Value))
        {
            var due = loan.NextDueDay == day ? loan with { BilledInstallments = loan.BilledInstallments + 1 } : loan;
            var owed = due.Arrears;
            if (owed.IsZero)
            {
                _loans[loan.Id] = due;
                continue;
            }

            var account = CustomerAccount(state, loan.BorrowerId);
            var balance = ledger.GetBalance(account);
            var payment = balance < owed ? balance : owed;
            if (!payment.IsZero)
            {
                var destination = state.Securities?.CollectionAccount(loan.Id) ?? SettlementAccounts.ForOwner(state, BankId.EntityId);
                ledger.Transfer(account, destination, payment);
                due = due with { Paid = due.Paid + payment };
            }

            if (due.RemainingBalance.IsZero && !due.CollateralId.IsNone)
            {
                state.Properties.ReleasePledge(due.CollateralId);
            }

            _loans[loan.Id] = due;
        }

        state.Securities?.Settle(state, day);
    }

    internal BankingState Clone()
    {
        var copy = new BankingState(BankId);
        foreach (var savings in _savings.Values)
        {
            copy.RestoreSavings(savings);
        }

        foreach (var loan in _loans.Values)
        {
            copy.RestoreLoan(loan);
        }

        return copy;
    }

    internal void RestoreSavings(SavingsAccount account) => _savings.Add(account.OwnerId, account);
    internal void RestoreLoan(LoanAgreement loan) => _loans.Add(loan.Id, loan);

    private AccountId CustomerAccount(SimulationState state, EntityId owner)
    {
        if (!ReferenceEquals(state.Banking, this) || owner == BankId.EntityId)
        {
            throw new InvalidOperationException("The operation requires a customer of this world's bank.");
        }

        return SettlementAccounts.ForOwner(state, owner);
    }

    private AccountId RequireSavings(SimulationState state, EntityId owner)
    {
        if (!_savings.TryGetValue(owner, out var savings))
        {
            throw new InvalidOperationException($"Customer {owner.Value} has no savings account.");
        }

        SettlementAccounts.RequireOwner(state.MoneyLedger, savings.AccountId, owner);
        return savings.AccountId;
    }

    private static void RequirePositiveAmount(MoneyLedger ledger, Money amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount.MinorUnits);
        if (amount.Currency != ledger.Currency)
        {
            throw new ArgumentException("The amount must use the ledger currency.", nameof(amount));
        }
    }
}
