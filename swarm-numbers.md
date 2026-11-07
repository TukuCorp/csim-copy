# Numbers lane: A8 minimum lot, J1 scoring basis, B3 allocation method, E6 leaderboard spread

Worktree C:\Users\tukum\Downloads\csim-swarm\numbers, branch swarm/numbers, 2026-11-07.
Baseline on entry: Engine 463 passed + 1 skipped (E6), Data 25, Web 337 passed + 1 skipped. Read:
this brief, reports/fidelity/audit-c-numbers.md, the envelopes in
research/2026-09-13_bot-logic-and-numeric-fidelity-options.md, the two activeContext sections, and
lessons.md (1, 6, 8, 9, 10, 12).

## A8 - the minimum lot is one tonne (done, MATCH)

Built. A shared `Lots.RequireWholeTonnes` (src/CarbonSim.Engine/Domain/Lots.cs) now guards the
exchange book, auction bids, OTC offers, and the surrender instruction (allowances, offsets and the
bank amount). Bots round their own volumes: an auction need is split per lot as whole tonnes with
the remainder on the first lots, a buy rounds up to the next tonne and down to what the cash allows,
a sell rounds down to whole tonnes. The compliance obligation is now whole: a project built part way
through a year removes a fraction of a tonne, which `Standing.Emissions` takes to the nearest tonne
so every settlement is exact; the offset usage limit is floored to whole tonnes for the same reason.

Files. src/CarbonSim.Engine/Domain/Lots.cs (new), Market/Exchange/OrderBook.cs, Market/Auction.cs,
Market/Otc/OtcMarket.cs, Compliance/ComplianceRegister.cs, Allocation/Standing.cs, Bots/ComplianceBot.cs;
tests in ExchangeTests, AuctionTests, OtcMarketTests, ManualSurrenderTests, FidelityRun (three
fractional-quantity counters), FidelityTests.

Tests, each seen red first:

| Test | Red evidence | Green |
|---|---|---|
| ExchangeTests.An_order_has_to_be_for_whole_tonnes | no exception thrown for 100.5 t | pass |
| AuctionTests.A_bid_has_to_be_for_whole_tonnes | no exception thrown for 1,000.5 t | pass |
| OtcMarketTests.An_offer_has_to_be_for_whole_tonnes | no exception thrown for 200.5 t | pass |
| ManualSurrenderTests.A_surrender_has_to_name_whole_tonnes | no exception for allowances/offsets/bank fractions | pass |
| FidelityTests.Every_instrument_moves_in_whole_tonnes | 943 fractional trades in the seeded run | pass (0 trades, 0 bids, 0 settlements) |

After the four channel guards the invariant still found 726 fractional settlements: the cause was
the fractional abatement credit in the obligation, fixed in `Standing.Emissions` as above.

Assumptions (each commented in code). The abatement credit is rounded to the nearest tonne rather
than the obligation being rounded, so BAU and the abatement figure stay whole and add up. The usage
limit floors to the last whole tonne. The engine refuses a fraction with "Only whole tonnes can be
ordered, traded, surrendered or banked" (the original's catalog key is OnlyWholeNumbers).

Moved (lesson 9). Only rounding-level: on its own re-baseline, year-1 auction volume 35,198,793 ->
35,198,632 t, year-3 resting asks 55 -> 19, bot actions 5,801 -> 5,708. Auction averages, compliance
and every held envelope were unchanged. Screen effect: a fractional order or surrender is refused
with the message above instead of being accepted; no form-only validation was added.

Left out. A dedicated "Only whole numbers" field check on the order and surrender forms; the refusal
currently arrives through the page's error strip.

## J1 - marginal cost of compliance on the glossary's basis (done, MATCH)

Built. `Scoring.ForYear` now counts only `AuctionPurchase`, `SecondaryPurchase`, `OtcPurchase`
and `AbatementNetRevenue` (plus the J2 life-spread capital charge), divided by the year's emissions
(the compliance obligation). `InstrumentSale`, `Penalty`, `Fine` and `Interest` are out. The
leaderboard still shows penalties beside the cost. J2's life-spread capital charge stays: the
glossary's "monies expended on abatements" is read as the year's share of the capital, which is what
the original's demo shows (a 546k project moving cost by 0.03 a tonne on 1.18 Mt).

Files. src/CarbonSim.Engine/Reporting/Scoring.cs; tests in ReportingTests and YearLeaderboardTests.

Tests, seen red first against the old category list:

| Test | Red evidence | Green |
|---|---|---|
| ReportingTests.The_cost_of_compliance_is_expenditure_on_abatements_and_instruments_over_the_obligation | 760,000 found against 1,250,000 expected (sale, penalty, fine and interest netted in) | pass |
| ReportingTests.A_company_score_is_the_money_it_spent_on_compliance_per_tonne_it_emitted | 500,000 against 1,000,000 | pass |

Five existing tests that used a sale or a penalty to create a cost difference were moved onto
purchases (ReportingTests leaderboard/overall/tie-break/short-company, YearLeaderboardTests year 2),
because a sale and a penalty are no longer compliance cost. The YearLeaderboard penalty column test
now charges both a purchase and a penalty, which also proves the two are separate.

Measured. Old basis: -109.81 to 44.29 a tonne. New basis with the old bot behaviour: 8.47 to 46.51;
the generous sellers' -109.81 was almost entirely the sales revenue that no longer nets off. The
scenario calibration for E6 then brought it to -0.03 to 36.88 (below).

Screens that moved (lesson 9). Every "Overall/Current Marginal Cost of Compliance" figure (top bar,
dashboard, leaderboard, console reports) is recomputed on the new basis; the finance report's
"Compliance net" line is a separate net figure and did not change. Not checked live in a browser.

## B3 - the per-unit allocation factor (assessed, kept; PARTIAL stays)

Measured with the throwaway harness (FidelityRun plus variant scenario files; harness deleted after
the report). "No factor" means every unit's `allocationFactor` set to 1.0, which is exactly what
removing the lever would do.

| Scenario (Normal, 3 years) | Auction y1/y2/y3 | Compliant | Penalties | MCC range | Resting asks y1/y2/y3 | Offset discount |
|---|---|---|---|---|---|---|
| shipped (factor 1.5 on 24 units) | 126.63 / 194.86 / 219.69 | 726/726 | 0 | -0.03 to 36.88 | 23 / 23 / 21 | 7.2% |
| no factor, shipped menus | 100.00 / 123.25 / 201.30 | 464/726 | 262 | 2.66 to 20.49 | 0 / 17 / 2 | 0.0% |
| no factor, offset providers 12% -> 20% | 100.00 / 112.50 / 199.69 | 491/726 | 235 | 2.66 to 19.66 | 0 / 19 / 0 | 0.0% |
| no factor, providers 20%, dear rung 200, growth 2-4% | 100.00 / 112.50 / 199.69 | 491/726 | 235 | 2.66 to 19.66 | 0 / 19 / 0 | 0.0% |
| no factor, cheap rung 12% at 2 a tonne (1-year build), dear 200, providers 20% | 100.00 / 100.00 / 100.00 | 726/726 | 0 | -0.04 to 7.91 | 0 / 59 / 194 | 0.0% |

Why it stays. The free share is 90% while year-1 BAU equals the cap, so every unit is short by about
a tenth before anything else; a unit only becomes long if its abatement outgrows that gap. With the
factor removed, no company holds an allowance to sell in year 1 (0 resting asks), compliance falls
to 464-491 of 726 company-years with 235-262 penalties, and raising the offset supply makes the
offset surrender 3.78% of the cap, outside the 2-3% envelope. The one authoritative workaround - a
12% abatement rung at 2 a tonne built in a year - restores full compliance and creates sells in years
2-3, but pins every auction to the 100 floor (envelope 2 fails: year 3 must be above year 1) and
leaves no same-year allowance trades for the offset discount (envelope 3 fails). Narrowing the
factor instead was already swept in 2026-10-24 and costs compliance. So the factor is kept as
documented scenario fiction, and the original's fixed allocation method remains a PARTIAL.

## E6 - the leaderboard spread inside -40..+40 (done, MATCH)

Built. Three changes, each measured:

1. A bot that already holds what it owes builds only projects that pay for themselves (negative net
   cost); it no longer buys costly abatement it has no tonne to replace. This is the change that
   creates the negative outlier the lecture reports, under the gross-cost basis. Assumption,
   commented: FAQ #8 (the AI acts rationally).
2. Each sector's cheap rung earns 4 a tonne net instead of costing 2-4 (the original's menus carry
   profitable options; the demo shows -14.36). It still delivers 0.71% of the cap in year 1, inside
   envelope 5.
3. The dearest rung is priced at 200 a tonne net instead of 240, and growth is 2-4% a year instead of
   2-6% (the lower half of the deck's band). Both are scenario authoring, written for this project.

Files. Bots/ComplianceBot.cs, tests/Bots/ComplianceBotTests.cs, scenarios/vietnam-2024.json,
tests/FidelityTests.cs (E6 un-skipped), Golden/fidelity-golden.md.

Tests. `ComplianceBotTests.A_company_already_covered_abates_only_where_the_project_pays_for_itself`
was red first: the covered bot had built P1 (costly) as well as P3 (profitable). `Envelope_six...`
was un-skipped and is green. The rest of the envelope suite was re-run after the scenario change and
all hold.

Sweep (Normal, throwaway harness; the B3 no-factor rows are in the section above):

| Menu / growth variant | Auction y1/y2/y3 | Compliant | MCC range | Asks y1/y2/y3 | Offset discount |
|---|---|---|---|---|---|
| shipped menus, bot rule only | 126.63 / 235.68 / 250.59 | 726 | 0.00 to 46.75 | 23 / 22 / 17 | 10.1% |
| dear 200, growth 2-4 | 126.63 / 194.86 / 219.69 | 726 | 0.00 to 36.96 | 23 / 23 / 21 | 7.3% |
| cheap earns 4, dear 200, growth 2-4 (chosen) | 126.63 / 194.86 / 219.69 | 726 | -0.03 to 36.88 | 23 / 23 / 21 | 7.2% |
| cheap earns 4, depth 2%, dear 200, growth 2-4 | 110.99 / 196.58 / 220.08 | 726 | -0.05 to 38.01 | 23 / 23 / 19 | 6.8% |
| depth 2%, dear 200, growth 2-5 | 110.99 / 197.28 / 220.85 | 726 | 0.00 to 39.26 | 23 / 23 / 16 | 7.9% |
| depth 2%, dear 195, growth 2-4 | 110.99 / 191.66 / 216.31 | 726 | 0.00 to 36.46 | 23 / 23 / 19 | 6.7% |
| depth 2%, dear 190, growth 2-6 | 110.99 / 188.26 / 214.45 | 698 | 0.00 to 40.97 | 23 / 21 / 16 | 8.9% |
| depth 2%, dear 200, growth 2-4, providers 10% | 111.05 / 196.95 / 219.74 | 726 | 0.00 to 36.14 | 23 / 23 / 17 | 0.0% (offset supply too low) |

The chosen point is the least scenario churn that clears both ends: all six envelopes hold, every
company-year complies, no penalties, abatement 0.71% of the cap, offsets surrendered 2.99%, vintage
prices 127.89 / 192.27 / 222.92, offset discount 7.2%.

Golden (re-baselined deliberately; old vs new):

| Figure | Before this lane | After |
|---|---|---|
| Auction average, Normal | 126.63 / 235.68 / 250.38 | 126.63 / 194.86 / 219.69 |
| MCC range, Normal | -109.81 to 44.29 | -0.03 to 36.88 |
| MCC range, Hard | -112.91 to 51.18 | -0.03 to 41.38 |
| Compliant company-years | 726 of 726 | 726 of 726 |
| Penalties / shortfall | 0 / 0 t | 0 / 0 t |
| Resting asks, Normal | 23 / 22 / 55 | 23 / 23 / 21 |
| Bot actions, Normal | 5,801 | 5,654 |

Hard difficulty still ends at 41.38, 1.4 above the lecture's band; envelope 6 is measured on Normal,
as before (Hard's offset premium already had a precedent in the Mexico run). Not tuned further.

## Gate

Through the shared lock, one command at a time, after the last code edit:

| Step | Result |
|---|---|
| dotnet build CarbonSim.sln -warnaserror | 0 warnings, 0 errors |
| dotnet format CarbonSim.sln --verify-no-changes | exit 0 |
| dotnet test tests/CarbonSim.Engine.Tests | 467 passed, 0 skipped, 0 failed |
| dotnet test tests/CarbonSim.Data.Tests | 26 passed |
| dotnet test tests/CarbonSim.Web.Tests | 373 passed + 1 skipped (LoadFullTests, by design), 0 failed |

Docs moved in the same pass (lesson 12): docs/trainer-runbook.md section 8 and docs/handover.md
section 5 now quote the new golden and say every envelope holds. activeContext.md and lessons.md were
not edited.

## Re-score against the recount rows

| Item | Before | After |
|---|---|---|
| A8 minimum lot | PARTIAL | MATCH (all four channels refuse fractions; bots round; invariant test) |
| J1 marginal cost | PARTIAL | MATCH (glossary basis; sale/penalty/fine/interest excluded; J2 retained) |
| B3 allocation method | PARTIAL | PARTIAL (kept; no-factor sweep cannot hold compliance + price path + offset discount) |
| E6 leaderboard spread | open skip | MATCH (Normal in -40..+40; test un-skipped) |

Assumptions to carry into the coordinator's merge: abatement credit rounded to whole tonnes; bot
abates for its own position only unless the project pays; growth band 2-4% and the 200 dear rung are
authored scenario values; Hard's spread is 41.38.
