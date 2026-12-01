using CapitalismSim.Simulation.Core.Diagnostics;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public class Phase3SaveLoadTests
{
    [Theory]
    [InlineData(123456UL, 29, 61)]
    [InlineData(123456UL, 30, 60)]
    [InlineData(123456UL, 31, 59)]
    [InlineData(123456UL, 173, 192)]
    [InlineData(987654UL, 30, 60)]
    [InlineData(424242UL, 173, 192)]
    public void Continuous_Versus_SplitSaveLoad_ProducesIdenticalFingerprint(
        ulong seed,
        int firstDuration,
        int secondDuration)
    {
        int totalDuration = firstDuration + secondDuration;

        // 1. Continuous Run
        var continuousScenario = Phase3Scenario.Create(seed);
        continuousScenario.AdvanceByDays(totalDuration);
        string continuousFingerprint = SimulationStateFingerprint.Compute(continuousScenario.Engine);

        // 2. Split Run: First Segment
        var splitScenario = Phase3Scenario.Create(seed);
        splitScenario.AdvanceByDays(firstDuration);

        // Capture full SimulationSnapshotDto
        var snapshot = SimulationSnapshotWriter.Capture(splitScenario.Engine);

        // 3. Split Run: Restore and Second Segment
        var restoredScenario = Phase3Scenario.FromSnapshot(snapshot);
        Assert.Equal(splitScenario.Engine.EntityIds.NextValue, restoredScenario.Engine.EntityIds.NextValue);
        Assert.Equal(
            SimulationStateFingerprint.Compute(splitScenario.Engine),
            SimulationStateFingerprint.Compute(restoredScenario.Engine));
        restoredScenario.AdvanceByDays(secondDuration);
        string splitFingerprint = SimulationStateFingerprint.Compute(restoredScenario.Engine);

        // Fingerprints must match down to the exact bit
        Assert.Equal(continuousFingerprint, splitFingerprint);

        // Detailed state assertions
        var continuousSummary = continuousScenario.GetSummary();
        var splitSummary = restoredScenario.GetSummary();

        Assert.Equal(continuousSummary.TotalContracts, splitSummary.TotalContracts);
        Assert.Equal(continuousSummary.ActiveContracts, splitSummary.ActiveContracts);
        Assert.Equal(continuousSummary.TerminatedContracts, splitSummary.TerminatedContracts);
        Assert.Equal(continuousSummary.ContractsInArrears, splitSummary.ContractsInArrears);
        Assert.Equal(continuousSummary.TotalUnpaidWages.MinorUnits, splitSummary.TotalUnpaidWages.MinorUnits);
        Assert.Equal(continuousSummary.TotalHouseholdSharedBalance.MinorUnits, splitSummary.TotalHouseholdSharedBalance.MinorUnits);
        Assert.Equal(continuousSummary.TotalPersonalBalance.MinorUnits, splitSummary.TotalPersonalBalance.MinorUnits);
        Assert.Equal(continuousSummary.TotalCompanyTreasury.MinorUnits, splitSummary.TotalCompanyTreasury.MinorUnits);
        Assert.Equal(continuousSummary.TotalLedgerBalance.MinorUnits, splitSummary.TotalLedgerBalance.MinorUnits);
        Assert.True(splitSummary.SupplyAccountingValid);
        Assert.True(splitSummary.IntegrityValid);
    }

    [Fact]
    public void Restore_PreservesTerminatedContractAndArrearsAfterPositionRemoval()
    {
        var scenario = Phase3Scenario.Create(123456, companyCount: 1, positionsPerCompany: 1);
        var state = scenario.Engine.State;
        var contractId = Assert.Single(state.Employment.GetAllContractIds());
        var contract = state.Employment.GetContract(contractId);
        var company = state.Companies.GetCompany(contract.CompanyId);
        Assert.NotNull(company);

        // Leave the company with enough for only half of the first wage payment.
        var treasury = state.MoneyLedger.GetBalance(company.TreasuryAccountId);
        var partialWage = new Money(contract.PayAmountMinorUnits / 2, treasury.Currency);
        state.MoneyLedger.ExternalDebit(company.TreasuryAccountId, treasury - partialWage, MoneyFlowReason.TestFixture);
        scenario.AdvanceByDays(contract.PayIntervalDays);
        var payroll = state.Employment.GetPayrollState(contractId);
        Assert.NotNull(payroll);
        var arrears = new Money(payroll.AccruedUnpaidWagesMinorUnits, treasury.Currency);
        Assert.Equal(partialWage, arrears);

        state.Employment.TerminateContract(contractId, contract.PayIntervalDays);
        state.Companies.RemovePosition(contract.JobPositionId, state.Employment);

        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        var restored = Phase3Scenario.FromSnapshot(snapshot);
        Assert.Equal(
            SimulationStateFingerprint.Compute(scenario.Engine),
            SimulationStateFingerprint.Compute(restored.Engine));
        Assert.True(restored.GetSummary().IntegrityValid);

        var restoredState = restored.Engine.State;
        var restoredContract = restoredState.Employment.GetContract(contractId);
        Assert.Equal(contract.PayIntervalDays, restoredContract.EndDayIndex);
        Assert.False(restoredState.Companies.PositionExists(contract.JobPositionId));
        var restoredPayroll = restoredState.Employment.GetPayrollState(contractId);
        Assert.NotNull(restoredPayroll);
        Assert.Equal(arrears.MinorUnits, restoredPayroll.AccruedUnpaidWagesMinorUnits);

        var personalAccount = restoredState.Population.GetPerson(contract.PersonId).PersonalAccountId;
        var initialBalance = restoredState.MoneyLedger.GetBalance(personalAccount);
        restoredState.MoneyLedger.ExternalCredit(company.TreasuryAccountId, arrears, MoneyFlowReason.TestFixture);
        restored.AdvanceByDays(1);
        Assert.Equal(initialBalance + arrears, restoredState.MoneyLedger.GetBalance(personalAccount));
        Assert.Equal(0, restoredPayroll.AccruedUnpaidWagesMinorUnits);
        Assert.True(restored.GetSummary().IntegrityValid);
    }
}
