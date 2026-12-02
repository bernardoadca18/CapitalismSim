using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Finance;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public sealed class SecuritiesSaveLoadTests
{
    [Fact]
    public void Restore_SettlesCollectedCashInPriority_AndReleasesCollateralOnce()
    {
        var scenario = Phase3Scenario.CreateWithMarkets(123456);
        var state = scenario.Engine.State;
        var market = state.Securities!;
        var currency = scenario.Currency;
        var wallet = state.Population.GetPerson(market.Investor).PersonalAccountId;
        state.MoneyLedger.ExternalCredit(wallet, new Money(50000, currency), MoneyFlowReason.TestFixture);
        var weakBorrower = state.Banking!.GetLoan(market.SecondMortgage)!.BorrowerId;
        var weakTreasury = state.Companies.GetCompany(new CompanyId(weakBorrower))!.TreasuryAccountId;
        state.MoneyLedger.ExternalCredit(weakTreasury, new Money(1, currency), MoneyFlowReason.TestFixture);
        market.Trade(state, market.Investor, SecurityKind.Senior, 3, buy: true);
        market.Trade(state, market.Investor, SecurityKind.Junior, 5, buy: true);
        market.BuyProtection(state, market.Investor);
        scenario.AdvanceByDays(8);
        var save = SimulationSnapshotWriter.Capture(scenario.Engine);
        Assert.Equal(15, save.FormatVersion);
        Assert.Equal(20501, state.MoneyLedger.GetBalance(market.PoolAccount).MinorUnits);
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(save with
        {
            Securities = save.Securities! with { HasProtection = false },
        }));
        var loaded = Phase3Scenario.FromSnapshot(save);

        scenario.AdvanceByDays(10);
        loaded.AdvanceByDays(10);
        var restoredState = loaded.Engine.State;
        var settled = restoredState.Securities!;
        Assert.Equal(new PoolSettlement(29400, 1601, 9620, 7500), settled.Settlement);
        Assert.True(restoredState.MoneyLedger.GetBalance(settled.PoolAccount).IsZero);
        Assert.True(restoredState.MoneyLedger.GetBalance(settled.ProtectionAccount).IsZero);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, loaded.GetSummary().CanonicalFingerprint);

        var closed = SimulationSnapshotWriter.Capture(loaded.Engine);
        var reopened = Phase3Scenario.FromSnapshot(closed);
        var ledger = reopened.Engine.State.MoneyLedger;
        var previousWallet = ledger.GetBalance(wallet);
        reopened.AdvanceByDays(1);
        Assert.True(ledger.GetBalance(wallet) <= previousWallet);
        Assert.True(ledger.VerifySupplyAccounting());
    }

    [Fact]
    public void CorrelatedDefaultAndDealerCashShortage_PreserveEscrowAndPreventUnfundedOrders()
    {
        var scenario = Phase3Scenario.CreateWithMarkets(123456);
        var state = scenario.Engine.State;
        var market = state.Securities!;
        var bank = state.Banking!;
        var currency = scenario.Currency;
        var ledger = state.MoneyLedger;
        var wallet = state.Population.GetPerson(market.Investor).PersonalAccountId;
        ledger.ExternalCredit(wallet, new Money(100000, currency), MoneyFlowReason.TestFixture);
        var developer = state.Construction!;
        var originalSharePrice = market.Quote(state, SecurityKind.Share).Ask;
        developer.Found(scenario.Engine, developer.OwnerId, "Construtora Teste");
        developer.BuyMaterials(scenario.Engine, developer.OwnerId, 2);
        Assert.True(market.Quote(state, SecurityKind.Share).Ask > originalSharePrice);
        market.Trade(state, market.Investor, SecurityKind.Share, 1, buy: true);
        market.BuyProtection(state, market.Investor);

        foreach (var id in new[] { market.FirstMortgage, market.SecondMortgage })
        {
            var borrower = bank.GetLoan(id)!.BorrowerId;
            var account = state.Companies.GetCompany(new CompanyId(borrower))!.TreasuryAccountId;
            ledger.ExternalDebit(account, ledger.GetBalance(account), MoneyFlowReason.TestFixture);
        }

        var dealer = state.Companies.GetCompany(bank.BankId)!.TreasuryAccountId;
        ledger.ExternalDebit(dealer, ledger.GetBalance(dealer), MoneyFlowReason.TestFixture);
        Assert.Throws<InvalidOperationException>(() => market.Trade(state, market.Investor, SecurityKind.Share, 1, buy: false));
        Assert.Equal(1, market.Shares);
        Assert.Equal(7500, ledger.GetBalance(market.ProtectionAccount).MinorUnits);

        scenario.AdvanceByDays(18);
        Assert.Equal(42000, market.PoolArrears(state));
        Assert.Equal(new PoolSettlement(0, 0, 0, 7500), market.Settlement);
        var recoveredBorrower = bank.GetLoan(market.FirstMortgage)!.BorrowerId;
        var recoveredTreasury = state.Companies.GetCompany(new CompanyId(recoveredBorrower))!.TreasuryAccountId;
        ledger.ExternalCredit(recoveredTreasury, new Money(2275, currency), MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(1);
        Assert.Equal(2275, ledger.GetBalance(dealer).MinorUnits);
        Assert.Equal(new PoolSettlement(0, 0, 0, 7500), market.Settlement);
        Assert.True(ledger.VerifySupplyAccounting());
    }
}
