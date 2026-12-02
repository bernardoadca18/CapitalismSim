# Testing Strategy

## Categories

- **Unit tests** (`tests/Simulation.Core.Tests`,
  `tests/Simulation.Persistence.Tests`) — xUnit, covering each kernel
  component in isolation: time value types, the clock, the scheduler, the
  PRNG and stream derivation, entity id allocation, command dispatch, the
  event bus, the engine, and snapshot capture/apply/store.
- **Deterministic/property-style tests** — rather than pulling in a
  property-based testing framework, several tests loop over multiple
  seeds/durations/split-points and assert an invariant holds for all of
  them (see `SaveLoadEquivalenceTests`'s `[Theory]` case and
  `SimulationSchedulerTests`'s large-advance and split-advance cases).
  This gives good confidence without adding a dependency the project
  brief doesn't call for.
- **Determinism tests** — assert that two independently constructed runs
  with the same seed and inputs produce identical observable state and
  identical fingerprints.
- **Save/load equivalence tests** — the single most important acceptance
  test for this phase (see below).
- **Benchmark baselines** (`src/Simulation.Benchmarks`) — not
  correctness tests, but part of the overall quality bar; see
  `PERFORMANCE_BUDGET.md`.
- **Headless integration tests** — exercise the registered systems using
  the real population, money, employment and payroll domains. The
  one-year scenario checks wage arrears, supply accounting and integrity.

## The save/load equivalence test

`SaveLoadEquivalenceTests.ContinuousRun_MatchesSaveLoadContinueRun_ForSameTotalDuration`
(in `tests/Simulation.Persistence.Tests`) implements the project brief's
central acceptance criterion:

```text
Run A: seed S, advance N minutes continuously.
Run B: seed S, advance N/2 minutes, save, load into a fresh engine,
       advance the remaining N/2 minutes.

Run A's final fingerprint must equal Run B's final fingerprint.
```

A companion `[Theory]` runs the same shape of test across multiple seeds
and durations, including a split that does not fall on a round number, to
reduce the chance that the plain case happens to hide an off-by-one.

The kernel test uses a minimal inline scheduled system. For Phase 3,
`Phase3SaveLoadTests` also exercises the actual scenario. It compares the
allocator cursor and canonical fingerprint at restore, then checks
fingerprint and domain outcomes after resuming. Splits cover days 29, 30
and 31 around payroll, as well as day 173 of a 365-day run. Corrupt
snapshots and historical contracts after position removal have specific
regression coverage.

## Coverage by area

| Area | Test file(s) |
|---|---|
| Time | `Time/SimulationInstantAndDurationTests.cs`, `Time/SimulationClockTests.cs` |
| Scheduler | `Scheduling/SimulationSchedulerTests.cs` |
| Entity ids | `Entities/EntityIdAllocatorTests.cs` |
| RNG | `Randomness/DeterministicRandomTests.cs`, `Randomness/RandomStreamCatalogTests.cs`, `Randomness/StableHashTests.cs` |
| Commands | `Commands/CommandDispatcherTests.cs` |
| Events | `Events/SimulationEventBusTests.cs` |
| Engine | `Engine/SimulationEngineTests.cs` |
| Persistence | `Snapshots/KernelSnapshotRoundTripTests.cs`, `Snapshots/SaveLoadEquivalenceTests.cs` |
| Companies and payroll | `Companies/CompaniesStateTests.cs`, `Employment/EmploymentStateAndOperationsTests.cs`, `Employment/PayrollSystemTests.cs` |
| Domain snapshots | `Snapshots/Phase2SaveLoadTests.cs`, `Snapshots/Phase3SaveLoadTests.cs`, `Snapshots/CorruptedSnapshotTests.cs` |
| One-year simulation | `Scenarios/Phase3ScenarioTests.cs` |
| Essential-goods market | `Scenarios/Phase4ScenarioTests.cs`, `Snapshots/Phase4SaveLoadTests.cs` |
| Title and occupancy | `Scenarios/Phase5ScenarioTests.cs`, `Snapshots/Phase5SaveLoadTests.cs` |
| Real estate market | `Scenarios/Phase6ScenarioTests.cs`, `Snapshots/Phase6SaveLoadTests.cs` |
| Banking and credit | `Scenarios/Phase7ScenarioTests.cs`, `Snapshots/Phase7SaveLoadTests.cs` |
| Integrated stress | `Scenarios/Phase8ScenarioTests.cs`, `Snapshots/Phase8SaveLoadTests.cs` |

## Known test vectors

`DeterministicRandomTests.KnownVector_Seed42Stream54_MatchesRecordedSequence`
and `StableHashTests.KnownVector_HelloString_MatchesRecordedHash` pin
exact output values captured from this implementation. If either test
ever needs to change, that means the underlying algorithm's *output
sequence* changed — which is a breaking change for any save file that
depends on it, and must be treated as such (bump
`KernelSnapshotWriter.CurrentFormatVersion` and document the break).

## Running the suite

```bash
dotnet test -c Release
```

## Local and CI verification

Run `bash scripts/verify.sh` to restore, build, run the Release suite, and
execute headless checks. CI executes the same script and publishes TRX
results. The CLI checks Phase 3 integrity over 365 simulated days,
determinism over 30 days, and equivalence through a JSON save/load after
day 173 of a 365-day run. Phase 4 checks the same year with production
and household purchases. Integration tests cover purchase accounting,
insufficient cash, stock contention, wage-funded purchases, and restores
across payday, input exhaustion, and a change in household membership.
Phase 5 validates a headless world with person-owned, company-owned
and vacant units. Tests cover rejected moves, title changes, save/load
after a move, conflicting occupant references, and property ID
collisions across domains.
Phase 6 tests cash settlement, insufficient purchase funds, rent and
partial payments, lease expiry and arrears repayment. It also restores
offers, active leases and arrears around due dates and expiry.
Phase 7 covers separate savings, mortgage settlement and lien release,
lender liquidity shortfalls, partial payments, and overdue debt after
restore.

Phase 8 compares identical local worlds with and without a liquidity
shock. It verifies the impact of missed payroll on purchases, the
producer's revenue, rent arrears and loan arrears. Other tests check
aggregate population and employment turnover. Save/load splits on days
28, 29, 30, 31 and 61 cover the shock, payday and rotations. CI also
exercises local, population and churn profiles through the CLI.

Phase 9 adds [a separate Godot integration check](GODOT.md#verify-the-round-trip).
It runs the actual C# scene in Godot, resumes its save in the headless
runner, and compares the result with the continuous headless run. It
also checks that a termination survives the round trip and that the
original snapshot remains intact.

Phase 10 extends the Godot integration check with an active shift save,
payroll, stock and wallet changes after buying food, and household
consumption on day 2. Persistence tests verify the ledger transfers, the
restored pantry, matching fingerprints after continuing both runs, and
the rejection of invalid provision quantities and household references.

Phase 11 adds a Godot physics check for entering from near a door,
driving to work, braking, returning to the walking controller and
settling payroll. It also checks reverse steering, stopping at a wall,
blocked door behavior, and the test car reset after opening a save.

Phase 12 verifies payment deferral for unfinished work, one-time payroll
after completion, the rejection of invalid cargo snapshots, and the
return of a canceled load to dispatch. The Godot work route restores an
active courier with loaded goods, drives to receiving and confirms both
paid shifts in the CLI along with the dispatch and retail stock counts.

Phase 13 verifies licensed payroll across save/load, settlement against
the distributor's and publisher's accounts, one payout per release,
expired licenses, and selective acquisition of rights. The Godot
integration exercises the three releases and checks the resulting
version 13 save in the CLI.

Phase 14 checks paused-site restoration, hiring and rehiring, property
reservations, payment arrears and material conservation. The Godot check
builds a house and a shop, resumes after a save during construction, and
verifies rent, renovation value and faster supplier restocking. The CLI
validates the version 14 save and the world ledger.

Phase 15 verifies priority payments, pro-rata rounding, restoration
before and after maturity, invalid collateral data, recovery after
settlement, correlated defaults and rejected sales when the dealer has
insufficient cash. The Godot test buys and sells shares, saves an open
portfolio and restores the payout in the CLI.
