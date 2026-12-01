using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public class CorruptedSnapshotTests
{
    private static SimulationSnapshotDto CreateValidSnapshot()
    {
        var scenario = Phase3Scenario.Create(123456);
        scenario.AdvanceByDays(30);
        return SimulationSnapshotWriter.Capture(scenario.Engine);
    }

    private static SimulationEngine CreateMatchingEngine(SimulationSnapshotDto snapshot)
    {
        return new SimulationEngine(new SimulationEngineOptions
        {
            WorldSeed = snapshot.Kernel.WorldSeed,
            Currency = new CurrencyCode(snapshot.MoneyLedger!.Currency),
        });
    }

    [Fact]
    public void FormatVersionMismatch_Throws()
    {
        var snapshot = CreateValidSnapshot();
        var corrupted = snapshot with { FormatVersion = 999 };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void ZeroOrNegativeEntityId_Throws(long invalidId)
    {
        var snapshot = CreateValidSnapshot();
        var individuals = snapshot.Population!.Individuals.ToArray();
        individuals[0] = individuals[0] with { PersonId = invalidId };
        var corrupted = snapshot with { Population = snapshot.Population with { Individuals = individuals } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void EntityIdCollision_BetweenDomains_Throws()
    {
        var snapshot = CreateValidSnapshot();
        // Give a Company the same EntityId as an individual Person
        long personId = snapshot.Population!.Individuals[0].PersonId;
        var companies = snapshot.Companies!.Companies.ToArray();
        companies[0] = companies[0] with { CompanyId = personId };
        var corrupted = snapshot with { Companies = snapshot.Companies with { Companies = companies } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void AllocatorCursor_NotGreaterThanMaxDeclared_Throws()
    {
        var snapshot = CreateValidSnapshot();
        // Set NextEntityId lower than max declared ID
        var corrupted = snapshot with { Kernel = snapshot.Kernel with { NextEntityId = 5 } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void TreasuryAccount_WrongOwner_Throws()
    {
        var snapshot = CreateValidSnapshot();
        // Point TreasuryAccountId to account owned by a person
        long personAccId = snapshot.Population!.Individuals[0].PersonalAccountId;
        var companies = snapshot.Companies!.Companies.ToArray();
        companies[0] = companies[0] with { TreasuryAccountId = personAccId };
        var corrupted = snapshot with { Companies = snapshot.Companies with { Companies = companies } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void PersonalAccount_WrongOwner_Throws()
    {
        var snapshot = CreateValidSnapshot();
        // Point person PersonalAccountId to household account
        long householdAccId = snapshot.Population!.Households[0].AccountId;
        var individuals = snapshot.Population.Individuals.ToArray();
        individuals[0] = individuals[0] with { PersonalAccountId = householdAccId };
        var corrupted = snapshot with { Population = snapshot.Population with { Individuals = individuals } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void ZeroPayPosition_Throws()
    {
        var snapshot = CreateValidSnapshot();
        var positions = snapshot.Companies!.JobPositions.ToArray();
        positions[0] = positions[0] with { PayAmountMinorUnits = 0 };
        var corrupted = snapshot with { Companies = snapshot.Companies with { JobPositions = positions } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void CurrencyMismatch_Throws()
    {
        var snapshot = CreateValidSnapshot();
        var positions = snapshot.Companies!.JobPositions.ToArray();
        positions[0] = positions[0] with { Currency = "EUR" };
        var corrupted = snapshot with { Companies = snapshot.Companies with { JobPositions = positions } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void Contract_EndDayBeforeStartDay_Throws()
    {
        var snapshot = CreateValidSnapshot();
        var contracts = snapshot.Employment!.Contracts.ToArray();
        contracts[0] = contracts[0] with { StartDayIndex = 50, EndDayIndex = 20 };
        var corrupted = snapshot with { Employment = snapshot.Employment with { Contracts = contracts } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void ActiveContract_MissingPosition_Throws()
    {
        var snapshot = CreateValidSnapshot();
        long occupiedPositionId = snapshot.Employment!.Contracts[0].JobPositionId;
        var positions = snapshot.Companies!.JobPositions
            .Where(position => position.JobPositionId != occupiedPositionId)
            .ToArray();
        var corrupted = snapshot with { Companies = snapshot.Companies with { JobPositions = positions } };
        var engine = CreateMatchingEngine(snapshot);

        var exception = Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
        Assert.Contains("references non-existent job position", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MultipleActiveContracts_OnSamePosition_Throws()
    {
        var snapshot = CreateValidSnapshot();
        var contracts = snapshot.Employment!.Contracts.ToArray();
        long activePosId = contracts[0].JobPositionId;
        // Make second active contract occupy the exact same position
        contracts[1] = contracts[1] with { JobPositionId = activePosId, EndDayIndex = -1 };
        var corrupted = snapshot with { Employment = snapshot.Employment with { Contracts = contracts } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void Contract_MissingPayroll_Throws()
    {
        var snapshot = CreateValidSnapshot();
        // Remove payroll for contract 0
        long contractId = snapshot.Employment!.Contracts[0].EmploymentContractId;
        var payrollStates = snapshot.Employment.PayrollStates
            .Where(payroll => payroll.EmploymentContractId != contractId)
            .ToArray();
        var corrupted = snapshot with { Employment = snapshot.Employment with { PayrollStates = payrollStates } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void OrphanPayroll_Throws()
    {
        var snapshot = CreateValidSnapshot();
        // Add payroll for non-existent contract
        var payrollStates = snapshot.Employment!.PayrollStates.ToArray();
        payrollStates[0] = payrollStates[0] with { EmploymentContractId = 99999 };
        var corrupted = snapshot with { Employment = snapshot.Employment with { PayrollStates = payrollStates } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void DuplicatePayroll_Throws()
    {
        var snapshot = CreateValidSnapshot();
        var payrollStates = snapshot.Employment!.PayrollStates.ToArray();
        payrollStates[1] = payrollStates[0];
        var corrupted = snapshot with { Employment = snapshot.Employment with { PayrollStates = payrollStates } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }

    [Fact]
    public void MoneySupplyAccountingMismatch_Throws()
    {
        var snapshot = CreateValidSnapshot();
        // Alter account balance without altering credits/debits
        var accounts = snapshot.MoneyLedger!.Accounts.ToArray();
        accounts[0] = accounts[0] with
        {
            BalanceMinorUnits = accounts[0].BalanceMinorUnits + 10000,
        };
        var corrupted = snapshot with { MoneyLedger = snapshot.MoneyLedger with { Accounts = accounts } };
        var engine = CreateMatchingEngine(snapshot);

        Assert.Throws<SnapshotFormatException>(() => SimulationSnapshotReader.Apply(engine, corrupted));
    }
}
