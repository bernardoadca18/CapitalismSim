# CapitalismSim

A systemic, single-player capitalism/economy simulator, engineered
engine-agnostic from day one. `CapitalismSim` is a **working name** for the
repository, not a final product title.

## Project scope

The project currently runs as a **headless socioeconomic simulation**.
The long-term vision (see [`docs/VISION.md`](docs/VISION.md)) is a
single-player game where careers, companies, banking, real estate, and
markets all affect each other through one shared, deterministic
simulation. A future Godot .NET frontend will visualize that simulation —
it does not exist yet, and nothing in this repository depends on it.

## Current state through Phase 8

See [`docs/ROADMAP.md`](docs/ROADMAP.md) for the completed milestones:

- **Phase 0 — Technical constitution**: repository layout, coding
  standards, CI, and foundational documentation.
- **Phase 1 — Simulation Kernel**: logical time, a deterministic
  scheduler, entity ids, a deterministic PRNG with independent stream
  derivation, command/event infrastructure, a headless runner, kernel
  snapshotting, and benchmarks.

- **Phase 2 — People, households, and money**: detailed population and
  aggregate cohorts, accounts and supply accounting, daily household needs,
  and domain snapshots.
- **Phase 3 — Companies and employment**: companies, treasuries, job positions,
  employment contracts, hiring, termination, payroll and wage arrears.
- **Phase 4 — Basic economy**: production from finite inputs, household
  purchases, market pricing, and company sales revenue.
- **Phase 5 — Fundamental properties**: residential units with stable
  identity, title held by people or companies, and household occupancy.
- **Phase 6 — Real estate market**: listings, cash purchases, fixed-term
  leases, scheduled rent, and arrears.
- **Phase 7 — Banking and credit**: separate savings accounts, funded
  loans, mortgages, and scheduled payments with arrears.
- **Phase 8 — Headless consolidation**: integrated workloads for
  economic shocks, population scale, and repeated employment turnover.

**Godot is not integrated.** It will not be until Phase 9. See
[`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md).

## Repository structure

```text
CapitalismSim/
├── .github/workflows/     CI (restore, build, test)
├── docs/                  Vision, architecture, design, ADRs, roadmap
├── scripts/verify.sh      One-shot local validation script
├── src/
│   ├── Simulation.Core/         Pure C# simulation kernel and economic domains
│   ├── Simulation.Persistence/  Versioned JSON snapshots
│   ├── Simulation.Headless/     CLI runner, no engine required
│   └── Simulation.Benchmarks/   BenchmarkDotNet baselines
├── tests/
│   ├── Simulation.Core.Tests/
│   ├── Simulation.Persistence.Tests/
│   └── Simulation.Headless.Tests/
├── AGENTS.md              Rules and commands for coding agents
└── CapitalismSim.sln
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/) (`net10.0`, pinned in
  `global.json`)
- Linux, macOS, or Windows (the kernel has no OS-specific dependencies)

## Build

```bash
dotnet restore
dotnet build -c Release
```

## Test

```bash
dotnet test -c Release
```

## Run the headless simulation

The simulation runs entirely without any engine or graphical frontend:

```bash
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase7 --seed 123456 \
  --duration-days 365
```

Other options:

```bash
# Verify that two runs with the same seed produce the same fingerprint.
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase7 --seed 123456 --duration-days 365 --verify-determinism

# Compare a continuous run with one that saves and resumes.
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase7 --seed 123456 --duration-days 365 --verify-save-load

# Save a Phase 7 snapshot after advancing.
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase7 --seed 123456 --duration-days 180 --save /tmp/mysave.json

# Resume from a snapshot and keep advancing.
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase7 --load /tmp/mysave.json --duration-days 185
```

Run `--help` for the full option list.

## Run an integrated stress workload

```bash
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase8 --profile population --seed 123456 --duration-days 730
```

Select `local`, `regional`, `population`, or `churn`. Each profile runs
the same payroll, credit, housing, production and consumption systems.
The CLI reports workload size, arrears, timing, managed memory, and
snapshot size. Use `--verify-determinism` or `--verify-save-load` to
compare runs. To resume a manually saved stress scenario, pass
`--phase8 --load <path>` with the remaining days. The snapshot determines
the workload size. See [Performance budget](docs/PERFORMANCE_BUDGET.md).

## Run the benchmarks

```bash
dotnet run --project src/Simulation.Benchmarks -c Release
```

See [`docs/PERFORMANCE_BUDGET.md`](docs/PERFORMANCE_BUDGET.md) for how to
interpret results — this phase establishes a baseline, not a fixed target.

## Verification script

```bash
bash scripts/verify.sh
```

Runs restore, the Release build and test suite, and headless checks through
Phase 8. The script includes one-year headless runs, determinism, and
JSON save/load equivalence. CI runs the same script with a TRX test logger.

## Documentation index

| Document | Purpose |
|---|---|
| [VISION.md](docs/VISION.md) | Why this project exists, at a glance |
| [GAME_DESIGN.md](docs/GAME_DESIGN.md) | Planned systems, current vs. future |
| [ARCHITECTURE.md](docs/ARCHITECTURE.md) | Dependency graph, invariants, threading |
| [DOMAIN_MODEL.md](docs/DOMAIN_MODEL.md) | Kernel, population, money, companies and employment |
| [SIMULATION_MODEL.md](docs/SIMULATION_MODEL.md) | Time, scheduling, LOD philosophy |
| [PERFORMANCE_BUDGET.md](docs/PERFORMANCE_BUDGET.md) | Benchmarking approach |
| [TESTING_STRATEGY.md](docs/TESTING_STRATEGY.md) | Test categories and coverage |
| [PERSISTENCE_STRATEGY.md](docs/PERSISTENCE_STRATEGY.md) | Save format now and later |
| [ROADMAP.md](docs/ROADMAP.md) | Phases 0–9 |
| [AI_DEVELOPMENT_WORKFLOW.md](docs/AI_DEVELOPMENT_WORKFLOW.md) | How AI agents should work on this repo |
| [adr/](docs/adr/) | Architecture Decision Records |

## Roadmap (summary)

Phases 0–8 are complete. Phase 9 is the first Godot integration. See
[`docs/ROADMAP.md`](docs/ROADMAP.md) for details.
