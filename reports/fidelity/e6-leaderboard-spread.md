# E6, the leaderboard spread: sweep and re-authoring (2026-11-04)

Batch F of the "Toward 95%" plan (activeContext.md). Goal: make envelope E6,
`FidelityTests.Envelope_six_the_bots_finish_within_forty_a_tonne_either_way` (every bot's overall
marginal cost of compliance between -40 and +40 a tonne; the test holds the top in 5..40 and the
bottom in -40..0), pass on the seeded run of `scenarios/vietnam-2024.json` without breaking the other
envelopes. Only scenario data moved; no engine rule, bot logic, screen, resource or migration
changed.

## Result

E6 passes and is unskipped. The shipped scenario now has:

| Lever | Before | After |
|---|---|---|
| Allocation factors (mean-preserving, per sector) | units 10, 20, ... at 1.5; the rest 0.9444 | units 10, 20, ... at 1.25 (the same 24 units, still the offset providers); units 5, 15, ... at 1.1; the rest 0.9563 |
| BAU growth band, every sector | 2% to 6% a year | 1.5% to 3.5% a year |
| Dear rung (rung 4) capital per tonne of annual reduction | P4 4000, C4 4900, S4 4750 (net about 240 a tonne) | P4 2500, C4 3200, S4 2900 (net 165, 155, 166 a tonne; rung 3 nets 150-160) |
| Offset supply | 2% each, 12% for the 24 providers | unchanged |
| Rungs 1-3 | as shipped | unchanged |

Golden (`tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md`), before and after:

| Figure | Normal before | Normal after | Hard before | Hard after |
|---|---|---|---|---|
| Auction average y1 / y2 / y3 | 126.63 / 235.68 / 250.38 | 100.00 / 154.17 / 157.22 | 203.37 / 237.31 / 253.48 | 100.00 / 157.16 / 158.29 |
| Compliant company-years | 726 of 726 | 717 of 726 | 726 of 726 | 726 of 726 |
| Penalties | none | 9 units in year 3, 141,017,691; shortfall 470,059 t (0.04% of obligations) | none | none |
| Bot cost of compliance per tonne (E6) | -109.81 to 44.29 | -31.32 to 28.82 | -112.91 to 51.18 | -28.01 to 33.19 |
| Offset discount (E3) | 9.6% | 9.5% | -2.4% | -1.0% |
| Vintage averages 1 / 2 / 3 (E4) | 127.89 / 231.87 / 252.62 | 99.86 / 152.66 / 156.43 | 205.74 / 234.90 / 254.08 | 99.92 / 155.47 / 156.51 |
| Abatement year 1 (E5) | 0.71% of the cap | 0.71% | 0.71% | 0.71% |
| Offsets surrendered year 1 (E5) | 2.99% of the cap | 2.99% | 2.99% | 2.99% |
| Year-1 exchange fills / volume | 182 / 3,848,685 t | 161 / 1,387,717 t | 185 / 3,923,161 t | 166 / 770,012 t |
| BotAction log | 5,801 actions | 5,347 actions | 5,871 actions | 5,384 actions |

Every other envelope holds: E1 (no year-1 penalty; 717 of 726 = 98.8% against >= 74%; shortfall
0.04% against <= 5%), Hard no worse than Normal (0 penalties against 9), E2 (year 1 100.00 in
100..130; year 3 157.22 above year 1 and under 300), E3 (9.5% in 5..25), E4 (rising vintages), E5
(0.71% in 0.5..2; 2.99% in 2..3).

## What it costs (decisions for the owner)

1. **Year 1 now clears at the floor.** 100.00 against the original demo's 123.55 (was 126.63). E2
   accepts it ("clears near the floor", 100..130). Every point found that passes E6 *and* keeps a
   trading year-1 exchange clears year 1 at exactly 100.00. The points that keep year 1 above the
   floor (one unit in ten at 1.25-1.3) leave the year-1 exchange nearly empty: 4-18 fills in Normal,
   none in Hard. (Every fifth unit at 1.3 clears year 1 at 101-111 with about 170 fills, but breaks E4
   or the Hard check.) The best of those is "1 in 10 at 1.25, growth 2-3.5%, rung 4 = 2800/3400/3300":
   112.31 / 166.78 / 169.83, 726 of 726, -30.45 to 29.82, but only 4 year-1 fills in Normal (114,035
   t) and none in Hard. Lesson 5 is the reason the shipped point keeps the liquidity: a market with
   no trades between companies in year 1 is what QA reported in lessons 4 and 5. If the owner
   prefers the off-floor year-1 price, that alternative is one data change away and holds every
   envelope too.
2. **The BAU growth band no longer matches the trainer deck.** The deck (audit A row B9, audit C)
   gives 2-6%; the scenario now uses 1.5-3.5%. With 2-6% held (batch b8 below), passing points exist,
   but they clear years 1 *and* 2 at the floor (100 / 100 / 170-235), the year-2 exchange nearly
   stops (7-40 fills), and they sit on a cliff: taking rung 3's capital from x0.6 to x0.7 sends years
   2-3 back to 235-250 and E6 fails. The runbook now says so, and that a trainer who sets 2-6% on
   the setup screen should expect dearer later years and a wider leaderboard.
3. **The Normal fleet is no longer fully compliant.** Nine units end year 3 short (717 of 726). E1
   never asked for full compliance ("no source shows a multi-year run without penalties"), and Hard
   is still at 726.
4. **The allocation script is one-tier.** `scenarios/tools/set-allocation-factors.ps1` cannot write
   the two tiers; its header now says that running it with its defaults restores 1.5 / 0.9444.

## What moves the spread, and what does not

- **The bottom is the generous sellers' surplus income.** The most negative bots are, in every run
  with the shipped allocation, the 24 units on the 1.5 basis: they hold about 35% more than they
  emit in year 1 and sell it at years 2-3 prices. No setting of the three named levers moves that far
  enough. Alone (b1): growth bands -73 to -112 (the -73 is 0-2%, which breaks E3 and E4), menus -80 to -113, offsets per provider -86 to -98.
  Combined (b4, "allocation as shipped" rows): never above -51.
- **Offsets per provider is not a usable lever.** Offsets trade only because the providers hold more
  than the 10% usage limit. Cutting the provider share to 2-6%, or spreading 3% to everyone, takes
  the offset discount to 0.0% (E3 fails, nothing trades), and some settings take year-1 surrender
  outside 2-3% (E5b). Moving the providers off the generous units (o_decouple12) leaves the bottom at
  -88, because the allowance surplus is the larger part.
- **The top is short units buying at years 2-3 prices.** It comes under 40 when years 2-3 get
  cheaper, through a lower or flat growth band (3% flat: 39.66; 0-4%: 42.75) or cheaper rungs 3-4
  (rung 3 x0.5: 36.34; rung 4 x0.5: 40.84). A wider growth band (2-8%) pushes it to 49.53.
- **Narrowing the generous basis is necessary but not enough.** With the growth band and the menus
  as shipped, every narrowed split in b2 fails E6 at the top (42.48 to 60.50), because years 2-3 stay
  at 230-250. It passes once years 2-3 get cheaper: through a lower growth band (b2 "growth 1-3%,
  menus as shipped" holds at 1 in 3 or 1 in 4 at 1.15) or a cheaper dear rung, which brings years 2-3
  down to about 120-190.
- **Prices are set by the dear rung.** Years 2-3 settle near the net cost of the cheapest rung the
  fleet still has to buy. The three rung-4 price sets in b7 (a few per cent apart) move years 2-3 by
  6-12 a tonne, and at the 1.3 tier or with a 2-4% band that is enough to flip E6.

## Robustness of the shipped point

In batch b7, with the first tier at 1.2, 1.25 or 1.3, the second at 1.05 or 1.1, growth 1.5-3.5% or
2-3.5% and three rung-4 price sets, 33 of 36 points hold every envelope; the three that fail are 1.3
+ 1.1 with growth 2-3.5% (E6, bottom -50 to -61). Growth 2-4% is the edge: 11 of its 18 matching
points fail (E6 at 1.25 + 1.1 and at 1.3; the Hard-vs-Normal check at two others), and year 3 runs
149-193. A second tier at 1.15 fails 15 of 27. The shipped growth band, 1.5-3.5%, holds at every
first and second tier tested except 1.3 + 1.15. Year-1 exchange liquidity needs the second tier at
1.1 or more: at 1.05 Hard has no year-1 fills.

## Screen figures that move (lesson 9)

No screen code changed, but the shipped scenario feeds the setup screen, the abatement screen and the
seeded demo, so these figures change:

- Setup screen, companies and units: the allocation factor column (1.5 -> 1.25 for units 10, 20, ...;
  0.9444 -> 1.1 for units 5, 15, ...; 0.9444 -> 0.9563 for the rest). Year-1 free allocation moves
  with it: the 24 sellers get about 1.13x their baseline (was about 1.35x), the second tier about
  0.99x, the rest about 0.86x (was about 0.85x).
- Setup screen, growth: 2% / 6% -> 1.5% / 3.5% in all three sectors.
- Abatement menus (setup screen, the player's Abatement page and MACC, the console's abatement card):
  P4, C4 and S4 upfront cost per tonne 4000 / 4900 / 4750 -> 2500 / 3200 / 2900, and their total
  upfront cost and cost per tonne (about 240 -> 155-166) with them. Rungs 1-3 do not move.
- Seeded demo: every price, position, cost-of-compliance and leaderboard figure, through the run
  itself (see the golden above for the bot-driven run).

Not checked live in a browser, and no Playwright run: this pass changed data only, and the Web suite
passed against the new scenario.

## Gate

After the last edit: `dotnet build CarbonSim.sln` 0 warnings 0 errors; `dotnet format CarbonSim.sln
--verify-no-changes` exit 0; Engine 442 passed, 0 skipped (E6 now runs); Data 25/25; Web 336 passed +
1 skipped (LoadFullTests, by design), 1 failed: PublishedDemoTests.The_launcher_serves_a_demo_that_survives_a_restart,
which starts `powershell` and fails only on this Linux box (the Windows CI runs it for real). Run on
Linux, .NET SDK 10.0.114, LC_ALL=en_US.UTF-8.

## Method

A throwaway harness (a scenario-path parameter on `FidelityRun.Play` and a sweep test reading a
folder of generated scenario files) ran the seeded Normal and Hard runs per variant and checked every
envelope with the same bounds as `FidelityTests`. Both were deleted before the commits. Variants were
generated from the scenario as it shipped before this pass. Allocation weights are normalised
inside each sector by the engine, so every allocation variant is mean-preserving and the cap, the
sector cakes and the auction volume do not move. A variant passes when no envelope is broken. "Hard"
in the broken column is `The_sharper_bot_setting_complies_at_least_as_well`. Year-1 exchange fills
were added to the harness from batch b5 on (and re-measured for every b2-b4 point that held). Rows
from b1-b4 that did not hold carry "not recorded".

## Full sweep (451 runs)

### b1: single levers

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| shipped before: 24 at 1.5, growth 2-6%, menus and offsets as shipped | 126.63 / 235.68 / 250.38 | 726 | -109.81 to 44.29 | 182 / 185 | E6 |
| growth 0-2% (else shipped) | 126.63 / 127.46 / 193.93 | 726 | -72.69 to 33.89 | not recorded | E3,E4,E6 |
| growth 0-4% (else shipped) | 126.63 / 231.34 / 234.23 | 726 | -90.38 to 42.75 | not recorded | E6 |
| growth 1-3% (else shipped) | 126.63 / 231.44 / 234.81 | 726 | -92.95 to 40.79 | not recorded | E6 |
| growth 2-4% (else shipped) | 126.63 / 233.87 / 249.22 | 726 | -110.36 to 41.86 | not recorded | E6 |
| growth 2-8% (else shipped) | 126.63 / 238.17 / 251.52 | 698 | -111.58 to 49.53 | not recorded | E6 |
| growth 3-3% (else shipped) | 126.63 / 233.77 / 249.11 | 726 | -106.19 to 39.66 | not recorded | E6 |
| growth 4-6% (else shipped) | 126.63 / 237.59 / 251.83 | 722 | -112.20 to 45.71 | not recorded | E6 |
| every rung size x0.5 (else shipped) | 226.40 / 297.47 / 295.43 | 717 | -108.39 to 66.69 | not recorded | Hard,E2a,E4,E5a,E6 |
| every rung size x1.5 (else shipped) | 110.85 / 234.79 / 234.55 | 726 | -93.05 to 43.70 | not recorded | E4,E6 |
| rung 1 size x3 (else shipped) | 111.67 / 235.96 / 249.59 | 726 | -110.93 to 43.48 | not recorded | E5a,E6 |
| rung 2 capital x0.5 (else shipped) | 126.63 / 235.68 / 250.38 | 726 | -110.93 to 43.08 | not recorded | E6 |
| rung 2 size x2 (else shipped) | 126.48 / 114.75 / 217.24 | 726 | -87.75 to 41.52 | not recorded | E3,E4,E6 |
| rung 3 capital x0.5 (else shipped) | 132.70 / 166.44 / 250.46 | 726 | -113.14 to 36.34 | not recorded | E2a,E6 |
| rung 3 size x1.5 (else shipped) | 124.67 / 233.13 / 237.16 | 726 | -94.28 to 45.21 | not recorded | E6 |
| rung 4 capital x0.5 (else shipped) | 112.00 / 148.48 / 177.18 | 726 | -80.53 to 40.84 | not recorded | E6 |
| providers (12%) moved off the generous units (else shipped) | 100.00 / 238.18 / 251.96 | 636 | -88.22 to 54.27 | not recorded | E6 |
| offset providers at 2% (else shipped) | 139.69 / 235.88 / 250.93 | 717 | -91.39 to 45.13 | not recorded | E2a,E3,E6 |
| offset providers at 3% (else shipped) | 139.69 / 235.88 / 250.93 | 726 | -90.13 to 45.09 | not recorded | E2a,E3,E6 |
| offset providers at 6% (else shipped) | 139.69 / 235.88 / 250.93 | 726 | -98.43 to 45.05 | not recorded | E2a,E3,E6 |
| every unit 3% offsets, no providers (else shipped) | 100.00 / 238.39 / 250.69 | 624 | -86.12 to 44.74 | not recorded | E3,E6 |

### b2: allocation x growth x menu

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| 1 in 10 at 1.3, growth 1-3%, rung 3 capital x0.5 | 136.04 / 100.00 / 134.44 | 726 | -13.99 to 21.63 | not recorded | E2a,E2b,E4 |
| 1 in 10 at 1.3, growth 1-3%, rung 4 capital x0.5 | 103.79 / 122.22 / 127.98 | 681 | -36.83 to 23.25 | not recorded | E3 |
| 1 in 10 at 1.3, growth 1-3%, menus as shipped | 112.20 / 233.09 / 232.91 | 726 | -54.45 to 33.19 | not recorded | E4,E6 |
| 1 in 10 at 1.3, growth 3% flat, rung 3 capital x0.5 | 136.04 / 100.00 / 234.32 | 726 | -54.79 to 26.72 | not recorded | E2a,E4,E6 |
| 1 in 10 at 1.3, growth 3% flat, rung 4 capital x0.5 | 103.79 / 124.48 / 144.16 | 626 | -38.06 to 24.16 | 18 / 0 | none |
| 1 in 10 at 1.3, growth 3% flat, menus as shipped | 112.20 / 234.48 / 239.12 | 726 | -55.25 to 33.93 | not recorded | E6 |
| 1 in 10 at 1.3, growth 2-6%, rung 3 capital x0.5 | 136.04 / 100.00 / 238.16 | 726 | -59.95 to 32.59 | not recorded | E2a,E4,E6 |
| 1 in 10 at 1.3, growth 2-6%, rung 4 capital x0.5 | 103.79 / 133.72 / 178.92 | 589 | -48.61 to 45.77 | not recorded | E6 |
| 1 in 10 at 1.3, growth 2-6%, menus as shipped | 112.20 / 236.24 / 249.99 | 649 | -59.77 to 42.48 | not recorded | Hard,E6 |
| 1 in 3 at 1.15, growth 1-3%, rung 3 capital x0.5 | 100.00 / 100.00 / 100.00 | 726 | -1.15 to 23.93 | not recorded | E2b,E4 |
| 1 in 3 at 1.15, growth 1-3%, rung 4 capital x0.5 | 100.00 / 107.04 / 133.64 | 665 | -16.70 to 35.62 | 149 / 152 | none |
| 1 in 3 at 1.15, growth 1-3%, menus as shipped | 100.00 / 122.67 / 195.87 | 638 | -24.24 to 35.73 | 149 / 152 | none |
| 1 in 3 at 1.15, growth 3% flat, rung 3 capital x0.5 | 100.00 / 100.00 / 136.05 | 726 | -22.58 to 28.66 | 149 / 152 | none |
| 1 in 3 at 1.15, growth 3% flat, rung 4 capital x0.5 | 100.00 / 129.44 / 175.61 | 615 | -26.88 to 49.70 | not recorded | E6 |
| 1 in 3 at 1.15, growth 3% flat, menus as shipped | 100.00 / 232.24 / 182.37 | 672 | -28.79 to 50.15 | not recorded | Hard,E4,E6 |
| 1 in 3 at 1.15, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 185.66 | 726 | -32.13 to 37.41 | 149 / 152 | none |
| 1 in 3 at 1.15, growth 2-6%, rung 4 capital x0.5 | 100.00 / 135.59 / 227.78 | 518 | -25.69 to 57.43 | not recorded | E1b,E6 |
| 1 in 3 at 1.15, growth 2-6%, menus as shipped | 100.00 / 235.53 / 267.90 | 563 | -27.34 to 60.50 | not recorded | Hard,E6 |
| 1 in 4 at 1.15, growth 1-3%, rung 3 capital x0.5 | 100.00 / 100.00 / 136.48 | 726 | 0.14 to 22.03 | not recorded | E6 |
| 1 in 4 at 1.15, growth 1-3%, rung 4 capital x0.5 | 100.00 / 107.05 / 130.04 | 666 | -16.55 to 24.46 | 172 / 173 | none |
| 1 in 4 at 1.15, growth 1-3%, menus as shipped | 100.00 / 122.61 / 194.50 | 636 | -23.96 to 27.82 | 172 / 173 | none |
| 1 in 4 at 1.15, growth 3% flat, rung 3 capital x0.5 | 100.00 / 100.00 / 166.84 | 726 | -23.85 to 27.64 | 172 / 173 | none |
| 1 in 4 at 1.15, growth 3% flat, rung 4 capital x0.5 | 100.00 / 128.19 / 182.54 | 548 | -28.38 to 41.29 | not recorded | E6 |
| 1 in 4 at 1.15, growth 3% flat, menus as shipped | 100.00 / 231.48 / 213.46 | 675 | -28.50 to 46.13 | not recorded | E4,E6 |
| 1 in 4 at 1.15, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 170.37 | 726 | -29.10 to 29.71 | 172 / 173 | none |
| 1 in 4 at 1.15, growth 2-6%, rung 4 capital x0.5 | 100.00 / 134.49 / 191.97 | 507 | -25.94 to 51.47 | not recorded | E1b,E6 |
| 1 in 4 at 1.15, growth 2-6%, menus as shipped | 100.00 / 234.78 / 256.57 | 532 | -28.98 to 56.09 | not recorded | E1b,E6 |
| 1 in 4 at 1.2, growth 1-3%, rung 3 capital x0.5 | 100.00 / 100.00 / 134.31 | 726 | -4.08 to 24.08 | 175 / 175 | none |
| 1 in 4 at 1.2, growth 1-3%, rung 4 capital x0.5 | 100.00 / 124.34 / 128.62 | 680 | -24.50 to 27.34 | 175 / 175 | none |
| 1 in 4 at 1.2, growth 1-3%, menus as shipped | 100.00 / 231.23 / 169.86 | 726 | -33.05 to 37.21 | not recorded | E4 |
| 1 in 4 at 1.2, growth 3% flat, rung 3 capital x0.5 | 100.00 / 100.00 / 168.99 | 726 | -34.24 to 27.85 | 175 / 175 | none |
| 1 in 4 at 1.2, growth 3% flat, rung 4 capital x0.5 | 100.00 / 130.54 / 167.52 | 646 | -35.37 to 47.48 | not recorded | E6 |
| 1 in 4 at 1.2, growth 3% flat, menus as shipped | 100.00 / 233.74 / 181.84 | 703 | -39.90 to 47.16 | not recorded | E4,E6 |
| 1 in 4 at 1.2, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 213.59 | 726 | -47.96 to 37.98 | not recorded | E6 |
| 1 in 4 at 1.2, growth 2-6%, rung 4 capital x0.5 | 100.00 / 139.85 / 221.34 | 528 | -34.44 to 53.96 | not recorded | E1b,E6 |
| 1 in 4 at 1.2, growth 2-6%, menus as shipped | 100.00 / 237.56 / 254.95 | 558 | -40.19 to 57.40 | not recorded | E6 |
| 1 in 5 at 1.25, growth 1-3%, rung 3 capital x0.5 | 100.00 / 100.00 / 230.79 | 726 | -43.67 to 27.83 | not recorded | E6 |
| 1 in 5 at 1.25, growth 1-3%, rung 4 capital x0.5 | 100.00 / 129.96 / 128.27 | 726 | -31.77 to 29.44 | 172 / 172 | none |
| 1 in 5 at 1.25, growth 1-3%, menus as shipped | 100.00 / 234.08 / 236.07 | 726 | -40.87 to 40.36 | not recorded | E6 |
| 1 in 5 at 1.25, growth 3% flat, rung 3 capital x0.5 | 100.00 / 136.63 / 237.20 | 726 | -43.74 to 33.53 | not recorded | E6 |
| 1 in 5 at 1.25, growth 3% flat, rung 4 capital x0.5 | 100.00 / 135.65 / 162.18 | 678 | -42.69 to 36.03 | not recorded | E6 |
| 1 in 5 at 1.25, growth 3% flat, menus as shipped | 100.00 / 236.00 / 248.04 | 726 | -54.33 to 40.55 | not recorded | E6 |
| 1 in 5 at 1.25, growth 2-6%, rung 3 capital x0.5 | 100.00 / 134.17 / 247.51 | 726 | -50.75 to 34.52 | not recorded | E6 |
| 1 in 5 at 1.25, growth 2-6%, rung 4 capital x0.5 | 100.00 / 142.09 / 181.18 | 576 | -43.48 to 52.49 | not recorded | E6 |
| 1 in 5 at 1.25, growth 2-6%, menus as shipped | 100.00 / 239.69 / 251.20 | 597 | -51.82 to 58.30 | not recorded | E6 |
| 1 in 5 at 1.2, growth 1-3%, rung 3 capital x0.5 | 100.00 / 100.00 / 134.25 | 726 | -13.82 to 22.30 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 1-3%, rung 4 capital x0.5 | 100.00 / 123.29 / 126.32 | 692 | -24.88 to 24.49 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 1-3%, menus as shipped | 100.00 / 232.26 / 232.77 | 726 | -32.48 to 36.01 | not recorded | E4 |
| 1 in 5 at 1.2, growth 3% flat, rung 3 capital x0.5 | 100.00 / 100.00 / 235.27 | 726 | -38.02 to 30.22 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 3% flat, rung 4 capital x0.5 | 100.00 / 130.78 / 163.07 | 664 | -33.83 to 34.93 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 3% flat, menus as shipped | 100.00 / 234.36 / 247.91 | 726 | -40.74 to 38.42 | not recorded | E6 |
| 1 in 5 at 1.2, growth 2-6%, rung 3 capital x0.5 | 100.00 / 136.62 / 246.63 | 726 | -40.04 to 32.56 | not recorded | E6 |
| 1 in 5 at 1.2, growth 2-6%, rung 4 capital x0.5 | 100.00 / 138.77 / 183.17 | 556 | -34.57 to 50.32 | not recorded | E6 |
| 1 in 5 at 1.2, growth 2-6%, menus as shipped | 100.00 / 236.84 / 251.25 | 561 | -40.67 to 54.11 | not recorded | E6 |

### b3: one in ten, growth x rung 4

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| 1 in 10 at 1.25, growth 1-3%, rung 3 capital x0.75 | 102.77 / 231.78 / 231.94 | 726 | -43.89 to 33.26 | not recorded | E4,E6 |
| 1 in 10 at 1.25, growth 1-3%, rung 4 capital x0.5 | 103.45 / 116.86 / 127.61 | 692 | -30.14 to 22.48 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 1-3%, rung 4 capital x0.6 | 110.18 / 140.92 / 147.11 | 699 | -30.69 to 23.48 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 1-3%, rung 4 capital x0.7 | 112.31 / 164.56 / 166.37 | 726 | -29.16 to 28.83 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-4%, rung 3 capital x0.75 | 102.77 / 233.89 / 236.67 | 726 | -46.48 to 33.32 | not recorded | E6 |
| 1 in 10 at 1.25, growth 2-4%, rung 4 capital x0.5 | 103.45 / 123.47 / 143.76 | 610 | -30.27 to 29.28 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-4%, rung 4 capital x0.6 | 110.18 / 146.21 / 150.08 | 662 | -30.66 to 29.32 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-4%, rung 4 capital x0.7 | 112.31 / 169.14 / 172.34 | 719 | -31.07 to 29.39 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 3% flat, rung 3 capital x0.75 | 102.77 / 233.91 / 235.92 | 726 | -47.47 to 31.44 | not recorded | E6 |
| 1 in 10 at 1.25, growth 3% flat, rung 4 capital x0.5 | 103.45 / 123.45 / 144.92 | 613 | -31.04 to 29.52 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 3% flat, rung 4 capital x0.6 | 110.18 / 146.18 / 149.58 | 668 | -30.40 to 28.10 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 3% flat, rung 4 capital x0.7 | 112.31 / 169.21 / 171.55 | 719 | -30.43 to 28.99 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-6%, rung 3 capital x0.75 | 102.77 / 235.52 / 249.79 | 601 | -51.23 to 44.80 | not recorded | Hard,E6 |
| 1 in 10 at 1.25, growth 2-6%, rung 4 capital x0.5 | 103.45 / 129.35 / 183.93 | 543 | -51.64 to 45.84 | not recorded | E6 |
| 1 in 10 at 1.25, growth 2-6%, rung 4 capital x0.6 | 110.18 / 150.97 / 193.54 | 557 | -51.73 to 47.96 | not recorded | E6 |
| 1 in 10 at 1.25, growth 2-6%, rung 4 capital x0.7 | 112.31 / 172.14 / 201.81 | 619 | -42.93 to 46.81 | not recorded | E6 |
| 1 in 10 at 1.2, growth 1-3%, rung 3 capital x0.75 | 100.00 / 203.76 / 231.53 | 726 | -32.94 to 33.90 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 1-3%, rung 4 capital x0.5 | 100.00 / 114.89 / 127.34 | 676 | -23.61 to 21.74 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 1-3%, rung 4 capital x0.6 | 100.00 / 138.72 / 147.38 | 669 | -24.86 to 22.69 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 1-3%, rung 4 capital x0.7 | 100.00 / 162.28 / 164.22 | 726 | -22.76 to 27.02 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 2-4%, rung 3 capital x0.75 | 100.00 / 233.03 / 236.11 | 726 | -35.96 to 32.28 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 2-4%, rung 4 capital x0.5 | 100.00 / 122.36 / 145.37 | 590 | -24.22 to 28.48 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 2-4%, rung 4 capital x0.6 | 100.00 / 143.75 / 149.99 | 647 | -23.43 to 33.75 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 2-4%, rung 4 capital x0.7 | 100.00 / 166.78 / 171.04 | 709 | -22.98 to 28.99 | not recorded | Hard |
| 1 in 10 at 1.2, growth 3% flat, rung 3 capital x0.75 | 100.00 / 233.23 / 235.87 | 726 | -36.50 to 30.41 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 3% flat, rung 4 capital x0.5 | 100.00 / 122.77 / 145.86 | 605 | -24.42 to 29.04 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 3% flat, rung 4 capital x0.6 | 100.00 / 144.46 / 149.41 | 641 | -23.44 to 35.57 | 0 / 0 | none |
| 1 in 10 at 1.2, growth 3% flat, rung 4 capital x0.7 | 100.00 / 167.20 / 171.38 | 710 | -22.69 to 28.11 | not recorded | Hard |
| 1 in 10 at 1.2, growth 2-6%, rung 3 capital x0.75 | 100.00 / 234.68 / 250.85 | 558 | -40.77 to 46.64 | not recorded | E6 |
| 1 in 10 at 1.2, growth 2-6%, rung 4 capital x0.5 | 100.00 / 125.02 / 184.95 | 517 | -39.04 to 44.77 | not recorded | E1b,E6 |
| 1 in 10 at 1.2, growth 2-6%, rung 4 capital x0.6 | 100.00 / 147.41 / 193.48 | 539 | -38.82 to 45.78 | not recorded | E6 |
| 1 in 10 at 1.2, growth 2-6%, rung 4 capital x0.7 | 100.00 / 170.60 / 203.20 | 602 | -34.06 to 45.89 | not recorded | Hard,E6 |
| 1 in 10 at 1.35, growth 1-3%, rung 3 capital x0.75 | 102.79 / 233.79 / 234.20 | 726 | -67.17 to 34.73 | not recorded | E4,E6 |
| 1 in 10 at 1.35, growth 1-3%, rung 4 capital x0.5 | 103.44 / 123.27 / 128.30 | 690 | -42.90 to 24.03 | not recorded | E6 |
| 1 in 10 at 1.35, growth 1-3%, rung 4 capital x0.6 | 109.78 / 146.00 / 147.71 | 726 | -41.66 to 28.34 | not recorded | E6 |
| 1 in 10 at 1.35, growth 1-3%, rung 4 capital x0.7 | 111.77 / 170.08 / 168.02 | 726 | -43.83 to 32.58 | not recorded | E4,E6 |
| 1 in 10 at 1.35, growth 2-4%, rung 3 capital x0.75 | 102.79 / 235.16 / 239.88 | 726 | -66.47 to 35.53 | not recorded | E6 |
| 1 in 10 at 1.35, growth 2-4%, rung 4 capital x0.5 | 103.44 / 126.35 / 144.91 | 628 | -44.66 to 25.81 | not recorded | E6 |
| 1 in 10 at 1.35, growth 2-4%, rung 4 capital x0.6 | 109.78 / 150.30 / 151.51 | 685 | -45.31 to 30.53 | not recorded | E6 |
| 1 in 10 at 1.35, growth 2-4%, rung 4 capital x0.7 | 111.77 / 173.12 / 173.34 | 724 | -45.44 to 34.51 | not recorded | E4,E6 |
| 1 in 10 at 1.35, growth 3% flat, rung 3 capital x0.75 | 102.79 / 235.27 / 249.35 | 726 | -74.68 to 35.50 | not recorded | E6 |
| 1 in 10 at 1.35, growth 3% flat, rung 4 capital x0.5 | 103.44 / 127.22 / 132.37 | 688 | -43.02 to 28.38 | not recorded | E3,E6 |
| 1 in 10 at 1.35, growth 3% flat, rung 4 capital x0.6 | 109.78 / 150.17 / 150.08 | 683 | -43.82 to 36.05 | not recorded | E6 |
| 1 in 10 at 1.35, growth 3% flat, rung 4 capital x0.7 | 111.77 / 172.75 / 198.43 | 722 | -75.61 to 38.10 | not recorded | E3,E6 |
| 1 in 10 at 1.35, growth 2-6%, rung 3 capital x0.75 | 102.79 / 237.13 / 250.77 | 648 | -74.75 to 41.62 | not recorded | E6 |
| 1 in 10 at 1.35, growth 2-6%, rung 4 capital x0.5 | 103.44 / 137.67 / 179.02 | 599 | -57.07 to 46.67 | not recorded | E6 |
| 1 in 10 at 1.35, growth 2-6%, rung 4 capital x0.6 | 109.78 / 154.94 / 183.69 | 644 | -71.04 to 49.45 | not recorded | E6 |
| 1 in 10 at 1.35, growth 2-6%, rung 4 capital x0.7 | 111.77 / 175.16 / 201.12 | 662 | -61.14 to 46.74 | not recorded | E6 |
| 1 in 10 at 1.3, growth 1-3%, rung 3 capital x0.75 | 103.12 / 233.08 / 233.06 | 726 | -56.02 to 31.81 | not recorded | E4,E6 |
| 1 in 10 at 1.3, growth 1-3%, rung 4 capital x0.5 | 103.79 / 122.22 / 127.98 | 681 | -36.83 to 23.25 | not recorded | E3 |
| 1 in 10 at 1.3, growth 1-3%, rung 4 capital x0.6 | 110.38 / 143.65 / 147.43 | 726 | -34.93 to 27.69 | 18 / 0 | none |
| 1 in 10 at 1.3, growth 1-3%, rung 4 capital x0.7 | 112.20 / 167.18 / 166.44 | 726 | -36.70 to 30.49 | not recorded | E4 |
| 1 in 10 at 1.3, growth 2-4%, rung 3 capital x0.75 | 103.12 / 234.61 / 238.28 | 726 | -56.92 to 34.45 | not recorded | E6 |
| 1 in 10 at 1.3, growth 2-4%, rung 4 capital x0.5 | 103.79 / 124.81 / 144.62 | 621 | -37.22 to 24.98 | 18 / 0 | none |
| 1 in 10 at 1.3, growth 2-4%, rung 4 capital x0.6 | 110.38 / 147.45 / 150.57 | 674 | -37.94 to 29.70 | 18 / 0 | none |
| 1 in 10 at 1.3, growth 2-4%, rung 4 capital x0.7 | 112.20 / 172.13 / 172.09 | 723 | -37.55 to 33.61 | not recorded | E4 |
| 1 in 10 at 1.3, growth 3% flat, rung 3 capital x0.75 | 103.12 / 234.48 / 239.12 | 726 | -56.68 to 32.60 | not recorded | E6 |
| 1 in 10 at 1.3, growth 3% flat, rung 4 capital x0.5 | 103.79 / 124.48 / 144.16 | 626 | -38.06 to 24.16 | 18 / 0 | none |
| 1 in 10 at 1.3, growth 3% flat, rung 4 capital x0.6 | 110.38 / 147.28 / 149.84 | 674 | -36.98 to 35.34 | 18 / 0 | none |
| 1 in 10 at 1.3, growth 3% flat, rung 4 capital x0.7 | 112.20 / 172.07 / 173.83 | 722 | -38.83 to 29.62 | 18 / 0 | none |
| 1 in 10 at 1.3, growth 2-6%, rung 3 capital x0.75 | 103.12 / 236.24 / 250.23 | 640 | -61.23 to 41.48 | not recorded | Hard,E6 |
| 1 in 10 at 1.3, growth 2-6%, rung 4 capital x0.5 | 103.79 / 133.72 / 178.92 | 589 | -48.61 to 45.77 | not recorded | E6 |
| 1 in 10 at 1.3, growth 2-6%, rung 4 capital x0.6 | 110.38 / 154.16 / 183.49 | 632 | -50.05 to 48.60 | not recorded | E6 |
| 1 in 10 at 1.3, growth 2-6%, rung 4 capital x0.7 | 112.20 / 174.29 / 200.81 | 648 | -51.42 to 46.85 | not recorded | Hard,E6 |

### b4: three named levers without allocation; neighbourhood of 1 in 10 at 1.25

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| 1 in 10 at 1.22, growth 1.5-4%, rung 4 = 2600/3200/3100 | 100.00 / 153.91 / 159.28 | 693 | -27.81 to 28.60 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 1.5-4%, rung 4 = 2800/3400/3300 | 100.00 / 165.09 / 168.99 | 726 | -26.43 to 29.03 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 1.5-4%, rung 4 = 3000/3700/3600 | 100.00 / 179.62 / 182.51 | 726 | -27.05 to 29.35 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 2-3.5%, rung 4 = 2600/3200/3100 | 100.00 / 154.04 / 159.27 | 694 | -27.86 to 28.06 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 2-3.5%, rung 4 = 2800/3400/3300 | 100.00 / 165.33 / 169.19 | 726 | -25.74 to 28.43 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 2-3.5%, rung 4 = 3000/3700/3600 | 100.00 / 179.76 / 183.00 | 726 | -27.35 to 28.67 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 2-4.5%, rung 4 = 2600/3200/3100 | 100.00 / 156.99 / 161.37 | 696 | -24.26 to 29.33 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 2-4.5%, rung 4 = 2800/3400/3300 | 100.00 / 167.08 / 171.69 | 704 | -26.34 to 32.58 | not recorded | Hard |
| 1 in 10 at 1.22, growth 2-4.5%, rung 4 = 3000/3700/3600 | 100.00 / 181.07 / 185.15 | 712 | -28.78 to 38.07 | not recorded | Hard |
| 1 in 10 at 1.22, growth 2-4%, rung 4 = 2600/3200/3100 | 100.00 / 154.73 / 159.87 | 663 | -27.90 to 29.04 | 0 / 0 | none |
| 1 in 10 at 1.22, growth 2-4%, rung 4 = 2800/3400/3300 | 100.00 / 166.13 / 170.18 | 717 | -25.99 to 28.36 | not recorded | Hard |
| 1 in 10 at 1.22, growth 2-4%, rung 4 = 3000/3700/3600 | 100.00 / 180.55 / 183.81 | 719 | -28.20 to 29.56 | not recorded | Hard |
| 1 in 10 at 1.25, growth 1.5-4%, rung 4 = 2600/3200/3100 | 112.31 / 154.88 / 159.48 | 705 | -31.99 to 29.46 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 1.5-4%, rung 4 = 2800/3400/3300 | 112.31 / 166.24 / 169.43 | 726 | -30.78 to 30.27 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 1.5-4%, rung 4 = 3000/3700/3600 | 112.31 / 180.62 / 183.31 | 726 | -31.86 to 30.34 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-3.5%, rung 4 = 2600/3200/3100 | 112.31 / 155.11 / 159.48 | 706 | -31.88 to 28.93 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-3.5%, rung 4 = 2800/3400/3300 | 112.31 / 166.78 / 169.83 | 726 | -30.45 to 29.82 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-3.5%, rung 4 = 3000/3700/3600 | 112.31 / 180.84 / 183.55 | 726 | -32.32 to 29.66 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-4.5%, rung 4 = 2600/3200/3100 | 112.31 / 158.21 / 162.13 | 708 | -29.41 to 29.45 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-4.5%, rung 4 = 2800/3400/3300 | 112.31 / 168.51 / 172.13 | 708 | -31.45 to 31.34 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-4.5%, rung 4 = 3000/3700/3600 | 112.31 / 181.88 / 186.20 | 712 | -34.01 to 32.01 | not recorded | Hard |
| 1 in 10 at 1.25, growth 2-4%, rung 4 = 2600/3200/3100 | 112.31 / 157.44 / 161.01 | 716 | -28.64 to 29.51 | 4 / 0 | none |
| 1 in 10 at 1.25, growth 2-4%, rung 4 = 2800/3400/3300 | 112.31 / 167.92 / 171.04 | 719 | -30.92 to 29.28 | not recorded | Hard |
| 1 in 10 at 1.25, growth 2-4%, rung 4 = 3000/3700/3600 | 112.31 / 181.38 / 185.24 | 713 | -33.93 to 31.16 | 4 / 0 | none |
| 1 in 10 at 1.28, growth 1.5-4%, rung 4 = 2600/3200/3100 | 112.27 / 158.70 / 159.55 | 726 | -31.69 to 29.59 | 14 / 0 | none |
| 1 in 10 at 1.28, growth 1.5-4%, rung 4 = 2800/3400/3300 | 112.27 / 169.18 / 169.15 | 726 | -33.96 to 30.56 | not recorded | E4 |
| 1 in 10 at 1.28, growth 1.5-4%, rung 4 = 3000/3700/3600 | 112.27 / 182.08 / 182.89 | 726 | -37.40 to 31.86 | not recorded | E4 |
| 1 in 10 at 1.28, growth 2-3.5%, rung 4 = 2600/3200/3100 | 112.27 / 158.63 / 159.75 | 726 | -31.54 to 29.12 | 14 / 0 | none |
| 1 in 10 at 1.28, growth 2-3.5%, rung 4 = 2800/3400/3300 | 112.27 / 169.05 / 169.36 | 726 | -33.79 to 30.07 | not recorded | E4 |
| 1 in 10 at 1.28, growth 2-3.5%, rung 4 = 3000/3700/3600 | 112.27 / 182.11 / 183.17 | 726 | -37.20 to 29.65 | 14 / 0 | none |
| 1 in 10 at 1.28, growth 2-4.5%, rung 4 = 2600/3200/3100 | 112.27 / 161.66 / 162.08 | 704 | -33.76 to 38.03 | 14 / 0 | none |
| 1 in 10 at 1.28, growth 2-4.5%, rung 4 = 2800/3400/3300 | 112.27 / 171.56 / 171.94 | 708 | -36.51 to 38.52 | 14 / 0 | none |
| 1 in 10 at 1.28, growth 2-4.5%, rung 4 = 3000/3700/3600 | 112.27 / 183.13 / 185.69 | 711 | -39.31 to 37.03 | 14 / 0 | none |
| 1 in 10 at 1.28, growth 2-4%, rung 4 = 2600/3200/3100 | 112.27 / 160.13 / 160.62 | 723 | -33.15 to 34.79 | not recorded | Hard |
| 1 in 10 at 1.28, growth 2-4%, rung 4 = 2800/3400/3300 | 112.27 / 170.38 / 170.23 | 724 | -35.31 to 35.14 | not recorded | Hard,E4 |
| 1 in 10 at 1.28, growth 2-4%, rung 4 = 3000/3700/3600 | 112.27 / 182.73 / 184.21 | 724 | -37.54 to 30.50 | 14 / 0 | none |
| allocation as shipped, growth 0-2%, rung 4 capital x0.5, offsets providers 6% | 120.31 / 140.53 / 141.16 | 726 | -54.09 to 30.76 | not recorded | E3,E6 |
| allocation as shipped, growth 0-2%, rung 4 capital x0.5, offsets providers 6%, rest 3% | 100.00 / 121.46 / 124.89 | 726 | -53.65 to 18.38 | not recorded | E3,E5b,E6 |
| allocation as shipped, growth 0-2%, rung 4 capital x0.5, offsets as shipped | 112.00 / 140.30 / 140.00 | 726 | -62.16 to 30.36 | not recorded | E6 |
| allocation as shipped, growth 0-2%, rung 4 capital x0.7, offsets providers 6% | 139.22 / 127.98 / 163.29 | 726 | -53.00 to 29.97 | not recorded | E2a,E3,E4,E6 |
| allocation as shipped, growth 0-2%, rung 4 capital x0.7, offsets providers 6%, rest 3% | 100.00 / 165.61 / 148.00 | 726 | -54.54 to 26.98 | not recorded | E3,E4,E5b,E6 |
| allocation as shipped, growth 0-2%, rung 4 capital x0.7, offsets as shipped | 126.12 / 127.46 / 161.81 | 726 | -60.01 to 32.34 | not recorded | E3,E4,E6 |
| allocation as shipped, growth 1-3%, rung 4 capital x0.5, offsets providers 6% | 120.31 / 143.72 / 122.90 | 726 | -51.93 to 35.92 | not recorded | E3,E4,E6 |
| allocation as shipped, growth 1-3%, rung 4 capital x0.5, offsets providers 6%, rest 3% | 100.00 / 124.10 / 126.46 | 726 | -53.88 to 19.80 | not recorded | E3,E5b,E6 |
| allocation as shipped, growth 1-3%, rung 4 capital x0.5, offsets as shipped | 112.00 / 143.23 / 123.00 | 726 | -58.20 to 35.58 | not recorded | E4,E6 |
| allocation as shipped, growth 1-3%, rung 4 capital x0.7, offsets providers 6% | 139.22 / 166.10 / 169.66 | 726 | -57.40 to 32.86 | not recorded | E2a,E3,E6 |
| allocation as shipped, growth 1-3%, rung 4 capital x0.7, offsets providers 6%, rest 3% | 100.00 / 169.33 / 167.89 | 726 | -57.75 to 29.27 | not recorded | E3,E4,E5b,E6 |
| allocation as shipped, growth 1-3%, rung 4 capital x0.7, offsets as shipped | 126.12 / 165.21 / 169.29 | 726 | -64.78 to 34.43 | not recorded | E6 |
| allocation as shipped, growth 2-4%, rung 4 capital x0.5, offsets providers 6% | 120.31 / 145.70 / 175.16 | 724 | -77.10 to 38.43 | not recorded | E3,E6 |
| allocation as shipped, growth 2-4%, rung 4 capital x0.5, offsets providers 6%, rest 3% | 100.00 / 133.79 / 160.11 | 708 | -96.96 to 32.39 | not recorded | E3,E5b,E6 |
| allocation as shipped, growth 2-4%, rung 4 capital x0.5, offsets as shipped | 112.00 / 145.59 / 174.51 | 726 | -84.65 to 40.33 | not recorded | E6 |
| allocation as shipped, growth 2-4%, rung 4 capital x0.7, offsets providers 6% | 139.22 / 169.66 / 199.91 | 726 | -101.09 to 35.76 | not recorded | E2a,E3,E6 |
| allocation as shipped, growth 2-4%, rung 4 capital x0.7, offsets providers 6%, rest 3% | 100.00 / 173.07 / 196.89 | 726 | -88.61 to 34.24 | not recorded | E3,E5b,E6 |
| allocation as shipped, growth 2-4%, rung 4 capital x0.7, offsets as shipped | 126.12 / 168.86 / 198.91 | 726 | -106.23 to 35.54 | not recorded | E3,E6 |

### b5: wider seller sets

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| 1 in 5 at 1.25, growth 1-3%, rung 4 capital x0.5 | 100.00 / 111.88 / 116.77 | 726 | -29.76 to 25.09 | 172 / 173 | none |
| 1 in 5 at 1.25, growth 1-3%, rung 4 capital x0.6 | 100.00 / 125.68 / 123.61 | 726 | -29.86 to 27.78 | 172 / 173 | none |
| 1 in 5 at 1.25, growth 1-3%, rung 4 capital x0.7 | 100.00 / 127.34 / 125.69 | 726 | -31.78 to 30.26 | 172 / 172 | none |
| 1 in 5 at 1.25, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 113.02 / 151.46 | 726 | -54.15 to 31.06 | 172 / 173 | Hard,E6 |
| 1 in 5 at 1.25, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 126.74 / 161.54 | 726 | -54.85 to 29.87 | 172 / 173 | E6 |
| 1 in 5 at 1.25, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 132.63 / 158.92 | 707 | -51.32 to 34.88 | 172 / 172 | E6 |
| 1 in 5 at 1.25, growth 2-4%, rung 4 capital x0.5 | 100.00 / 120.91 / 152.05 | 726 | -41.48 to 33.80 | 172 / 173 | Hard,E6 |
| 1 in 5 at 1.25, growth 2-4%, rung 4 capital x0.6 | 100.00 / 131.23 / 155.68 | 726 | -42.41 to 38.58 | 172 / 173 | E6 |
| 1 in 5 at 1.25, growth 2-4%, rung 4 capital x0.7 | 100.00 / 133.30 / 159.59 | 683 | -51.86 to 35.43 | 172 / 172 | E6 |
| 1 in 5 at 1.2, growth 1-3%, rung 4 capital x0.5 | 100.00 / 109.05 / 115.34 | 726 | -23.07 to 23.65 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 1-3%, rung 4 capital x0.6 | 100.00 / 122.72 / 118.92 | 726 | -23.12 to 26.16 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 1-3%, rung 4 capital x0.7 | 100.00 / 120.16 / 123.71 | 690 | -24.85 to 24.08 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 111.35 / 117.41 | 725 | -22.62 to 24.34 | 172 / 179 | Hard |
| 1 in 5 at 1.2, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 125.15 / 124.07 | 724 | -22.66 to 26.98 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 123.40 / 156.57 | 692 | -43.17 to 40.72 | 172 / 179 | E6 |
| 1 in 5 at 1.2, growth 2-4%, rung 4 capital x0.5 | 100.00 / 111.92 / 119.13 | 712 | -20.98 to 26.59 | 172 / 179 | Hard |
| 1 in 5 at 1.2, growth 2-4%, rung 4 capital x0.6 | 100.00 / 125.74 / 129.33 | 712 | -21.95 to 27.69 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 2-4%, rung 4 capital x0.7 | 100.00 / 127.23 / 158.56 | 663 | -33.71 to 38.57 | 172 / 179 | none |
| 1 in 5 at 1.35, growth 1-3%, rung 4 capital x0.5 | 109.81 / 288.66 / 100.00 | 719 | -29.88 to 44.01 | 179 / 170 | E2b,E3,E4,E6 |
| 1 in 5 at 1.35, growth 1-3%, rung 4 capital x0.6 | 169.16 / 293.52 / 100.00 | 726 | -21.81 to 50.46 | 170 / 172 | E2a,E2b,E4,E6 |
| 1 in 5 at 1.35, growth 1-3%, rung 4 capital x0.7 | 172.47 / 293.28 / 100.00 | 721 | -23.67 to 52.97 | 172 / 172 | E2a,E2b,E3,E4,E6 |
| 1 in 5 at 1.35, growth 2-3.5%, rung 4 capital x0.5 | 109.81 / 291.00 / 100.00 | 710 | -40.00 to 46.78 | 179 / 170 | E2b,E3,E4,E6 |
| 1 in 5 at 1.35, growth 2-3.5%, rung 4 capital x0.6 | 169.16 / 295.24 / 100.00 | 726 | -21.13 to 51.94 | 170 / 172 | Hard,E2a,E2b,E4,E6 |
| 1 in 5 at 1.35, growth 2-3.5%, rung 4 capital x0.7 | 172.47 / 295.72 / 100.00 | 725 | -22.63 to 54.67 | 172 / 172 | E2a,E2b,E3,E4,E6 |
| 1 in 5 at 1.35, growth 2-4%, rung 4 capital x0.5 | 109.81 / 291.38 / 100.00 | 715 | -39.49 to 47.37 | 179 / 170 | E2b,E3,E4,E6 |
| 1 in 5 at 1.35, growth 2-4%, rung 4 capital x0.6 | 169.16 / 295.58 / 100.00 | 712 | -23.34 to 54.76 | 170 / 172 | E2a,E2b,E3,E4,E6 |
| 1 in 5 at 1.35, growth 2-4%, rung 4 capital x0.7 | 172.47 / 295.23 / 100.00 | 724 | -27.35 to 55.79 | 172 / 172 | E2a,E2b,E3,E4,E6 |
| 1 in 5 at 1.3, growth 1-3%, rung 4 capital x0.5 | 101.38 / 120.88 / 117.13 | 726 | -37.35 to 32.84 | 171 / 175 | Hard |
| 1 in 5 at 1.3, growth 1-3%, rung 4 capital x0.6 | 104.94 / 131.25 / 122.08 | 726 | -33.97 to 35.20 | 170 / 172 | E4 |
| 1 in 5 at 1.3, growth 1-3%, rung 4 capital x0.7 | 111.22 / 141.63 / 124.46 | 726 | -32.93 to 38.10 | 170 / 171 | E4 |
| 1 in 5 at 1.3, growth 2-3.5%, rung 4 capital x0.5 | 101.38 / 122.61 / 150.92 | 726 | -47.07 to 35.27 | 171 / 175 | Hard,E6 |
| 1 in 5 at 1.3, growth 2-3.5%, rung 4 capital x0.6 | 104.94 / 132.62 / 154.48 | 726 | -45.37 to 37.60 | 170 / 172 | E6 |
| 1 in 5 at 1.3, growth 2-3.5%, rung 4 capital x0.7 | 111.22 / 143.28 / 156.84 | 726 | -44.75 to 38.74 | 170 / 171 | E6 |
| 1 in 5 at 1.3, growth 2-4%, rung 4 capital x0.5 | 101.38 / 123.66 / 150.94 | 726 | -46.68 to 37.07 | 171 / 175 | Hard,E6 |
| 1 in 5 at 1.3, growth 2-4%, rung 4 capital x0.6 | 104.94 / 133.80 / 154.46 | 726 | -44.92 to 40.88 | 170 / 172 | E6 |
| 1 in 5 at 1.3, growth 2-4%, rung 4 capital x0.7 | 111.22 / 144.46 / 165.20 | 726 | -44.71 to 42.04 | 170 / 171 | E6 |
| 1 in 6 at 1.25, growth 1-3%, rung 4 capital x0.5 | 100.00 / 108.71 / 115.29 | 726 | -29.06 to 25.65 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 1-3%, rung 4 capital x0.6 | 100.00 / 122.45 / 118.51 | 726 | -27.43 to 26.16 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 1-3%, rung 4 capital x0.7 | 100.00 / 118.69 / 124.42 | 685 | -30.65 to 24.94 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 110.63 / 116.96 | 726 | -27.75 to 24.36 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 124.16 / 119.34 | 726 | -28.31 to 26.82 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 122.30 / 144.69 | 632 | -31.80 to 26.36 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 2-4%, rung 4 capital x0.5 | 100.00 / 111.39 / 119.73 | 711 | -26.03 to 24.93 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 2-4%, rung 4 capital x0.6 | 100.00 / 124.96 / 129.75 | 701 | -27.31 to 27.71 | 184 / 183 | none |
| 1 in 6 at 1.25, growth 2-4%, rung 4 capital x0.7 | 100.00 / 126.26 / 146.71 | 619 | -30.14 to 27.38 | 184 / 183 | none |
| 1 in 6 at 1.2, growth 1-3%, rung 4 capital x0.5 | 100.00 / 105.98 / 113.32 | 726 | -21.21 to 24.16 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 1-3%, rung 4 capital x0.6 | 100.00 / 119.45 / 116.79 | 726 | -21.66 to 24.95 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 1-3%, rung 4 capital x0.7 | 100.00 / 111.15 / 124.54 | 676 | -23.77 to 23.64 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 107.97 / 117.82 | 719 | -20.24 to 23.22 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 121.81 / 123.45 | 717 | -21.27 to 25.78 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 118.97 / 143.66 | 620 | -23.70 to 25.19 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-4%, rung 4 capital x0.5 | 100.00 / 109.13 / 119.48 | 700 | -20.72 to 23.89 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-4%, rung 4 capital x0.6 | 100.00 / 122.77 / 129.99 | 698 | -21.96 to 26.52 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-4%, rung 4 capital x0.7 | 100.00 / 119.72 / 145.44 | 599 | -23.20 to 27.83 | 183 / 125 | none |
| 1 in 6 at 1.35, growth 1-3%, rung 4 capital x0.5 | 100.00 / 112.26 / 115.60 | 726 | -36.82 to 25.88 | 179 / 182 | none |
| 1 in 6 at 1.35, growth 1-3%, rung 4 capital x0.6 | 100.00 / 126.06 / 118.99 | 726 | -38.07 to 28.50 | 179 / 181 | none |
| 1 in 6 at 1.35, growth 1-3%, rung 4 capital x0.7 | 100.00 / 128.28 / 125.50 | 726 | -40.11 to 28.87 | 179 / 180 | E6 |
| 1 in 6 at 1.35, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 121.08 / 152.46 | 726 | -62.75 to 36.77 | 179 / 182 | E6 |
| 1 in 6 at 1.35, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 131.39 / 156.17 | 726 | -61.20 to 34.80 | 179 / 181 | E6 |
| 1 in 6 at 1.35, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 133.31 / 158.14 | 713 | -59.68 to 34.16 | 179 / 180 | E6 |
| 1 in 6 at 1.35, growth 2-4%, rung 4 capital x0.5 | 100.00 / 121.80 / 151.46 | 726 | -43.04 to 39.44 | 179 / 182 | E6 |
| 1 in 6 at 1.35, growth 2-4%, rung 4 capital x0.6 | 100.00 / 132.22 / 155.07 | 726 | -44.62 to 39.42 | 179 / 181 | E6 |
| 1 in 6 at 1.35, growth 2-4%, rung 4 capital x0.7 | 100.00 / 134.53 / 160.14 | 686 | -64.04 to 36.49 | 179 / 180 | E6 |
| 1 in 6 at 1.3, growth 1-3%, rung 4 capital x0.5 | 100.00 / 110.67 / 115.43 | 726 | -31.15 to 24.78 | 178 / 182 | none |
| 1 in 6 at 1.3, growth 1-3%, rung 4 capital x0.6 | 100.00 / 124.22 / 119.04 | 726 | -32.46 to 27.33 | 178 / 182 | none |
| 1 in 6 at 1.3, growth 1-3%, rung 4 capital x0.7 | 100.00 / 121.99 / 123.40 | 698 | -36.93 to 25.79 | 178 / 181 | none |
| 1 in 6 at 1.3, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 112.20 / 117.76 | 726 | -32.15 to 25.46 | 178 / 182 | none |
| 1 in 6 at 1.3, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 125.81 / 124.58 | 726 | -34.96 to 28.17 | 178 / 182 | none |
| 1 in 6 at 1.3, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 128.28 / 157.03 | 695 | -58.94 to 32.25 | 178 / 181 | E6 |
| 1 in 6 at 1.3, growth 2-4%, rung 4 capital x0.5 | 100.00 / 112.63 / 119.73 | 719 | -31.37 to 26.07 | 178 / 182 | none |
| 1 in 6 at 1.3, growth 2-4%, rung 4 capital x0.6 | 100.00 / 126.20 / 129.84 | 719 | -33.07 to 28.92 | 178 / 182 | none |
| 1 in 6 at 1.3, growth 2-4%, rung 4 capital x0.7 | 100.00 / 132.07 / 160.49 | 671 | -53.79 to 35.20 | 178 / 181 | E6 |
| 1 in 8 at 1.25, growth 1-3%, rung 4 capital x0.5 | 100.00 / 106.59 / 113.63 | 726 | -28.04 to 22.06 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 1-3%, rung 4 capital x0.6 | 100.00 / 120.11 / 116.95 | 726 | -27.94 to 24.48 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 1-3%, rung 4 capital x0.7 | 100.00 / 111.49 / 123.34 | 681 | -29.30 to 22.99 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 108.07 / 118.69 | 726 | -26.47 to 22.75 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 121.65 / 123.31 | 726 | -29.54 to 25.24 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 118.88 / 142.61 | 629 | -31.05 to 24.85 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 2-4%, rung 4 capital x0.5 | 100.00 / 108.98 / 120.13 | 704 | -30.38 to 23.29 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 2-4%, rung 4 capital x0.6 | 100.00 / 122.56 / 130.40 | 707 | -30.30 to 25.99 | 115 / 21 | none |
| 1 in 8 at 1.25, growth 2-4%, rung 4 capital x0.7 | 100.00 / 119.71 / 144.58 | 611 | -31.23 to 25.16 | 115 / 21 | none |
| 1 in 8 at 1.2, growth 1-3%, rung 4 capital x0.5 | 100.00 / 103.71 / 106.41 | 726 | -17.78 to 21.73 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 1-3%, rung 4 capital x0.6 | 100.00 / 110.56 / 113.56 | 726 | -20.55 to 24.34 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 1-3%, rung 4 capital x0.7 | 100.00 / 105.83 / 125.60 | 666 | -22.99 to 22.05 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 106.73 / 118.12 | 713 | -22.16 to 22.01 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 120.11 / 127.83 | 710 | -23.02 to 24.58 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 117.39 / 142.99 | 614 | -24.23 to 23.73 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 2-4%, rung 4 capital x0.5 | 100.00 / 107.55 / 120.25 | 684 | -21.39 to 22.56 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 2-4%, rung 4 capital x0.6 | 100.00 / 120.93 / 130.79 | 694 | -21.50 to 25.20 | 21 / 21 | none |
| 1 in 8 at 1.2, growth 2-4%, rung 4 capital x0.7 | 100.00 / 118.11 / 145.03 | 590 | -24.59 to 26.41 | 21 / 21 | none |
| 1 in 8 at 1.35, growth 1-3%, rung 4 capital x0.5 | 100.00 / 109.49 / 114.90 | 726 | -41.53 to 23.58 | 180 / 181 | E6 |
| 1 in 8 at 1.35, growth 1-3%, rung 4 capital x0.6 | 100.00 / 122.95 / 118.15 | 726 | -41.76 to 27.35 | 180 / 181 | E6 |
| 1 in 8 at 1.35, growth 1-3%, rung 4 capital x0.7 | 100.00 / 119.92 / 124.81 | 707 | -43.82 to 24.68 | 180 / 181 | E6 |
| 1 in 8 at 1.35, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 111.50 / 117.83 | 726 | -39.16 to 25.19 | 180 / 181 | none |
| 1 in 8 at 1.35, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 125.09 / 124.35 | 726 | -42.23 to 27.72 | 180 / 181 | E6 |
| 1 in 8 at 1.35, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 123.39 / 143.06 | 634 | -45.79 to 26.32 | 180 / 181 | E6 |
| 1 in 8 at 1.35, growth 2-4%, rung 4 capital x0.5 | 100.00 / 112.18 / 120.89 | 722 | -39.53 to 24.94 | 180 / 181 | none |
| 1 in 8 at 1.35, growth 2-4%, rung 4 capital x0.6 | 100.00 / 125.61 / 130.92 | 720 | -39.09 to 27.66 | 180 / 181 | none |
| 1 in 8 at 1.35, growth 2-4%, rung 4 capital x0.7 | 100.00 / 127.22 / 175.95 | 613 | -80.22 to 31.88 | 180 / 181 | E6 |
| 1 in 8 at 1.3, growth 1-3%, rung 4 capital x0.5 | 100.00 / 108.10 / 114.10 | 726 | -34.81 to 22.81 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 1-3%, rung 4 capital x0.6 | 100.00 / 121.88 / 117.48 | 726 | -34.03 to 25.28 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 1-3%, rung 4 capital x0.7 | 100.00 / 118.73 / 123.89 | 697 | -36.22 to 23.78 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 2-3.5%, rung 4 capital x0.5 | 100.00 / 109.87 / 118.83 | 726 | -32.99 to 23.53 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 123.18 / 123.99 | 726 | -33.05 to 26.06 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 120.65 / 143.25 | 630 | -38.52 to 25.51 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 2-4%, rung 4 capital x0.5 | 100.00 / 110.51 / 120.19 | 714 | -32.55 to 24.06 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 2-4%, rung 4 capital x0.6 | 100.00 / 124.09 / 130.47 | 715 | -37.29 to 26.81 | 181 / 184 | none |
| 1 in 8 at 1.3, growth 2-4%, rung 4 capital x0.7 | 100.00 / 121.39 / 145.50 | 615 | -38.94 to 26.11 | 181 / 184 | none |

### b6: two tiers

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| tiers 1.25 + 1.05, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 123.04 / 129.51 | 726 | -28.97 to 25.73 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 119.53 / 140.94 | 626 | -29.56 to 24.67 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-4%, rung 4 capital x0.6 | 100.00 / 123.47 / 130.49 | 711 | -28.90 to 26.28 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-4%, rung 4 capital x0.7 | 100.00 / 120.32 / 142.71 | 608 | -30.99 to 25.28 | 165 / 0 | none |
| tiers 1.25 + 1.15, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 125.16 / 124.13 | 726 | -28.71 to 26.98 | 174 / 177 | none |
| tiers 1.25 + 1.15, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 123.61 / 156.61 | 687 | -54.87 to 42.01 | 174 / 177 | E6 |
| tiers 1.25 + 1.15, growth 2-4%, rung 4 capital x0.6 | 100.00 / 125.90 / 129.24 | 712 | -27.70 to 27.69 | 174 / 177 | none |
| tiers 1.25 + 1.15, growth 2-4%, rung 4 capital x0.7 | 100.00 / 127.55 / 158.82 | 663 | -42.24 to 43.68 | 174 / 177 | E6 |
| tiers 1.25 + 1.1, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 123.35 / 128.98 | 726 | -28.92 to 26.38 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 120.74 / 142.32 | 626 | -31.47 to 25.48 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-4%, rung 4 capital x0.6 | 100.00 / 124.00 / 129.89 | 706 | -28.09 to 26.94 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-4%, rung 4 capital x0.7 | 100.00 / 121.97 / 145.67 | 603 | -30.68 to 33.31 | 161 / 166 | none |
| tiers 1.3 + 1.05, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 124.49 / 130.37 | 726 | -32.26 to 26.47 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 121.29 / 141.09 | 635 | -37.01 to 25.44 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 2-4%, rung 4 capital x0.6 | 100.00 / 125.35 / 130.86 | 718 | -35.60 to 27.04 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 2-4%, rung 4 capital x0.7 | 100.00 / 122.79 / 145.02 | 616 | -37.74 to 26.23 | 166 / 165 | none |
| tiers 1.3 + 1.15, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 126.29 / 129.30 | 723 | -33.90 to 27.92 | 172 / 178 | none |
| tiers 1.3 + 1.15, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 128.35 / 157.47 | 702 | -62.02 to 33.12 | 172 / 174 | E6 |
| tiers 1.3 + 1.15, growth 2-4%, rung 4 capital x0.6 | 100.00 / 126.64 / 129.54 | 719 | -34.16 to 32.91 | 172 / 178 | none |
| tiers 1.3 + 1.15, growth 2-4%, rung 4 capital x0.7 | 100.00 / 132.22 / 158.99 | 675 | -52.85 to 34.29 | 172 / 174 | E6 |
| tiers 1.3 + 1.1, growth 2-3.5%, rung 4 capital x0.6 | 100.00 / 125.16 / 129.44 | 726 | -35.48 to 27.15 | 158 / 162 | none |
| tiers 1.3 + 1.1, growth 2-3.5%, rung 4 capital x0.7 | 100.00 / 123.49 / 156.96 | 692 | -65.03 to 32.16 | 158 / 162 | E6 |
| tiers 1.3 + 1.1, growth 2-4%, rung 4 capital x0.6 | 100.00 / 125.81 / 130.19 | 714 | -33.87 to 27.72 | 158 / 162 | none |
| tiers 1.3 + 1.1, growth 2-4%, rung 4 capital x0.7 | 100.00 / 127.25 / 159.70 | 667 | -65.66 to 34.95 | 158 / 162 | E6 |

### b7: two tiers, rounded rung 4 (shipped point and neighbours)

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| tiers 1.2 + 1.05, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 157.61 / 161.98 | 726 | -20.81 to 28.83 | 0 / 0 | none |
| tiers 1.2 + 1.05, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 140.28 / 145.62 | 702 | -23.68 to 27.12 | 0 / 0 | none |
| tiers 1.2 + 1.05, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 152.03 / 156.52 | 710 | -23.81 to 27.59 | 0 / 0 | none |
| tiers 1.2 + 1.05, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 158.91 / 163.02 | 726 | -21.91 to 29.02 | 0 / 0 | none |
| tiers 1.2 + 1.05, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 141.46 / 146.74 | 667 | -23.58 to 28.39 | 0 / 0 | none |
| tiers 1.2 + 1.05, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 152.92 / 157.34 | 680 | -24.47 to 29.00 | 0 / 0 | none |
| tiers 1.2 + 1.05, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 159.63 / 164.33 | 715 | -22.13 to 28.68 | 0 / 0 | Hard |
| tiers 1.2 + 1.05, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 142.17 / 149.99 | 648 | -23.61 to 32.85 | 0 / 0 | none |
| tiers 1.2 + 1.05, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 153.93 / 160.12 | 658 | -24.60 to 29.83 | 0 / 0 | none |
| tiers 1.2 + 1.15, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 159.99 / 162.50 | 726 | -20.61 to 30.93 | 177 / 183 | none |
| tiers 1.2 + 1.15, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 142.70 / 145.12 | 718 | -24.79 to 30.79 | 177 / 183 | none |
| tiers 1.2 + 1.15, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 154.40 / 156.22 | 718 | -25.33 to 28.77 | 177 / 183 | none |
| tiers 1.2 + 1.15, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 161.00 / 163.92 | 721 | -22.38 to 33.51 | 177 / 183 | none |
| tiers 1.2 + 1.15, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 143.34 / 145.55 | 682 | -24.59 to 36.93 | 177 / 183 | none |
| tiers 1.2 + 1.15, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 155.77 / 157.48 | 721 | -21.27 to 32.94 | 177 / 183 | none |
| tiers 1.2 + 1.15, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 162.89 / 191.79 | 716 | -37.20 to 39.37 | 177 / 183 | none |
| tiers 1.2 + 1.15, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 146.60 / 179.96 | 653 | -34.81 to 43.48 | 177 / 183 | E6 |
| tiers 1.2 + 1.15, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 156.96 / 188.01 | 711 | -39.54 to 38.06 | 177 / 183 | none |
| tiers 1.2 + 1.1, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 157.45 / 161.44 | 726 | -21.09 to 29.69 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 140.12 / 144.66 | 712 | -23.83 to 27.09 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 151.89 / 156.07 | 708 | -24.51 to 28.00 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 158.55 / 163.21 | 726 | -22.48 to 29.97 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 141.17 / 145.77 | 680 | -24.24 to 28.97 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 152.71 / 157.02 | 678 | -24.51 to 29.48 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 159.78 / 164.02 | 726 | -22.57 to 29.40 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 142.27 / 151.37 | 650 | -24.40 to 36.79 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 154.06 / 160.49 | 652 | -24.90 to 30.29 | 166 / 0 | none |
| tiers 1.25 + 1.05, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 159.49 / 162.82 | 726 | -27.97 to 29.81 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 142.10 / 146.07 | 708 | -28.81 to 27.91 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 153.74 / 157.15 | 715 | -31.38 to 28.40 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 160.23 / 164.21 | 726 | -29.44 to 30.04 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 142.70 / 147.22 | 690 | -29.81 to 28.98 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 154.51 / 157.98 | 697 | -31.75 to 28.78 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 161.12 / 165.53 | 721 | -30.26 to 29.54 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 143.61 / 148.78 | 668 | -31.16 to 29.91 | 165 / 0 | none |
| tiers 1.25 + 1.05, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 156.10 / 159.06 | 725 | -28.39 to 28.90 | 165 / 0 | Hard |
| tiers 1.25 + 1.15, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 162.73 / 164.15 | 726 | -28.05 to 31.74 | 174 / 177 | none |
| tiers 1.25 + 1.15, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 146.50 / 145.71 | 726 | -31.75 to 28.71 | 174 / 177 | none |
| tiers 1.25 + 1.15, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 156.92 / 157.83 | 726 | -26.87 to 31.00 | 174 / 177 | none |
| tiers 1.25 + 1.15, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 163.44 / 191.65 | 725 | -47.19 to 37.76 | 174 / 177 | E6 |
| tiers 1.25 + 1.15, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 147.46 / 147.97 | 700 | -30.77 to 36.01 | 174 / 177 | none |
| tiers 1.25 + 1.15, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 157.41 / 187.65 | 725 | -47.16 to 36.57 | 174 / 177 | E6 |
| tiers 1.25 + 1.15, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 164.87 / 192.79 | 710 | -51.92 to 39.63 | 174 / 177 | E6 |
| tiers 1.25 + 1.15, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 148.67 / 178.45 | 656 | -55.31 to 41.17 | 174 / 177 | E6 |
| tiers 1.25 + 1.15, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 158.04 / 188.35 | 718 | -41.85 to 38.63 | 174 / 177 | E6 |
| tiers 1.25 + 1.1, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 159.84 / 162.92 | 726 | -27.81 to 30.69 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 142.47 / 145.88 | 714 | -29.71 to 28.22 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 1.5-3.5%, rung 4 = 2500/3200/2900 **(shipped)** | 100.00 / 154.17 / 157.22 | 717 | -31.32 to 28.82 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 160.99 / 164.30 | 726 | -29.24 to 29.58 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 143.33 / 146.82 | 684 | -31.33 to 30.09 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 155.69 / 157.71 | 726 | -27.61 to 30.23 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 162.69 / 191.47 | 726 | -44.31 to 36.56 | 161 / 166 | E6 |
| tiers 1.25 + 1.1, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 146.47 / 179.30 | 657 | -54.69 to 40.66 | 161 / 166 | E6 |
| tiers 1.25 + 1.1, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 156.90 / 187.49 | 725 | -41.12 to 35.08 | 161 / 166 | E6 |
| tiers 1.3 + 1.05, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 161.33 / 164.21 | 726 | -36.41 to 30.79 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 143.66 / 146.85 | 708 | -34.91 to 28.73 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 156.04 / 157.83 | 726 | -34.14 to 30.11 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 162.36 / 165.41 | 726 | -37.82 to 31.02 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 144.70 / 147.87 | 694 | -38.00 to 29.72 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 156.81 / 159.09 | 726 | -35.62 to 30.34 | 166 / 165 | none |
| tiers 1.3 + 1.05, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 163.20 / 192.97 | 726 | -62.69 to 34.28 | 166 / 165 | E6 |
| tiers 1.3 + 1.05, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 146.93 / 179.96 | 666 | -65.73 to 34.14 | 166 / 165 | E6 |
| tiers 1.3 + 1.05, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 157.35 / 188.86 | 726 | -64.61 to 35.05 | 166 / 165 | E6 |
| tiers 1.3 + 1.15, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 164.29 / 191.18 | 726 | -48.47 to 38.40 | 172 / 179 | E6 |
| tiers 1.3 + 1.15, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 148.39 / 176.04 | 724 | -67.22 to 35.61 | 172 / 174 | E6 |
| tiers 1.3 + 1.15, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 157.83 / 187.21 | 726 | -47.96 to 38.02 | 172 / 179 | E6 |
| tiers 1.3 + 1.15, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 165.51 / 192.30 | 716 | -64.93 to 42.16 | 172 / 179 | E6 |
| tiers 1.3 + 1.15, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 149.33 / 177.18 | 693 | -62.42 to 33.82 | 172 / 174 | E6 |
| tiers 1.3 + 1.15, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 158.40 / 188.61 | 723 | -66.30 to 37.73 | 172 / 179 | E6 |
| tiers 1.3 + 1.15, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 166.31 / 193.29 | 718 | -51.57 to 42.02 | 172 / 179 | E6 |
| tiers 1.3 + 1.15, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 150.08 / 178.57 | 662 | -58.48 to 44.96 | 172 / 174 | E6 |
| tiers 1.3 + 1.15, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 159.10 / 189.19 | 714 | -50.63 to 39.75 | 172 / 179 | E6 |
| tiers 1.3 + 1.1, growth 1.5-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 162.54 / 164.29 | 726 | -36.29 to 31.93 | 158 / 162 | none |
| tiers 1.3 + 1.1, growth 1.5-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 146.31 / 146.21 | 717 | -38.38 to 28.70 | 158 / 162 | none |
| tiers 1.3 + 1.1, growth 1.5-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 156.78 / 157.89 | 726 | -34.43 to 31.00 | 158 / 162 | none |
| tiers 1.3 + 1.1, growth 2-3.5%, rung 4 = 2700/3300/3100 | 100.00 / 163.38 / 191.67 | 726 | -50.62 to 35.95 | 158 / 162 | E6 |
| tiers 1.3 + 1.1, growth 2-3.5%, rung 4 = 2400/2900/2850 | 100.00 / 147.41 / 176.76 | 687 | -61.11 to 32.92 | 158 / 162 | E6 |
| tiers 1.3 + 1.1, growth 2-3.5%, rung 4 = 2500/3200/2900 | 100.00 / 157.35 / 187.59 | 726 | -49.97 to 35.38 | 158 / 162 | E6 |
| tiers 1.3 + 1.1, growth 2-4%, rung 4 = 2700/3300/3100 | 100.00 / 164.37 / 192.67 | 726 | -55.33 to 35.43 | 158 / 162 | Hard,E6 |
| tiers 1.3 + 1.1, growth 2-4%, rung 4 = 2400/2900/2850 | 100.00 / 148.34 / 180.83 | 674 | -63.99 to 33.98 | 158 / 162 | E6 |
| tiers 1.3 + 1.1, growth 2-4%, rung 4 = 2500/3200/2900 | 100.00 / 157.91 / 188.64 | 717 | -54.83 to 35.12 | 158 / 162 | E6 |

### b8: growth held at the deck's 2-6%

| Setting | Auction y1 / y2 / y3 | Compliant of 726 | MCC range | Y1 exchange fills Normal / Hard | Envelopes broken |
|---|---|---|---|---|---|
| 1 in 10 at 1.25, growth 2-6%, rung 3 capital x0.5 | 136.99 / 100.00 / 237.83 | 726 | -49.74 to 32.32 | 4 / 0 | E2a,E4,E6 |
| 1 in 10 at 1.25, growth 2-6%, rung 3 capital x0.6 | 136.99 / 100.00 / 237.83 | 726 | -48.68 to 33.34 | 4 / 0 | E2a,E4,E6 |
| 1 in 10 at 1.25, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 116.92 / 100.00 / 172.82 | 726 | -32.30 to 28.40 | 4 / 0 | E4 |
| 1 in 10 at 1.25, growth 2-6%, rung 3 capital x0.7 | 100.84 / 235.52 / 249.79 | 601 | -51.51 to 44.41 | 4 / 0 | E6 |
| 1 in 10 at 1.25, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.84 / 151.59 / 183.74 | 620 | -43.57 to 42.74 | 4 / 0 | E6 |
| 1 in 4 at 1.15, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 170.37 | 726 | -29.10 to 29.71 | 172 / 173 | none |
| 1 in 4 at 1.15, growth 2-6%, rung 3 capital x0.6 | 100.00 / 100.00 / 170.37 | 726 | -28.05 to 30.57 | 172 / 173 | none |
| 1 in 4 at 1.15, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 100.00 / 138.57 | 726 | -19.52 to 28.77 | 172 / 173 | none |
| 1 in 4 at 1.15, growth 2-6%, rung 3 capital x0.7 | 100.00 / 234.78 / 256.57 | 532 | -30.69 to 54.12 | 172 / 173 | E1b,E6 |
| 1 in 4 at 1.15, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 149.59 / 193.67 | 556 | -27.62 to 48.71 | 172 / 173 | E6 |
| 1 in 4 at 1.2, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 213.59 | 726 | -47.96 to 37.98 | 175 / 175 | E6 |
| 1 in 4 at 1.2, growth 2-6%, rung 3 capital x0.6 | 100.00 / 100.00 / 213.59 | 726 | -46.91 to 39.00 | 175 / 175 | E6 |
| 1 in 4 at 1.2, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 100.00 / 179.36 | 726 | -46.91 to 37.56 | 175 / 175 | E6 |
| 1 in 4 at 1.2, growth 2-6%, rung 3 capital x0.7 | 100.00 / 237.56 / 254.95 | 558 | -42.23 to 55.40 | 175 / 175 | E6 |
| 1 in 4 at 1.2, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 155.92 / 192.27 | 586 | -35.88 to 51.68 | 175 / 175 | E6 |
| 1 in 5 at 1.15, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 235.08 | 726 | -27.97 to 30.21 | 183 / 0 | none |
| 1 in 5 at 1.15, growth 2-6%, rung 3 capital x0.6 | 100.00 / 100.00 / 235.08 | 726 | -27.09 to 31.11 | 183 / 0 | none |
| 1 in 5 at 1.15, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 100.00 / 170.28 | 726 | -17.84 to 28.30 | 183 / 0 | none |
| 1 in 5 at 1.15, growth 2-6%, rung 3 capital x0.7 | 100.00 / 234.93 / 252.77 | 539 | -31.54 to 49.49 | 183 / 0 | E6 |
| 1 in 5 at 1.15, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 148.10 / 190.44 | 582 | -28.50 to 46.80 | 183 / 0 | E6 |
| 1 in 5 at 1.2, growth 2-6%, rung 3 capital x0.5 | 100.00 / 136.62 / 246.63 | 726 | -40.04 to 32.56 | 172 / 179 | E6 |
| 1 in 5 at 1.2, growth 2-6%, rung 3 capital x0.6 | 100.00 / 136.62 / 246.63 | 726 | -39.01 to 33.41 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 116.73 / 196.84 | 726 | -39.01 to 33.12 | 172 / 179 | none |
| 1 in 5 at 1.2, growth 2-6%, rung 3 capital x0.7 | 100.00 / 236.84 / 251.25 | 561 | -42.38 to 52.14 | 172 / 179 | E6 |
| 1 in 5 at 1.2, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 153.96 / 186.75 | 607 | -41.47 to 48.35 | 172 / 179 | E6 |
| 1 in 6 at 1.2, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 233.83 | 726 | -37.30 to 33.66 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-6%, rung 3 capital x0.6 | 100.00 / 100.00 / 233.83 | 726 | -36.43 to 34.68 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 100.00 / 168.82 | 726 | -24.10 to 30.08 | 183 / 125 | none |
| 1 in 6 at 1.2, growth 2-6%, rung 3 capital x0.7 | 100.00 / 234.31 / 253.75 | 572 | -40.99 to 48.24 | 183 / 125 | E6 |
| 1 in 6 at 1.2, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 147.28 / 192.30 | 599 | -34.15 to 47.97 | 183 / 125 | E6 |
| tiers 1.2 + 1.05, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 235.62 | 726 | -39.28 to 28.46 | 0 / 0 | E4 |
| tiers 1.2 + 1.05, growth 2-6%, rung 3 capital x0.6 | 100.00 / 100.00 / 235.62 | 726 | -38.22 to 29.49 | 0 / 0 | E4 |
| tiers 1.2 + 1.05, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 100.00 / 170.75 | 726 | -24.90 to 28.01 | 0 / 0 | E4 |
| tiers 1.2 + 1.05, growth 2-6%, rung 3 capital x0.7 | 100.00 / 234.46 / 251.77 | 559 | -40.55 to 45.17 | 0 / 0 | E6 |
| tiers 1.2 + 1.05, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 146.79 / 186.89 | 603 | -40.63 to 45.38 | 0 / 0 | E6 |
| tiers 1.2 + 1.1, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 235.02 | 726 | -36.98 to 29.07 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-6%, rung 3 capital x0.6 | 100.00 / 100.00 / 235.02 | 726 | -36.11 to 29.93 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 100.00 / 169.89 | 726 | -25.39 to 28.87 | 166 / 0 | none |
| tiers 1.2 + 1.1, growth 2-6%, rung 3 capital x0.7 | 100.00 / 234.98 / 251.93 | 565 | -41.70 to 50.70 | 166 / 0 | E6 |
| tiers 1.2 + 1.1, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 147.77 / 189.96 | 600 | -34.92 to 44.31 | 166 / 0 | E6 |
| tiers 1.25 + 1.1, growth 2-6%, rung 3 capital x0.5 | 100.00 / 100.00 / 236.87 | 726 | -50.73 to 34.11 | 161 / 166 | E6 |
| tiers 1.25 + 1.1, growth 2-6%, rung 3 capital x0.6 | 100.00 / 100.00 / 236.87 | 726 | -49.67 to 35.02 | 161 / 166 | E6 |
| tiers 1.25 + 1.1, growth 2-6%, rung 3 capital x0.6, rung 4 capital x0.7 | 100.00 / 100.00 / 171.80 | 726 | -35.60 to 29.91 | 161 / 166 | none |
| tiers 1.25 + 1.1, growth 2-6%, rung 3 capital x0.7 | 100.00 / 235.55 / 251.71 | 582 | -51.61 to 50.05 | 161 / 166 | E6 |
| tiers 1.25 + 1.1, growth 2-6%, rung 3 capital x0.7, rung 4 capital x0.6 | 100.00 / 151.72 / 191.95 | 582 | -53.98 to 45.40 | 161 / 166 | E6 |
