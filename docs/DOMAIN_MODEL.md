# Domain Model

The simulation combines the kernel introduced in Phase 1 with
population and money from Phase 2, companies and employment from
Phase 3, the basic economy from Phase 4, residential property from
Phase 5, the real estate market from Phase 6, and banking from Phase 7.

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

## Residential properties

- Each residential unit has a stable `PropertyId` issued by the world
  allocator, a name, a titleholder, and optional household occupancy.
  Title can be held by a person or company already in the simulation.
- Each unit houses at most one household, and each household has at most
  one residence. Moving into a vacant unit releases the old one. A
  rejected move preserves both residences. Vacating changes occupancy
  and leaves title intact.
- An administrative title assignment preserves the property ID and
  occupancy. Listings and active leases reserve the unit for handling by
  the market, including during restoration.
- Every registered unit survives a save. The physical representation
  can later be loaded or unloaded while retaining the same property ID.

## Real estate market

- The owner of a vacant unit can offer it for sale or lease and can
  withdraw the offer. A quote applies a 10% premium when households
  without a residence outnumber vacant units or a 10% discount when
  vacant units are more numerous, rounded in minor units. The owner
  chooses the asking price, which stays fixed for the listing.
- A purchase transfers the asking price between the buyer and seller
  settlement accounts and changes title. Insufficient funds leave the
  balances, title, and offer available for retry.
- A fixed-term lease moves the household into the unit and starts a rent
  schedule with a defined amount, cadence and number of instalments.
  After payroll, the rent system collects what is available from the
  shared household balance and member contributions. Unpaid amounts
  stay as arrears. Older leases have priority by ID.
- The last scheduled charge ends the lease and releases the property.
  The final balance remains payable to the original landlord even after
  the household moves. An occupied unit satisfies the housing need.
  Households without a residence record a housing shortfall. The market
  uses rent transfers to represent housing expenses, with the existing
  external debits retained for utilities.

## Banking, credit, and debt

- One company acts as the bank. Each eligible person or company may
  open a savings account with its own ledger balance. Deposits and
  withdrawals transfer funds between the customer's ordinary account
  and savings. The bank lends from its company treasury.
- The bank can disburse an unsecured loan to a customer account. For a
  mortgage, it pays the full asking price directly to the seller. The
  buyer receives title, and the property secures the loan. A pledged
  unit can be occupied or rented. Transferring its title or listing it
  for sale requires settling the loan first.
- A loan uses integer minor units and fixed simple interest over the
  full term. Interest in basis points is calculated on the original
  principal and rounded down. The total is split across instalments,
  distributing rounding remainders to the earliest ones. Payments
  reduce interest first and then principal.
- The daily schedule runs payroll, debt service, rent, production and
  consumption in that order when all domains are enabled. Debts are
  serviced by ID from the borrower's ordinary account. Unpaid billed
  amounts become arrears and can be repaid as funds arrive, including
  after the final due date. Repayment releases the lien at zero balance.
  Balances stay nonnegative, and all disbursements and repayments are
  ledger transfers.

## Future domains

Headless consolidation and stress testing come next. The game design
and roadmap cover later domains including expanded markets, transportation, and
jurisdictions. See [Game design](GAME_DESIGN.md) and [Roadmap](ROADMAP.md).
