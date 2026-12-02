# Game Design (high level)

The game design builds on the headless simulation described in
[`DOMAIN_MODEL.md`](DOMAIN_MODEL.md). See [`ROADMAP.md`](ROADMAP.md)
for milestone order.

## Implemented through Phase 7

- People, households, shared and personal accounts, population cohorts,
  and daily household needs.
- Companies, job positions, compensation terms, hiring, termination,
  payroll, and wage arrears.
- Production and household consumption of one essential good, with
  limited inputs, stock, bounded price adjustments, and sales revenue.
- Registered residential units with persistent title and household occupancy.
- Cash sales and fixed-term leases for vacant residential units, with
  rent collection and arrears linked to household finances.
- Separate savings balances, unsecured loans and mortgages funded
  from the bank's treasury, with instalments and arrears.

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

### Property and real estate
- Land ownership, construction, and building management.
- Expanded property financing and the interaction between housing prices,
  financing conditions, and the broader economy.

### Banking and finance
- Eventually broader banking products and multiple financial institutions.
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

### Media studios and conglomerates

This is a management game within the wider simulation. The player can
start or buy a specialist studio, operate it independently, or build a
group that owns studios, publishers and distributors. Studios can focus
on games, film, comics or other media. A parent company can allocate
budgets, approve projects, acquire subsidiaries and license franchises
across its portfolio. Studios retain their own workforce, projects and
financial results.

1. **Staff and finance the project.** Define required roles by format.
   Games can require designers, programmers and artists. Film can
   require writers, directors, cast and editors. Comics can require
   writers, illustrators and editors. The company hires, contracts and
   pays these teams through the employment and treasury systems.
2. **Produce and release the work.** Set a budget, schedule and target
   audience. Team skills, staffing and decisions affect completion,
   quality and costs. Marketing, distribution, price, reputation and
   competing releases affect reception and revenue. Royalties and
   distribution shares flow to the relevant companies and creators.
3. **Manage intellectual property.** Track the owner of each character,
   franchise or work, plus licenses by medium, territory, term and
   exclusivity. A license can include royalties, renewal terms or
   reversion. Contracts determine which assets and licenses transfer
   with a studio acquisition. A film license can coexist with comic
   publishing and game rights held by other companies.

Use original fictional companies, characters and franchises for parody.
A fictional entertainment group might own a superhero publisher and
acquire a film studio that controls screen rights to one of its teams.
This can enable a crossover film while leaving an existing game license
with a third party. The group's decision affects the subsidiaries'
budgets and the partners' future royalty income.

The initial scenario is one studio taking one project from hiring to
release and reconciling wages, sales and royalties. Add a second media
format and a time-limited adaptation license before expanding to
subsidiaries, acquisitions and multi-format franchises.

### Financial derivatives and market misconduct

The concepts behind *The Big Short* include mortgage-backed securities
(MBS), collateralized debt obligations (CDOs), credit default swaps
(CDS), and synthetic CDOs. For the simulation, start with mortgage
payments flowing into pooled securities. Model tranches with different
payment priority and loss exposure. A CDS buyer pays a premium for a
contractual payout on a defined credit event. Synthetic CDOs bundle
exposure through derivatives such as CDS. Repackaging tranches from
other CDOs can be explored later through CDO-squared structures.
[Financial Crisis Inquiry Commission report, chapter 8](https://www.govinfo.gov/content/pkg/GPO-FCIC/pdf/GPO-FCIC.pdf#page=173)

In-game contracts should expose their reference obligations, premiums,
payment dates, settlement triggers, priority, collateral and counterparty
exposure. A stress scenario can drive correlated mortgage defaults and
show the effects on tranche losses, payouts, liquidity and institutions
that owe more than they can settle. Connect settlement to the ledger
and make positions and losses traceable across holders.

For stories inspired by *The Wolf of Wall Street*, model fictional
brokerages, commission incentives, misleading promotions,
pump-and-dump manipulation and conflicts of interest. Simulate impacts
on investor demand, prices, investor losses, evidence, reputation and
regulatory or judicial consequences. Market behavior can exist before
the enforcement system connects investigations and sanctions.
[SEC market manipulation example](https://www.sec.gov/newsroom/press-releases/2018-37)

### Underground businesses and wagering

- **Clandestine cockfighting ventures.** Represent events with abstract
  contestants, simulated outcomes and cancellation. The business has
  venue costs, event revenue, liabilities and consequences under local
  rules. The event model focuses on the operation and its economic
  consequences.
- **Illegal wildlife resale.** The player buys existing inventory from
  fictional suppliers and resells it. Model supplier relationships,
  availability, provenance records, cash flow and potential confiscation
  under jurisdiction rules. Supply enters through the resale network.
- **Wagers and secondary contracts.** First add event wagers with
  odds, stakes, reserves, settlement and refunds on cancellation.
  Later, explore contracts referencing a betting pool's payout or a
  bookmaker's outstanding obligations. Track their collateral and
  losses separately from the original stakes. Reuse reference and
  settlement concepts from the derivatives system, with a separate
  rule set for event outcomes.

These businesses use the same core company, inventory and ledger
systems as other segments. A headless scenario should be able to
trace a canceled event or confiscated inventory through unpaid
obligations, financial loss and evidence for investigation.

### Prisons, gangs and organized crime

A prison is a persistent institution added through the justice system.
An incarcerated character keeps their identity, relationships, debts,
outside assets and relevant affiliations. A sentence and facility
placement change the person's schedule and available actions. Daily
routines can include work, services, visitation, privileges, discipline,
transfers and eventual release or parole.

Gangs, factions and mafia organizations have members, reputations,
alliances and rivalries. Prison factions can have ties to outside
organizations, and affiliation changes can affect a person's standing
inside and outside prison. Institutional events, witnesses, debts and
relationships feed the existing evidence, reputation and justice systems.
Escapes can be modeled as abstract game challenges with consequences
for custody, investigation and sentence state.

Start with admission, daily routine, affiliation, transfer and release
in one facility. Verify that the same person and their relationships
persist across the full sequence. Add deeper faction interactions and
links to outside organizations once that lifecycle works.

## Systemic interconnection and replayability

The player should want to see what happens next because a choice can
change what they can do tomorrow. Every major system should respond to
changes elsewhere in the world and produce outcomes that matter elsewhere.
Connections can run through shared people, money, contracts, resources,
reputation, or public events.

### Playable decisions

- **Make the situation readable.** Show what changed, its most relevant
  causes, and what the player can do about it. A studio owner can see
  a loan payment coming due and how a delay changes the cash forecast.
- **Give choices different costs and opportunities.** A studio missing
  a release date might negotiate a distribution advance, reduce the
  project's scope, or license a franchise to another studio. Each option
  changes what the player keeps, owes, or can do next.
- **Give actions immediate and lasting consequences.** A signed license
  can solve today's cash shortage, change next quarter's royalties, and
  give a competitor access to a new audience. Setbacks can open new
  paths through employment, entrepreneurship, or negotiation.
- **Let different runs produce different stories.** The same business
  decision can pay off in one market and struggle in another because
  prices, competitors, relationships, and demand have changed.

For each major system, define an incoming influence, an outgoing
consequence, and a player decision affected by the connection. Prove
the causal chain in a headless scenario. Once playable, test whether
players can explain the result and identify a meaningful next move.

### Examples of economic consequences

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
