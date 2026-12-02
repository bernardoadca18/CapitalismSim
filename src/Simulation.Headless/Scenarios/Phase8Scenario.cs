using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Finance;
using CapitalismSim.Simulation.Core.Population;
using CapitalismSim.Simulation.Core.Time;
using CapitalismSim.Simulation.Persistence.Snapshots;

namespace CapitalismSim.Simulation.Headless.Scenarios;

public enum StressProfile
{
    Local,
    Regional,
    Population,
    Churn,
}

/// <summary>Drives the normal simulation with a deterministic external stress schedule.</summary>
public sealed class Phase8Scenario
{
    private const int ShockDay = 29;
    private const int RotationInterval = 30;
    private static readonly long SecondsPerDay = SimulationDuration.FromDays(1).TotalSeconds;
    private readonly CompanyId _affectedEmployer;
    private readonly Phase3Scenario _domain;

    private Phase8Scenario(Phase3Scenario domain)
    {
        _domain = domain;
        var state = Engine.State;
        if (state.Banking is null || state.BasicEconomy is null || state.RealEstateMarket is null)
        {
            throw new SnapshotFormatException("The stress scenario requires banking, production, and real estate.");
        }

        _affectedEmployer = state.Companies.GetAllCompanyIds()
            .Where(id => id != state.Banking.BankId && id != state.BasicEconomy.SellerId)
            .MinBy(id => id.EntityId.Value);
        if (_affectedEmployer.IsNone)
        {
            throw new SnapshotFormatException("The stress scenario needs a separate employer and producer.");
        }

        Engine.Commands.RegisterHandler(new TerminateEmploymentCommandHandler(state.Employment));
    }

    public SimulationEngine Engine => _domain.Engine;

    public static Phase8Scenario Create(ulong seed, StressProfile profile)
    {
        var (companies, workersPerCompany, cohorts) = profile switch
        {
            StressProfile.Local => (2, 6, 0),
            StressProfile.Regional => (64, 32, 0),
            StressProfile.Population => (16, 16, 1024),
            StressProfile.Churn => (16, 32, 32),
            _ => throw new ArgumentOutOfRangeException(nameof(profile)),
        };

        int householdCount = companies * workersPerCompany;
        var engine = Phase3Scenario.CreateWorld(seed, companies, workersPerCompany, householdCount, 1, null);
        var state = engine.State;
        var currency = state.MoneyLedger.Currency;
        var companyIds = state.Companies.GetAllCompanyIds().OrderBy(id => id.EntityId.Value).ToArray();
        var producer = companyIds[1];

        state.EnableBasicEconomy(producer, householdCount * 1200L, householdCount);
        for (int i = 0; i < cohorts; i++)
        {
            var id = new PopulationCohortId(engine.EntityIds.Allocate());
            state.Population.SetCohort(new PopulationCohort(id, 10000, HouseholdId.None));
        }

        var bankId = new CompanyId(engine.EntityIds.Allocate());
        var treasury = new AccountId(engine.EntityIds.Allocate());
        state.MoneyLedger.CreateAccount(treasury, bankId.EntityId);
        state.MoneyLedger.ExternalCredit(treasury, new Money(householdCount * 1000000L, currency), MoneyFlowReason.InitialEndowment);
        state.Companies.CreateCompany(new Company(bankId, "Regional Bank", treasury), state.MoneyLedger);
        var bank = state.EnableBanking(bankId);
        var market = state.EnableRealEstateMarket();
        bank.Borrow(engine, producer.EntityId, new Money(600000, currency), new LoanTerms(400, 30, 24));
        bank.OpenSavings(engine, producer.EntityId);
        bank.Deposit(state, producer.EntityId, new Money(50000, currency));

        int index = 0;
        foreach (var householdId in state.Population.GetAllHouseholdIds().OrderBy(id => id.EntityId.Value))
        {
            var household = state.Population.GetHousehold(householdId)!;
            var resident = household.Members.Single().EntityId;
            var owner = index % 4 == 3 ? resident : producer.EntityId;
            var property = state.Properties.Register(
                engine.EntityIds, $"Residence {householdId.EntityId.Value}", owner, state.Population, state.Companies);
            switch (index % 4)
            {
                case 0:
                    market.ListForSale(state, property, owner, new Money(315000, currency));
                    bank.FinancePurchase(engine, resident, property, new LoanTerms(500, 30, 48));
                    state.Properties.MoveIn(householdId, property, state.Population);
                    break;
                case 1:
                case 2:
                    market.ListForRent(state, property, owner, new Money(240000, currency), 30, 48);
                    market.SignLease(engine, property, householdId);
                    break;
                default:
                    state.Properties.MoveIn(householdId, property, state.Population);
                    break;
            }

            index++;
        }

        return new Phase8Scenario(Phase3Scenario.RegisterSystems(engine));
    }

    public static Phase8Scenario FromSnapshot(SimulationSnapshotDto snapshot) =>
        new(Phase3Scenario.FromSnapshot(snapshot));

    public Phase3Summary GetSummary() => _domain.GetSummary();

    /// <summary>Applies inputs after the scheduled ticks on each boundary day, including a save on that day.</summary>
    public long AdvanceByDays(int days, bool applyLiquidityShock = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        var target = Engine.Clock.Current + SimulationDuration.FromDays(days);
        long targetDay = target.TotalSeconds / SecondsPerDay;
        long executed = 0;
        while (Engine.Clock.Current < target)
        {
            long currentDay = Engine.Clock.Current.TotalSeconds / SecondsPerDay;
            long nextRotation = (Math.Max(0, currentDay - 1) / RotationInterval + 1) * RotationInterval + 1;
            bool shock = applyLiquidityShock && currentDay < ShockDay;
            long nextDay = shock ? ShockDay : nextRotation;
            if (nextDay > targetDay)
            {
                return executed + Engine.AdvanceTo(target);
            }

            executed += Engine.AdvanceTo(new SimulationInstant(nextDay * SecondsPerDay));
            if (shock)
            {
                ApplyLiquidityShock();
            }
            else
            {
                RotateWorkers(nextDay);
            }
        }

        return executed;
    }

    private void ApplyLiquidityShock()
    {
        var state = Engine.State;
        var ledger = state.MoneyLedger;
        var employer = state.Companies.GetCompany(_affectedEmployer)!;
        var bank = state.Companies.GetCompany(state.Banking!.BankId)!;
        // The external scenario input is a one-off settlement to the bank.
        ledger.Transfer(employer.TreasuryAccountId, bank.TreasuryAccountId, ledger.GetBalance(employer.TreasuryAccountId));
    }

    private void RotateWorkers(long day)
    {
        var employment = Engine.State.Employment;
        var rotation = employment.GetAllContractIds()
            .Where(id => employment.GetContract(id).IsActive)
            .OrderBy(id => id.EntityId.Value)
            .Where((_, index) => index % 8 == 0)
            .Select(employment.GetContract)
            .ToArray();
        foreach (var contract in rotation)
        {
            Engine.Commands.Dispatch(new TerminateEmploymentCommand { ContractId = contract.Id, EndDayIndex = day });
        }

        for (int index = 0; index < rotation.Length; index++)
        {
            var worker = rotation[(index + 1) % rotation.Length].PersonId;
            Engine.Commands.Dispatch(new HirePersonCommand
            {
                PersonId = worker,
                JobPositionId = rotation[index].JobPositionId,
                StartDayIndex = day,
            });
        }
    }
}
