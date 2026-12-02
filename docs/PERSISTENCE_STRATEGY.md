# Persistence Strategy

## Current JSON snapshots

`SimulationSnapshotDto` is the typed format used by the Phase 3 through
Phase 7 scenarios. Format version 6 contains the following sections:

- Kernel state with world seed, logical clock, next entity ID, and next
  event sequence number.
- Population and household needs, including individuals, households, and cohorts.
- Monetary ledger with account owners, balances, currency, and supply counters.
- Companies and job positions, including treasury accounts and compensation.
- Employment contracts and payroll state, including due dates and arrears.

Phase 4 writes version 7 with a required `BasicEconomy` section. It
records the seller, input reserve, production limit, current unit price,
and cumulative production, demand, sales, and revenue. Remaining inputs
and unsold stock are derived from those quantities. The reader checks the
seller and validates the prices, revenue and quantity bounds. Version 6
saves still load with the systems and snapshot format of their scenario.

Phase 5 writes version 8 with a required property registry and the
preceding domain sections. Each entry stores the property ID, name,
titleholder ID, and occupant household ID (zero for vacancy). The reader
validates property IDs against the global allocator, checks owner and
occupant references, and reconstructs the residence lookup. Version 6
and 7 saves still load in their original modes.

Phase 6 writes version 9 with the real estate market section. It
contains offers, sales totals, and lease contracts with accrued arrears,
paid rent and the next due day. The reader reconciles the schedule and
amounts with elapsed simulation time, validates settlement participants,
and reconstructs reservations for offers and active leases. Version 8
remains readable for property worlds created before the market.

Phase 7 writes version 10 with the bank company, customer savings
account links, and loans with their terms, billed instalments, and
payments. Savings balances remain in the ledger. The reader checks
account ownership, payment totals and schedules, and reconstructs liens
from outstanding mortgages. Versions 6 through 9 retain their original
layouts and scenario compatibility.

The Phase 3 through Phase 7 CLI scenarios write and load their formats through
`JsonFileSimulationSnapshotStore`. To resume, it reconstructs an engine
with the snapshot seed and currency and registers the scenario's systems
at the original cadences. The restored clock determines the next due
occurrences. Restoring preserves entity IDs and the allocator cursor.

The Phase 8 stress runner also uses version 10. Its external stress
schedule is reconstructed from the saved logical clock and world
entities. On a boundary day it advances the scheduled systems and
applies the external input before saving. Resume a stress snapshot in
`--phase8` mode to continue that schedule.

The reader validates the version, entity identities, account ownership,
supply accounting, and relationships across domains. An active contract
requires an existing position. A terminated contract can retain the ID of
a removed position, and its wage arrears remain payable through the
employee's account and the company's treasury.

The default CLI mode uses `KernelSnapshotDto` through
`JsonFileKernelSnapshotStore`. That format also carries diagnostic probe
state keyed by system ID. Both stores use JSON via `System.Text.Json`.
An unsupported version is rejected with `SnapshotFormatException`.

## Future: hybrid persistence (not implemented)

As real domains (people, companies, property, etc.) are added, a single
flat JSON document will not scale to the data volumes implied by
`docs/SIMULATION_MODEL.md`'s "simulation LOD" philosophy. The expected
long-term direction — not designed in detail here, since doing so now
would be speculative — is a hybrid of:

- **Snapshots** for compact, frequently-needed state (much like today's
  kernel snapshot, extended with new top-level sections per domain).
- **Deltas** for large, slowly-changing state, so we don't need to
  rewrite an entire world's data on every save.
- **Indexed/queryable data** (plausibly SQLite) for domains that
  genuinely need random access at scale — for example, per-property or
  per-company records in a large world — rather than being deserialized
  wholesale into memory.

A guiding principle for that future work: **procedurally generated state
should preferably be reconstructed from `(seed, deltas)` rather than
persisted in full**, consistent with `RandomStreamCatalog`'s design —
if a piece of world state can be regenerated deterministically from the
world seed plus a short history of the decisions that diverged from pure
generation, storing that history is far cheaper than storing the
generated result itself.

No SQLite dependency, delta format, or indexing scheme is introduced in
this phase; that would be exactly the kind of premature, speculative
infrastructure the project brief asks us to avoid.

## Versioning discipline

Bump the affected version constant for breaking format changes.
`KernelSnapshotWriter.CurrentFormatVersion` remains at 6 because the
kernel format retains its shape. Keep the save/load equivalence tests
passing whenever snapshot contracts change.
