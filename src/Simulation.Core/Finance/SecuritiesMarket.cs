using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Finance;

public enum SecurityKind { Share, Senior, Junior }

public readonly record struct SecurityQuote(Money Bid, Money Ask);

public sealed record PoolSettlement(long SeniorPaid, long JuniorPaid, long InvestorPaid, long ProtectionPaid);

/// <summary>A dealer market for one equity issue and a two-tranche pass-through mortgage pool.</summary>
public sealed class SecuritiesMarket(PersonId investor, CompanyId issuer, EntityId firstMortgage, EntityId secondMortgage,
    AccountId poolAccount, AccountId protectionAccount, long maturityDay, long totalFace)
{
    public const int UnitsPerIssue = 10;
    public const long EquityIssueProceeds = 10000;
    public const long ProtectionPremium = 2000;
    public const long ProtectionLimit = 7500;
    public const int GraceDays = 2;

    public PersonId Investor { get; } = investor;
    public CompanyId Issuer { get; } = issuer;
    public EntityId FirstMortgage { get; } = firstMortgage;
    public EntityId SecondMortgage { get; } = secondMortgage;
    public AccountId PoolAccount { get; } = poolAccount;
    public AccountId ProtectionAccount { get; } = protectionAccount;
    public long MaturityDay { get; } = maturityDay;
    public long TotalFace { get; } = totalFace;
    public long SeniorFace => (long)(TotalFace * 0.7m);
    public long JuniorFace => TotalFace - SeniorFace;
    public int Shares { get; private set; }
    public int SeniorUnits { get; private set; }
    public int JuniorUnits { get; private set; }
    public bool HasProtection { get; private set; }
    public PoolSettlement? Settlement { get; private set; }

    public int Units(SecurityKind kind) => kind switch
    {
        SecurityKind.Share => Shares,
        SecurityKind.Senior => SeniorUnits,
        SecurityKind.Junior => JuniorUnits,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public long PoolArrears(SimulationState state) => state.Banking!.GetLoan(FirstMortgage)!.Arrears.MinorUnits
        + state.Banking.GetLoan(SecondMortgage)!.Arrears.MinorUnits;

    internal AccountId? CollectionAccount(EntityId loan) => Settlement is null && (loan == FirstMortgage || loan == SecondMortgage)
        ? PoolAccount : null;

    public SecurityQuote Quote(SimulationState state, SecurityKind kind)
    {
        long expected = TotalFace - PoolArrears(state);
        long mark = kind switch
        {
            SecurityKind.Share => state.MoneyLedger.GetBalance(SettlementAccounts.ForOwner(state, Issuer.EntityId)).MinorUnits / 100,
            SecurityKind.Senior => Math.Min(expected, SeniorFace) / UnitsPerIssue,
            SecurityKind.Junior => Math.Max(0, expected - SeniorFace) / UnitsPerIssue,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        long spread = Math.Max(1, mark / 20);
        return new SecurityQuote(Amount(state, Math.Max(1, mark - spread)), Amount(state, checked(mark + spread)));
    }

    public void Trade(SimulationState state, PersonId investorId, SecurityKind kind, int quantity, bool buy)
    {
        var (wallet, dealer) = Accounts(state, investorId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (kind != SecurityKind.Share && Settlement is not null)
        {
            throw new InvalidOperationException("O título chegou ao vencimento.");
        }

        int held = Units(kind);
        if (quantity > (buy ? UnitsPerIssue - held : held))
        {
            throw new InvalidOperationException("Quantidade indisponível nesta operação.");
        }

        var quote = Quote(state, kind);
        Transfer(state, buy ? wallet : dealer, buy ? dealer : wallet, (buy ? quote.Ask : quote.Bid) * quantity);
        int units = buy ? held + quantity : held - quantity;
        switch (kind)
        {
            case SecurityKind.Share: Shares = units; break;
            case SecurityKind.Senior: SeniorUnits = units; break;
            case SecurityKind.Junior: JuniorUnits = units; break;
        }
    }

    public void BuyProtection(SimulationState state, PersonId investorId)
    {
        var (wallet, dealer) = Accounts(state, investorId);
        if (HasProtection || Settlement is not null)
        {
            throw new InvalidOperationException("A proteção só pode ser contratada uma vez, antes do vencimento.");
        }

        var premium = Amount(state, ProtectionPremium);
        var limit = Amount(state, ProtectionLimit);
        var ledger = state.MoneyLedger;
        SettlementAccounts.RequireOwner(ledger, ProtectionAccount, state.Banking!.BankId.EntityId);
        if (ledger.GetBalance(wallet) < premium || ledger.GetBalance(dealer) < limit)
        {
            throw new InvalidOperationException("O prêmio ou a garantia da contraparte está sem cobertura.");
        }

        ledger.Transfer(dealer, ProtectionAccount, limit);
        ledger.Transfer(wallet, dealer, premium);
        HasProtection = true;
    }

    internal void Settle(SimulationState state, long day)
    {
        if (Settlement is not null || day < MaturityDay)
        {
            return;
        }

        var (wallet, dealer) = Accounts(state, Investor);
        var ledger = state.MoneyLedger;
        var payments = ledger.GetBalance(PoolAccount);
        var collateral = ledger.GetBalance(ProtectionAccount);
        if (payments.MinorUnits > TotalFace || collateral.MinorUnits != (HasProtection ? ProtectionLimit : 0))
        {
            throw new InvalidOperationException("Os recebíveis ou a garantia não correspondem à emissão.");
        }

        long senior = Math.Min(payments.MinorUnits, SeniorFace);
        long junior = payments.MinorUnits - senior;
        long investor = PayoutFor(senior, SeniorUnits) + PayoutFor(junior, JuniorUnits);
        long protection = HasProtection ? Math.Min(ProtectionLimit, JuniorFace - junior) : 0;
        var investorCash = Amount(state, investor);
        var protectionCash = Amount(state, protection);
        ledger.Transfer(PoolAccount, wallet, investorCash);
        ledger.Transfer(PoolAccount, dealer, payments - investorCash);
        ledger.Transfer(ProtectionAccount, wallet, protectionCash);
        ledger.Transfer(ProtectionAccount, dealer, collateral - protectionCash);
        Settlement = new PoolSettlement(senior, junior, investor, protection);
    }

    internal static long PayoutFor(long amount, int units) => amount / UnitsPerIssue * units + amount % UnitsPerIssue * units / UnitsPerIssue;

    internal static long LastPaymentDay(LoanAgreement loan) => loan.StartDay + (long)loan.Terms.IntervalDays * loan.Terms.Installments;

    private (AccountId Wallet, AccountId Dealer) Accounts(SimulationState state, PersonId investorId)
    {
        if (!ReferenceEquals(state.Securities, this) || Investor != investorId || state.Banking is null)
        {
            throw new InvalidOperationException("A operação exige o investidor habilitado na corretora.");
        }

        return (SettlementAccounts.ForOwner(state, investorId.EntityId), SettlementAccounts.ForOwner(state, state.Banking.BankId.EntityId));
    }

    private static void Transfer(SimulationState state, AccountId buyer, AccountId seller, Money amount)
    {
        if (state.MoneyLedger.GetBalance(buyer) < amount)
        {
            throw new InvalidOperationException("Saldo insuficiente para liquidar a ordem.");
        }

        state.MoneyLedger.Transfer(buyer, seller, amount);
    }

    private static Money Amount(SimulationState state, long value) => new(value, state.MoneyLedger.Currency);

    internal void Restore(int shares, int senior, int junior, bool protection, PoolSettlement? settlement) =>
        (Shares, SeniorUnits, JuniorUnits, HasProtection, Settlement) = (shares, senior, junior, protection, settlement);

    internal SecuritiesMarket Clone()
    {
        var copy = new SecuritiesMarket(Investor, Issuer, FirstMortgage, SecondMortgage, PoolAccount, ProtectionAccount, MaturityDay, TotalFace);
        copy.Restore(Shares, SeniorUnits, JuniorUnits, HasProtection, Settlement);
        return copy;
    }

    public static void Open(SimulationEngine engine, PersonId investor, CompanyId issuer, EntityId firstId, EntityId secondId)
    {
        var state = engine.State;
        var banking = state.Banking;
        if (state.Securities is not null || banking is null || banking.BankId == issuer
            || !state.Companies.CompanyExists(issuer) || !state.Population.PersonExists(investor) || firstId == secondId
            || banking.GetLoan(firstId) is not { CollateralId.IsNone: false, BilledInstallments: 0 } first
            || banking.GetLoan(secondId) is not { CollateralId.IsNone: false, BilledInstallments: 0 } second)
        {
            throw new InvalidOperationException("A emissão requer dois financiamentos imobiliários ainda não cobrados.");
        }

        var dealer = SettlementAccounts.ForOwner(state, banking.BankId.EntityId);
        var company = SettlementAccounts.ForOwner(state, issuer.EntityId);
        var proceeds = Amount(state, EquityIssueProceeds);
        _ = SettlementAccounts.ForOwner(state, investor.EntityId);
        if (state.MoneyLedger.GetBalance(dealer) < proceeds || engine.EntityIds.NextValue > long.MaxValue - 2)
        {
            throw new InvalidOperationException("A emissão não tem cobertura ou contas disponíveis.");
        }

        long maturity = Math.Max(LastPaymentDay(first), LastPaymentDay(second)) + GraceDays;
        long total = checked(first.TotalDue.MinorUnits + second.TotalDue.MinorUnits);
        if (maturity > long.MaxValue / SimulationDuration.FromDays(1).TotalSeconds)
        {
            throw new InvalidOperationException("O vencimento ultrapassa o relógio da simulação.");
        }

        var pool = new AccountId(engine.EntityIds.Allocate());
        var collateral = new AccountId(engine.EntityIds.Allocate());
        state.MoneyLedger.CreateAccount(pool, banking.BankId.EntityId);
        state.MoneyLedger.CreateAccount(collateral, banking.BankId.EntityId);
        state.MoneyLedger.Transfer(dealer, company, proceeds);
        state.Securities = new SecuritiesMarket(investor, issuer, firstId, secondId, pool, collateral, maturity, total);
    }
}
