# Roadmap

## Phase 0 — Technical constitution ✅ implemented in this delivery

Repository layout, solution/project structure, dependency graph,
coding standards (`.editorconfig`, analyzers, `TreatWarningsAsErrors`),
CI, and foundational documentation (this file and its siblings in
`docs/`).

## Phase 1 — Simulation Kernel ✅ implemented in this delivery

Logical time (`SimulationInstant`/`SimulationDuration`), a deterministic
`SimulationClock`, a deterministic `SimulationScheduler`, `EntityId`
allocation, a deterministic PRNG (`DeterministicRandom`, PCG32) with
independent stream derivation (`RandomStreamCatalog`), synchronous
command (`CommandDispatcher`) and event (`SimulationEventBus`)
infrastructure, a top-level `SimulationEngine`, kernel snapshotting
(`Simulation.Persistence`), a headless CLI runner
(`Simulation.Headless`), a diagnostic probe system, benchmarks
(`Simulation.Benchmarks`), and an automated test suite including a
save/load equivalence test.

## Phase 2 — People, families and money ✅ implemented in this delivery

Population system with `Person` and `Household` entities, `PopulationState`
tracking both detailed individuals and aggregate cohorts (LOD architecture),
`PopulationCohort` for large-scale populations (millions without per-entity
allocation), `MoneyLedger` for double-entry accounting with supply
invariants, `BasicNeedsProfile` and `HouseholdNeedsState` for consumption
modeling, snapshot persistence for all Phase 2 state, Phase 2 benchmarks,
and `--verify-save-load` for save/load verification.

## Phase 3 — Companies and employment ✅ complete

Company entities with `Company` and `JobPosition` types, `CompaniesState`
managing companies and their positions with cross-domain validation,
`EmploymentContract` linking persons to job positions, `EmploymentState`
tracking contracts and payroll with wage arrears support, `PayrollState`
for tracking unpaid wages and missed pay periods, snapshot persistence
for all Phase 3 state, and extended validation for cross-domain integrity.

Terminated contracts retain their historical position ID and outstanding
wages after an unoccupied position is removed. The snapshot reader preserves
that history and requires an existing position for each active contract.

### Phase 3 verification

Run [`scripts/verify.sh`](../scripts/verify.sh) with Bash. The Release
suite passed 309 tests (256 Core, 42 Persistence, 11 Headless). The
script exercises the real Phase 3 scenario with seed `123456`.

| Check | Simulated days | Result |
|---|---:|---|
| `--phase3 --verify-determinism` | 30 | Both runs produced `b987cd6bf6dd3705`. |
| `--phase3` | 365 | Integrity and supply accounting passed. Both treasuries were exhausted and all 10 contracts recorded arrears. |
| `--phase3 --verify-save-load` | 365 | Continuous and restored runs produced `aca9ec3e0c077d4f`; the snapshot was written on day 173. |

## Phase 4 — Production and consumption ✅ complete

One company produces an essential good from a finite input reserve.
Households buy and consume the good using shared balances and member
contributions. Sales transfer money to the company treasury, which funds
payroll. The simulation tracks inventory, unmet demand, and bounded
price adjustments. Version 7 snapshots persist the market and keep
version 6 saves readable for earlier scenarios.

The Release suite passed 318 tests. In the 365-day scenario with seed
`123456`, the company sold 720 units, ran out of inputs, and ended with
10 units of unmet demand and no wage arrears. Integrity and monetary
supply accounting passed. Repeated runs and the run restored on day 173
all produced `74f9c1f62e95163c`. [Verification script](../scripts/verify.sh)

## Phase 5 — Fundamental properties — FUTURE

Not started.

## Phase 6 — Real estate market — FUTURE

Not started.

## Phase 7 — Banks, credit and debt — FUTURE

Not started.

## Phase 8 — Headless consolidation and stress testing — FUTURE

Not started. Intended to validate Phases 2–7 together at larger scale
before any rendering frontend is introduced.

## Phase 9 — First Godot integration — FUTURE

Not started. This is the first phase in which `Game.Godot` (or
equivalent) is introduced as a new project depending on
`Simulation.Core`/`Simulation.Persistence` — never the reverse. See
`docs/ARCHITECTURE.md`.

## Beyond Phase 9 — FUTURE, unscoped

Multiple jurisdictions/currencies, additional financial markets, the
informal/underground economy, law enforcement, and combat are all named
in `GAME_DESIGN.md` as long-term ambitions with no assigned phase number
yet.
