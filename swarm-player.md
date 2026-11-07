# Swarm lane report: player (player #34 + admin #3, #15, #16, #17, #18, #29)

Branch `swarm/player`, base `swarm/integration` (recount 6c1e50f, 93.1% overall). Today is 2026-11-07.

## Starting position

Four of the six items were already implemented in the tree when the lane began (Batch A-D work the
recount-2026-11-07 re-score missed): per-bid pending rows with cancel (#15), the global
auction-ended alert (#16), percent-filled plus bid count (#17), and monthly per-product candles with
close lines from journaled trades (#18). The halt warning (#34 + admin #3) was half-built: the
player header strip counts down from `PlayerView.TimeToHalt` and the admin halt-with-warning control
exists, but `SimulationRun` dropped the clock halt events and the hub had no halt messages, so the
SignalR push the brief asks for carried nothing. The system CSV (#29) lacked four rows the report
screens read. All work below is additive; defaults are unchanged.

## Item 1: player #34 + admin #3 - halt warning on every player screen, live, clears on resume

What was built: `SimulationRun.RequestHalt` now queues the clock halt events into the run notices
instead of dropping them, `Advance` queues `TradingHaltWarned`/`TradingHalted` like the auction
kinds, and `Collect` reports them (`TimeLeft` from `Clock.TimeToHalt`). `ISimulationClient` gains
`TradingHaltWarned(year, timeLeft)` and `TradingHalted(year, auction)`, and
`SimulationRegistry.BroadcastAsync` announces both on the run group. Every player screen already
shows the countdown in the header strip (`ProgressStrip` from `TimeToHalt`, in `MainLayout` above
every page) and it clears when trading resumes because `TimeToHalt` is null unless the clock is
running with a pending halt; the hub push now carries the same notices for any SignalR consumer.

Files touched: `src/CarbonSim.Engine/Run/SimulationRun.cs`, `src/CarbonSim.Engine/Run/RunFacts.cs`
(doc comment), `src/CarbonSim.Web/Simulations/ISimulationClient.cs`,
`src/CarbonSim.Web/Simulations/SimulationRegistry.cs`.

Tests added (each seen red first): `tests/CarbonSim.Engine.Tests/Run/HaltNoticeTests.cs` (3 tests:
warned halt announces the countdown; the tick that stops trading announces the halt once; an
unwarned halt announces at once - the first failed with an empty notice list before the fix) and
`tests/CarbonSim.Web.Tests/Simulations/HaltBroadcastTests.cs` (a warned halt pushes the countdown
then the halt over real hub connections; bite-proven by stashing the implementation: both new tests
failed without it, 2 failed / 0 passed, then passed with it). The strip countdown itself was already
covered (`FeedbackScreensTests.A_warned_halt_counts_down_on_every_players_screen`).

Assumptions: nothing in the browser holds a hub connection of its own today (pages re-read the run
on their refresh and the Blazor circuit carries the redraw); the halt push is the hub broadcast and
the screens read it on their next refresh. One inline comment in `SimulationRegistry` marks this.

Screen/golden movement: no screen text changed; the banner and the countdown already rendered. The
golden file does not move (lesson 9/12: no numbers changed, no re-baseline).

Left out: nothing.

Proposed re-score: player #34 MISSING -> MATCH; console #3 PARTIAL -> HAVE.

## Item 2: player #15 - pending bids one row per bid with cancel

What was built: nothing new in shipped code - the engine verb (`Auction.CancelBid` with escrow
release, owner and window checks), the registry owner-checked path, the per-bid rows with a cancel
button disabled while the window is shut, and the hub-adjacent session call all pre-date this lane.
I added the missing acceptance cover: a registry-level test proving a player cancels their own
pending bid while the auction is open and the screen then lists no pending bids
(`PlayerRuleVerbsTests.A_player_cancels_their_own_pending_bid_while_its_auction_is_open`), and a
bUnit test proving the cancel control is present but disabled once the window shuts
(`PlayerActionsTests.A_pending_bid_cannot_be_cancelled_once_its_window_has_shut`). Both are
green-first characterization tests over pre-existing behavior, reported as such.

Files touched (tests only): `tests/CarbonSim.Web.Tests/Simulations/PlayerRuleVerbsTests.cs`,
`tests/CarbonSim.Web.Tests/Components/PlayerActionsTests.cs`.

Assumptions: none new.

Screen/golden movement: none.

Left out: nothing; the catalog bid states (in progress / partial / below clearing) are not shown as
labels, but the brief only asks for the list plus cancel, which is what was verified.

Proposed re-score: player #15 PARTIAL -> MATCH.

## Item 3: player #16 - auction-ended alert on whichever page the player is on

What was built: nothing new in shipped code - the `Alerts` component lives in `MainLayout` above
every page and raises the ended-auction modal (with the per-bid vintage/volume/price/won/paid
table), the open/closing-soon alerts and the OTC offer alert for new events only. I added the
missing acceptance cover: a `MainLayout`-level test proving the ended-auction alert appears on a
non-auction screen (the exchange page) after a refresh
(`FeedbackScreensTests.The_auction_ended_alert_finds_the_player_on_another_screen`). Green-first
characterization, reported as such.

Files touched (tests only): `tests/CarbonSim.Web.Tests/Components/FeedbackScreensTests.cs`.

Assumptions: none new.

Screen/golden movement: none.

Left out: nothing.

Proposed re-score: player #16 PARTIAL -> MATCH.

## Item 4: player #17 - system auctions table gains percent filled

What was built: nothing new in shipped code - the auction history already carries Filled
(sold / offered, blank until cleared) and TotalBids columns. I added the missing acceptance cover:
an open auction shows dashes until it clears
(`SmallScreenGapsTests.An_open_auction_shows_dashes_until_it_clears`). Green-first
characterization, reported as such.

Files touched (tests only): `tests/CarbonSim.Web.Tests/Components/SmallScreenGapsTests.cs`.

Assumptions: none new.

Screen/golden movement: none.

Left out: nothing.

Proposed re-score: player #17 PARTIAL -> MATCH.

## Item 5: player #18 - per-vintage intra-year price series from journaled trades

What was built: nothing new in shipped code - `PlayerSession.MonthPrices` groups the journaled
exchange trades by virtual month per product (every tradable product, vintages and offsets) and
`Charts.Prices` draws one monthly candle plus the close line per product alongside the floor line,
used by the exchange page. Covered by
`FeedbackScreensTests.The_price_chart_draws_the_year_month_by_month` (36 monthly points over three
years, traded months as candles, quiet months as gaps) and the chart i18n test in
`ScreenLabelsTests`. No new test: the acceptance is pinned as written.

Files touched: none.

Assumptions: the monthly candle-plus-close reading is the conventional reading of the brief line
of trade prices through the year per vintage (a monthly OHLC plus its close, rather than one
candle per year). Listed here per the brief.

Screen/golden movement: none.

Left out: nothing.

Proposed re-score: player #18 DIFFERENT -> MATCH.

## Item 6: player #29 - system report rows and CSV parity

What was built: the report screens already read the full catalog set through `SystemReportRows`
(government and secondary-market sales apart, abatement in tonnes, forecast net of abatement,
penalty count and value as two lines). The CSV export was behind, so `AdminCsv.System` gains the
same rows: government reserve withheld (only when the run withholds, mirroring the screen),
secondary market sales, average auction price, and abatement undertaken in tonnes. Existing CSV rows
are untouched.

Files touched: `src/CarbonSim.Web/Admin/AdminCsv.cs`.

Tests added (seen red first): `tests/CarbonSim.Web.Tests/Admin/AdminCsvTests.cs` (bite-proven by
stashing the implementation: fails on the missing reserve row without it, passes with it).

Assumptions: none new; CSV labels stay in the file existing plain-English style, so no new
resource keys were needed.

Screen/golden movement: the on-screen report is unchanged; the CSV gains four rows. The golden file
does not move (no engine numbers changed).

Left out: nothing.

Proposed re-score: player #29 PARTIAL -> MATCH.

## Gate (TBD)

## Commits

- 017b111 Player halt warning: queue and broadcast TradingHaltWarned/Halted
- 527aa8a Player rows 15-17 acceptance cover: registry cancel, disabled cancel, dashes, global alert
- 8d7dec8 Player row 29: system CSV gains the report rows the screens read
- (this report; swarm-player.md committed on the branch, brief file not committed)
## Gate progress

- `dotnet build CarbonSim.sln`: green, 0 warnings, 0 errors.
- New tests green: `HaltNoticeTests` 3/3 (seen red first), `HaltBroadcastTests` +
  `AdminCsvTests` 2/2 (bite-proven red-without/green-with), plus the four acceptance-cover
  tests `PlayerActionsTests.A_pending_bid_cannot_be_cancelled_once_its_window_has_shut`,
  `SmallScreenGapsTests.An_open_auction_shows_dashes_until_it_clears`,
  `FeedbackScreensTests.The_auction_ended_alert_finds_the_player_on_another_screen`,
  `PlayerRuleVerbsTests.A_player_cancels_their_own_pending_bid_while_its_auction_is_open`
  (3 bUnit + 1 registry, 4/4 green).
- Still pending through the shared build lock: `dotnet format --verify-no-changes` re-run after
  the CRLF-to-LF normalisation, then the full Engine, Data and Web suites with counts.
