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

The Release suite passed 319 tests, including save/load after a person
moves between households. In the 365-day scenario with seed
`123456`, the company sold 720 units, ran out of inputs, and ended with
10 units of unmet demand and no wage arrears. Integrity and monetary
supply accounting passed. Repeated runs and the run restored on day 173
all produced `74f9c1f62e95163c`. [Verification script](../scripts/verify.sh)

## Phase 5 — Fundamental properties ✅ complete

Residential units have stable IDs, titleholders, and optional household
occupancy. People and companies can hold title. A household can move
into a vacant unit, releasing its prior residence, or vacate a unit.
Title and occupancy are persisted separately in version 8 snapshots.
The Phase 6 market uses this registry for sales and leases.

The Release suite passed 323 tests. In the 365-day scenario with seed
`123456`, the registry retained three homes, two occupied and one
vacant. Repeated runs and the run restored on day 173 produced the
fingerprint `27a5f5c89f79424f`. Tests also verify save/load after
a household moves and the titleholder changes.

## Phase 6 — Real estate market ✅ complete

Owners can list vacant units for cash sale or fixed-term lease. Sales
transfer money and title, and a lease grants occupancy while collecting
rent from the household budget. Partial payments create arrears that
persist after expiry. The daily housing need follows occupancy.

The Release suite passed 331 tests. In the 365-day scenario with seed
`123456`, one sale settled for 270,000 minor units and the lease paid
972,000 minor units in rent before expiry. The continuous run, repeated
run and restored run produced `ed61c04dd7536d95`. Version 9 saves
store listings and leases. The earlier scenario formats remain readable.

## Phase 7 — Banks, credit and debt ✅ complete

A bank holds savings in separate ledger accounts, issues unsecured
credit from its treasury, and finances listed properties against the
buyer's title. Instalments split interest and principal and track arrears
as obligations. Repayment releases a mortgage lien.

The Release suite passed 340 tests. In the 365-day scenario with seed
`123456`, a 315,000-minor-unit mortgage and a 60,000-minor-unit business
loan were both repaid. The bank received 18,150 minor units in interest.
Repeated and restored runs produced `e388675f1838ef0a`. Version 10
saves persist both credit and savings, alongside the earlier formats.

## Phase 8 — Headless consolidation and stress testing ✅ complete

Four workloads run the domains from Phases 2–7 together. They compare
a local economy, 2,048 detailed residents, 10.24 million aggregate
residents in 1,024 cohorts, and three years of employment turnover.
The stress schedule transfers cash out of one employer before payday
and rotates jobs through the normal employment commands.

In the paired local test, stressed households had more overdue wages,
rent, and loan payments and bought less from a separate producer. The
Release suite passed 348 tests. All four workloads passed the
determinism and JSON save/load checks at their reference durations.
The public CLI records a [performance baseline](PERFORMANCE_BUDGET.md#phase-8-integrated-workloads)
for future changes.

## Phase 9 — First Godot integration — FUTURE

Not started. This is the first phase in which `Game.Godot` (or
equivalent) is introduced as a new project depending on
`Simulation.Core`/`Simulation.Persistence` — never the reverse. See
`docs/ARCHITECTURE.md`.

## Later milestones with expanded design

The following assignments use the later milestone numbers in the Master
Handoff. Each is future work. The [game design](GAME_DESIGN.md#planned-systems)
describes the mechanics and initial scenarios.

For playable milestones, check whether players can understand a
cross-system consequence and see what they can do next. The
[design criteria](GAME_DESIGN.md#systemic-interconnection-and-replayability)
also apply to the first gameplay loop.

| Phase | Planned expansion | Dependencies and acceptance scenario |
|---|---|---|
| **10 — First gameplay loop** | Work a shift, earn a wage, and decide how to spend it. | Connect employment and consumption through the same world state. In playtests, check whether players understand how their choices change the next day and can see more than one useful action. |
| **13 — Player businesses** | Media production, specialist studios, intellectual property licensing, and later conglomerates and acquisitions. | Build on employment, treasury and production systems. A studio hires, ships one project and pays royalties. Then license an adaptation and test that an acquisition transfers only the agreed rights. |
| **15 — Financial markets** | Debt-backed securities, tranches, CDS, synthetic CDOs, and market misconduct. | Requires banking and credit from Phase 7. Build securities and settlement first, then add synthetic exposure and scenarios for correlated default, liquidity stress, and brokerage fraud. Connect enforcement in Phase 18. |
| **16 — Regions and jurisdictions** | Rules and institutions that differ across jurisdictions. | Provide the jurisdiction rules used by the underground market, regulatory enforcement and prison placement. |
| **17 — Underground economy** | Clandestine cockfighting businesses, illegal wildlife resale, event wagering, and secondary contracts on wagering obligations. | Build resale and wager settlement first. Secondary wagering contracts reuse concepts from Phase 15. Test canceled events, refunds and cash shortfalls. |
| **18 — Police, justice and combat** | Investigation and sanctions for financial and underground activity. Prisons, gangs, factions and mafia organizations. | Build adjudication and custody before playable prison routines and links to outside organized crime. Test continuity of identity, affiliations and consequences through custody, transfer and release. |
