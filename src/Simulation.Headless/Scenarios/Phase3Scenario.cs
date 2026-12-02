using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Diagnostics;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Finance;
using CapitalismSim.Simulation.Core.Population;
using CapitalismSim.Simulation.Core.Properties;
using CapitalismSim.Simulation.Core.Systems;
using CapitalismSim.Simulation.Core.Time;
using CapitalismSim.Simulation.Persistence.Snapshots;

namespace CapitalismSim.Simulation.Headless.Scenarios;

/// <summary>
/// Headless demonstration of companies, employment, payroll, and the optional basic economy.
/// Builds on Phase 2 (population with basic needs) and adds:
/// - Companies with treasury accounts
/// - Job positions with compensation
/// - Employment contracts linking persons to positions
/// - PayrollSystem for wage payments
/// </summary>
/// <remarks>
/// This scenario demonstrates:
/// - CompaniesState with companies and job positions
/// - EmploymentState with contracts and payroll tracking
/// - PayrollSystem transferring wages from company treasuries to employee accounts
/// - Wage arrears when companies cannot pay
/// </remarks>
public sealed class Phase3Scenario
{
    public required SimulationEngine Engine { get; init; }
    public required HouseholdNeedsSystem NeedsSystem { get; init; }
    public required PayrollSystem PayrollSystem { get; init; }
    public required CurrencyCode Currency { get; init; }

    public static Phase3Scenario Create(
        ulong seed,
        int companyCount = 2,
        int positionsPerCompany = 5,
        int householdCount = 10,
        int personsPerHousehold = 4) =>
        RegisterSystems(CreateWorld(seed, companyCount, positionsPerCompany, householdCount, personsPerHousehold, null));

    public static Phase3Scenario CreateWithBasicEconomy(ulong seed, long initialInputs = 720, int dailyProductionLimit = 2) =>
        RegisterSystems(CreateWorld(seed, 1, 2, 2, 1, (initialInputs, dailyProductionLimit)));

    public static Phase3Scenario CreateFirstShift(ulong seed)
        => RegisterSystems(CreateFirstShiftWorld(seed, enableProfessions: false));

    public static Phase3Scenario CreateWithProfessions(ulong seed)
        => RegisterSystems(CreateFirstShiftWorld(seed, enableProfessions: true));

    public static Phase3Scenario CreateWithStudio(ulong seed)
        => RegisterSystems(CreateStudioWorld(seed));

    public static Phase3Scenario CreateWithConstruction(ulong seed)
        => RegisterSystems(CreateConstructionWorld(seed));

    public static Phase3Scenario CreateWithMarkets(ulong seed)
    {
        var engine = CreateConstructionWorld(seed);
        var state = engine.State;
        var ledger = state.MoneyLedger;
        var media = state.Media!;
        var bankId = new CompanyId(engine.EntityIds.Allocate());
        var treasury = new AccountId(engine.EntityIds.Allocate());
        ledger.CreateAccount(treasury, bankId.EntityId);
        ledger.ExternalCredit(treasury, new Money(700000, ledger.Currency), MoneyFlowReason.InitialEndowment);
        state.Companies.CreateCompany(new Company(bankId, "Banco Aurora", treasury), ledger);
        var bank = state.EnableBanking(bankId);

        EntityId MakeMortgage(string name, CompanyId buyer)
        {
            var market = state.RealEstateMarket!;
            var seller = media.DistributorId.EntityId;
            var home = state.Properties.Register(engine.EntityIds, name, seller, state.Population, state.Companies);
            market.ListForSale(state, home, seller, new Money(20000, ledger.Currency));
            return bank.FinancePurchase(engine, buyer.EntityId, home, new LoanTerms(500, 4, 4));
        }

        var first = MakeMortgage("Residencial das Garças", media.LicensorId);
        var second = MakeMortgage("Residencial da Estação", media.AcquisitionTargetId);
        SecuritiesMarket.Open(engine, media.OwnerId, state.Construction!.SupplierId, first, second);
        return RegisterSystems(engine);
    }

    private static SimulationEngine CreateConstructionWorld(ulong seed)
    {
        var engine = CreateStudioWorld(seed);
        var state = engine.State;
        var ledger = state.MoneyLedger;
        var media = state.Media!;
        var market = state.RealEstateMarket!;

        var builder = new PersonId(engine.EntityIds.Allocate());
        var wallet = new AccountId(engine.EntityIds.Allocate());
        var household = new HouseholdId(engine.EntityIds.Allocate());
        var shared = new AccountId(engine.EntityIds.Allocate());
        ledger.CreateAccount(wallet, builder.EntityId);
        ledger.CreateAccount(shared, household.EntityId);
        state.Population.CreateHousehold(household, shared);
        state.Population.AddPerson(Person.WithAge(builder, household, 35, referenceSimulationDay: 0, wallet));
        var existingHome = state.Properties.Register(engine.EntityIds, "Casa da equipe de obras", builder.EntityId, state.Population, state.Companies);
        state.Properties.MoveIn(household, existingHome, state.Population);

        var supplier = new CompanyId(engine.EntityIds.Allocate());
        var treasury = new AccountId(engine.EntityIds.Allocate());
        ledger.CreateAccount(treasury, supplier.EntityId);
        ledger.ExternalCredit(treasury, new Money(200000, ledger.Currency), MoneyFlowReason.InitialEndowment);
        state.Companies.CreateCompany(new Company(supplier, "Pedra Alta Materiais", treasury), ledger);

        var landOwner = media.LicensorId.EntityId;
        var first = state.Properties.Register(engine.EntityIds, "Lote A", landOwner, state.Population, state.Companies, PropertyUse.VacantLot);
        var second = state.Properties.Register(engine.EntityIds, "Lote B", landOwner, state.Population, state.Companies, PropertyUse.VacantLot);
        market.ListForSale(state, first, landOwner, new Money(6000, ledger.Currency));
        market.ListForSale(state, second, landOwner, new Money(8000, ledger.Currency));
        state.EnableConstruction(media.OwnerId, builder, supplier, media.DistributorId, first, second);
        return engine;
    }

    private static SimulationEngine CreateStudioWorld(ulong seed)
    {
        var engine = CreateFirstShiftWorld(seed, enableProfessions: true);
        var state = engine.State;
        var ledger = state.MoneyLedger;
        var household = new HouseholdId(engine.EntityIds.Allocate());
        var shared = new AccountId(engine.EntityIds.Allocate());
        ledger.CreateAccount(shared, household.EntityId);
        state.Population.CreateHousehold(household, shared);

        PersonId CreateCreator(int age)
        {
            var id = new PersonId(engine.EntityIds.Allocate());
            var account = new AccountId(engine.EntityIds.Allocate());
            ledger.CreateAccount(account, id.EntityId);
            state.Population.AddPerson(Person.WithAge(id, household, age, referenceSimulationDay: 0, account));
            return id;
        }

        CompanyId CreatePartner(string name, long funds)
        {
            var id = new CompanyId(engine.EntityIds.Allocate());
            var treasury = new AccountId(engine.EntityIds.Allocate());
            ledger.CreateAccount(treasury, id.EntityId);
            ledger.ExternalCredit(treasury, new Money(funds, ledger.Currency), MoneyFlowReason.InitialEndowment);
            state.Companies.CreateCompany(new Company(id, name, treasury), ledger);
            return id;
        }

        var developer = CreateCreator(28);
        var illustrator = CreateCreator(31);
        var home = state.Properties.Register(engine.EntityIds, "Casa dos criadores", developer.EntityId, state.Population, state.Companies);
        state.Properties.MoveIn(household, home, state.Population);

        var distributor = CreatePartner("Farol Distribuição", 240000);
        var licensor = CreatePartner("Quadrantes Editora", 100000);
        var target = CreatePartner("Oficina Nacre", 10000);
        state.EnableMediaBusiness(state.Professions!.WorkerId, developer, illustrator, distributor, licensor, target);
        return engine;
    }

    private static SimulationEngine CreateFirstShiftWorld(ulong seed, bool enableProfessions)
    {
        var engine = CreateWorld(seed, 1, 1, 2, 1, (720, 3), householdEndowment: 0);
        var state = engine.State;
        var company = state.Companies.GetAllCompanyIds().Single();
        var shiftPositionId = new JobPositionId(engine.EntityIds.Allocate());
        var warehouseRole = enableProfessions ? JobRoleCode.FromString("warehouse-operator") : JobRoleCode.GeneralWorker;
        state.Companies.AddPosition(new JobPosition(shiftPositionId, company, warehouseRole,
            new CompensationTerms(18000, 1, state.MoneyLedger.Currency)));

        state.EnableRealEstateMarket();
        var unemployed = state.Population.GetAllPersonIds()
            .Single(id => !state.Employment.GetActiveContractsForPerson(id).Any());
        state.EnableManualProvisioning(state.Population.GetPerson(unemployed).HouseholdId);
        foreach (var householdId in state.Population.GetAllHouseholdIds().OrderBy(id => id.EntityId.Value))
        {
            var resident = state.Population.GetHousehold(householdId)!.Members.Single();
            var home = state.Properties.Register(engine.EntityIds, $"Home {householdId.EntityId.Value}",
                resident.EntityId, state.Population, state.Companies);
            state.Properties.MoveIn(householdId, home, state.Population);
        }

        if (enableProfessions)
        {
            var courierId = new JobPositionId(engine.EntityIds.Allocate());
            state.Companies.AddPosition(new JobPosition(courierId, company, JobRoleCode.FromString("courier"),
                new CompensationTerms(24000, 1, state.MoneyLedger.Currency)));
            state.EnableProfessions(unemployed, shiftPositionId, courierId);
        }

        return engine;
    }

    public static Phase3Scenario CreateWithProperties(ulong seed) => RegisterSystems(CreatePropertyWorld(seed));

    public static Phase3Scenario CreateWithRealEstateMarket(ulong seed) => RegisterSystems(CreateRealEstateWorld(seed));

    public static Phase3Scenario CreateWithBanking(ulong seed)
    {
        var engine = CreateRealEstateWorld(seed);
        var state = engine.State;
        var currency = state.MoneyLedger.Currency;
        var seller = state.BasicEconomy!.SellerId;
        var ownerOccupied = state.Properties.GetAllProperties().Single(property => property.OwnerId != seller.EntityId);

        var bankId = new CompanyId(engine.EntityIds.Allocate());
        var treasury = new AccountId(engine.EntityIds.Allocate());
        state.MoneyLedger.CreateAccount(treasury, bankId.EntityId);
        state.MoneyLedger.ExternalCredit(treasury, new Money(2000000, currency), MoneyFlowReason.InitialEndowment);
        state.Companies.CreateCompany(new Company(bankId, "Community Bank", treasury), state.MoneyLedger);
        var bank = state.EnableBanking(bankId);

        bank.OpenSavings(engine, ownerOccupied.OwnerId);
        bank.Deposit(state, ownerOccupied.OwnerId, new Money(50000, currency));
        var forSale = state.RealEstateMarket!.GetListings().Single();
        bank.FinancePurchase(engine, ownerOccupied.OwnerId, forSale.PropertyId, new LoanTerms(500, 30, 12));
        state.Properties.MoveIn(ownerOccupied.OccupantId, forSale.PropertyId, state.Population);
        bank.Borrow(engine, seller.EntityId, new Money(60000, currency), new LoanTerms(400, 30, 6));
        return RegisterSystems(engine);
    }

    private static SimulationEngine CreateRealEstateWorld(ulong seed)
    {
        var engine = CreatePropertyWorld(seed);
        var state = engine.State;
        var market = state.EnableRealEstateMarket();
        var currency = state.MoneyLedger.Currency;
        var company = state.Companies.GetAllCompanyIds().Single();
        var homes = state.Properties.GetAllProperties().OrderBy(home => home.Id.EntityId.Value).ToArray();
        var ownerFlat = state.Properties.Register(
            engine.EntityIds, "Maple Flat", homes[0].OwnerId, state.Population, state.Companies);
        market.ListForSale(state, ownerFlat, homes[0].OwnerId, market.Quote(state, new Money(300000, currency)));
        market.Buy(state, ownerFlat, company.EntityId);
        market.ListForRent(state, homes[2].Id, company.EntityId, market.Quote(state, new Money(90000, currency)), 30, 12);
        market.SignLease(engine, homes[2].Id, homes[1].OccupantId);
        market.ListForSale(state, homes[1].Id, company.EntityId, market.Quote(state, new Money(350000, currency)));
        return engine;
    }

    private static SimulationEngine CreatePropertyWorld(ulong seed)
    {
        var engine = CreateWorld(seed, 1, 2, 2, 1, (720, 2));
        var state = engine.State;
        var population = state.Population;
        var households = population.GetAllHouseholdIds().OrderBy(id => id.EntityId.Value).ToArray();
        var resident = population.GetHousehold(households[0])!.Members.Single();
        var company = state.Companies.GetAllCompanyIds().Single();
        var firstHome = state.Properties.Register(engine.EntityIds, "Oak House", resident.EntityId, population, state.Companies);
        var secondHome = state.Properties.Register(engine.EntityIds, "Mill Apartment", company.EntityId, population, state.Companies);
        state.Properties.Register(engine.EntityIds, "Station Apartment", company.EntityId, population, state.Companies);
        state.Properties.MoveIn(households[0], firstHome, population);
        state.Properties.MoveIn(households[1], secondHome, population);
        return engine;
    }

    internal static SimulationEngine CreateWorld(
        ulong seed,
        int companyCount,
        int positionsPerCompany,
        int householdCount,
        int personsPerHousehold,
        (long InitialInputs, int DailyProductionLimit)? economySettings,
        long householdEndowment = 300000)
    {
        var currency = CurrencyCode.USD;
        var engine = new SimulationEngine(new SimulationEngineOptions
        {
            WorldSeed = seed,
            StartInstant = SimulationInstant.Epoch,
            Currency = currency,
        });

        PopulateSimulation(engine, companyCount, positionsPerCompany, householdCount, personsPerHousehold, currency, householdEndowment);
        if (economySettings is { } settings)
        {
            var seller = engine.State.Companies.GetAllCompanyIds().Single();
            engine.State.EnableBasicEconomy(seller, settings.InitialInputs, settings.DailyProductionLimit);
        }

        return engine;
    }

    internal static Phase3Scenario RegisterSystems(SimulationEngine engine)
    {
        var currency = engine.State.MoneyLedger.Currency;
        var (needsSystem, payrollSystem) = EconomicRuntime.RegisterDailySystems(engine);

        return new Phase3Scenario
        {
            Engine = engine,
            NeedsSystem = needsSystem,
            PayrollSystem = payrollSystem,
            Currency = currency,
        };
    }

    private static void PopulateSimulation(
        SimulationEngine engine,
        int companyCount,
        int positionsPerCompany,
        int householdCount,
        int personsPerHousehold,
        CurrencyCode currency,
        long householdEndowment)
    {
        var population = engine.State.Population;
        var ledger = engine.State.MoneyLedger;
        var companies = engine.State.Companies;

        // Create households and persons first
        var allPersons = new List<PersonId>();
        for (int h = 0; h < householdCount; h++)
        {
            // Create household with account
            var householdEntityId = engine.EntityIds.Allocate();
            var householdId = new HouseholdId(householdEntityId);
            var accountEntityId = engine.EntityIds.Allocate();
            var accountId = new AccountId(accountEntityId);

            population.CreateHousehold(householdId, accountId);
            ledger.CreateAccount(accountId, householdEntityId);

            // Initial endowment: $3000 per household (less than Phase 2 to simulate need for wages)
            ledger.ExternalCredit(accountId, new Money(householdEndowment, currency), MoneyFlowReason.InitialEndowment);

            // Create persons in household
            for (int p = 0; p < personsPerHousehold; p++)
            {
                var personEntityId = engine.EntityIds.Allocate();
                var personId = new PersonId(personEntityId);

                // Create personal account for the person
                var personalAccountEntityId = engine.EntityIds.Allocate();
                var personalAccountId = new AccountId(personalAccountEntityId);
                ledger.CreateAccount(personalAccountId, personEntityId);

                // Create person (age 18-65 for working adults at epoch)
                int age = 18 + (int)(h * personsPerHousehold + p) % 48;
                var person = Person.WithAge(personId, householdId, age, referenceSimulationDay: 0, personalAccountId);
                population.AddPerson(person);

                allPersons.Add(personId);
            }
        }

        // Create companies with treasury accounts
        var allPositions = new List<(CompanyId CompanyId, JobPositionId PositionId, CompensationTerms Compensation)>();
        for (int c = 0; c < companyCount; c++)
        {
            var companyEntityId = engine.EntityIds.Allocate();
            var companyId = new CompanyId(companyEntityId);
            var treasuryAccountEntityId = engine.EntityIds.Allocate();
            var treasuryAccountId = new AccountId(treasuryAccountEntityId);

            // Create treasury account first (required by CreateCompany)
            ledger.CreateAccount(treasuryAccountId, companyEntityId);
            // Initial treasury: $100,000 per company
            ledger.ExternalCredit(treasuryAccountId, new Money(10000000, currency), MoneyFlowReason.InitialEndowment);

            // Create company
            var company = new Company(companyId, $"Company-{c}", treasuryAccountId);
            companies.CreateCompany(company, ledger);

            // Create job positions
            for (int p = 0; p < positionsPerCompany; p++)
            {
                var positionEntityId = engine.EntityIds.Allocate();
                var positionId = new JobPositionId(positionEntityId);

                // Compensation: $5000/pay period (monthly), varying by position
                long payAmount = 400000 + (p * 50000); // $4000-$6500 per month
                var compensation = new CompensationTerms(payAmount, 30, currency); // 30-day pay interval

                var position = new JobPosition(positionId, companyId, JobRoleCode.GeneralWorker, compensation);
                companies.AddPosition(position);

                allPositions.Add((companyId, positionId, compensation));
            }
        }

        EconomicRuntime.RegisterEmploymentCommands(engine);

        // Hire persons for available positions using the public HirePersonCommand
        int personIndex = 0;
        foreach (var (companyId, positionId, compensation) in allPositions)
        {
            if (personIndex >= allPersons.Count)
                break;

            var personId = allPersons[personIndex++];

            engine.Commands.Dispatch(new HirePersonCommand
            {
                PersonId = personId,
                JobPositionId = positionId,
                StartDayIndex = 0,
            });
        }
    }

    /// <summary>
    /// Advances the simulation by the given number of simulated days.
    /// </summary>
    public void AdvanceByDays(int days)
    {
        Engine.AdvanceBy(SimulationDuration.FromDays(days));
    }

    /// <summary>
    /// Restores a Phase3Scenario from a snapshot, including system re-registration.
    /// </summary>
    public static Phase3Scenario FromSnapshot(SimulationSnapshotDto snapshot)
    {
        var engine = SimulationSnapshotReader.Restore(snapshot);
        EconomicRuntime.RegisterEmploymentCommands(engine);
        return RegisterSystems(engine);
    }

    /// <summary>
    /// Validates full simulation integrity for Phase 3.
    /// </summary>
    public (bool IsValid, IReadOnlyList<string> Violations) ValidateIntegrity()
    {
        var violations = new List<string>();

        var popResult = Engine.State.Population.ValidateIntegrity(Engine.State.MoneyLedger);
        if (!popResult.IsValid)
        {
            violations.AddRange(popResult.Violations);
        }

        var compResult = Engine.State.Companies.ValidateIntegrity(Engine.State.MoneyLedger);
        if (!compResult.IsValid)
        {
            violations.AddRange(compResult.Violations);
        }

        var empResult = Engine.State.Employment.ValidateIntegrity(Engine.State.Population, Engine.State.Companies);
        if (!empResult.IsValid)
        {
            violations.AddRange(empResult.Violations);
        }

        if (Engine.State.Properties.Count > 0)
        {
            violations.AddRange(Engine.State.Properties.FindInvalidReferences(Engine.State.Population, Engine.State.Companies));
        }

        if (!Engine.State.MoneyLedger.VerifySupplyAccounting())
        {
            violations.Add("Money ledger supply accounting invariant violated.");
        }

        var ledger = Engine.State.MoneyLedger;
        var population = Engine.State.Population;
        var companies = Engine.State.Companies;
        var employment = Engine.State.Employment;

        // Account ownership checks
        foreach (var personId in population.GetAllPersonIds())
        {
            var person = population.GetPerson(personId);
            if (!person.PersonalAccountId.IsNone)
            {
                if (!ledger.AccountExists(person.PersonalAccountId))
                {
                    violations.Add($"Person {personId} personal account {person.PersonalAccountId} missing in ledger.");
                }
                else if (ledger.GetOwner(person.PersonalAccountId) != person.Id.EntityId)
                {
                    violations.Add($"Person {personId} personal account {person.PersonalAccountId} owned by {ledger.GetOwner(person.PersonalAccountId)}, expected {person.Id.EntityId}.");
                }
            }
        }

        foreach (var householdId in population.GetAllHouseholdIds())
        {
            var household = population.GetHousehold(householdId);
            if (household is not null)
            {
                if (!ledger.AccountExists(household.AccountId))
                {
                    violations.Add($"Household {householdId} account {household.AccountId} missing in ledger.");
                }
                else if (ledger.GetOwner(household.AccountId) != household.Id.EntityId)
                {
                    violations.Add($"Household {householdId} account {household.AccountId} owned by {ledger.GetOwner(household.AccountId)}, expected {household.Id.EntityId}.");
                }
            }
        }

        foreach (var companyId in companies.GetAllCompanyIds())
        {
            var company = companies.GetCompany(companyId);
            if (company is not null)
            {
                if (!ledger.AccountExists(company.TreasuryAccountId))
                {
                    violations.Add($"Company {companyId} treasury account {company.TreasuryAccountId} missing in ledger.");
                }
                else if (ledger.GetOwner(company.TreasuryAccountId) != company.Id.EntityId)
                {
                    violations.Add($"Company {companyId} treasury account {company.TreasuryAccountId} owned by {ledger.GetOwner(company.TreasuryAccountId)}, expected {company.Id.EntityId}.");
                }
            }
        }

        // Position occupancy checks
        foreach (var positionId in companies.GetAllPositionIds())
        {
            var occupyingContractId = employment.GetOccupyingContractId(positionId);
            if (!occupyingContractId.IsNone)
            {
                var contract = employment.GetContract(occupyingContractId);
                if (contract.IsNone || !contract.IsActive || contract.JobPositionId != positionId)
                {
                    violations.Add($"Position {positionId} occupied by invalid contract {occupyingContractId}.");
                }
            }
        }

        // Payroll validity checks
        foreach (var contractId in employment.GetAllContractIds())
        {
            var payroll = employment.GetPayrollState(contractId);
            if (payroll is null)
            {
                violations.Add($"Contract {contractId} has no payroll state.");
            }
            else
            {
                if (payroll.AccruedUnpaidWagesMinorUnits < 0)
                {
                    violations.Add($"Contract {contractId} has negative unpaid wages: {payroll.AccruedUnpaidWagesMinorUnits}.");
                }
                if (payroll.ConsecutiveMissedPayPeriods < 0)
                {
                    violations.Add($"Contract {contractId} has negative missed pay periods: {payroll.ConsecutiveMissedPayPeriods}.");
                }
            }
        }

        return (violations.Count == 0, violations);
    }

    /// <summary>
    /// Gets a summary of the current simulation state.
    /// </summary>
    public Phase3Summary GetSummary()
    {
        var population = Engine.State.Population;
        var ledger = Engine.State.MoneyLedger;
        var companies = Engine.State.Companies;
        var employment = Engine.State.Employment;

        long totalHouseholdSharedBalance = 0;
        int totalPersons = 0;

        foreach (var householdId in population.GetAllHouseholdIds())
        {
            var household = population.GetHousehold(householdId);
            if (household is null) continue;

            var balance = ledger.GetBalance(household.AccountId);
            totalHouseholdSharedBalance += balance.MinorUnits;
            totalPersons += household.MemberCount;
        }

        long totalPersonalBalance = 0;
        foreach (var personId in population.GetAllPersonIds())
        {
            var person = population.GetPerson(personId);
            if (!person.PersonalAccountId.IsNone)
            {
                totalPersonalBalance += ledger.GetBalance(person.PersonalAccountId).MinorUnits;
            }
        }

        long totalTreasuryBalance = 0;
        foreach (var companyId in companies.GetAllCompanyIds())
        {
            var company = companies.GetCompany(companyId);
            if (company is null) continue;

            var balance = ledger.GetBalance(company.TreasuryAccountId);
            totalTreasuryBalance += balance.MinorUnits;
        }

        long totalUnpaidWages = 0;
        int contractsInArrears = 0;
        int terminatedContracts = 0;
        foreach (var contractId in employment.GetAllContractIds())
        {
            var contract = employment.GetContract(contractId);
            if (!contract.IsActive)
            {
                terminatedContracts++;
            }

            var payroll = employment.GetPayrollState(contractId);
            if (payroll is not null && payroll.AccruedUnpaidWagesMinorUnits > 0)
            {
                totalUnpaidWages += payroll.AccruedUnpaidWagesMinorUnits;
                contractsInArrears++;
            }
        }

        long aggregateCohortPopulation = 0;
        foreach (var cohortId in population.GetAllCohortIds())
        {
            var cohort = population.GetCohort(cohortId);
            aggregateCohortPopulation += cohort.Count;
        }

        var (integrityValid, integrityViolations) = ValidateIntegrity();

        return new Phase3Summary
        {
            TotalHouseholds = population.HouseholdCount,
            DetailedPersons = population.IndividualCount,
            AggregatePopulation = aggregateCohortPopulation,
            TotalPersons = totalPersons,
            TotalCompanies = companies.CompanyCount,
            TotalJobPositions = companies.PositionCount,
            TotalContracts = employment.ContractCount,
            ActiveContracts = employment.ActiveContractCount,
            TerminatedContracts = terminatedContracts,
            TotalHouseholdSharedBalance = new Money(totalHouseholdSharedBalance, Currency),
            TotalPersonalBalance = new Money(totalPersonalBalance, Currency),
            TotalCompanyTreasury = new Money(totalTreasuryBalance, Currency),
            TotalLedgerBalance = ledger.GetTotalBalance(),
            TotalExternalCredits = ledger.TotalExternalCredits,
            TotalExternalDebits = ledger.TotalExternalDebits,
            TotalUnpaidWages = new Money(totalUnpaidWages, Currency),
            ContractsInArrears = contractsInArrears,
            SupplyAccountingValid = ledger.VerifySupplyAccounting(),
            IntegrityValid = integrityValid,
            IntegrityViolations = integrityViolations,
            CanonicalFingerprint = SimulationStateFingerprint.Compute(Engine),
        };
    }
}

/// <summary>
/// Summary statistics for Phase 3 scenario.
/// </summary>
public sealed record Phase3Summary
{
    public required int TotalHouseholds { get; init; }
    public required int DetailedPersons { get; init; }
    public required long AggregatePopulation { get; init; }
    public required int TotalPersons { get; init; }
    public required int TotalCompanies { get; init; }
    public required int TotalJobPositions { get; init; }
    public required int TotalContracts { get; init; }
    public required int ActiveContracts { get; init; }
    public required int TerminatedContracts { get; init; }
    public required Money TotalHouseholdSharedBalance { get; init; }
    public required Money TotalPersonalBalance { get; init; }
    public required Money TotalCompanyTreasury { get; init; }
    public required Money TotalLedgerBalance { get; init; }
    public required Money TotalExternalCredits { get; init; }
    public required Money TotalExternalDebits { get; init; }
    public required Money TotalUnpaidWages { get; init; }
    public required int ContractsInArrears { get; init; }
    public required bool SupplyAccountingValid { get; init; }
    public required bool IntegrityValid { get; init; }
    public required IReadOnlyList<string> IntegrityViolations { get; init; }
    public required string CanonicalFingerprint { get; init; }

    /// <summary>
    /// Backward-compatibility property representing household shared balance.
    /// </summary>
    public Money TotalHouseholdMoneySupply => TotalHouseholdSharedBalance;
}
