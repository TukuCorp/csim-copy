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
| Exchange order book (market, limit, stop, partial fill, band, FitToBand) | src/CarbonSim.Engine/Market/Exchange/ |
| The outcome of an exchange order (fills, resting, refusal) | src/CarbonSim.Engine/Run/OrderOutcome.cs |
| OTC offers | src/CarbonSim.Engine/Market/Otc/ |
| Instrument balances and escrow | src/CarbonSim.Engine/Market/AllowanceLedger.cs |
| Year-end surrender, banking, penalties, fines | src/CarbonSim.Engine/Compliance/ComplianceRegister.cs |
| Capital, overdraft and interest, operating profit | src/CarbonSim.Engine/Finance/ |
| Marginal cost of compliance, leaderboard, system report | src/CarbonSim.Engine/Reporting/ |
| Rule-based bots and the AutoTrade fleet | src/CarbonSim.Engine/Bots/ |
| Scenario JSON loader and validation | src/CarbonSim.Engine/Scenarios/ScenarioLoader.cs |
| The save/restore boundary (every drawn value is carried) | src/CarbonSim.Engine/Snapshot/ |
| EF model and the engine-to-table map | src/CarbonSim.Data/CarbonSimDbContext.cs, Persistence/SimulationMapper.cs |
| Live runs, the per-run gate, the one ApplyAsync primitive, the event feed | src/CarbonSim.Web/Simulations/SimulationRegistry.cs |
| Run-view helpers both sessions share (year-of, reserve, a sector's benchmark and AI settings) | src/CarbonSim.Web/Simulations/RunViews.cs |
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

**Every fidelity envelope holds, at a price.** Since 2026-10-23 the envelopes hold the clone to what
the original was observed doing (the owner's decision; sources in reports/fidelity/audit-c-numbers.md,
section 3). Since 2026-11-04 the seeded three-year run of scenarios/vietnam-2024.json holds all of
them, the leaderboard spread included: bot cost of compliance runs from -31.32 to 28.82 per tonne
(Hard -28.01 to 33.19) against the lecture's +/-40, where it ran from -109.81 to 44.29 before. That
came from re-authoring the scenario, not the bots (reports/fidelity/e6-leaderboard-spread.md has the
sweep): two allocation tiers at 1.25 and 1.1 instead of one at 1.5, BAU growth 1.5-3.5% instead of
2-6%, and the dear abatement rung at about 155-165 a tonne instead of 240. What it cost: year 1 now
clears at the 100.00 floor (was 126.63; the original's demo 123.55), prices rise to 154.17 and
157.22 (were 235.68 and 250.38), 717 of 726 company-years comply (was 726; 9 units short in year 3,
470,059 t), and the growth band no longer matches the trainer deck's 2-6%. Nothing is hand-tuned to
pass. The numbers live in tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md, which the suite
asserts on every run.

**A crash loses the year in progress.** Runs are saved when created and at each year end. A reload
replays that year; the pending notice queues are not saved, so one auction notice may repeat.

**One currency per exercise.** The host's DisplayCurrency is the default; an exercise may name its
own (Parameters.CurrencyCode, CurrencySymbol, ExchangeRate), and every screen of that run writes money
through PlayerView.Currency or AdminRunDetail.Currency (CurrencyDisplay.For). Two languages wanting
different currencies for one exercise is not supported (one currency, two languages is). Exports keep
the engine's unit.

**PostgreSQL is switchable but unexercised.** The provider is chosen in configuration and the model
scripts as PostgreSQL SQL, but the schema has not been applied to a live server. The shipped
migration set is SQLite-only; PostgreSQL builds from the model.

**One trading system per simulation**, as the snapshot and the registry both assume.

**Admin setup covers the exercise and the roster.** The setup screen edits the rules (including
the cap reduction as an end-of-simulation target, the linear cap path, the schedule of sales by
vintage, automatic banking, the unlimited budget, a credit-limit factor and the four optional rules),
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

**Batch D player screens (merged in PR #2).** The dashboard and the Abatement page share one
timeline component (src/CarbonSim.Web/Components/Shared/AbatementTimeline.razor), fed by the phases
`ImplementedAbatement` gives each project. The pill reads `ImplementedAbatement.StatusAt` at the
red "now" marker; `StatusIn` (the whole year) is still what the books use. The dashboard's **How you
compare** chart (`Charts.Comparison`) sets the company's `Scoring.Overall` cost per tonne beside
`PlayerView.BoardAverageMarginalCost`, a plain mean of the board the player is shown, so it is null,
and the chart hidden, when the leaderboard is hidden. Assumption: the original's comparison bar names
neither side. **My trade history** is one row per order (`PlayerSession.BuildMyOrders`, at most 200
rows). The engine keeps closed orders for this (`Exchange.HistoryOf`; migration
`ClosedOrderHistory` adds Orders.Year, so an order saved before it shows year "-"). The Exchange
summary has per-product auction prices (`AuctionSchedule.PricesFor`: low, latest, high and a plain,
unweighted mean of the vintage's clearings) and an OTC **Top open offer**
(`OtcMarket.BestBidFor(product, viewer)`). That is the highest price of the pending offers the
viewer is a party to. Assumption: the OTC market has no bids of its own, so the original's
"best bid" is read this way. The console's functions are separate pages under /admin/run/{id}/
(AdminMessages, AdminFines, AdminOffsets, AdminAbatement, AdminShocks, AdminModifications,
AdminAutoTrade; AdminFunctionPage holds what they share), and AdminRun.razor keeps the clock, the
halt, the market switches and the rules panel.

**Batch E rules (merged in PR #3), all off by default.** None of them moves the golden with the
defaults, and the bots use none of them.
- *Offset carry-over limit* (A5): `Parameters.OffsetCarryOverLimit` (null = no limit; else 0..1 of
  the year's obligation; scenario key `offsetCarryOverLimit`). `ComplianceRegister.Plan` works out
  `SurrenderPlan.OffsetsCarriedOver` and the year end takes away the rest
  (`CompanyCompliance.OffsetsForfeited`, saved; migration `OffsetCarryOverLimit`). Assumption:
  measured against the obligation like the banking cap; a company with no obligation keeps all.
  **Open:** `OffsetsForfeited` reaches no screen, report or CSV. The Surrender screen's Forfeited
  line is allowances only, and the screen does not preview the loss.
- *Government reserve withheld* (E12): `Parameters.GovernmentReservePercent` (default 0; scenario key
  `governmentReservePercent`). `AuctionSchedule.LayOut` schedules each vintage less that share,
  rounded to the tonne, which stays in the reserve; `GovernmentReserveToAuctionPercent` is what
  offers it again. It also applies to `ChangeFutureYears`. Migration `GovernmentReservePercent`.
- Both are setup-only: the setup boxes are `setup-offset-carry-over` and `setup-government-reserve`.
  System info shows the reserve line always and the carry-over line only when set. Neither is on
  the console's rules panel or in `ChangeComplianceRules`.
- *All-or-none orders* (F3): `FillPolicy.AllOrNone`, appended so saved values keep their meaning.
  Every fill goes through `OrderBook.Plan`, which trades it only against one counterparty that fills
  it whole, rests it otherwise, and never part-fills it. A market or triggered stop order with it is
  cancelled. The order form maps the two flags to the four policies (Exchange.razor,
  `PlaceOrderAsync`). The trade history shows AllOrNone and FillOrKill alike as "No".
- *One OTC offer to several partners* (G3): `OtcMarket.Send(seller, buyers, ...)` makes a copy per
  partner sharing `OtcOffer.GroupId` and escrows once. The first acceptance marks the other pending
  copies `OtcOfferState.Missed` (appended); a decline frees the escrow only when no copy is left
  pending; a withdrawal cancels every copy. Migration `OtcOfferGroups`. `OtcOfferReceived` and
  `OtcOfferResolved` go only to the seller's and buyer's company groups
  (`SimulationGroups.ForCompany`). **Open:** the seller's history has one row per copy; an accepted
  OTC trade still reaches every watcher through `TradeExecuted` (the trade tape); a hub connection
  that joins before its account claims a company is not in a company group until it reconnects.

## 6. Prioritised next steps

1. Run the human dry run in docs/tester-guide.md section 9 on the demo box, then the internal
   session; file findings with the Demo feedback issue template.
2. Push the branch so .github/workflows/ci.yml runs once and is proven on a hosted runner.
3. Split a bot's plan from its execution (architecture candidate 6), with the golden as the net.
4. Verify the PostgreSQL path against a real server before any multi-box deployment.
5. Settle the licensing question with EDF before any use outside the company.
