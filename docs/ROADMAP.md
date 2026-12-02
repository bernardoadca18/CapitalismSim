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

## Phase 9 — First Godot integration ✅ complete

`Game.Godot` opens a version 10 demonstration snapshot at day 29 and
shows the live economy, property occupancy and employment IDs. The
screen drives the shared clock, dispatches employment termination, and
saves copies of a loaded world.

The integration check exercised day 30 in Godot and continued to day 60
in the CLI, matching the continuous run's fingerprint
`eb89bf5b8985aa96`. A second run confirmed that the CLI retained the
termination made in Godot. See [Godot setup and verification](GODOT.md).

## Phase 10 — First gameplay loop ✅ implemented

The first-person district connects a job board, warehouse, market and
home. The player can accept a daily contract, complete a shift, keep the
wage or buy food, and rest. Payroll and production settle through the
shared simulation. A purchase pays the producer, removes a unit from
stock, and supplies the household when the next day begins. The starter
scenario and version 11 saves preserve active shifts and provisions.

The Godot integration check restores a save taken during a shift,
settles payroll, buys a provision and consumes it by day 2. The CLI
restores that result and verifies the ledger. Playtests with players
still need to evaluate whether the consequences and next choices are
clear. The Release suite passed 350 tests. See
[First shift controls and verification](GODOT.md).

## Phase 11 — Vehicles and driving ✅ implemented

The temporary district has a test car with arcade acceleration, steering,
reverse, braking and collisions. The player switches between first-person
walking and a follow camera while driving. They can drive to work, use a
clear door to get out, and complete the same paid shift on foot. Loading
returns the car to its starting spot with the character nearby. See
[Godot controls and verification](GODOT.md).

## Phase 12 — Playable professions ✅ implemented

The job board offers shifts as a warehouse operator and a courier. The
operator collects inputs and processes a batch for dispatch. The courier
loads goods, drives to the market, and unloads into the sellable stock.
Each role uses its own daily employment contract. Payroll settles only
after the assigned work is complete, then closes the contract. Version 12
saves preserve job progress and loaded cargo. Phase 10 saves keep their
original work loop. See [controls and verification](GODOT.md).

The Godot test works both shifts, resumes a loaded delivery and drives to
receiving. The headless runner verifies both wage settlements, inventory
and ledger integrity. Additional careers such as taxi and bus routes
remain in the [employment design](GAME_DESIGN.md#employment-and-careers).

## Phase 13 — Player businesses ✅ first playable studio

The player funds a studio with their wages. For each project, the studio
hires a programmer for a game or an illustrator for a comic. Paid work
advances production on the city clock. A distributor buys ready projects
from its own treasury, with a share going to the rights holder on licensed
releases. A limited acquisition transfers the subsidiary and comic
adaptation rights to the player studio. The publisher retains game rights.

Version 13 saves preserve company ownership, contracts, production,
licensing and the acquisition. The Godot test reopens a game in production,
launches a game and two comics and verifies the selective rights transfer.
See [studio controls](GODOT.md#run-a-studio) and the
[broader media design](GAME_DESIGN.md#media-studios-and-conglomerates).

## Phase 14 — Construction ✅ first playable construction cycle

The player opens a developer with personal savings, buys a registered
lot, orders materials and hires a builder. A workday advances the site
when materials are available and payroll clears. The company can release
and rehire the crew while keeping progress. Completing a house or shop
updates the same title record. A renovation of a vacant building adds
value to its resale offer.

Homes can enter the existing rental market. Selling the shop to the
material supplier creates a depot that replenishes stock faster. Version
14 saves preserve the active site, crew, material balances and finished
buildings. The [Godot check](GODOT.md#run-a-construction-company) builds,
rents and renovates a home, then builds a commercial depot.

## Phase 15 — Financial markets · first playable instruments

A bank funds an equity issue by the materials supplier, trades the
shares against its own treasury and pools two mortgage cash flows.
The pool issues senior and junior units with payment priority and
settles at maturity using the cash received. Players can also buy
collateralized junior CDS protection. Orders settle immediately. The save
preserves holdings, pooled receipts, collateral and final distributions.
Tests cover correlated mortgage defaults and a cash-constrained dealer.
See [brokerage controls](GODOT.md#use-the-brokerage).

The next financial-market work covers multi-name synthetic CDOs,
broader issuance and order matching, and simulated brokerage misconduct.
The enforcement consequences connect to Phase 18. See the
[market design](GAME_DESIGN.md#financial-derivatives-and-market-misconduct).

## Dedicated pass — Realistic procedural map

The current district serves as a placeholder for gameplay checks. This
pass starts with the assets provided for the project and integrates them
into an initial district with realistic scale, streets, lots, and usable
routes on foot and by car. Each new save generates a layout from its
world seed. The save retains the generator version so a saved layout can
be reopened with the same places and links to jobs, shops and homes.

Acceptance checks cover distinct layouts across seeds, a matching layout
when reloading the same save, and the first shift reachable on foot and
by car. The initial district pass provides a starting point for the
larger procedural world in Phase 19.

## Open-world rollout — Phases 16 and 19

The [open-world design](GAME_DESIGN.md#open-world-and-jurisdictions)
uses the district asset pass as its first visual and gameplay benchmark.
The district remains the test area until the road and city checks pass.

1. **Jurisdiction catalog (Phase 16).** Prototype two cities under
   different regional rules. Verify that the same job, construction
   request or financial action resolves under the applicable rule and
   displays the reason in the interface.
2. **First generated district (dedicated asset pass).** Integrate the
   supplied assets, generate terrain and blocks from the save seed, and
   connect parcels to work, housing and shopping. Validate layout
   variation between saves and stable identity when restoring one save.
3. **Two cities and a road (Phase 19).** Connect the first two generated
   destinations. Verify uninterrupted driving in both directions, a
   turnaround, a mid-route save, and bounded scene memory across repeated
   trips. Use measured trip duration and frame times as tuning inputs.
4. **City identity and functioning interiors (Phase 19).** Build distinct
   art profiles and reusable residential, retail and office interiors.
   Test whether players recognize each city from ordinary streets and
   complete a linked interaction inside each interior type.
5. **Travel and relocation (Phase 19).** Expand to regional and national
   borders, travel modes and off-screen simulation. Buy or renovate a
   property, leave the city, advance time, and return to verify geometry,
   ownership, leases and financial obligations. Expand cities and catalog
   entries after this loop works across multiple representative regions.

## Dedicated pass — Devices and in-game internet

Build the phone, desktop, fictional operating systems and in-world browser
on shared simulation commands. The first pass exposes balances and
payments from Phase 7 and job assignments from Phase 12, then adds studio
tools from Phase 13. In Phase 15, add stock and other financial-market
services through the same orders, accounts and settlement systems.

Add buyable computer tiers, then a parts market and assembly rules. Tie
hardware requirements to paid remote work and media production. The
acceptance scenario uses a phone for the first assignment, earns money
in the existing economy, buys and configures an upgrade, completes a job
on the computer and sees its pay in the same bank account after reloading.
See the [device design](GAME_DESIGN.md#devices-and-the-in-game-internet).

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
| **16 — Regions and jurisdictions** | Country, region and city catalog with rules and institutions by jurisdiction. | Verify location-specific rules for work, construction and finance. Provide the regional rules used by enforcement and prison placement. |
| **17 — Underground economy** | Clandestine cockfighting businesses, illegal wildlife resale, event wagering, and secondary contracts on wagering obligations. | Build resale and wager settlement first. Secondary wagering contracts reuse concepts from Phase 15. Test canceled events, refunds and cash shortfalls. |
| **18 — Police, justice and combat** | Investigation and sanctions for financial and underground activity. Prisons, gangs, factions and mafia organizations. | Build adjudication and custody before playable prison routines and links to outside organized crime. Test continuity of identity, affiliations and consequences through custody, transfer and release. |
| **19 — Procedural open world** | Terrain and cities generated by save, continuous roads, distinctive city profiles, accessible interiors and relocation. | Build from the district asset pass and Phase 16 catalog. Verify streaming, persistent local state and city-to-city gameplay with the open-world rollout above. |
