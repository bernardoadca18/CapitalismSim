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
- Playable warehouse and courier shifts link production, transport, store
  inventory and payroll. The operator batches goods for dispatch and
  the courier uses the vehicle to replenish the market.
- Further work includes career progression and roles such as taxi or
  rideshare driver, bus driver, truck driver and hearse driver.

### Companies
- Founding and operating companies as a player.
- Physical establishments and a broader range of production and sales.

### Property and real estate
- The playable construction scenario supports buying a plot, building a
  home or shop, and renovating a vacant building. Materials, payroll and
  title transfers affect the same accounts as other economic activity.
- Building management, permits, larger sites and more varied materials
  remain future extensions.
- Expanded property financing and the interaction between housing prices,
  financing conditions, and the broader economy.

### Banking and finance
- Eventually broader banking products and multiple financial institutions.
- Investing; a stock market; eventually other financial markets
  (explicitly including future crypto/other markets as later work, not
  named systems today)

### Vehicles and transportation
- The temporary district supports driving a test car between stops in
  the first gameplay loop.
- Vehicle ownership and transactions are future work.
- Operating transportation-related professions (see Employment above)

### Open world and jurisdictions

#### World catalog and local rules

Plan a versioned catalog with worldwide coverage. A country contains
states, provinces or equivalent subdivisions, which contain cities.
Each entry has a stable ID and records its government, population,
economy, institutions and policies at the appropriate level. City
profiles add density, climate, terrain, industries, transport, services,
architecture and neighborhood patterns. Countries may use real names.
Real names for subdivisions and cities are an option. Geographic names,
dated reference data and game rules remain independently editable.

Resolve national, regional and municipal rules at the location of each
action, with explicit authority when rules overlap. A wage floor can
change a job offer, zoning and permits can constrain construction, and
local income and housing supply can affect rent and demand. Currency,
bank access, market rules and licensing affect business and investing.
The phone and computer show the same local rules and services as their
physical counterparts. Record the source and reference date of any real
data adopted for the catalog. The design starts with a small number of
representative jurisdictions and expands coverage over time.

#### Generation, persistence and travel

Generate terrain, roads, districts, lots and buildings from the save's
seed, the place profile and a versioned generator. Keep recognizable
anchors such as a coastline, river or street pattern, and vary the local
layout between saves. Persist stable parcel and building identities,
ownership, construction, contracts and changes to the generated layout.
Rebuild geometry on demand. Hold only nearby terrain, roads, exterior
cells and interiors in memory. Unloaded cities continue in aggregate,
preserving obligations such as mortgages, leases and payroll for tracked
entities. Loading a city restores its latest state.

Driving connects cities through a continuous road network. Load route
segments and the destination approach ahead of the player. Release the
departure city behind them once it is outside the active area. Handle
turnarounds, route changes and saves made on the road. Travel supports
visits and relocation between cities, regions and countries. Domestic
and international trips can use bus, rail or air where appropriate.
Relocation preserves the character's identity, assets and obligations
while changing their residence and access to local services.

Use compressed distances with plausible transitions through suburbs,
rural stretches, junctions and destination approaches. An initial
playtest target is two to five minutes between neighboring city edges.
Use the regional scale of the PS2-era *Grand Theft Auto* games as a
reference for pacing, with room to expand when routes support gameplay.
Test that route compression also works for delivery deadlines, travel
costs and the shared simulation clock.

#### Art direction, controls and interiors

Use *GTA III*, *Vice City* and *San Andreas* as references for distinctive
city moods and readable street-level play. Develop original buildings,
streets, signs and art. A dense northeastern city can use cool light,
overcast skies and heavy masonry. A subtropical coastal city can use
pastel facades, humid light and saturated evenings. A dry western city
can use warm haze, broad roads and sun-bleached surfaces. Give each city
its own combination of lighting, weather, color grading, street width,
materials, vegetation, signage and ambient sound. Allow variation by
district, time and weather within each profile.

Prioritize responsive walking, stable cameras and predictable collisions.
Use *San Andreas* as a handling reference for accessible arcade driving,
with progressive steering, readable braking and distinct vehicle feel.
Set a consistent baseline for controls and tune on a test route with
city streets, bends and a highway section.

Assign authored, reusable interiors by building use, occupant business,
footprint and neighborhood. Keep the entrance and interior linked to the
same property record. Homes support residence and everyday needs, stores
support purchases and stock, offices support jobs and company actions,
and banks support account services. Load interiors on entry and preserve
changes such as furniture, inventory and ownership. Start with a small
set of usable templates and expand the number of accessible buildings
as their interactions become playable.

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

The playable scenario has a studio that makes games and comics, a
time-limited adaptation license, a distribution deal and one acquisition
that transfers comic adaptation rights. Films, larger teams, independent
subsidiary operations, wider acquisitions and multi-format franchises
remain in the broader design above.

### Devices and the in-game internet

The player can carry a phone and use a computer at home or at work. Each
device runs a fictional operating system with its own interface and apps.
The in-world browser connects to fictional banks, brokerages, job boards,
retailers, government services and company sites. An action in an app uses
the same accounts, orders and contracts as its in-person counterpart.
Notifications report events from those systems, such as a bill due, a
trade execution, a delivery assignment or a project milestone.

- **Banking and investing.** Show balances and debt schedules, transfer
  money between eligible accounts, and access loans and repayments. Add
  brokerage screens for securities, quotes, positions, orders and
  settlement with the financial markets milestone. Access depends on
  the character's account, company role and jurisdiction.
- **Work and companies.** A phone can receive courier assignments, guide
  physical deliveries and support paid tasks such as responding to orders
  or customer messages. A computer can run remote office work, company
  payroll and studio production tools. A project may need better hardware
  to run, or finish faster with a stronger machine.
- **Property and public services.** Search the existing sale and rental
  listings, view leases and payments, and apply for construction permits
  when those systems are available. Each site uses the relevant property
  registry and local rules.
- **Equipment.** Sell complete computers and compatible parts through
  the same economy as other goods. Record owned hardware, installed parts,
  operating system and software in the save. Begin with prebuilt upgrade
  tiers, then support assembly with a case, motherboard, CPU, memory,
  storage, GPU and power supply. Simulated compatibility and capacity
  determine which configurations boot and which work they can run.

Start with a phone, a desktop and a shared service for a bank and a job
board. Verify that the same balance or assignment appears at a bank
branch, on the phone and on the computer. Then verify that a hardware
upgrade bought with earned money unlocks a paid task and that both the
device and the job survive saving and loading. Add brokerage, studio and
government services as their underlying systems become available.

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

The first playable market includes the supplier's equity issue, two
mortgage tranches, dealer quotes, and capped junior CDS protection.
Compare holding a junior bond, which receives the residual mortgage cash,
with buying protection, which pays when the junior tranche falls short.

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
