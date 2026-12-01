# Domain Model

The simulation combines the kernel introduced in Phase 1 with
population and money from Phase 2, companies and employment from
Phase 3, and the basic economy from Phase 4.

## Kernel concepts (implemented)

- **`SimulationInstant` / `SimulationDuration`** — integer-second logical
  time values. See `SIMULATION_MODEL.md`.
- **`SimulationClock`** — the authoritative current instant for a world.
- **`EntityId`** — a stable 64-bit identifier. Domain-specific wrappers
  include `PersonId`, `HouseholdId`, `CompanyId` and `JobPositionId`.
- **`ISimulationSystem` / `SchedulingPolicy` / `SimulationScheduler`** —
  the mechanism by which behavior is attached to the passage of time.
- **`DeterministicRandom` / `RandomStreamCatalog`** — reproducible
  randomness, with independent streams derivable per future domain,
  entity, and purpose.
- **`ISimulationCommand` / `CommandDispatcher`** — a request to change
  state, synchronously handled by exactly one handler.
- **`ISimulationEvent` / `SimulationEventBus`** — a notification that
  something happened, synchronously delivered to subscribers.
- **`SimulationEngine`** — composes all of the above into one coherent
  runtime for a single simulated world.
- **`SimulationSnapshotDto`** (in `Simulation.Persistence`) — the typed
  serializable representation of kernel and domain state.

## People, households, and money

- **`PopulationState`** tracks detailed persons and households, as well
  as aggregate cohorts with their own IDs. A household has a shared
  account. People who receive wages use a personal account.
- **`MoneyLedger`** uses integer minor units in one currency per world.
  Account balances stay nonnegative. Transfers preserve supply, and
  the sum of balances equals external credits minus external debits.
- **`HouseholdNeedsSystem`** uses the shared account to cover daily needs
  and records the cost that the household could not cover. Phase 4 uses
  market purchases for essential goods and external debits for the
  remaining housing and utilities costs.

## Companies and employment

- **`Company`** owns a treasury account and job positions.
  **`JobPosition`** defines a role and compensation terms.
- **`EmploymentContract`** connects a person to a company and position
  and records the agreed compensation. A position can have at most one
  active contract. Termination releases the position and retains the
  contract and its payroll history, even if the vacant position is removed.
- **`PayrollSystem`** transfers due wages from treasury to the employee's
  personal account. Insufficient funds leave arrears in `PayrollState`.
  Terminated contracts can receive repayments of arrears without accruing
  new wages.

## Production and consumption

- **`BasicEconomyState`** represents one good and a company that makes it.
  One input unit yields one finished unit up to a daily production limit.
  Inputs are finite. Production requires a current employee.
- Payroll, production, and household purchases run daily in that order.
  Households buy up to one unit per member, constrained by stock and
  cash. When the shared balance falls short of the day's budget, members
  transfer available funds up to the shortfall in ascending ID order.
  Households are served in ascending ID order.
- Each purchased unit is consumed immediately and satisfies one member's
  essential need. The buyer pays the seller through the ledger. The need
  is valued at the profile's per-person reference cost and the transaction
  uses the current market price.
- The price starts at 2,500 minor units. If the day's requested units
  exceed the stock immediately after production, the next day's price
  rises by 250. Surplus supply lowers it by 250. The bounds are 1,250 and
  5,000. Requested units include needs that households cannot afford.

## Future domains

Fundamental properties come next. The game design and roadmap cover
later domains including banking, expanded markets, transportation, and
jurisdictions. See [Game design](GAME_DESIGN.md) and [Roadmap](ROADMAP.md).
