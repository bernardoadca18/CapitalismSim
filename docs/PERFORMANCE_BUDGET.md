# Performance Budget

## Philosophy

Performance matters architecturally (see `docs/VISION.md` and
`docs/ARCHITECTURE.md`'s threading policy), but Phase 1 does not invent
absolute performance numbers to promise. The goal here is to establish a
**measured baseline** with `Simulation.Benchmarks`, so that:

1. Future phases can tell whether a change made things faster or slower.
2. Optimization work is driven by actual measurement, not guesswork —
   per the project brief: "simple architecture + benchmark +
   measurement-driven optimization," not premature or obscure
   optimization.

Benchmarks are not unit tests. Nothing in CI fails because a benchmark
number regressed by some percentage; that kind of gating requires a
stable, dedicated benchmarking machine, which this phase does not set up.

## What's benchmarked today (`Simulation.Benchmarks`)

| Suite | What it measures |
|---|---|
| `RandomnessBenchmarks` | `DeterministicRandom` draw throughput (`uint`/`ulong`/`double`) and `RandomStreamCatalog` stream derivation cost |
| `EntityIdBenchmarks` | Entity id allocation throughput |
| `SchedulerBenchmarks` | Scheduler throughput advancing one simulated day with a handful (5) vs. many (200) registered systems |
| `DispatchBenchmarks` | Event publish and command dispatch throughput |
| `SnapshotBenchmarks` | Kernel snapshot capture, JSON serialization, and JSON deserialization cost |
| `SimulationAdvanceBenchmarks` | End-to-end cost of advancing a wired-up engine by one simulated year |

Run them with:

```bash
dotnet run --project src/Simulation.Benchmarks -c Release
```

## Phase 8 integrated workloads

Run one workload from the repository root:

```bash
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase8 --profile regional --seed 123456 --duration-days 365
```

Reference readings use the Release build on Windows x64 with .NET SDK
10.0.401 and an AMD Ryzen 5 4500. Advance time and allocations cover
logical ticks and stress inputs. Managed heap is process-wide after a
collection. Snapshot size is the actual version 10 JSON file. MB uses
decimal units.

| Profile | Days | Detailed / aggregate residents | Advance | Allocated | Managed heap | Save |
|---|---:|---:|---:|---:|---:|---:|
| `local` | 365 | 12 / 0 | 50 ms | 2.50 MB | 0.30 MB | 0.035 MB |
| `regional` | 365 | 2,048 / 0 | 956 ms | 367.28 MB | 4.34 MB | 5.26 MB |
| `population` | 730 | 256 / 10,240,000 | 580 ms | 103.41 MB | 0.98 MB | 0.94 MB |
| `churn` | 1,095 | 512 / 320,000 | 879 ms | 336.83 MB | 1.59 MB | 2.06 MB |

The population profile stores 10.24 million people in 1,024 cohorts.
Individual transactions occur in the detailed population. The churn
profile retained 2,304 terminated contracts and 512 active contracts,
with recurring payroll, rent and debt schedules in the same run.

Use these initial investigation thresholds for repeatable regressions
on the reference machine:

| Profile | Advance | Allocated | Managed heap | Save |
|---|---:|---:|---:|---:|
| `local` | 200 ms | 8 MB | 1 MB | 0.25 MB |
| `regional` | 3,000 ms | 750 MB | 16 MB | 12 MB |
| `population` | 2,000 ms | 250 MB | 4 MB | 2 MB |
| `churn` | 3,000 ms | 750 MB | 8 MB | 5 MB |

Repeat samples under the same conditions before treating a threshold
crossing as a regression. CI checks correctness and reproducibility.

## How to measure a regression

1. Run `dotnet run --project src/Simulation.Benchmarks -c Release` on the
   `main` branch (or whatever your baseline is) and record the results
   (BenchmarkDotNet writes a report to `BenchmarkDotNet.Artifacts/`,
   which is gitignored — copy the numbers you care about into your PR
   description or an issue instead of committing that folder).
2. Run the same command on your branch.
3. Compare mean time and allocated bytes per operation for the affected
   benchmark(s). A regression worth investigating is a sustained,
   repeatable increase — not a one-off noisy sample. Re-run a benchmark
   if a single result looks like an outlier.

## Hot-path discipline

Independent of formal benchmark gating, the following are enforced by
review discipline throughout `Simulation.Core`'s hot paths (the
scheduler's due-occurrence collection, the PRNG, and stable hashing):

- No unnecessary heap allocation per tick (the scheduler uses a min-heap
  with O(S) entries for S systems, reused across calls to `RunDueOccurrences`).
- No reflection.
- No LINQ where a plain loop is clearer and cheaper.
- No boxing of value types in hot paths (`SimulationInstant`,
  `SimulationDuration`, `EntityId` are all `readonly struct`s).
