# CarbonSim clone - handover

This is the map for whoever picks the project up next: what it is, where everything lives, how to
build, test, run and deploy it, what is deliberately not finished, and what to do first.

## 1. What this is

A from-scratch, behaviourally faithful clone of EDF CarbonSim: a multi-user emissions-trading
system training game. A trainer configures an exercise (sectors, companies, units, abatement menus,
ETS parameters), players run virtual companies that must comply with a declining cap at least cost,
and rule-based bots trade alongside them. Compliance is possible through free allocation, government
auctions, an exchange, OTC trades and abatement, with surrender, banking and penalties at year end.

The original is proprietary and may not be copied. Everything here is written for this project
from public documentation and observed behaviour; research/ is a specification reference, never a
source of strings, styles or assets (see lessons.md).

Fidelity means the acceptance envelopes in
research/2026-09-13_bot-logic-and-numeric-fidelity-options.md section 6, not EDF numbers.

## 2. Architecture map

Three source projects and three test projects.

| Project | What it holds |
|---|---|
| src/CarbonSim.Engine | The whole game, as a pure class library. No web, no database, no clock of its own. |
| src/CarbonSim.Data | EF Core model, one SQLite migration set, the repository, and the account store. |
| src/CarbonSim.Web | ASP.NET Core host: Blazor Server player screens, the admin console, JSON endpoints, the SignalR hub, and the in-process driver. |
| tests/CarbonSim.Engine.Tests | Engine rules and the seeded fidelity run. |
| tests/CarbonSim.Data.Tests | Save/reload round trips, provider selection, the SQLite backup drill. |
| tests/CarbonSim.Web.Tests | bUnit component tests, host integration tests, the load harness, and the Playwright walks (screens, phone width, Vietnamese, admin, accessibility). |

Inside the engine the shape is: a Simulation holds the state and the scenario; the run module
(Engine/Run) owns the order of operations and returns a typed result for each verb; the host
(Web/Simulations) holds the one gate every mutation goes through and broadcasts from that result. Every
screen reads a copy built while the gate is held, never a live engine object.

    Engine             Simulation state: AllocationPlan, Abatement, AllowanceLedger, Cash, Compliance
    Engine/Run         SimulationRun owns the verbs; each returns a RunResult (notices, fills, books, order)
    Engine/Allocation  Standing: the one answer to "where does this company stand this year"
    Engine/Market      Auction, Exchange (OrderBook.FitToBand), Otc, TradingWindow (who may trade when)
    Engine/Reporting   Scoring, Leaderboard, SystemReport -> SystemTotals
    Web/Simulations    SimulationRegistry: the gate and ApplyAsync (verb -> collect -> invalidate -> broadcast)
    Web/Simulations    SimulationClockService: the tick loop and the trainer's controls; HostedRun holds a live run
    Web/Player         PlayerSession: the PlayerView read model; actions return typed results (OrderOutcome)
    Web/Admin          AdminSession: the AdminRunDetail read model and the console's actions
    Web/Components     Blazor screens; Display formats every figure they share

The engine owns state; the host owns time. A run advances only when something calls the driver,
which in production is a hosted service ticking once a second.

## 3. Where each mechanic lives

| Mechanic | File |
|---|---|
| Virtual-year clock, states, auction sections | src/CarbonSim.Engine/Clock/SimulationClock.cs |
| The run module: verbs, order of operations, typed results | src/CarbonSim.Engine/Run/SimulationRun.cs, RunFacts.cs |
| The current rules (the Parameters accessor) | src/CarbonSim.Engine/Domain/Simulation.cs (Simulation.Rules) |
| Cap, sector cakes, free allocation, BAU growth | src/CarbonSim.Engine/Allocation/AllocationPlan.cs |
| Where a company stands: emissions, held, available, shortfall, position | src/CarbonSim.Engine/Allocation/Standing.cs |
| Abatement lifecycle (build, operate, expire, shutdown) | src/CarbonSim.Engine/Abatement/ |
| Sealed-bid uniform-price auction, collar, forward vintages | src/CarbonSim.Engine/Market/Auction.cs, AuctionSchedule.cs |
| Government reserve and auction revenue | src/CarbonSim.Engine/Market/GovernmentAccount.cs |
| Exchange order book (market, limit, stop, partial fill, all-or-none, band, FitToBand) | src/CarbonSim.Engine/Market/Exchange/ |
| The outcome of an exchange order (fills, resting, refusal) | src/CarbonSim.Engine/Run/OrderOutcome.cs |
| OTC offers (one partner or several; missed) | src/CarbonSim.Engine/Market/Otc/ |
| Instrument balances and escrow | src/CarbonSim.Engine/Market/AllowanceLedger.cs |
| Year-end surrender, banking, penalties, fines | src/CarbonSim.Engine/Compliance/ComplianceRegister.cs |
| Capital, overdraft and interest, operating profit | src/CarbonSim.Engine/Finance/ |
| Marginal cost of compliance, leaderboard, system report | src/CarbonSim.Engine/Reporting/ |
| Rule-based bots and the AutoTrade fleet | src/CarbonSim.Engine/Bots/ |
| Scenario JSON loader and validation | src/CarbonSim.Engine/Scenarios/ScenarioLoader.cs |
| The save/restore boundary (every drawn value is carried) | src/CarbonSim.Engine/Snapshot/ |
| EF model and the engine-to-table map | src/CarbonSim.Data/CarbonSimDbContext.cs, Persistence/SimulationMapper.cs |
| Live runs, the per-run gate, the one ApplyAsync primitive, the event feed | src/CarbonSim.Web/Simulations/SimulationRegistry.cs |
| Run-view helpers both sessions share (year-of, reserve) | src/CarbonSim.Web/Simulations/RunViews.cs |
| The tick loop and admin controls | src/CarbonSim.Web/Simulations/SimulationClockService.cs |
| Player read model and its shared view cache | src/CarbonSim.Web/Player/PlayerSession.cs |
| Admin read model and controls | src/CarbonSim.Web/Admin/ |
| Player and admin screens | src/CarbonSim.Web/Components/ |
| Styles (palette, focus ring, phone layout) | src/CarbonSim.Web/wwwroot/app.css |

## 4. Build, test, run, deploy

    dotnet build CarbonSim.sln          # zero warnings, warnings are errors
    dotnet test CarbonSim.sln           # everything, Playwright included
    dotnet format CarbonSim.sln         # house style
    dotnet run --project src/CarbonSim.Web          # development, localhost only
    powershell -File scripts/run-demo.ps1           # the internal demo host

The solution targets net10.0 (LTS, supported to November 2028); Directory.Build.props holds the
single TargetFramework line. .github/workflows/ci.yml runs the same gate (build, format, test with Playwright) on windows-latest.

The full load run is opt-in (about twenty minutes of real time):

    $env:CARBONSIM_LOAD_FULL = '1'
    dotnet test tests/CarbonSim.Web.Tests --filter FullyQualifiedName~LoadFullTests

Deployment is a published build on one host started by the script; there are no containers. The
detail (configuration, tunnels, TLS, PostgreSQL, backup and restore, password resets) is in
[deployment.md](deployment.md). Running the two-day agenda is in
[trainer-runbook.md](trainer-runbook.md), and the guide for internal testers is
[tester-guide.md](tester-guide.md).

## 5. Known gaps

**The fidelity envelopes all hold.** Since 2026-10-23 the envelopes hold the clone to what the
original was observed doing (the owner's decision; sources in reports/fidelity/audit-c-numbers.md,
section 3). The seeded three-year run of scenarios/vietnam-2024.json holds all of them: every
company-year complies (726 of 726, no penalties), year 1 clears at 126.08 (the original's demo
123.55) and prices rise to 199.71 by year 3. The leaderboard spread runs from -0.03 to 35.73 per
tonne against the lecture's +/-40. Since 2026-11-07 the cost is the glossary's basis (money spent on
abatements and compliance instruments over the obligation), which removed the sale and penalty
figures that had pushed the bottom to -109.81, and a bot now builds a costly project only when it
owes tonnes the project can replace. The top came down when the dearest menu rung was priced at 200
and the growth band narrowed to 2-4%; both are scenario authoring, and the sweep table is in
swarm-numbers.md. Bots also bid on the auction's forward lots now, taking part of a later vintage's
expected shortfall in the year's last auction at a discount to the current vintage, which is why the
price path rises less steeply (swarm-e10.md). The golden is re-baselined deliberately and the suite
asserts it. The numbers live in tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md, which the
suite asserts on every run.

**The per-unit allocation factor stays.** The original's allocation method is fixed (Glossary,
Allocation), and the clone's allocation-based weighting is not in it. Removing it was measured
(swarm-numbers.md): the fleet is short by the free-allocation gap in every year, so no company has
allowances to sell until abatement outgrows its shortfall; the no-factor runs lose the exchange's ask
side in year 1 and fall to 464-491 of 726 compliant company-years, and the one menu deep enough to
restore compliance pins the auction to the 100 floor for all three years. The weighting keeps the
market two-sided and is documented as scenario fiction in the scenario's notes.

**A crash loses the year in progress.** Runs are saved when created and at each year end. A reload
replays that year; the pending notice queues are not saved, so one auction notice may repeat.

**One currency per exercise, not per deployment.** Each run carries its own code and sign
(`Parameters.CurrencyCode/Symbol`, chosen on setup, defaulting to the host display currency),
and the run pages render in it (`Components/Shared/RunCurrency.razor`, which scopes
`Display.Currency` anew on every render). The host setting stays the default for new drafts
and for pages without a run.

**PostgreSQL is switchable but unexercised.** The provider is chosen in configuration and the model
scripts as PostgreSQL SQL, but the schema has not been applied to a live server. The shipped
migration set is SQLite-only; PostgreSQL builds from the model.

**One trading system per simulation**, as the snapshot and the registry both assume.

**Admin setup covers the exercise and the roster.** The setup screen edits the rules (including
the cap reduction as an end-of-simulation target, the linear cap path, the schedule of sales by
vintage, automatic banking, the unlimited budget, a credit-limit factor and the four optional rules),
the offset carry-over limit (blank for none; anything over it is cancelled at the year end and
announced in Messages) and the share of each year's volume withheld from the auction schedule
(reported as "allowances withheld for the reserve"; `GovernmentReserveToAuctionPercent` still
decides whether any of the reserve is offered again),
the AI difficulty, the companies (add, delete, rename, move to another sector, player or AI owner,
capital and credit limit), the units (add, delete, name, baseline, operating profit, a maximum
abatement share, allow re-implement, and projects of their own beside the sector menu), the sectors
(an optional free allocation share and emission variation range each, and a new sector) and their
menus; the setup downloads as scenario JSON and an uploaded file fills it once `ScenarioLoader`
accepts it (1 MB limit). The credit-limit factor multiplies a company's yearly operating profit, an
assumption: the original names no base. The maximum abatement share is read as a cap on the tonnes a
unit's projects may remove in a year, as a share of its emissions (`Unit.MaximumAbatementShare`,
catalog `MaximumQuantityOfAbatement`, "(%)"), an assumption; a project that would take a unit past it
is still sold. Bots never re-implement, whatever the switch. Renaming a sector does not rename its
growth row or its companies' sector. Forward lots further out than next year get no AI demand (bots
bid only on the current vintage).
Setup also covers an intensity target per sector (benchmark tonnes per unit of output times each
unit's yearly output, replacing the sector cake share), an AI share per sector applied to the draft
deterministically (first companies in draft order go to the bots) with a per-sector difficulty,
and the exercise currency. The **Server** page (/admin/server) shows health, build,
database size, recent log lines and run counts, with the database download and the guarded
database reset (word RESET, backup first, refused while a live exercise is on the shelf) and
server restart (word RESTART, the host stops and is started again from outside); a player is
turned away.

**The allocation method is fixed.** Each unit carries an allocation factor as scenario fiction,
like its baseline emissions: the factor weights the unit's share of its sector's free allocation
(mean-preserving within the sector) and the console offers no control that edits it, so the method
of allocation cannot be adjusted mid-exercise. System info states this as fixed text, and the
scenario file's notes say the same.

**Manual surrender covers the surrender and the bank.** In a manual exercise a human company sets
how many allowances and offsets it surrenders and, optionally, the most it banks of what is left
(`ComplianceRegister.SetSurrender(..., bank)`, one plan behind the year end and the screen's
preview); blank banks automatically up to the limit, or nothing when the exercise turns automatic
banking off (`Parameters.AutomaticBanking`), and the rest is forfeited. The bank amount is saved
(migration `BankAmountAndOptionalRules`).

**The trade history is per order.** The exchange keeps every order it accepted (`OrderBook.Orders`,
saved in the Orders table by status), and the dashboard lists a company's orders with what each
traded for (`Exchange.HistoryOf`); an OTC offer is a row of its own. The two markets number orders
apart and neither stamps a time, so inside a year the exchange's orders list before the OTC ones.

**A mid-run change cannot touch a year already granted or the roster.** The trainer can add a
project to a sector's menu or change one (`SimulationRun.SetAbatementOption`: units that have not
bought it see the new terms, a unit that has keeps its own; a unit's own projects are setup-only).
The trainer can also
move the collar, change the offset usage limit, banking limit and cash penalty
(`SimulationRun.ChangeComplianceRules`), open or close the markets (`SimulationRun.SetMarketAccess`),
set a stopped clock (`SimulationRun.SetClock`), and change the cap, its reduction, the free share, a
sector's growth band and the offset supply of the years not yet granted
(`SimulationRun.ChangeFutureYears`, which lays those years' auctions out again). A reserve re-offered
into the first such auction goes back to the reserve when that year is laid out again.

**Batch D player screens.** The dashboard and the Abatement page share one timeline component
(`src/CarbonSim.Web/Components/Shared/AbatementTimeline.razor`), fed by the phases
`ImplementedAbatement` gives each project. The pill reads `ImplementedAbatement.StatusAt` at the
red "now" marker; `StatusIn` (the whole year) is still what the books use. The dashboard's **How
you compare** chart sets the company's overall marginal cost per tonne
(`Compliance.OverallMarginalCost`, from `Scoring.Overall`) beside
`PlayerView.BoardAverageMarginalCost`, a plain mean of the board the player is shown, so it is null,
and the chart hidden, when the leaderboard is hidden. Assumption: the original's comparison bar names
neither side. **My trade history** is one row per order (`PlayerSession.BuildMyOrders`, at most 200
rows, exchange orders before OTC offers inside a year). The engine keeps every order it accepted
(`OrderBook.Orders`, `OrderBook.HistoryOf`; migration `ClosedOrderHistory` adds `Orders.Year`, so an
order saved before it shows year "-"). The Exchange summary has
per-vintage auction prices (`AuctionSchedule.PricesFor`: low, latest, high and a plain, unweighted
mean of the vintage's clearings; a lot that sold nothing is not counted) and an OTC **Top open
offer** (`OtcMarket.BestBidFor(product, viewer)`): the highest price of the pending offers the viewer
is a party to, so an outsider reads nothing. The OTC last trade is the run's latest OTC deal in the
product, whoever made it. Assumption: the OTC market has no bids of its own, so the strip's best bid
reads the highest price still asked among the offers the company can see. The console's run functions
are separate pages under `/admin/run/{id}/` (AdminMessages, AdminFines, AdminOffsets, AdminAbatement,
AdminShocks, AdminModifications, AdminAutoTrade), and AdminRun.razor keeps the clock, the halt, the
per-market switches and the rules panel.

**Batch E rules, both off by default.** Neither moves the golden with the defaults, and the bots use
neither.
- *Offset carry-over limit* (A5): `Parameters.OffsetCarryOverLimit` (null = no limit; else a volume
  in tonnes; scenario key `offsetCarryOverLimit`). The year end surrenders first, then the register
  cancels whatever offsets are left above the limit (`CompanyCompliance.OffsetsForfeited`, saved;
  migration `RulesOffsetCarryOver`). A company with no obligation keeps all its offsets, and AI
  companies are bound too. Each loss is announced in the room's Messages feed
  (`SimulationClockService.AnnounceCancelledOffsets`). Assumption: a volume, since the sources name
  a limitation without saying what it is. **Open:** the Surrender screen's Forfeited line is
  allowances only, and no screen previews the loss.
- *Government reserve withheld* (E12): `Parameters.GovernmentReservePercent` (default 0; scenario key
  `governmentReservePercent`). `AuctionSchedule` lays out each vintage less that share, rounded to
  the tonne (`ScheduledVolume`), which stays in the reserve; `GovernmentReserveToAuctionPercent`
  is what offers it again. It also applies to `ChangeFutureYears`. Migration
  `RulesGovernmentReserve`.
- Both are setup-only: the setup boxes are `setup-offset-carry-over` (below Banking limit, blank
  for none) and `setup-reserve-withheld` (below the re-offer share). System info shows the
  carry-over line only when set (in tonnes) and the reserve-withheld line only when above zero.
  Neither is on the console's rules panel or in `ChangeComplianceRules`.
- *All-or-none orders* (F3): `FillPolicy.AllOrNone`, appended so saved values keep their meaning;
  the default is `AllowPartial`, so the bots, which never set a policy, fill partially as normal.
  The book fills such an order only whole against one counterparty (`OrderBook` fill path), rests it
  otherwise, and never part-fills it; a market or triggered stop order with it is cancelled instead.
  The order form maps the two flags to the four policies (Exchange.razor, `PlaceOrderAsync`). In the
  trade history all-or-none and fill-or-kill both read "No" (`PartialFill` in Dashboard.razor).
- *One OTC offer to several partners* (G3): `OtcMarket.Send(seller, buyers, ...)` makes a copy per
  partner sharing `GroupId` and escrows once. The first acceptance turns the other pending copies
  `OtcOfferState.Missed`; a decline frees the escrow only when no copy is left pending; a withdrawal
  cancels every copy. Migration `RulesOtcMultiPartner`. The seller's history has one row per copy; a
  buyer sees a copy only once accepted (`BuildMyOrders`), and missed copies land under "Offers I
  missed", minus one the viewer's own company took (`BuildMissedOffers`). `OtcOfferReceived` and
  `OtcOfferResolved` go only to the seller's and buyer's company groups
  (`SimulationGroups.ForCompany`). An accepted OTC trade still reaches every watcher through
  `TradeExecuted` on the run group. **Open:** a hub connection that joins before its account claims
  a company is in no company group until it reconnects.

## 6. Prioritised next steps

## Several trading systems in one exercise (2026-11-07)

A simulation can now carry more than one trading system, each with its own parameters, cap path,
sectors, companies, government reserve, auctions, exchange books and OTC desk. The clock is the
exercise's: every system must share the same years, auctions per year, year length and auction
window, or the run is refused when it is built (Simulation.RequireOneClockShape). A company belongs
to exactly one system (Company.System), and every per-system object is read through that system's
scope (Simulation.ScopeOf, Simulation.ScopeFor).

Designing them: the setup screen has a *Trading systems* card that adds, duplicates, renames and
removes a system, and a table that moves a company from one system into another. The scenario file
carries a "systems" array; a file without one is still today's single-system scenario and loads
exactly as before.

On the console, a run with more than one system shows a *Choose system* picker in the header, and
every report page, the live markets and the CSV scope to the chosen system. A player sees only their
own company's system.

Offsets may come from another system: the trainer's Disburse offsets form can name the issuing
system, and a system counts such offsets only up to its offsetsFromOtherSystemsLimit share of the
obligation (default 0, so today's runs are unchanged). The system report shows offsets from this
system and from other systems apart, with the two average sale prices.

Known limits. The trainer's mid-run controls that take a system-level rule (collar, compliance
limits, the years not yet granted, market access) apply to every system at once from the console,
although the engine also offers per-system overloads. A company cannot hold allowances that belong to
another system; offsets travel with their origin through trades. Deleting the first system is
refused, as is deleting one that still has companies. The SQLite migration rebuilds several run
tables for their new keys and, to do so cleanly, drops some of the child-to-parent foreign keys
(the rows still cascade from the run); nothing in a saved run is lost.


1. Run the human dry run in docs/tester-guide.md section 9 on the demo box, then the internal
   session; file findings with the Demo feedback issue template.
2. Push the branch so .github/workflows/ci.yml runs once and is proven on a hosted runner.
3. Split a bot's plan from its execution (architecture candidate 6), with the golden as the net.
4. Verify the PostgreSQL path against a real server before any multi-box deployment.
5. Settle the licensing question with EDF before any use outside the company.
