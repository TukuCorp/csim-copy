# fx-docs: port the Batch D/E docs onto the merged code

Branch `swarm/fx-docs`, off `swarm/fx-integration` (main 1963e23 plus the four fx lanes merged).
Brief `C:/Users/tukum/Downloads/csim-copy/fx-brief-fx-docs.md`. Three doc commits, one per doc, no
`src/` or `tests/` changes, no build or test runs. Vietnamese labels below are exactly as in
`SharedStrings.vi.resx` (resolved from the resx, not typed by hand).

Method: read each dropped commit in full, checked every paragraph against this branch's code, and
ported with corrections. Main kept its own Batch D/E choices: the A5 carry-over limit is a volume
in tonnes, the currency comes from the managed list, and E12/F3/G3 are main's versions. The merged
fx lanes are taken as built: strip top offer and OTC hub messages are private to the two parties,
the pill reads the bar, AI shares apply on load, switches and comparison labels are per-item, and
the server log copy redacts secrets and keeps EF chatter out.

## Dropped b7d6eef (trainer runbook) — paragraph verdicts

| # | Dropped paragraph | Verdict | Reason and citation |
|---|---|---|---|
| 1 | 2.4 intro: both rules off by default, setup-only, not in system modifications or the rules panel, System info lines | ADAPT, VERIFIED | Ported to runbook 2.2 bullets and 5.1 still-open. Corrected: the reserve-withheld line shows only when above zero and the carry-over line only when set (`src/CarbonSim.Web/Components/Pages/SystemInfo.razor:36-43`); the rules panel lists no carry-over or reserve-withheld (`src/CarbonSim.Web/Components/Admin/AdminRun.razor:142-157`); `ChangeComplianceRules` takes only the offset, banking and penalty rules (`src/CarbonSim.Engine/Run/SimulationRun.cs:411`). |
| 2 | 2.4 settings table (labels, defaults, positions) | ADAPT, VERIFIED | Labels differ: `Offsets a company may carry over` and `Share of each year's volume withheld from auction` (`SharedStrings.resx:192-193`). Positions differ: carry-over sits below Banking limit (`AdminSetup.razor:191-194`), the withheld share below the re-offer share (`AdminSetup.razor:96-106`). |
| 3 | Type either as a percentage; scenario keys as shares | ADAPT, VERIFIED | Only the reserve is a percentage (`SetupPercentHint`, `SharedStrings.resx:400`); the carry-over box is tonnes with its own hint (`SetupOffsetCarryOverHint`, `SharedStrings.resx:195`). Scenario keys are `offsetCarryOverLimit` / `governmentReservePercent` (`ScenarioFile.cs:58`, `ScenarioLoader.cs:232`). |
| 4 | Carry-over rule (share of obligation, excess taken, blank carries over, no-obligation keeps all, AI bound) | ADAPT, VERIFIED | The limit is a volume, not a share: the year end cancels holdings above it (`ComplianceRegister.cs:529-548`, `Parameters.cs:97`). |
| 5 | Worked year end (2,550,258 t owed, 2,051,005 held, 127,513 kept) | SKIP figures, ADAPT rule | The figures are the dropped calibration and wrong here; recomputed illustration in runbook 2.2 (see Figures). |
| 6 | No screen warns or reports the loss; Surrender Forfeited reads 0; holding drops | ADAPT, VERIFIED | This branch announces each loss in Messages (`SimulationClockService.cs:143-162`); the Surrender plan card still has no carry-over line (`SurrenderAndBanking.razor:17-29`) and the screen Forfeited line is allowances only (`:86`). |
| 7 | Reserve mechanics, free allocation unaffected, future years, System info table, 10% check figure | ADAPT, VERIFIED | Withholding is whole tonnes from the auctionable volume (`AuctionSchedule.cs:271-275`), which is cap minus free allocation (`AllocationPlan.cs:280`); the reserve table is on System info (`SystemInfo.razor:83-90`); the 10% figure is recomputed from the golden (see Figures). |
| 8 | Agenda items 3-4 (AON wording, multi-partner OTC) | SKIP | Already covered on this branch; the existing pointers to 5.1 are now real. |
| 9 | 4.1 console menu table, confusables, Messages link, switch labels | ADAPT, VERIFIED | Menu order follows `AdminNav.razor:3-26`; switch labels are per-market (`AdminRun.razor:118-135`); Vietnamese from the branch resx. |
| 10 | Dashboard bullet (orders and offers, section 5.1 pointer) | ADAPT | Wording updated, pointer added. |
| 11 | Exchange flags, OTC multi-partner bullets | ADAPT | Pointers to 5.1 added; the flag wording already matches this branch (`FillOrKillHint`, `OrderBook.cs:255-330`). |
| 12 | Timeline (bars, red line, pill) | ADAPT, VERIFIED | Pill reads `StatusAt` at the marker, books use `StatusIn` (`ImplementedAbatement.cs:79-112`, `PlayerSession.cs:594`). |
| 13 | How you compare (labels, plain mean, hidden with board) | ADAPT, VERIFIED | Labels `Comparison`, `ComparisonYourCost`, `ComparisonBoardAverage` (`SharedStrings.resx:601-603`); null average hides the chart (`PlayerView.cs:82-86`, `Dashboard.razor:42-53`). |
| 14 | Per-order history (columns, statuses, seller/buyer visibility, 200 rows, ordering, both read No) | ADAPT, VERIFIED | Columns and statuses match `Dashboard.razor:132-195`; buyer sees a copy only once accepted and history caps at 200 (`PlayerSession.cs:899-940`, `:31`); all-or-none and fill-or-kill both map to No (`Dashboard.razor:190-195`). |
| 15 | Price strip (three groups, private top offer, market-wide OTC last, auction low/latest/high/plain mean, offsets -, collar-only block) | ADAPT, VERIFIED | Strip layout `Exchange.razor:28-70`; top offer reads pending offers the viewer is a party to (`OtcMarket.cs:67`, `PlayerSession.cs:754`); auction summary excludes unsold lots and averages plainly (`AuctionSchedule.cs:233-248`); block is collar only (`Exchange.razor:23-27`). |
| 16 | All-or-none four-way table, market/stop killed, bots never | ADAPT, VERIFIED | Combinations match the book paths (`OrderBook.cs:255-330`) and the form mapping (`Exchange.razor:295-320`); a killed order reports only `OrderSent` (`Exchange.razor:336-348`, `SharedStrings.resx:244`); the default policy is `AllowPartial` (`Order.cs:14`) and no bot code sets a fill policy (search, VERIFIED). |
| 17 | Multi-partner OTC (Ctrl, suggest once, greyed send, escrow once, first-accept, reject own, withdraw all, per-copy rows, missed card, hub privacy, trade tape) | ADAPT, VERIFIED | Picker and send guard `Otc.razor:63,147,182-185`; group escrow and copy states `OtcMarket.cs:88-230`; per-copy rows and the `Offers I missed` filter minus own-company takes (`PlayerSession.cs:855-875`); hub copies go only to the two company groups (`SimulationRegistry.cs:550-556`) while an accepted deal still reaches every watcher on the run group (`:798-807`). Note: this branch's missed card is `Offers I missed` (Chào hàng tôi đã lỡ), not the dropped `Offers made to you`. |
| 18 | Still-open list | ADAPT | Rewritten as the 5.1 still-open list; each item re-verdict below. |
| 19 | System info note (setup cannot edit the four optional rules) | ADAPT, VERIFIED | The four named here (penalty multiplier, market order limit, emission variation, free-allocation schedule) all have setup inputs (`AdminSetup.razor:88-106,196-240`), so the sentence now says the setup screen edits all four. |

## Dropped 7f28708 (tester guide) — paragraph verdicts

| # | Dropped paragraph | Verdict | Reason and citation |
|---|---|---|---|
| 1 | Section 10 intro | ADAPT | Became section 11 (10 is taken by Several trading systems); references runbook 2.2, 4.1 and 5.1. |
| 2 | Player checks: timeline, comparison, history, strip | ADAPT, VERIFIED | Same code cites as b7d6eef rows 12-15. |
| 3 | Player checks: AON limit rests, AON market killed, fill-or-kill whole-or-nothing | ADAPT or SKIP | Rest and killed checks ported with the branch `Working` status and `Order sent.` wording; fill-or-kill is SKIP, already covered by guide section 4. |
| 4 | Player checks: multi-partner send, top-offer privacy with outsider, accept, reject, withdraw | ADAPT, VERIFIED | Privacy includes the outsider `-` (row 15 cites); the missed state reads Đã lỡ: đối tác khác đã nhận (`SharedStrings.resx:533`), whose branch wording (`Missed: another partner accepted`) differs from the dropped `Taken by another buyer`. |
| 5 | Trainer checks: setup boxes, build exercise, carry-over year end, reserve table, console walk | ADAPT, VERIFIED | Boxes and defaults per AdminSetup cites above; exercise uses 1,000 t and 10% with recomputed illustrations; the year-end check asserts the Messages line (`SimulationClockService.cs:143-162`); the console walk uses the branch page list. |
| 6 | Known limits (7 items) | ADAPT or KEEP | Carry-over `not shown anywhere` is ADAPT: it is announced in Messages now. Setup-only, bots, both-read-No, per-copy rows, exchange-before-OTC, plain-mean average are KEEP, all true as written on this branch. |
| 7 | Fix checks (brief task 5) | ADDED, VERIFIED | One check per merged fix: strip privacy, hub privacy (outsider sees nothing), pill matches bar, AI share applies on draft load (`AdminSetup.razor:668`), per-switch labels, comparison labels, server log redaction plus PIN masking plus no EF chatter (`ServerLogStore`, `Program.cs` filter; see fx-log lane report). |

## Dropped 1c015ce (handover) — paragraph verdicts

| # | Dropped paragraph | Verdict | Reason and citation |
|---|---|---|---|
| 1 | Batch D screens (timeline, comparison, history, strip, admin pages) | ADAPT, VERIFIED | `AbatementTimeline.razor` with `StatusAt`/`StatusIn`; `BoardAverageMarginalCost` null hides the chart; history via `OrderBook.HistoryOf` with `ClosedOrderHistory` adding `Orders.Year` (older saves show `-`, `Dashboard.razor:161`); `PricesFor` and viewer-scoped `BestBidFor`; admin pages under `/admin/run/{id}/` with the clock, halt, switches and rules panel on AdminRun. |
| 2 | Batch E carry-over (parameters, plan, offsets carried, year-end takes rest, migration, assumption, open screen gap) | ADAPT, VERIFIED | No `SurrenderPlan.OffsetsCarriedOver` on this branch: surrender runs first, then the register cancels the excess and saves `OffsetsForfeited` (`ComplianceRegister.cs:293-307`, `CompanyCompliance.cs:22`, migration `RulesOffsetCarryOver`), announced per loss in Messages. |
| 3 | Reserve (parameters, lay out, rounding, re-offer, future years, migration) | ADAPT, VERIFIED | Same cites as b7d6eef row 7; migration `RulesGovernmentReserve`. |
| 4 | Setup-only boxes, System info lines, not in rules panel or `ChangeComplianceRules` | ADAPT, VERIFIED | Box ids and positions per AdminSetup cites; System info conditional lines; panel and signature cites per b7d6eef row 1. |
| 5 | All-or-none (`FillPolicy.AllOrNone`, `OrderBook.Plan`, form mapping, history No) | ADAPT, VERIFIED | This branch has no `OrderBook.Plan`: the fill/rest/kill paths are in `OrderBook.cs:255-330`; the rest matches. |
| 6 | Multi-partner OTC (Send, GroupId, Missed, escrow, migration, hub groups, trade tape, reconnect caveat) | ADAPT, VERIFIED | Matches `OtcMarket.cs`, `SimulationRegistry.cs` and `SimulationHub.cs:33-50`; migration `RulesOtcMultiPartner`. |

## Found-not-fixed verdicts (bf10ffa list, checked on this branch)

| # | Item | Verdict | Citation |
|---|---|---|---|
| 1 | Carry-over removals reaching a screen, report or CSV | FIXED, VERIFIED | Each loss is announced in the Messages feed (`SimulationClockService.cs:143-162`) and the value is saved and round-tripped (`CompanyCompliance.cs:22`, `RoundTripTests.cs:340-348`). Residual, recorded as a known limit: the Surrender screen Forfeited line is still allowances only and no screen previews the loss. |
| 2 | New rules in the rules panel and changeable mid-run | STILL OPEN, VERIFIED | The panel shows no carry-over or reserve-withheld line (`AdminRun.razor:142-157`) and `ChangeComplianceRules` moves only the offset, banking and penalty rules (`SimulationRun.cs:411-429`). Recorded in the tester guide and handover open lists. |
| 3 | AllOrNone vs FillOrKill reading the same No | STILL OPEN, VERIFIED | `PartialFill` maps both to No (`Dashboard.razor:190-195`). Recorded in both open lists. |
| 4 | Cancelled all-or-none market order reporting only Order sent. | STILL OPEN, VERIFIED | A killed order (nothing filled or resting) returns `OrderSent` (`Exchange.razor:336-348`). Recorded in both open lists. |

## Doc sections added or changed

- `docs/trainer-runbook.md`: two setup bullets plus a recomputed illustration in 2.2; new 4.1 (console menu page by page); dashboard, exchange, OTC and System info bullets corrected with 5.1 pointers; new 5.1 (timeline, comparison, per-order history, strip, all-or-none, multi-partner OTC, still-open list).
- `docs/tester-guide.md`: new section 11 (player, trainer and fix checks; known limits); no existing section touched.
- `docs/handover.md`: two Batch D/E paragraphs at the end of section 5 (screens with file paths and assumptions; rules with migrations and open items). Section 3 tables and the Several-systems section are untouched.

## Figures recomputed and their sources

- Carry-over illustration: holding 2,500 offsets with a 1,000 t limit keeps 1,000 and loses 1,500. Pure arithmetic from the rule (`ComplianceRegister.cs:529-548`); labelled as an illustration, not a measurement.
- Reserve illustration: 10% of the shipped scenario's year-1 auctionable volume of 35,585,000 t is 3,558,500 t a year held back. Volume from `tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md:11`; share arithmetic from `AuctionSchedule.cs:271-275`.
- No dropped-calibration figure is reused anywhere (not 100.00/154.17/157.22, not 2,550,258 or 127,513, not 717 of 726). The golden's Normal-run envelopes (126.08 year-1 average, 726 of 726 compliant, -0.03 to 35.73 per tonne) were read but no doc added a measured figure, so none needed quoting.
