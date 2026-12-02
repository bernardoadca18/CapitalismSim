using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public class Phase7SaveLoadTests
{
    [Theory]
    [InlineData(29)]
    [InlineData(359)]
    [InlineData(360)]
    public void Restore_PreservesSavingsScheduleAndCollateral(int splitDay)
    {
        var continuous = Phase3Scenario.CreateWithBanking(123456);
        continuous.AdvanceByDays(365);
        var split = Phase3Scenario.CreateWithBanking(123456);
        split.AdvanceByDays(splitDay);
        var snapshot = SimulationSnapshotWriter.Capture(split.Engine);
        var restored = Phase3Scenario.FromSnapshot(snapshot);
        var restoredState = restored.Engine.State;
        var bank = restoredState.Banking!;
        var mortgage = Assert.Single(bank.GetLoans(), loan => !loan.CollateralId.IsNone);
        Assert.Equal(10, snapshot.FormatVersion);
        Assert.Equal(50000, restoredState.MoneyLedger.GetBalance(Assert.Single(bank.GetSavingsAccounts()).AccountId).MinorUnits);
        Assert.Equal(splitDay < 360, restoredState.Properties.IsPledged(mortgage.CollateralId));
        Assert.Equal(split.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);

        restored.AdvanceByDays(365 - splitDay);
        Assert.Equal(continuous.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
    }

    [Fact]
    public void Restore_KeepsMortgageArrearsSeparateFromCash()
    {
        var scenario = Phase3Scenario.CreateWithBanking(123456);
        var state = scenario.Engine.State;
        var mortgage = Assert.Single(state.Banking!.GetLoans(), loan => !loan.CollateralId.IsNone);
        var borrower = state.Population.GetPerson(new PersonId(mortgage.BorrowerId));
        state.Employment.TerminateContract(Assert.Single(state.Employment.GetActiveContractsForPerson(borrower.Id)).Id, 0);
        var ledger = state.MoneyLedger;
        ledger.ExternalDebit(borrower.PersonalAccountId, ledger.GetBalance(borrower.PersonalAccountId), MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(30);

        var restored = Phase3Scenario.FromSnapshot(SimulationSnapshotWriter.Capture(scenario.Engine));
        var loan = restored.Engine.State.Banking!.GetLoan(mortgage.Id)!;
        Assert.Equal(27563, loan.Arrears.MinorUnits);
        Assert.True(restored.Engine.State.Properties.IsPledged(loan.CollateralId));
        Assert.True(restored.Engine.State.MoneyLedger.GetBalance(borrower.PersonalAccountId).IsZero);
        scenario.AdvanceByDays(30);
        restored.AdvanceByDays(30);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
    }

    [Fact]
    public void Restore_RejectsASettlementAccountAsSavingsAndInvalidLoanAmountsOrCollateral()
    {
        var scenario = Phase3Scenario.CreateWithBanking(123456);
        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        var bank = snapshot.Banking!;
        var savings = Assert.Single(bank.Savings);
        var owner = Assert.Single(snapshot.Population!.Individuals, person => person.PersonId == savings.OwnerId);
        var mortgage = Assert.Single(bank.Loans, loan => loan.CollateralId != 0);
        var other = Assert.Single(bank.Loans, loan => loan.CollateralId == 0);

        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Banking = bank with { Savings = [savings with { AccountId = owner.PersonalAccountId }] },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Banking = bank with { Loans = [mortgage with { PaidMinorUnits = 1 }, other] },
        }));
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Banking = bank with { Loans = [mortgage with { CollateralId = long.MaxValue }, other] },
        }));
    }
}
