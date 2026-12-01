# Game Design (high level)

The game design builds on the headless simulation described in
[`DOMAIN_MODEL.md`](DOMAIN_MODEL.md). See [`ROADMAP.md`](ROADMAP.md)
for milestone order.

## Implemented through Phase 4

- People, households, shared and personal accounts, population cohorts,
  and daily household needs.
- Companies, job positions, compensation terms, hiring, termination,
  payroll, and wage arrears.
- Production and household consumption of one essential good, with
  limited inputs, stock, bounded price adjustments, and sales revenue.

## Planned systems

### People and households
- Consumption of a broader range of goods and services.
- Dynamic changes between individual and aggregate population detail.

### Employment and careers
- Career progression and playable shifts.
- Active professions: taxi driver, rideshare/app driver, bus driver,
  courier, truck driver, hearse/funeral driver, etc.

### Companies
- Founding and operating companies as a player.
- Physical establishments and a broader range of production and sales.

### Property and real estate — FUTURE
- Owning land, constructing and managing buildings
- Buying, renting, financing property
- A real estate market with prices influenced by the broader economy

### Banking and finance — FUTURE
- Bank accounts, savings, debt, loans, mortgages
- Investing; a stock market; eventually other financial markets
  (explicitly including future crypto/other markets as later work, not
  named systems today)

### Vehicles and transportation — FUTURE
- Owning and driving vehicles
- Operating transportation-related professions (see Employment above)

### Geography and jurisdiction — FUTURE
- Multiple cities, later multiple states/provinces and countries
- Distinct currencies and legislation per jurisdiction

### Formal and informal economy — FUTURE
- A formal, regulated economy (implemented first)
- Eventually an underground/clandestine economy
- Eventually enforcement, crime, a judicial system, and possibly combat

## Systemic interconnection (the core differentiator)

The defining goal is that these systems, once they exist, share one
economic reality. Illustrative future scenarios (not implemented):

- A company closing a factory can destroy jobs, reduce regional income,
  reduce consumption, raise loan delinquency, affect rents and property
  prices, ripple into other companies' results, move equity prices, and
  change public tax revenue.
- A central bank raising interest rates can raise the cost of credit and
  mortgages, cool real estate demand, reduce investment and consumption,
  trigger bankruptcies, and move financial markets.

Realizing this requires the deterministic, shared kernel built in
Phase 1 — a common clock, a common scheduler, and a common source of
reproducible randomness that future systems can safely build on.
