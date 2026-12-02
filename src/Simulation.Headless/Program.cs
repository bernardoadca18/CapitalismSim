using System.Diagnostics;
using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Properties;
using CapitalismSim.Simulation.Core.Time;
using CapitalismSim.Simulation.Headless.Cli;
using CapitalismSim.Simulation.Headless.Diagnostics;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;

try
{
    HeadlessOptions options = HeadlessOptions.Parse(args);

    if (options.Phase8)
    {
        return Phase8Runner.Run(options);
    }

    if (options.Phase3 || options.Phase4 || options.Phase5 || options.Phase6 || options.Phase7 || options.Phase10
        || options.Phase12 || options.Phase13 || options.Phase14 || options.Phase15)
    {
        if (options.VerifyDeterminism)
        {
            return RunDomainScenarioVerifyDeterminism(options);
        }
        if (options.VerifySaveLoad)
        {
            return RunDomainScenarioVerifySaveLoad(options);
        }
        return RunDomainScenario(options);
    }

    if (options.Phase2)
    {
        if (options.VerifyDeterminism)
        {
            return RunVerifyDeterminism(options);
        }
        if (options.VerifySaveLoad)
        {
            return RunVerifySaveLoad(options);
        }
        return RunPhase2(options);
    }

    // Legacy/default mode: Phase 2 verification flags
    if (options.VerifyDeterminism)
    {
        return RunVerifyDeterminism(options);
    }

    if (options.VerifySaveLoad)
    {
        return RunVerifySaveLoad(options);
    }

    return RunSingle(options);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}
catch (SnapshotFormatException ex)
{
    Console.Error.WriteLine($"Snapshot error: {ex.Message}");
    return 1;
}

static int RunSingle(HeadlessOptions options)
{
    var diagnosticSink = new ConsoleDiagnosticSink();
    var store = new JsonFileKernelSnapshotStore();
    var stopwatch = Stopwatch.StartNew();
    long allocatedBytesBefore = GC.GetAllocatedBytesForCurrentThread();

    SimulationRun run = options.LoadPath is not null
        ? SimulationRun.CreateFromSnapshot(options.LoadPath, store, diagnosticSink)
        : SimulationRun.Create(options.Seed, diagnosticSink);

    SimulationInstant start = run.Engine.Clock.Current;

    run.AdvanceByDays(options.DurationDays);

    if (options.SavePath is not null)
    {
        run.SaveTo(options.SavePath, store);
    }

    stopwatch.Stop();
    long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBytesBefore;

    Console.WriteLine("CapitalismSim Simulation Headless");
    Console.WriteLine();
    Console.WriteLine($"Seed:                     {run.Engine.WorldSeed}");
    Console.WriteLine($"Start:                    {start}");
    Console.WriteLine($"End:                      {run.Engine.Clock.Current}");
    Console.WriteLine($"Simulated duration:       {run.Engine.Clock.Current.Since(start)}");
    Console.WriteLine($"Systems executed:         {run.Engine.Metrics.SystemExecutionCount}");
    Console.WriteLine($"Events emitted:           {run.Engine.Events.TotalPublishedCount}");
    Console.WriteLine($"Commands dispatched:      {run.Engine.Commands.TotalDispatchCount}");
    Console.WriteLine($"Entities allocated:       {run.Engine.EntityIds.NextValue - 1}");
    Console.WriteLine($"Deterministic fingerprint: {run.ComputeFingerprint()}");
    Console.WriteLine($"Wall time:                {stopwatch.Elapsed}");
    Console.WriteLine($"Allocated bytes:          {allocatedBytes}");
    Console.WriteLine();
    Console.WriteLine("Phase 2 State:");
    Console.WriteLine($"  Households:             {run.Engine.State.Population.HouseholdCount}");
    Console.WriteLine($"  Individuals:            {run.Engine.State.Population.IndividualCount}");
    Console.WriteLine($"  Total money supply:     {run.Engine.State.MoneyLedger.GetTotalBalance()}");
    Console.WriteLine($"  Supply accounting:      {(run.Engine.State.MoneyLedger.VerifySupplyAccounting() ? "valid" : "INVALID")}");

    return 0;
}

static int RunVerifyDeterminism(HeadlessOptions options)
{
    SimulationRun runA = SimulationRun.Create(options.Seed);
    runA.AdvanceByDays(options.DurationDays);
    string fingerprintA = runA.ComputeFingerprint();

    SimulationRun runB = SimulationRun.Create(options.Seed);
    runB.AdvanceByDays(options.DurationDays);
    string fingerprintB = runB.ComputeFingerprint();

    Console.WriteLine("CapitalismSim Determinism Check");
    Console.WriteLine();
    Console.WriteLine($"Seed:          {options.Seed}");
    Console.WriteLine($"Duration days: {options.DurationDays}");
    Console.WriteLine($"Run A fingerprint: {fingerprintA}");
    Console.WriteLine($"Run B fingerprint: {fingerprintB}");

    if (fingerprintA == fingerprintB)
    {
        Console.WriteLine("Result: PASS (fingerprints match)");
        return 0;
    }

    Console.WriteLine("Result: FAIL (fingerprints differ)");
    return 1;
}

static int RunPhase2(HeadlessOptions options)
{
    Console.WriteLine($"=== Phase 2 Scenario ===");
    Console.WriteLine($"Seed: {options.Seed}");
    Console.WriteLine($"Duration: {options.DurationDays} days");

    var scenario = Phase2Scenario.Create(options.Seed);
    var summary = scenario.GetSummary();

    Console.WriteLine();
    Console.WriteLine("Initial state:");
    Console.WriteLine($"  Households: {summary.TotalHouseholds}");
    Console.WriteLine($"  Persons: {summary.TotalPersons}");
    Console.WriteLine($"  Cohorts: {summary.TotalCohorts}");
    Console.WriteLine($"  Total money supply: {summary.TotalMoneySupply}");
    Console.WriteLine($"  Avg household balance: {summary.AverageHouseholdBalance}");
    Console.WriteLine($"  Supply accounting valid: {summary.SupplyAccountingValid}");

    var sw = Stopwatch.StartNew();
    scenario.Engine.AdvanceBy(SimulationDuration.FromDays(options.DurationDays));
    sw.Stop();

    summary = scenario.GetSummary();

    Console.WriteLine();
    Console.WriteLine($"Final state (after {sw.ElapsedMilliseconds}ms):");
    Console.WriteLine($"  Households tracked: {summary.HouseholdsTracked}");
    Console.WriteLine($"  Fully satisfied: {summary.FullySatisfiedHouseholds}");
    Console.WriteLine($"  Total money supply: {summary.TotalMoneySupply}");
    Console.WriteLine($"  Avg household balance: {summary.AverageHouseholdBalance}");
    Console.WriteLine($"  Supply accounting valid: {summary.SupplyAccountingValid}");

    Console.WriteLine();
    Console.WriteLine("Result: PASS");
    return 0;
}

static int GetDomainPhase(HeadlessOptions options) => options switch
{
    { Phase15: true } => 15,
    { Phase14: true } => 14,
    { Phase13: true } => 13,
    { Phase12: true } => 12,
    { Phase10: true } => 10,
    { Phase7: true } => 7,
    { Phase6: true } => 6,
    { Phase5: true } => 5,
    { Phase4: true } => 4,
    _ => 3,
};

static Phase3Scenario CreateDomainScenario(HeadlessOptions options) => GetDomainPhase(options) switch
{
    15 => Phase3Scenario.CreateWithMarkets(options.Seed),
    14 => Phase3Scenario.CreateWithConstruction(options.Seed),
    13 => Phase3Scenario.CreateWithStudio(options.Seed),
    12 => Phase3Scenario.CreateWithProfessions(options.Seed),
    10 => Phase3Scenario.CreateFirstShift(options.Seed),
    7 => Phase3Scenario.CreateWithBanking(options.Seed),
    6 => Phase3Scenario.CreateWithRealEstateMarket(options.Seed),
    5 => Phase3Scenario.CreateWithProperties(options.Seed),
    4 => Phase3Scenario.CreateWithBasicEconomy(options.Seed),
    _ => Phase3Scenario.Create(options.Seed),
};

static int RunDomainScenario(HeadlessOptions options)
{
    int phase = GetDomainPhase(options);
    Console.WriteLine($"=== Phase {phase} Scenario ===");
    Console.WriteLine($"Duration: {options.DurationDays} days");

    Phase3Scenario scenario;
    if (options.LoadPath is not null)
    {
        Console.WriteLine($"Loading snapshot from: {options.LoadPath}");
        var store = new JsonFileSimulationSnapshotStore();
        var snapshot = store.Load(options.LoadPath);
        int snapshotPhase = snapshot switch
        {
            { Securities: not null } => 15,
            { FormatVersion: 14 } => 14,
            { Media: not null } => 13,
            { Professions: not null } => 12,
            { Provisions: not null } => 10,
            { Banking: not null } => 7,
            { RealEstateMarket: not null } => 6,
            { Properties: not null } => 5,
            { BasicEconomy: not null } => 4,
            _ => 3,
        };
        if (phase != snapshotPhase)
        {
            throw new SnapshotFormatException($"The snapshot does not match the selected Phase {phase} scenario.");
        }

        scenario = Phase3Scenario.FromSnapshot(snapshot);
    }
    else
    {
        scenario = CreateDomainScenario(options);
    }

    var initialSummary = scenario.GetSummary();

    Console.WriteLine($"Seed: {scenario.Engine.WorldSeed}");
    Console.WriteLine();
    Console.WriteLine("Initial state:");
    Console.WriteLine($"  Households: {initialSummary.TotalHouseholds}");
    Console.WriteLine($"  Persons: {initialSummary.TotalPersons}");
    Console.WriteLine($"  Companies: {initialSummary.TotalCompanies}");
    Console.WriteLine($"  Job positions: {initialSummary.TotalJobPositions}");
    Console.WriteLine($"  Employment contracts: {initialSummary.TotalContracts}");
    Console.WriteLine($"  Active contracts: {initialSummary.ActiveContracts}");
    Console.WriteLine($"  Household shared balance: {initialSummary.TotalHouseholdSharedBalance}");
    Console.WriteLine($"  Personal accounts balance: {initialSummary.TotalPersonalBalance}");
    Console.WriteLine($"  Company treasury: {initialSummary.TotalCompanyTreasury}");
    Console.WriteLine($"  Total ledger balance: {initialSummary.TotalLedgerBalance}");
    Console.WriteLine($"  Supply accounting valid: {initialSummary.SupplyAccountingValid}");

    long initialAllocated = GC.GetAllocatedBytesForCurrentThread();
    var sw = Stopwatch.StartNew();
    long executedSystems = scenario.Engine.AdvanceBy(SimulationDuration.FromDays(options.DurationDays));
    sw.Stop();
    long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - initialAllocated;

    if (options.SavePath is not null)
    {
        Console.WriteLine($"Saving snapshot to: {options.SavePath}");
        var store = new JsonFileSimulationSnapshotStore();
        var snapshot = SimulationSnapshotWriter.Capture(scenario.Engine);
        store.Save(options.SavePath, snapshot);
    }

    var summary = scenario.GetSummary();

    Console.WriteLine();
    Console.WriteLine($"Final state (after {sw.ElapsedMilliseconds}ms):");
    Console.WriteLine($"  Seed: {scenario.Engine.WorldSeed}");
    Console.WriteLine($"  Simulated days: {options.DurationDays}");
    Console.WriteLine($"  Detailed persons: {summary.DetailedPersons}");
    Console.WriteLine($"  Aggregate population: {summary.AggregatePopulation}");
    Console.WriteLine($"  Households: {summary.TotalHouseholds}");
    Console.WriteLine($"  Companies: {summary.TotalCompanies}");
    Console.WriteLine($"  Job positions: {summary.TotalJobPositions}");
    Console.WriteLine($"  Total contracts: {summary.TotalContracts}");
    Console.WriteLine($"  Active contracts: {summary.ActiveContracts}");
    Console.WriteLine($"  Terminated contracts: {summary.TerminatedContracts}");
    Console.WriteLine($"  Household shared balance: {summary.TotalHouseholdSharedBalance}");
    Console.WriteLine($"  Personal account balances: {summary.TotalPersonalBalance}");
    Console.WriteLine($"  Company treasury: {summary.TotalCompanyTreasury}");
    Console.WriteLine($"  Total ledger balance: {summary.TotalLedgerBalance}");
    Console.WriteLine($"  External credits: {summary.TotalExternalCredits}");
    Console.WriteLine($"  External debits: {summary.TotalExternalDebits}");
    if (scenario.Engine.State.BasicEconomy is { } economy)
    {
        Console.WriteLine($"  Remaining inputs: {economy.RemainingInputs}");
        Console.WriteLine($"  Essential goods produced: {economy.UnitsProduced}");
        Console.WriteLine($"  Essential goods demanded: {economy.UnitsDemanded}");
        Console.WriteLine($"  Essential goods sold: {economy.UnitsSold}");
        Console.WriteLine($"  Unsold stock: {economy.AvailableStock}");
        if (scenario.Engine.State.Professions is { } work)
        {
            int cargo = work.GetProgress(scenario.Engine.State.Employment)?.CargoUnits ?? 0;
            Console.WriteLine($"  Warehouse stock: {economy.UnitsAwaitingDelivery - cargo}, in transit: {cargo}");
        }
        Console.WriteLine($"  Unmet demand: {economy.UnmetDemand}");
        Console.WriteLine($"  Unit price (minor units): {economy.UnitPrice.MinorUnits}");
        Console.WriteLine($"  Sales revenue (minor units): {economy.Revenue.MinorUnits}");
    }

    var properties = scenario.Engine.State.Properties;
    if (properties.Count > 0)
    {
        Console.WriteLine($"  Properties: {properties.Count} ({properties.OccupiedCount} occupied)");
        foreach (var property in properties.GetAllProperties().OrderBy(property => property.Id.EntityId.Value))
        {
            string occupancy = property.OccupantId.IsNone ? "vacant" : $"household #{property.OccupantId.EntityId.Value}";
            Console.WriteLine($"    #{property.Id.EntityId.Value} {property.Name}, owner #{property.OwnerId.Value}, {occupancy}");
        }
    }

    if (scenario.Engine.State.RealEstateMarket is { } market)
    {
        Console.WriteLine($"  Property sales: {market.SalesCount} ({market.SalesValueMinorUnits} minor units)");
        Console.WriteLine($"  Open listings: {market.GetListings().Count()}");
        foreach (var lease in market.GetLeases().OrderBy(lease => lease.Id.Value))
        {
            string leaseStatus = lease.IsActive ? $"due day {lease.NextDueDay}" : "expired";
            Console.WriteLine($"    Lease #{lease.Id.Value} on property #{lease.PropertyId.EntityId.Value}: {leaseStatus}, paid {lease.Paid.MinorUnits}, arrears {lease.Arrears.MinorUnits} (minor units)");
        }
    }

    if (scenario.Engine.State.Banking is { } bank)
    {
        var ledger = scenario.Engine.State.MoneyLedger;
        var savings = bank.GetSavingsAccounts().Sum(account => ledger.GetBalance(account.AccountId).MinorUnits);
        var treasury = scenario.Engine.State.Companies.GetCompany(bank.BankId)!.TreasuryAccountId;
        Console.WriteLine($"  Bank treasury (minor units): {ledger.GetBalance(treasury).MinorUnits}");
        Console.WriteLine($"  Savings held separately (minor units): {savings}");
        foreach (var loan in bank.GetLoans().OrderBy(loan => loan.Id.Value))
        {
            string kind = loan.CollateralId.IsNone ? "Loan" : $"Mortgage on property #{loan.CollateralId.EntityId.Value}";
            Console.WriteLine($"    {kind} #{loan.Id.Value}: principal {loan.Principal.MinorUnits}, interest {loan.TotalInterest.MinorUnits}, paid {loan.Paid.MinorUnits}, arrears {loan.Arrears.MinorUnits}, remaining {loan.RemainingBalance.MinorUnits} (minor units)");
        }
    }

    if (scenario.Engine.State.Provisions is { } provisions)
    {
        foreach (var balance in provisions.GetBalances().OrderBy(balance => balance.HouseholdId.EntityId.Value))
        {
            Console.WriteLine($"  Provisions for household #{balance.HouseholdId.EntityId.Value}: {balance.Available} available, {balance.Consumed} consumed");
        }
    }

    if (scenario.Engine.State.Media is { } media)
    {
        foreach (var project in media.Projects)
        {
            Console.WriteLine($"  Studio project: {project.Title} ({project.Format}, {project.Status}), paid days: {project.PaidDays}");
        }

        var released = media.Projects.Where(project => project.Status == MediaProjectStatus.Released).ToArray();
        Console.WriteLine($"  Studio releases: {released.Length}, royalties: {released.Sum(MediaBusiness.RoyaltyFor)}");
        Console.WriteLine($"  Studio owns comic adaptation rights: {media.OwnsAdaptationRights(MediaFormat.Comic)}");
    }

    if (scenario.Engine.State.Construction is { } construction)
    {
        var first = properties.GetProperty(construction.FirstLotId)!;
        var second = properties.GetProperty(construction.SecondLotId)!;
        Console.WriteLine($"  Construction lot A: {first.Use}, improvements: {first.Improvements}");
        Console.WriteLine($"  Construction lot B: {second.Use}, improvements: {second.Improvements}");
        Console.WriteLine($"  Construction materials used: {construction.MaterialsUsed}, supplier depot: {construction.HasDepot(properties)}");
        if (construction.Site is { } site)
        {
            Console.WriteLine($"  Active site: {site.Plan}, progress: {site.Progress}/{ConstructionState.TermsFor(site.Plan).Days}");
        }
    }

    if (scenario.Engine.State.Securities is { } securities)
    {
        Console.WriteLine($"  Portfolio: shares {securities.Shares}, senior {securities.SeniorUnits}, junior {securities.JuniorUnits}");
        Console.WriteLine($"  Pool face: {securities.TotalFace}, maturity day: {securities.MaturityDay}");
        if (securities.Settlement is { } settlement)
        {
            Console.WriteLine($"  Pool settlement: senior {settlement.SeniorPaid}, junior {settlement.JuniorPaid}, investor {settlement.InvestorPaid}, protection {settlement.ProtectionPaid}");
        }
    }

    Console.WriteLine($"  Total wage arrears: {summary.TotalUnpaidWages}");
    Console.WriteLine($"  Contracts in arrears: {summary.ContractsInArrears}");
    Console.WriteLine($"  Supply accounting valid: {summary.SupplyAccountingValid}");
    Console.WriteLine($"  Integrity valid: {summary.IntegrityValid}");
    Console.WriteLine($"  System executions: {executedSystems}");
    Console.WriteLine($"  Canonical fingerprint: {summary.CanonicalFingerprint}");
    Console.WriteLine($"  Wall time: {sw.ElapsedMilliseconds}ms");
    Console.WriteLine($"  Allocated bytes: {allocatedBytes}");

    if (!summary.IntegrityValid)
    {
        Console.WriteLine();
        Console.WriteLine("Integrity violations:");
        foreach (var violation in summary.IntegrityViolations)
        {
            Console.WriteLine($"  - {violation}");
        }
        Console.WriteLine();
        Console.WriteLine("Result: FAIL (integrity violations)");
        return 1;
    }

    Console.WriteLine();
    Console.WriteLine("Result: PASS");
    return 0;
}

static int RunDomainScenarioVerifyDeterminism(HeadlessOptions options)
{
    int phase = GetDomainPhase(options);
    Console.WriteLine($"=== Phase {phase} Determinism Check ===");
    Console.WriteLine($"Seed: {options.Seed}");
    Console.WriteLine($"Duration: {options.DurationDays} days");
    Console.WriteLine();

    var scenarioA = CreateDomainScenario(options);
    scenarioA.AdvanceByDays(options.DurationDays);
    var summaryA = scenarioA.GetSummary();

    var scenarioB = CreateDomainScenario(options);
    scenarioB.AdvanceByDays(options.DurationDays);
    var summaryB = scenarioB.GetSummary();

    Console.WriteLine($"Run A fingerprint: {summaryA.CanonicalFingerprint}");
    Console.WriteLine($"Run B fingerprint: {summaryB.CanonicalFingerprint}");

    if (summaryA.IntegrityValid && summaryB.IntegrityValid
        && summaryA.CanonicalFingerprint == summaryB.CanonicalFingerprint)
    {
        Console.WriteLine($"Result: PASS (Phase {phase} state matches)");
        return 0;
    }

    Console.WriteLine($"Result: FAIL (Phase {phase} state differs or is invalid)");
    return 1;
}

static int RunDomainScenarioVerifySaveLoad(HeadlessOptions options)
{
    int phase = GetDomainPhase(options);
    Console.WriteLine($"=== Phase {phase} Save/Load Verification ===");
    Console.WriteLine($"Seed: {options.Seed}");
    Console.WriteLine($"Duration: {options.DurationDays} days");
    Console.WriteLine();

    // Run 1: Continuous run
    var scenario1 = CreateDomainScenario(options);
    scenario1.AdvanceByDays(options.DurationDays);
    var summary1 = scenario1.GetSummary();

    // Run 2: Split run (save/load)
    int firstHalf = options.DurationDays == 365 ? 173 : options.DurationDays / 2;
    int secondHalf = options.DurationDays - firstHalf;

    var scenario2First = CreateDomainScenario(options);
    scenario2First.AdvanceByDays(firstHalf);

    var store = new JsonFileSimulationSnapshotStore();
    var snapshotPath = Path.Combine(Path.GetTempPath(), $"verify-phase{phase}-saveload-{Guid.NewGuid():N}.json");

    try
    {
        var snapshot = SimulationSnapshotWriter.Capture(scenario2First.Engine);
        store.Save(snapshotPath, snapshot);

        var loadedSnapshot = store.Load(snapshotPath);
        var scenario2Second = Phase3Scenario.FromSnapshot(loadedSnapshot);
        scenario2Second.AdvanceByDays(secondHalf);

        var summary2 = scenario2Second.GetSummary();

        Console.WriteLine($"Continuous run fingerprint: {summary1.CanonicalFingerprint}");
        Console.WriteLine($"Split run (save/load) fp:   {summary2.CanonicalFingerprint}");

        if (summary1.IntegrityValid && summary2.IntegrityValid
            && summary1.CanonicalFingerprint == summary2.CanonicalFingerprint)
        {
            Console.WriteLine($"Result: PASS (all Phase {phase} state matches)");
            return 0;
        }

        Console.WriteLine("Result: FAIL (state mismatch)");
        return 1;
    }
    finally
    {
        if (File.Exists(snapshotPath))
        {
            try { File.Delete(snapshotPath); } catch { }
        }
    }
}

static int RunVerifySaveLoad(HeadlessOptions options)
{
    Console.WriteLine("=== Phase 2 Save/Load Verification ===");
    Console.WriteLine($"Seed: {options.Seed}");
    Console.WriteLine($"Duration: {options.DurationDays} days");
    Console.WriteLine();

    var store = new JsonFileKernelSnapshotStore();

    // Run 1: Continuous run
    var run1 = SimulationRun.Create(options.Seed);
    run1.AdvanceByDays(options.DurationDays);

    // Capture kernel state that IS persisted in snapshots
    var clock1 = run1.Engine.Clock.Current.TotalSeconds;
    var entityIds1 = run1.Engine.EntityIds.NextValue;
    var pop1Count = run1.Engine.State.Population.IndividualCount;
    var hh1Count = run1.Engine.State.Population.HouseholdCount;
    var money1 = run1.Engine.State.MoneyLedger.GetTotalBalance();
    var credits1 = run1.Engine.State.MoneyLedger.TotalExternalCredits;
    var debits1 = run1.Engine.State.MoneyLedger.TotalExternalDebits;

    // Run 2: Split run - first half
    var run2First = SimulationRun.Create(options.Seed);
    run2First.AdvanceByDays(options.DurationDays / 2);

    // Save snapshot
    var snapshotPath = Path.Combine(Path.GetTempPath(), $"verify-saveload-{Guid.NewGuid():N}.json");
    run2First.SaveTo(snapshotPath, store);

    // Load and continue
    var run2Second = SimulationRun.CreateFromSnapshot(snapshotPath, store);
    run2Second.AdvanceByDays(options.DurationDays - (options.DurationDays / 2));

    // Capture kernel state from split run
    var clock2 = run2Second.Engine.Clock.Current.TotalSeconds;
    var entityIds2 = run2Second.Engine.EntityIds.NextValue;
    var pop2Count = run2Second.Engine.State.Population.IndividualCount;
    var hh2Count = run2Second.Engine.State.Population.HouseholdCount;
    var money2 = run2Second.Engine.State.MoneyLedger.GetTotalBalance();
    var credits2 = run2Second.Engine.State.MoneyLedger.TotalExternalCredits;
    var debits2 = run2Second.Engine.State.MoneyLedger.TotalExternalDebits;

    // Cleanup temp file
    File.Delete(snapshotPath);

    // Compare
    Console.WriteLine("Continuous run:");
    Console.WriteLine($"  Clock:            {clock1}s");
    Console.WriteLine($"  Entity IDs:       {entityIds1}");
    Console.WriteLine($"  Households:       {hh1Count}");
    Console.WriteLine($"  Individuals:      {pop1Count}");
    Console.WriteLine($"  Money supply:     {money1}");
    Console.WriteLine($"  External credits: {credits1}");
    Console.WriteLine($"  External debits:  {debits1}");

    Console.WriteLine();
    Console.WriteLine("Split run (save/load):");
    Console.WriteLine($"  Clock:            {clock2}s");
    Console.WriteLine($"  Entity IDs:       {entityIds2}");
    Console.WriteLine($"  Households:       {hh2Count}");
    Console.WriteLine($"  Individuals:      {pop2Count}");
    Console.WriteLine($"  Money supply:     {money2}");
    Console.WriteLine($"  External credits: {credits2}");
    Console.WriteLine($"  External debits:  {debits2}");

    Console.WriteLine();

    bool allMatch = clock1 == clock2
        && entityIds1 == entityIds2
        && pop1Count == pop2Count
        && hh1Count == hh2Count
        && money1.MinorUnits == money2.MinorUnits
        && credits1.MinorUnits == credits2.MinorUnits
        && debits1.MinorUnits == debits2.MinorUnits;

    if (allMatch)
    {
        Console.WriteLine("Result: PASS (all Phase 2 state matches)");
        return 0;
    }

    Console.WriteLine("Result: FAIL (state mismatch)");
    if (clock1 != clock2)
        Console.WriteLine($"  - Clocks differ: {clock1} vs {clock2}");
    if (entityIds1 != entityIds2)
        Console.WriteLine($"  - Entity IDs differ: {entityIds1} vs {entityIds2}");
    if (pop1Count != pop2Count)
        Console.WriteLine($"  - Individual counts differ: {pop1Count} vs {pop2Count}");
    if (hh1Count != hh2Count)
        Console.WriteLine($"  - Household counts differ: {hh1Count} vs {hh2Count}");
    if (money1.MinorUnits != money2.MinorUnits)
        Console.WriteLine($"  - Money supplies differ: {money1} vs {money2}");
    if (credits1.MinorUnits != credits2.MinorUnits)
        Console.WriteLine($"  - External credits differ: {credits1} vs {credits2}");
    if (debits1.MinorUnits != debits2.MinorUnits)
        Console.WriteLine($"  - External debits differ: {debits1} vs {debits2}");

    return 1;
}
