# Systems lane: several trading systems in one simulation

Worktree C:\Users\tukum\Downloads\csim-swarm\systems, branch swarm/systems, based on swarm/integration.
All work is on that branch; nothing was pushed.

## What was built

### 1. K8: N trading systems under one clock

A Simulation now owns one TradingSystemScope per trading system. Each scope holds that system's
allocation plan, abatement portfolio, compliance register, allowance ledger, government account, cash
book, company finance, market journal, and (in SystemMarkets) its exchange, OTC desk and auction
schedule. The engine's modules take ISystemScope instead of Simulation, so nothing inside them
changed shape: the twenty-odd modules read the same members they always did, from their own system.

- src/CarbonSim.Engine/Domain/ISystemScope.cs, TradingSystemScope.cs (new)
- src/CarbonSim.Engine/Run/SystemMarkets.cs (new), SimulationRun.cs (rewritten around per-system
  markets; Exchange/Otc/Auctions remain as the one-system shorthands and refuse on more than one)
- Domain/Simulation.cs: Scopes, ScopeFor, ScopeOf, ClockRules, and the single-system shorthand
  properties that now refuse with a message on a multi-system run
- Domain/Company.cs: Company.System, attached once by the TradingSystem that lists the company;
  Unit.System follows its company. A company in two systems is refused.
- Domain/TradingSystem.cs: attaches its companies
- Market/Auction.cs, Market/Exchange/OrderBook.cs, Market/Otc/OtcMarket.cs: bids, orders and
  offers name a system and refuse one from another system
- Bots/SimulationBots.cs: each bot trades out of its own company's system; Act takes the
  per-system markets
- Snapshot/*: capture and restore change to a list of system bundles

Assumption (one comment in Simulation): the clock is the exercise's, not a system's, so every system
must share years, auctions per year, year length and auction window. The run is refused at creation
otherwise.

Tests: tests/CarbonSim.Engine.Tests/Market/MultipleSystemTests.cs (6). First run was red on two of the
six and both were real: the OTC desk accepted an offer between systems (now refused, with a test), and
my auction-price expectation was wrong (a part-sold lot clears at the system's own floor, which the
test now records as evidence that the two floors are separate). The engine scaffolding itself was
written before these tests; the first red for it was the whole engine suite failing to compile
against the old single-system constructors, and the one-system behaviour was then pinned by the
existing golden, which did not move.

### 2. C6: offsets from another system

Offsets now remember the system that issued them. A system may count another system's offsets only up
to Parameters.OffsetsFromOtherSystemsLimit (share of the year's obligation, default 0, so today's runs
are unchanged), and the ordinary offset usage limit still applies. Own offsets fill the usage limit
first and foreign offsets take what is left of their own share (assumed; commented in
ComplianceRegister.Plan). The split is recorded on the year-end result
(CompanyCompliance.OffsetsFromOtherSystems) and reported as two rows with their two average sale
prices (this system's journal, and the mean of the other systems' journals over the same years).

- Market/AllowanceLedger.cs: offsets kept per (company, origin system), carried through trades;
  GrantOffsetsFrom, AvailableFrom, AvailableFromOthers, HeldFromOthers
- Compliance/ComplianceRegister.cs, Compliance/SurrenderPlan.cs, Compliance/CompanyCompliance.cs
- Reporting/SystemReport.cs: OffsetsFromThisSystem, OffsetsFromOtherSystems,
  AverageOffsetPriceThisSystem, AverageOffsetPriceOtherSystems, and ISystemScope.AllSystems
- Domain/Parameters.cs, Scenarios/ScenarioFile.cs and ScenarioLoader.cs (offsetsFromOtherSystemsLimit)
- Host: SimulationClockService.DisburseOffsetsAsync(..., int? fromSystemId), IAdminSession, the
  Disburse offsets form's issuing-system select
- Screens: SystemReportRows two new rows and two prices; CSV the same four rows

Tests: tests/CarbonSim.Engine.Tests/Market/OffsetsFromOtherSystemsTests.cs (5). One went red on the
first run and found a real defect: the plan reserved the cross-system share before the own pool, so a
company holding 150,000 of its own offsets used only 100,000 and 100,000 foreign; the computation was
corrected so own offsets fill the limit first.

### 3. Persistence round trip with two systems

Migration 20261107102707_SystemsMultiple: TradingSystems from one row to many; TradingSystemId on
sectors, companies, allocation years, granted years, government, reserve, issued, cash, fines,
journal, exchange, order books, orders, book trades, OTC offers and every auction table; keys widened
accordingly; OriginSystemId on the ledger; OffsetsFromOtherSystems on compliance results;
OffsetsFromOtherSystemsLimit on parameters.

The generated migration was repaired twice by hand: the previous lane's snapshot was missing several
columns that the database already had (the generator tried to add AnnualOutput, AiShare, AiDifficulty,
IntensityBenchmark, CurrencyCode and CurrencySymbol again - removed from both Up and Down), and the
generator rebuilt OrderBooks without any foreign key (added back explicitly). To let SQLite rebuild
the tables whose key changed, the child-to-parent foreign keys among the market and government tables
were replaced by cascades from the run row; the keys still join the rows and the mapper writes them
together. Noted in docs/handover.md.

Tests: tests/CarbonSim.Data.Tests/MultipleSystemRoundTripTests.cs (2). Red first: the first run
failed on the migration (foreign key mismatch), then on a duplicate BausGrowthId, then on the
OrderBooks cascade - each was a real schema defect, fixed in turn. The second test pins that a
scenario without a systems array still loads as one system.

### 4. Admin #31: system design on setup, and the scenario's systems array

- ScenarioFile: a systems array; when absent, today's single-system file loads unchanged. Loader:
  per-system parameters, sectors and companies; globally unique company names and system ids; the
  clock-shape check comes from Simulation.
- ScenarioDraft: Systems beside the first system (which stays in the draft's own fields, so every
  existing setup binding keeps working); AddSystem, DuplicateSystem, RenameSystem, DeleteSystem,
  AssignCompany, and ToJson writing the systems array when there is more than one. Deleting the first
  system or one that still has companies is refused.
- AdminSetup.razor: a *Trading systems* card (list, rename, duplicate, remove, add) and a company
  assignment table; the existing setup fields continue to edit the first system's rules.

Tests: tests/CarbonSim.Web.Tests/Admin/ScenarioDraftSystemsTests.cs (5). One went red first and
corrected the test rather than the code: a system with no companies is refused by the loader, which is
the behaviour we want, so the fixture now keeps one company in each system.

### 5. Admin #21 / player #33: Choose System

- AdminSession.SnapshotAsync(runId, systemId) builds the console detail from the chosen system;
  AdminRunDetail carries SystemId, SystemName and the run's Systems.
- AdminLayout: a *Choose system* picker in the header when the run has more than one system;
  AdminContext keeps the choice and reloads every report page with it. Reports, live markets and the
  CSV all read the scoped detail.
- PlayerSession reads the company's own system for every figure (rules, books, markets,
  counterparties, leaderboard); a player therefore sees only their own system, with no picker, because
  a company belongs to exactly one system.

Assumption: the player's Choose System is satisfied by scoping to the player's company rather than a
dropdown, since the chosen model gives a company one system.

## What moved on screen or in the golden (lesson 9)

- The seeded single-system run did not move: fidelity-golden.md is unchanged and the Engine suite
  asserts it.
- New: the setup screen's *Trading systems* card and company assignment table; the console header's
  *Choose system* picker; four rows in the system report (offsets from this system, from other
  systems, and the two average sale prices) on the player's System info, the console Reports and the
  CSV; the Disburse offsets form's issuing-system select.
- No existing row changed its label or number with the defaults.

## What was left out, and why

- The console's mid-run rule controls (collar, compliance limits, years not yet granted, market
  access) apply to every system at once. The engine has per-system overloads
  (ChangeCollar(system, ...) and the same for the other three); the console does not yet name a
  system for them.
- Additional systems' rules and sectors are edited through the scenario JSON (the setup's own fields
  edit the first system). Adding a system copies the first system's rules and sectors.
- The *Choose system* picker itself has no bUnit test; it is covered by the green Web suite and the
  draft tests, not by an assertion on the rendered picker.
- Allowance linking across systems (allowances are not fungible between systems by design) and
  cross-system exchange/OTC trading are out of scope.
- A player's company is found by name; duplicate company names across systems are refused by the
  loader.

## Gate (after the last code edit, through the build lock, one at a time)

| Check | Result |
|---|---|
| dotnet build CarbonSim.sln | 0 warnings, 0 errors |
| dotnet format CarbonSim.sln --verify-no-changes | clean |
| dotnet test tests/CarbonSim.Engine.Tests | 518 passed, 0 skipped, 0 failed (was 507) |
| dotnet test tests/CarbonSim.Data.Tests | 32 passed, 0 failed (was 30) |
| dotnet test tests/CarbonSim.Web.Tests | 400 passed, 1 skipped (LoadFullTests, by design), 0 failed (was 395) |

The three suites were re-run after the final edits (the mapper split and the documentation changes)
at the counts above.

## Proposed re-score (recount rows, full 1 / partial 0.5)

| Row | Before | After | Why |
|---|---|---|---|
| K8 (rules) | MISSING | MATCH | N systems under one clock, per-system books and markets, each system's auctions clear independently; one-system run unchanged (golden). |
| C6 (rules) | MISSING | MATCH | Offsets carry their origin; a system's cross-system share caps their use; the report rows and both average sale prices are in place. Assumption: own offsets are spent before foreign ones. |
| Player #33 (Choose System) | MISSING | MATCH | A player reads only their own company's system, which is the multi-system behaviour the row asks for; a picker is not needed when a company has one system. |
| Admin #21 (Choose System) | MISSING | MATCH | Header picker scopes every report page, the live markets and the CSV. |
| Admin #31 (system design) | MISSING | MATCH | Add, duplicate, rename, delete a system; companies assigned between systems; scenario JSON carries systems while single-system files still load. |

