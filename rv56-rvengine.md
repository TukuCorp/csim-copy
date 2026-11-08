# rvengine: the dropped engine/data/scenario commits, reviewed

Reviewer lane: engine, data and scenario commits of the 56 dropped on 2026-11-08.
Refs compared: current main (1963e23, the merge of swarm/integration) against the dropped line at
tag backup/origin-main-2026-11-08 (dcf1212). Merge base 293c89b. Today is 2026-11-08.
Read-only: no branch, checkout, build or test was run; every claim below comes from git show,
git grep, git diff and git log on the two refs.

## 1. Summary

15 commits reviewed.

| Class | Count | SHAs |
|---|---|---|
| COVERED | 5 | 1c61387, a7b39e8, 336c9b0, ca2c9ac, 3d4a2ba |
| DIFFERENT | 5 | c43644e, f25ccc3, b89246f, 441589a, bdd1e10 |
| MISSING | 4 | 99d4fb7, ab1e3f1, 8a16786, e6428bf |
| OBSOLETE | 1 | a705b7c |

| Action | Count |
|---|---|
| PORT | 7 |
| DROP | 6 |
| DECIDE | 2 |

The headline: current main already carries A5, E12, F3, G3, B12, #30, #38, the data persistence
behind them and the migration BOM state; in most cases its version is the stronger one (more tests,
a room message, stricter validation). Four things are genuinely missing, and two of them are
defects a trainer would see.

Top 3 to port:

1. 99d4fb7 - the exchange strip leaks the price of another company's private OTC offer to every
   player (main has no viewer argument on BestBidFor). One signature, one caller, two tests.
2. ab1e3f1 - in the year a build finishes the abatement pill reads Operating while the timeline bar
   still shows Building; main documents the mismatch and does not fix it.
3. b89246f - the B12 acceptance row names CarbonIntensityGrowth, and the catalog defines the target
   as carbon per unit of normal operating profit; main has neither the growth field nor the profit
   base (it multiplies a fixed benchmark by AnnualOutput).

## 2. Commit table

The main-side location column gives the current implementation, or the search that found nothing.

| sha | subject | class | action | effort | conflict risk | evidence | main-side location | note |
|---|---|---|---|---|---|---|---|---|
| c43644e | A5 offset carry-over limit | DIFFERENT | DROP | S to switch | medium | VERIFIED | Parameters.cs:97, ComplianceRegister.cs:293,529, SystemInfo.razor:36, AdminSetup.razor:191, OffsetCarryOverTests.cs:23-100, migration RulesOffsetCarryOver | main's limit is a volume in tonnes; the dropped one is a share of the obligation. main's is reviewed, documented and announced in Messages. |
| 1c61387 | E12 government reserve withheld | COVERED | DROP | none | none | VERIFIED | AuctionSchedule.cs:274, Parameters.cs:183, SystemReport.cs:64, GovernmentReserveWithholdingTests.cs (5 tests) | Same rule, same clamp, same application to forward slices; main also covers the reoffer and the system report. |
| a7b39e8 | F3 non-partial order rests until fillable whole | COVERED | DROP | none | none | VERIFIED | OrderTypes.cs:41, OrderBook.cs:264,304,474,577, Exchange.razor:311, AllOrNoneTests.cs (5 tests) | FillPolicy.AllOrNone added last, rests, passes over smaller counterparties, market and stop all-or-none are killed. Identical behaviour, different internals. |
| 336c9b0 | G3 one OTC offer to several partners | COVERED | PORT (tests only) | S | low | VERIFIED | OtcMarket.cs:154,193, OtcOfferState.cs:16, MarketRecords.cs:129, OtcMultiPartnerTests.cs (6), OtcPartnerScreenTests.cs (2) | Behaviour and screen are covered; main has no test that a halt releases a group's escrow exactly once. |
| 99d4fb7 | OTC top open offer reads only offers the player is a party to | MISSING | PORT | S | low | VERIFIED | OtcMarket.cs:65 (no viewer), PlayerSession.cs:749; MarketSummaryTests.cs has no bystander case | BestBidFor(product) takes the highest pending price across the whole run, so a bystander reads another pair's private price. |
| ab1e3f1 | abatement status pill reads the same moment as the timeline bar | MISSING | PORT | S | low | VERIFIED | ImplementedAbatement.cs:79 (StatusIn), :97-100 (comment accepts the mismatch), PlayerSession.cs:589, Abatement.razor:22-23 counts | No StatusAt on main (git grep -c StatusAt main returns 0). Pill and phase bar disagree inside a build year. |
| 8a16786 | F3 review: triggered stop and restored resting order | MISSING (tests) | PORT | S | low | VERIFIED | behaviour at OrderBook.cs:577 and restore at MarketSnapshots.cs:41; no matching test names | main has 5 AllOrNoneTests cases and neither of these two. main's capture is Capture(simulation, clock, markets, bots), so the test needs adapting. |
| f25ccc3 | Batch F: re-author the scenario so E6 holds | DIFFERENT | DECIDE | L (re-measure, re-baseline) | high | VERIFIED (both sides); PARTIAL (no sweep run) | scenarios/vietnam-2024.json:22-36,323, Golden/fidelity-golden.md:12,19,20,51, FidelityTests.cs:179-184 | main reaches E6 by other means. Normal is -0.03..35.73 (passes by 0.03 at the bottom); Hard is -0.03..41.01 and no test asserts Hard. |
| a705b7c | Batch F docs: quote the re-baselined golden | OBSOLETE | DROP | none | none | VERIFIED | handover.md:111-112 and trainer-runbook.md:417 already quote main's golden | Its numbers (100.00/154.17/157.22, 717 of 726) describe the dropped calibration. main's docs are current against main's own golden. |
| e6428bf | Batch F record: the E6 sweep table | MISSING (document) | DECIDE | S | low | VERIFIED (absence); PARTIAL (key rows only) | reports/fidelity/ holds audit-a/b/c, two recounts and the verify report; no e6-leaderboard-spread.md | 451 seeded runs of a calibration main did not adopt. The method and the what-moves-the-spread finding still transfer; the shipped-point rows do not. |
| b89246f | B12 per-sector intensity target | DIFFERENT | PORT | M | medium | VERIFIED | Sector.cs:104, AllocationPlan.cs:96,141,206, ScenarioFile.cs:176, BatchGLoaderTests.cs | main: fixed benchmark times AnnualOutput, over-allocation refused at load. Dropped: target times normal operating profit, with a yearly growth. |
| 441589a | #30 sector AI share and difficulty | DIFFERENT | PORT | S | low/medium | VERIFIED | difficulty at SimulationBots.cs:76,116; share applied only in AdminSetup.razor:800-830,1042; ScenarioLoader.cs:367 stores it and nothing reads it | A scenario's aiShare changes owners in the console but not in a headless run. Direction also differs (main's draft makes the first companies bots). |
| bdd1e10 | #38 exercise currency (engine) | DIFFERENT | PORT | S (engine) / M with the web lane | medium | VERIFIED | Parameters.cs:261,266,416-424, ExerciseCurrencyTests.cs (3 tests), BatchGLoaderTests.cs | Code and symbol per exercise are covered; there is no ExchangeRate anywhere on main (git grep -c ExchangeRate main -- src tests scenarios docs returns nothing). |
| ca2c9ac | Data: save/load intensity target, AI distribution, currency | COVERED | DROP | none | none | VERIFIED | SectorRecord.cs:25,28,31, SimulationRecord.cs:132,135, migrations ConsoleBatchG and RulesOtcMultiPartner | main persists the benchmark, AI share, AI difficulty, currency code and symbol, with round-trip tests. Only the columns that follow b89246f and bdd1e10 are absent. |
| 3d4a2ba | Migration files: drop the byte order mark | COVERED | DROP | none | none | VERIFIED | byte check of every file under main:src/CarbonSim.Data/Migrations (all start with a plain character, zero with a BOM) | Nothing to fix on main; dotnet format has no BOM to complain about. |

## 3. Detail

### c43644e A5 - offset carry-over limit (DIFFERENT)

Dropped: Parameters.OffsetCarryOverLimit is a share of the year's obligation, validated 0..1, and
the year end forfeits every offset above obligation times the limit
(c43644e:src/CarbonSim.Engine/Compliance/ComplianceRegister.cs:396-400,278). Tests:
OffsetCarryOverTests (6 cases written against a share of the obligation), plus RuleSettingsTests.

main: the same parameter name and property, but a volume in tonnes, validated non-negative
(Parameters.cs:97,434-437), forfeiting everything above the absolute limit
(ComplianceRegister.cs:293,529-545). Tests: OffsetCarryOverTests (6:
Offsets_above_the_carry_over_limit_are_cancelled_at_the_year_end,
The_limit_applies_to_an_ai_company_the_same_way, A_scenario_names_the_limit_and_a_save_keeps_it),
plus OffsetCarryOverScreenTests, OffsetCarryOverMessageTests and RoundTripTests. The console box is
a plain number with the hint "In tonnes. Leave the box blank for no limit."
(SharedStrings.resx:195), the System information page prints Display.Tonnes (SystemInfo.razor:38),
and the clock announces the cancellation to the room (SimulationClockService.cs:152-162).

Neither unit is documented: the glossary says only "subject to limitations set by the
Administrator" (quoted in reports/fidelity/audit-a-rules.md:78), and the string catalog has no key
for the setting. So this is two assumptions, not two readings of a source.

Recommendation: DROP. main's version is the reviewed one (recount-2026-11-07-final.md:37, MATCH),
carries a room message and screen tests the dropped line never wrote, and switching units would
invalidate its docs and hints for no fidelity gain. The one argument the other way is consistency:
BankingLimit, OffsetUsageLimit and FreeAllocationShare are all shares, so a share here would match
the parameter family. That is the owner's call (DECIDE item 1); if taken, the change is S but
touches the setup box, the System information line, the hint string and 4 tests.

### f25ccc3 Batch F - E6 leaderboard spread (DIFFERENT)

Dropped: re-authored only the scenario. The sweep's shipped point is allocation 1.25 (24 units) /
1.1 (24) / 0.9563 (194), BAU growth 1.5-3.5% in every sector, and dear rungs at about 155-165 a
tonne (dcf1212:scenarios/vietnam-2024.json:4 notes and the factors in that file). Golden: auction
100.00 / 154.17 / 157.22, 717 of 726 compliant, cost of compliance -31.32..28.82 Normal and
-28.01..33.19 Hard (dcf1212:tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md:12,19,20,42,50).
Envelope_six_the_bots_finish_within_forty_a_tonne_either_way is unskipped
(dcf1212:tests/CarbonSim.Engine.Tests/FidelityTests.cs:164).

main: kept one tier at 1.5 and the rest at 0.9444 (scenarios/vietnam-2024.json:323 and 23 more),
growth 2-4% (:22-36, notes at :4), and reached E6 by other changes made in October. Its golden reads
126.08 / 193.41 / 199.71, 726 of 726 compliant, cost of compliance -0.03..35.73 Normal
(Golden/fidelity-golden.md:12,19,20) and -0.03..41.01 Hard (:51). Same test name, plain [Fact], at
FidelityTests.cs:179.

Two things to weigh, both from main's own artefacts:

- Normal passes E6 by 0.03 at the bottom (the assertion is BeInRange(-40m, 0m),
  FidelityTests.cs:184). The dropped point sits at -31.32, comfortably inside. main's handover.md:112
  publishes the -0.03 figure, so the fragility is visible to a reader.
- Hard reads +41.01 (Golden/fidelity-golden.md:51), outside the +40 top of the envelope, and no test
  asserts the Hard spread: the envelope tests read Measured, which is the Normal run
  (FidelityTests.cs:23). The dropped line held Hard at 33.19.

Recommendation: DECIDE, and do not cherry-pick. The dropped sweep was measured against the
pre-merge engine (-109.81..44.29 on its own base), and main's bot and market changes since then have
already moved the same metric to -0.03..35.73, so the dropped factors cannot be assumed to land the
same way. The honest next step is to re-measure the sweep on main's code and then choose between
(a) accepting the near-boundary Normal pass and adding a Hard assertion with a stated tolerance, or
(b) adopting the two-tier weights plus the 1.5-3.5% growth band, which re-baselines the golden, the
handover, the runbook and the tester guide in one pass (lesson 12). Neither sweep could be run here
(brief rule 2).

### b89246f B12 - per-sector intensity target (DIFFERENT)

Dropped: Sector.CarbonIntensityTarget (tonnes per unit of normal operating profit) with
CarbonIntensityGrowth, a yearly multiplier Pow(1 + growth, year - 1), and each unit allocated
Round(target x max(0, NormalOperatingProfit)). A benchmark above the cap leaves zero to auction
(Math.Max(0m, ...), b89246f:src/CarbonSim.Engine/Allocation/AllocationPlan.cs:216). Scenario fields
carbonIntensityTarget and carbonIntensityGrowth. Tests: IntensityTargetTests (8, including
A_sector_with_a_target_gives_each_unit_the_benchmark_times_its_normal_profit,
The_benchmark_moves_by_the_sectors_growth_each_year and
A_benchmark_that_hands_out_more_than_the_cap_leaves_nothing_to_auction_rather_than_a_negative_lot).

main: Sector.IntensityBenchmark is a fixed benchmark with no growth, multiplied by the unit's
optional AnnualOutput (AllocationPlan.cs:206-222, Sector.cs:100-104, ScenarioFile.cs:176). Tests:
IntensityTargetTests (5, including A_benchmark_unit_is_allocated_benchmark_times_output and
Benchmark_allocations_leave_a_non_negative_auction_volume), plus BatchGLoaderTests cases that
refuse a benchmark without an output and one that leaves no auction volume.

The catalog is explicit on both points, and it favours the dropped reading:
research/carbonsim-sources/sim3-instance/resourcestrings_en.json:497 - "Carbon Intensity Target
(Carbon per dollar of normal operating profit)" - and :637 - "Carbon Intensity Target Growth per
year". The B12 acceptance row names both keys (reports/fidelity/audit-a-rules.md:99), yet the
recount scores B12 MATCH citing only Sector.cs:104 (recount-2026-11-07-final.md:56). By the row's
own wording, main is short of a whole field.

Two secondary differences, both worth keeping main's side or deciding deliberately:

- main refuses a benchmark that hands out more than the cap
  (BatchGLoaderTests.A_benchmark_that_does_not_leave_any_auction_volume_is_rejected);
  the dropped line clamps the auction volume to zero. Refusing at load is the safer rule, and no
  source says which the original does.
- main's base needs an AnnualOutput per unit, which the shipped scenario does not set
  (git grep -c annualOutput main -- scenarios is empty), so a benchmark sector in the shipped
  scenario would fail to load. Normal operating profit is already on every unit, so the
  profit-based base removes that trap as well.

Recommendation: PORT the definition, keep main's structure. Concretely: rename IntensityBenchmark
to CarbonIntensityTarget (scenario key carbonIntensityTarget), add CarbonIntensityGrowth applied per
year, change the per-unit entitlement from benchmark x AnnualOutput to benchmark x
NormalOperatingProfit, and keep both main's refusal of a negative auction volume and its per-sector
cake layout (AllocationPlan.cs:96-105,135-160). Tests to bring: the three named IntensityTargetTests
cases plus The_other_sectors_keep_their_slice_of_the_cap_... and the scenario/save/refusal case,
adapted to main's TestSimulation.Build signatures; extend RoundTripTests and the setup screen tests
by the growth column. Effort M (engine, loader, snapshot, SectorRecord, one migration, setup screen
label, docs). Conflict risk medium: the file regions are the same, but main's SectorCakes/PerSector
split is a rewrite of the dropped version, so a cherry-pick will not apply.

### 441589a #30 - sector AI share and difficulty (DIFFERENT)

Dropped: the loader applies the share, hand-assigning the last companies of each sector to bots and
the rest to people (ScenarioLoader.WithAiShares), and SimulationBots plays each company at its
sector's difficulty. Tests: AiDistributionTests (8) and TestSimulation helpers.

main: stores both fields and plays at the sector difficulty (SimulationBots.cs:76,116,
SectorDifficultyTests, AiDifficultyTests, BatchGLoaderTests.Loads_a_sector_ai_share_and_difficulty),
but the engine never reads Sector.AiShare: git grep -n '.AiShare' main -- src finds it in the
loader, the snapshot, the data mapper and AdminSetup.razor:800-830. The console applies the share,
on demand with the "Apply to draft" button and at run creation (AdminSetup.razor:1042), taking the
first companies in draft order as bots (AdminSetup.razor:800-812).

Consequence: the same scenario file yields different owners depending on the route. Through the
console the share is honoured; through ScenarioLoader.LoadJson (fidelity runs, engine and data
tests, any headless harness) it is inert and the file's ownerKind stands. The shipped scenario sets
no aiShare (git grep aiShare main -- scenarios is empty), so nothing in the golden moves either way.

Recommendation: PORT the loader application, using main's direction (first companies in file order
become bots) so console and engine agree, and round the same way (MidpointRounding.AwayFromZero).
Leave out the dropped commit's ordering: it hands the last companies to bots, which would disagree
with the console's own button. Tests to bring: the count and rounding cases from AiDistributionTests
(names read at 441589a:tests/CarbonSim.Engine.Tests/Scenarios/AiDistributionTests.cs), plus one that
a sector without a share keeps the file's owners. Effort S.

### bdd1e10 #38 - exercise currency (DIFFERENT)

Dropped: Parameters.CurrencyCode (three letters, null leaves it to the host), CurrencySymbol and
ExchangeRate (shown units per engine unit, default 1), validated, loaded from the scenario and
carried on the snapshot (bdd1e10). Tests: ExerciseCurrencyTests (4, including
A_scenario_names_its_code_symbol_and_rate_and_a_save_keeps_them and a refusal theory) plus the
web-side CurrencyDisplay work in the rvconsole lane (5a830d9, 874dbe6).

main: CurrencyCode defaulting to USD and CurrencySymbol defaulting to a dollar sign, per exercise
and persisted (Parameters.cs:261,266, SimulationRecord.cs:132,135), with code required and at most
8 characters, symbol at most 4 (Parameters.cs:416-424). Tests: Domain/ExerciseCurrencyTests (3:
default, empty code, symbol length) and
BatchGLoaderTests.Loads_a_currency_per_exercise_and_defaults_to_dollars. The conversion rate is a
host setting, not an exercise setting (CarbonSimHostOptions.VndPerUsd, CurrencyDisplay.ToDisplay).
There is no ExchangeRate on main at all (searched src, tests, scenarios, docs: no match), and the
catalog has the key (resourcestrings_en.json:215, "Exchange Rate", alongside AddCurrency,
EditCurrency, ManageCurrency).

Consequence: today a trainer can label an exercise in dong, but the conversion is the host's
25,000-per-dollar default for every run on that host; per-exercise rates cannot differ, which is
what ManageCurrency implies the original allows.

Recommendation: PORT ExchangeRate only. Keep main's code and symbol fields and its validation; add
the rate as a positive decimal defaulting to 1, on the parameter record, the snapshot,
SimulationRecord (one migration), the loader and the setup screen. Tests to bring: a
scenario-names-code-symbol-rate-and-save-keeps-them case and a refusal case for a non-positive
rate, in Domain/ExerciseCurrencyTests; the display wiring belongs to the rvconsole lane (5a830d9,
874dbe6), so agree the field name there first. Effort S on the engine, M with the screen; conflict
risk medium because main's currency is a web host option as well as an exercise field.

### 99d4fb7 - the OTC top open offer (MISSING)

main: OtcMarket.BestBidFor(Product) returns the highest price among every pending offer in the run
(OtcMarket.cs:60-66), and the exchange strip reads it for whatever company is looking
(PlayerSession.cs:749). Its own test asserts exactly that: MarketSummaryTests
The_otc_best_bid_is_the_highest_price_among_the_offers_still_open_for_that_product
(MarketSummaryTests.cs:57-80), with no third party in the fixture.

Dropped: BestBidFor(Product product, Company viewer) reads PendingFor(viewer), so a company sees
only the offers it made or was addressed in; the engine test adds a bystander and asserts null, and
a host test with a third human company sees the leak end to end.

Why it matters: OTC offers on main are addressed to named buyers and refused to AI units
(OtcMarket.cs:120-131), and the missed-offers card is already filtered by party
(PlayerSession.cs:856-860), so the strip is the one place where a private price escapes. This is
the only MISSING item that is a wrong number on a screen rather than a missing setting.

Port: change the signature to take the viewing Company, implement as
PendingFor(viewer).Where(offer => offer.Product == product).Max(...), update the single caller,
rewrite MarketSummaryTests in place, and add the host test (needs MekongCompany in TestRunFactory
and the FakeCompanyRoster in SimulationTestHost, both one-line additions). Effort S, conflict risk
low.

### ab1e3f1 - the abatement pill (MISSING)

main: ImplementedAbatement.StatusIn(int year) is whole-year; the phases the bar draws come from
PhasesThrough (ImplementedAbatement.cs:79-125), and its own doc comment states the disagreement:
"in the year a build finishes the status already reads Operating" (ImplementedAbatement.cs:97-100).
PlayerSession.BuildAbatements writes StatusIn(year) (PlayerSession.cs:589), and the Abatement
page's per-status counts read those same strings (Abatement.razor:22-23).

Dropped: adds StatusAt(decimal point) - the phase the bar shows at that point - and reads it at
PlayerView.PointIn(year, yearLength, timeLeftInYear), the same expression the bar's marker uses.
Tests: a 5-row theory at points 1.30/1.49/1.50/2.00/3.99 plus an in-profit/expired case in
AbatementPhaseTests, and a host test that buys a quarter-year build a quarter into year 1 and
asserts the pill at 1.35 reads Building while the bar runs to 1.5.

main's AbatementPhaseTests already asserts StatusIn((int)phase.From) equals the phase at its start
(AbatementPhaseTests.cs:44-47), the weaker invariant that lets the mismatch live.

Port: add StatusAt, lift RunPosition's expression into a static PlayerView.PointIn, pass the point
into BuildAbatements (PlayerSession.cs already has run, parameters, year and yearOver in scope at
the call site), and read StatusAt when a point is available. Bring both tests, adapting the engine
type to main's ISystemScope. Effort S, conflict risk low. The figures that move, as the dropped
commit says: the dashboard and Abatement pills, and the per-status counts, read Building until the
build ends and Expired once a lifetime ends inside a year.

### 8a16786 - F3 review tests (MISSING, tests only)

main's AllOrNoneTests (AllOrNoneTests.cs:38-100) covers rest, whole fill by one counterparty,
refusal by a smaller one, refusal by two together, and immediate-or-cancel. It has nothing for:

- A_triggered_stop_order_with_no_single_counterparty_is_cancelled_rather_than_partly_filled -
  main's code does this (OrderBook.cs:577-590, Reject), untested.
- A_resting_order_restored_from_a_save_is_still_never_partly_filled - main restores resting orders
  with their FillPolicy (MarketSnapshots.cs:41, SimulationMapper.Read.cs:172), untested for this
  policy.

Both are worth porting as-is minus the harness: main's capture is
SimulationSnapshots.Capture(simulation, clock, markets, bots), and the exchange is reached through
the run's markets, not a bare run.Exchange. Effort S, conflict risk low.

### e6428bf - the E6 sweep record (MISSING, document only)

reports/fidelity/e6-leaderboard-spread.md (631 lines) is absent from main; main's fidelity folder
holds the three audits, two recount reports and a verify report
(git ls-tree -r --name-only main reports/fidelity). The document's method and its central finding
still transfer to main's code - the bottom of the spread is the generous sellers' surplus income,
and only the allocation basis moves it far enough; the three named levers alone never lifted it
above -51 - while its shipped-point rows describe a calibration main does not ship.

Recommendation: DECIDE. If the owner asks for the E6 re-measure in f25ccc3, port the table and the
method and mark the shipped rows as the pre-merge calibration; if not, leave it out, because a
report that publishes numbers the build does not produce is exactly lesson 12.

## 4. DECIDE list for the owner

1. A5 units. Keep main's absolute limit in tonnes (my recommendation, no work), or switch to a
   share of the obligation to match BankingLimit and OffsetUsageLimit (S: rule, validation, setup
   box, System information line, 4 tests, one docs line).
2. E6 calibration. Accept main's Normal pass at -0.03 and add a Hard assertion with a stated
   tolerance, or adopt the two-tier allocation plus the 1.5-3.5% growth band after re-measuring on
   main's code (L: re-measure, re-baseline golden, handover, runbook, tester guide).
3. The E6 sweep record. Port it as a method record with the shipped rows relabelled, or drop it with
   the calibration it describes (S / none).
4. B12 base. Confirm the move from AnnualOutput to normal operating profit. The catalog says profit;
   the console already shows a "Yearly output" column and the dashboard computes a target from it
   (Dashboard.razor:212-217), so that column and the gauge become unused for benchmark sectors.

## 5. Suggested order to port

1. 99d4fb7 - privacy defect on a live screen; smallest change, no design decision.
2. ab1e3f1 - visible pill/bar disagreement; no design decision.
3. 8a16786 - two tests that pin paths already in main; write them before touching OrderBook.
4. b89246f - the B12 growth and profit base; the only item where an acceptance row names a field
   main does not have. Land it with the SectorRecord column and migration in the same change.
5. bdd1e10 - ExchangeRate, after agreeing the field name with the rvconsole lane that carries the
   display work (5a830d9, 874dbe6).
6. 441589a - loader-side AI share, using main's first-companies direction.
7. 336c9b0 - one halt test for the OTC group.
8. Then, only if decided: A5 units, the E6 re-measure, the sweep record.

Items 1-3 and 7 are independent of everything else and can go in one branch. Items 4-6 each touch
the scenario loader or the allocation path, so keep them separate from each other to keep the
golden's movement attributable.