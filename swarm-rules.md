# Batch E, rules lane: A5, E12, F3, G3

Worktree `C:\Users\tukum\Downloads\csim-swarm\rules`, branch `swarm/rules`. Four items, one commit
each (A5 `4f786c9`, E12 `ff34757`, F3 `01d5459`, G3 `f1a2cf1`), plus a formatting commit for the new
migrations (`a170288`). Engine first, then persistence, then the screens. `activeContext.md` and
`lessons.md` untouched; short notes added to `docs/trainer-runbook.md`, `docs/tester-guide.md` and
`docs/handover.md`.

## 1. A5 - offsets carry over "subject to limitations set by the Administrator"

**Built.** `Parameters.OffsetCarryOverLimit` (decimal tonnes, null = no limit, the old behaviour),
scenario field `offsetCarryOverLimit`, setup box `#setup-offset-carry-over` (blank = none), a System
info line shown only when set, and enforcement in `ComplianceRegister.Reconcile`: after the surrender
and the allowance banking, offsets held above the limit are consumed (cancelled) and the figure is
carried on `CompanyCompliance.OffsetsForfeited` (saved). The host adds one Messages line per affected
company at the year end (`SimulationClockService.AnnounceCancelledOffsets`).

Files: `Domain/Parameters.cs`, `Compliance/ComplianceRegister.cs`, `Compliance/CompanyCompliance.cs`,
`Scenarios/ScenarioFile.cs`, `Scenarios/ScenarioLoader.cs`, `Snapshot/SimulationSnapshot.cs`,
`Snapshot/SimulationSnapshots.cs`, `Snapshot/LedgerSnapshots.cs`,
`Data/Persistence/{SimulationRecord,SimulationMapper,ComplianceRecords}.cs`, migration
`20261107042941_RulesOffsetCarryOver`, `Web/Admin/ScenarioDraft.cs`, `Components/Admin/AdminSetup.razor`,
`Components/Pages/SystemInfo.razor`, `Player/{PlayerView,PlayerSession}.cs`, `Simulations/SimulationClockService.cs`,
`Resources/SharedStrings{,.vi}.resx`.

**Tests, red first.** `Compliance/OffsetCarryOverTests` (6: default unlimited; excess cancelled;
below the limit kept whole; the limit applies to AI companies; scenario field + save round trip; a
negative limit refused). Seen red: forfeited expected 1,600,000 got 0 and the AI holding expected
500,000 got 800,000. `Data.Tests/RoundTripTests` +1 (parameters and compliance columns); red with the
EF "pending model changes" warning before the migration. `Web.Tests/Components/OffsetCarryOverScreenTests`
(setup box, blank -> null; System info shows only when set) and
`Web.Tests/Simulations/OffsetCarryOverMessageTests` (year end writes the line) were written after the
engine change and passed on their first run (declared, per the red/green rule).

**Assumption.** The sources name a limitation and never say what it is (audit open question 7). Taken
here as a volume a company keeps at the year end; what is over it is cancelled for good, with the
Messages line. Commented in `Parameters` and `ComplianceRegister`.

**What moves.** With the default nothing moves. When set: a setup box, a System info line, and a
Messages line at each year end that cancels something. Golden unchanged.

**Left out.** No per-company "offsets cancelled" column in the system report (the Messages line and
`CompanyCompliance.OffsetsForfeited` carry it).

## 2. E12 - the government reserve withheld from the auction schedule

**Built.** `Parameters.GovernmentReservePercent` (share of each year's auctionable volume withheld,
default 0), scenario field `governmentReservePercent`, setup box `#setup-reserve-withheld`, System
info line and a system report row ("Allowances withheld for the reserve", this year / to date) shown
only when something is withheld. `AuctionSchedule.LayOut` now schedules `auctionable - withheld`
(whole tonnes) for every year, and forward slices are taken from that scheduled volume, so the
withheld part stays in the government reserve and the existing `GovernmentReserveToAuctionPercent`
re-offer still decides whether it returns at the next auction.

Files: `Domain/Parameters.cs`, `Market/AuctionSchedule.cs`, `Reporting/SystemReport.cs`,
`Scenarios/ScenarioFile.cs`, `Scenarios/ScenarioLoader.cs`, `Snapshot/SimulationSnapshot.cs`,
`Snapshot/SimulationSnapshots.cs`, `Data/Persistence/{SimulationRecord,SimulationMapper}.cs`, migration
`20261107044647_RulesGovernmentReserve`, `Web/Admin/{ScenarioDraft,AdminView,AdminSession}.cs`,
`Components/Admin/{AdminSetup,AdminReports}.razor`, `Components/Pages/SystemInfo.razor`,
`Components/Shared/SystemReportRows.cs`, `Player/{PlayerView,PlayerSession}.cs`, resources.

**Tests, red first.** `Market/GovernmentReserveWithholdingTests` (5: default schedules everything and
leaves nothing behind; 25% withheld; every year; the re-offer share still brings it back; the report
figures). Seen red: the year's lots summed 950,000 where 712,500 was expected. `Data.Tests` +1
(`governmentReservePercent` round trip) and `Web.Tests/Components/GovernmentReserveScreenTests`
(setup percentage, System info line and report row) followed.

**Assumption.** The withheld share applies to each year's auctionable volume, is rounded to whole
tonnes as the schedule already does, and is taken before forward sales (forward lots are shares of
what is actually on offer). Commented in `AuctionSchedule.ScheduledVolume`.

**What moves.** With 0 nothing (report and System info unchanged). When set, the auctions offer less,
the reserve holds the difference, and the report gains one row. Golden unchanged at the default.

**Left out.** The console CSV export (`AdminCsv`) still writes the report without the new row; the
report's "Total allowances on offer" continues to mean the traded volume, not the scheduled offer.

## 3. F3 - a non-partial order rests until one counterparty can take it

**Built.** `FillPolicy.AllOrNone` (whole, and rests). `OrderBook.FillWhole` finds the single resting
order that can take the lot; `FillOrKill` now uses it and is killed when none is there; `AllOrNone`
rests instead. A resting all-or-none order is never part-filled by a larger incoming order. Market
and triggered stop orders with either whole-order policy are killed when no single counterparty can
take them (assumption, commented). The order form maps its two flags to the four policies
(partial+rest = `AllowPartial`, partial+IOC = `ImmediateOrCancel`, whole+IOC = `FillOrKill`,
whole+rest = `AllOrNone`), the IOC box is no longer disabled when partial fills are off, and the host
parses `allornone`/`aon`.

Files: `Market/Exchange/{OrderTypes,OrderBook}.cs`, `Web/Components/Pages/{Exchange.razor,Dashboard.razor}`
(the partial-fill column already reads the policy), `Web/Simulations/SimulationRegistry.cs`, resources.

**Tests, red first.** `Market/AllOrNoneTests` (5: rests when the book cannot cover it; a whole
counterparty later completes it; a smaller counterparty cannot part-fill it; two halves do not make
one whole; IOC+whole is still killed). Red first as a compile failure (no `AllOrNone`), then one
assertion failed because I expected a trade at the incoming price instead of the resting one - the
test was wrong and was corrected to 110. Web: `Components/OrderFlagsTests` changed (whole+rest now
sends `AllOrNone`) and gained a case for whole+IOC = `FillOrKill`; `Simulations/OrderOutcomeTests`
+1 (an `AllOrNone` order through the host rests).

**Behaviour that moved.** `FillOrKill` now needs one counterparty rather than walking several, which
is what the recount row describes ("matches only one same-size counterparty"). Bots place
`AllowPartial` orders only, so the market they play is untouched.

**Assumption.** An all-or-none stop order that triggers into a book no single counterparty can take
is killed rather than left waiting; a market order can never rest, so its all-or-none form is killed
the same way.

**What moves on screen.** The order form's IOC box is usable with partial fills off, the hint says
what each combination does, and the dashboard's partial-fill column reads "No" for `AllOrNone`.
Golden unchanged (checked by the full suite).

**Left out.** No separate flag on the admin live-books view; the order's policy is already shown
where orders are listed.

## 4. G3 - one OTC offer to several partners, the rest "Missed"

**Built.** `OtcOffer.GroupId` (offers from one send share it; a single-buyer offer is its own group),
`OtcOfferState.Missed`, and `OtcMarket.Send(seller, buyers, ...)`: one pending offer per partner with
the instruments escrowed once. The first acceptance settles the escrow and marks the other copies
`Missed`; a rejection keeps the offer open while any partner is pending; the seller's withdrawal
cancels the whole group; a halt cancels and releases each group once. Saved with the offer (migration
`RulesOtcMultiPartner`) and reached from the player session, the registry and the hub. The OTC screen
takes several partners in its picker and lists "Offers I missed" for the buyer.

Files: `Market/Otc/{OtcMarket,OtcOffer,OtcOfferState}.cs`, `Run/SimulationRun.cs`,
`Snapshot/{MarketSnapshots,SimulationSnapshots}.cs`, `Data/Persistence/{MarketRecords,SimulationMapper}.cs`,
migration `20261107051801_RulesOtcMultiPartner`, `Web/Simulations/{SimulationRegistry,SimulationHub}.cs`,
`Web/Player/{IPlayerSession,PlayerSession,PlayerView}.cs`, `Components/Pages/Otc.razor`, resources.

**Tests, red first.** `Market/OtcMultiPartnerTests` (6: escrow once for two partners; first accept
takes it and the other is missed; a rejection leaves it open; withdrawal cancels all; a missed offer
cannot be accepted; an AI in the list is refused whole). Red first as a compile failure, then two
test-side mistakes (wrong unit ids in the fixture, an inverted uniqueness assertion) were corrected.
`Data.Tests/RoundTripTests` +1 (group id and missed state survive) and
`Web.Tests/Components/OtcPartnerScreenTests` (2: both partners in the action; missed card renders).
The picker test had to dispatch a real `ChangeEventArgs` with `string[]` because bUnit's `Change(array)`
does not deliver an array; a browser does, and the handler reads both shapes.

**Assumption.** A rejection by one partner does not withdraw the offer from the others (only the
seller does that); a missed offer is a state of that partner's copy, not of the seller's offer.

**What moves on screen.** The counterparty picker is now a multi-select (the label says "choose one
or more"), and the OTC screen gains an "Offers I missed" table with "Missed: another partner
accepted". Golden unchanged (bots never send OTC offers, and G2's AI filter is untouched).

**Left out.** Offers still have no expiry (not asked); missed copies do not appear in the order
history, only on the OTC screen.

## Gate (after the last edit)

Through the shared lock, one at a time:

| Step | Result |
|---|---|
| `dotnet build CarbonSim.sln` | 0 warnings, 0 errors |
| `dotnet format CarbonSim.sln --verify-no-changes` | clean (exit 0) |
| `dotnet test tests/CarbonSim.Engine.Tests` | 481 passed, 1 skipped (E6, by design), 0 failed |
| `dotnet test tests/CarbonSim.Data.Tests` | 29 passed, 0 failed |
| `dotnet test tests/CarbonSim.Web.Tests` | 382 passed, 1 skipped (LoadFullTests, by design), 0 failed |

The golden (`tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md`) did not move; FidelityTests ran
green in the Engine suite. No browser/Playwright run was made.

## Proposed re-score (against the recount rows)

| Id | Recount | Now | Why |
|---|---|---|---|
| A5 | PARTIAL | **MATCH** | Setting, scenario field, setup box, System info, enforcement with a stated assumption and a Messages line. |
| E12 | PARTIAL | **MATCH** | `GovernmentReservePercent` withholds from the schedule, interacts with the re-offer, setup box, System info line, system report row. |
| F3 | PARTIAL | **MATCH** | Partial fill and IOC are four separate combinations; a non-partial order rests all-or-none and matches one same-size counterparty. |
| G3 | PARTIAL | **MATCH** | One offer to several partners, first accept wins, the rest are `Missed`, and the player screen lists them. |

Lane total: 4 of 4 items done, golden untouched.
