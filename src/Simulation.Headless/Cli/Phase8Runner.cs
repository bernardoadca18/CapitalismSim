using System.Diagnostics;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;

namespace CapitalismSim.Simulation.Headless.Cli;

internal static class Phase8Runner
{
    public static int Run(HeadlessOptions options)
    {
        var store = new JsonFileSimulationSnapshotStore();
        if (options.VerifyDeterminism || options.VerifySaveLoad)
        {
            return Verify(options, store);
        }

        var clock = Stopwatch.StartNew();
        var scenario = options.LoadPath is null
            ? Phase8Scenario.Create(options.Seed, options.StressProfile)
            : Phase8Scenario.FromSnapshot(store.Load(options.LoadPath));
        long setupMs = clock.ElapsedMilliseconds;
        long allocationBase = GC.GetAllocatedBytesForCurrentThread();
        clock.Restart();
        long executions = scenario.AdvanceByDays(options.DurationDays);
        long advanceMs = clock.ElapsedMilliseconds;
        long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocationBase;
        long retainedManagedBytes = GC.GetTotalMemory(forceFullCollection: true);
        var summary = scenario.GetSummary();

        Console.WriteLine("=== Phase 8 Integrated Stress Scenario ===");
        if (options.LoadPath is null)
        {
            Console.WriteLine($"Profile: {options.StressProfile}");
        }

        Console.WriteLine($"Seed: {scenario.Engine.WorldSeed}, simulated days: {options.DurationDays}");
        PrintMetrics(scenario, summary);

        Console.WriteLine($"System executions: {executions}");
        Console.WriteLine($"Setup or restore (ms): {setupMs}");
        Console.WriteLine($"Advance (ms): {advanceMs}");
        Console.WriteLine($"Advance allocations (bytes): {allocatedBytes}");
        Console.WriteLine($"Live process managed heap (bytes): {retainedManagedBytes}");
        Console.WriteLine($"Canonical fingerprint: {summary.CanonicalFingerprint}");

        if (!summary.IntegrityValid)
        {
            foreach (var violation in summary.IntegrityViolations)
            {
                Console.WriteLine(violation);
            }

            Console.WriteLine("Result: FAIL (domain integrity)");
            return 1;
        }

        string path = options.SavePath ?? TemporarySnapshotPath();
        try
        {
            clock.Restart();
            store.Save(path, SimulationSnapshotWriter.Capture(scenario.Engine));
            Console.WriteLine($"Snapshot capture and write (ms): {clock.ElapsedMilliseconds}");
            Console.WriteLine($"Snapshot size (bytes): {new FileInfo(path).Length}");
        }
        finally
        {
            if (options.SavePath is null)
            {
                File.Delete(path);
            }
        }

        Console.WriteLine("Result: PASS");
        return 0;
    }

    private static void PrintMetrics(Phase8Scenario scenario, Phase3Summary summary)
    {
        var state = scenario.Engine.State;
        var economy = state.BasicEconomy!;
        var market = state.RealEstateMarket!;
        var bank = state.Banking!;
        Console.WriteLine($"Detailed residents: {summary.DetailedPersons}");
        Console.WriteLine($"Aggregate residents: {summary.AggregatePopulation} in {state.Population.GetAllCohortIds().Count()} cohorts");
        Console.WriteLine($"Properties: {state.Properties.Count} ({state.Properties.OccupiedCount} occupied)");
        Console.WriteLine($"Contracts: {summary.ActiveContracts} active, {summary.TerminatedContracts} terminated");
        Console.WriteLine($"Wage arrears (minor units): {summary.TotalUnpaidWages.MinorUnits}");
        Console.WriteLine($"Rent arrears (minor units): {market.GetLeases().Sum(lease => lease.Arrears.MinorUnits)}");
        Console.WriteLine($"Loan arrears (minor units): {bank.GetLoans().Sum(loan => loan.Arrears.MinorUnits)}");
        Console.WriteLine($"Goods bought: {economy.UnitsSold}, unmet demand: {economy.UnmetDemand}");
        Console.WriteLine($"Producer sales revenue (minor units): {economy.Revenue.MinorUnits}");
        Console.WriteLine($"Supply accounting valid: {summary.SupplyAccountingValid}");
    }

    private static int Verify(HeadlessOptions options, JsonFileSimulationSnapshotStore store)
    {
        bool saveLoad = !options.VerifyDeterminism;
        var first = Phase8Scenario.Create(options.Seed, options.StressProfile);
        first.AdvanceByDays(options.DurationDays);
        var repeated = Phase8Scenario.Create(options.Seed, options.StressProfile);
        int remaining = options.DurationDays;
        if (saveLoad)
        {
            int splitDay = options.DurationDays == 365 ? 173 : options.DurationDays / 2;
            repeated.AdvanceByDays(splitDay);
            remaining -= splitDay;
            var path = TemporarySnapshotPath();
            try
            {
                store.Save(path, SimulationSnapshotWriter.Capture(repeated.Engine));
                repeated = Phase8Scenario.FromSnapshot(store.Load(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        repeated.AdvanceByDays(remaining);
        var expected = first.GetSummary();
        var actual = repeated.GetSummary();
        bool valid = expected.IntegrityValid && actual.IntegrityValid
            && expected.CanonicalFingerprint == actual.CanonicalFingerprint;
        Console.WriteLine(saveLoad ? "=== Phase 8 Save/Load Verification ===" : "=== Phase 8 Determinism Check ===");
        Console.WriteLine($"Profile: {options.StressProfile}, seed: {options.Seed}, days: {options.DurationDays}");
        Console.WriteLine($"Continuous fingerprint: {expected.CanonicalFingerprint}");
        Console.WriteLine($"Comparison fingerprint: {actual.CanonicalFingerprint}");
        Console.WriteLine(valid ? "Result: PASS (Phase 8 state matches)" : "Result: FAIL (Phase 8 state differs or is invalid)");
        return valid ? 0 : 1;
    }

    private static string TemporarySnapshotPath() => Path.Combine(Path.GetTempPath(), $"capitalismsim-phase8-{Guid.NewGuid():N}.json");
}
