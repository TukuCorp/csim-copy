# E10 demand: bots bid on forward-vintage auction lots

Worktree C:\Users\tukum\Downloads\csim-swarm\e10 (branch swarm/e10), 2026-11-07.
Base: swarm/integration at d651457 (rounds 1-4 merged, bots lane L6 and L8 included).
Item: row E10 in reports/fidelity/audit-a-rules.md. One item in this brief, and it is done:
the engine now bids forward lots, all fifteen fidelity envelopes still hold, and the golden is
re-baselined deliberately with the old and new figures below.

## What was built

A bot that is still short when the year's last auction opens also takes a position in that
auction's forward lots: 30% of a later vintage's expected shortfall, bid at 10% under the price it
bids for this year's vintage, and only after this year's own bid has been placed (so the cash it
can spend on the year it is actually short in comes first). Cover already held of that vintage,
including cover bought in an earlier year, is inside the shortfall it reads, so nothing is bought
twice. The bid is clamped into the price collar like every other bid.

Two constants, both in src/CarbonSim.Engine/Bots/ComplianceBot.cs:

| Constant | Value | Why |
|---|---|---|
| ForwardShare | 0.30 | Part of the later year's expected shortfall, not all of it: the sweep's smallest point (0.05-0.15) bought so little that the fleet's forward demand never cleared a lot, and the largest (0.50) cleared the same tonnes at the same prices (cash, not appetite, is the limit at the last auction). 0.30 is inside the plateau. |
| ForwardPriceDiscount | 0.10 | A tonne a vintage ahead is worth less than one today; the sweep's deeper discounts (0.25-0.40) dragged the offset discount below its 5% floor or far enough to matter, and 0.10 sits mid-band with the offset discount at 8.3%. |

Design choices the brief listed as knobs, and what was chosen:

| Knob | Swept range | Chosen | Evidence |
|---|---|---|---|
| Share of next year's expected shortfall | 0.05 - 0.50 | 0.30 | Table 1: below 0.30 the forward lots never clear (offset discount collapses to -0.8 to -2.1%); 0.30-0.50 hold every envelope. |
| Discount to the current-vintage price | 0 (0%) - 0.40 (40%) | 0.10 | Tables 1 and 3: 0-0.15% holds; 0.25 is 5.6% offset discount (the lower edge) and 0.40 fails envelope 3 at 2.5-2.7%. |
| Wait for the year's last auction | yes / no | yes | Table 2: bidding in every section multiplies forward demand ~2.2x (3.4M to 7.4M t), takes year 2 to 126.64, the year-1 average to 114.87-135.23 and turns the offset discount negative (-12.6%, envelope 3) at 0.30/0.05. |
| Cap on forward volume as a share of the lot | 0.02 - 1.00 | none in the code | Table 2: at 0.02 of the lot the identical figures come out (3.3M vs 3.4M bid, 2.4M sold), because one bot's 30% share is far below even 2% of a 1.76M t lot; the cap is the share and the cash, not the lot. Shipped without a lot cap. |
| Next vintage only, or every forward vintage | next / all | every forward lot on offer | Table 3: identical figures in the seeded run (year 1's cash is spent on the next vintage first), and "every lot" is the general rule the original shows; the multi-vintage path is pinned by a unit test. |

## Files touched

- src/CarbonSim.Engine/Bots/ComplianceBot.cs: the two constants, the call to BidForward from Bid
  when sectionsLeft == 1, and BidForward itself (+62 lines).
- tests/CarbonSim.Engine.Tests/Bots/ComplianceBotTests.cs: three tests, and an optional
  forwardVintageShare argument on the suite's Run helper (+53 lines).
- tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md: re-baselined (Normal and Hard).
- tests/CarbonSim.Engine.Tests/FidelityTests.cs: the envelope-six comment now says about 35.7 and
  names the forward demand.
- docs/trainer-runbook.md section 8 and docs/handover.md section 5: the published figures now
  match the golden (lesson 12); both say bots buy forward cover and that the year-3 average is
  lower than it was before this change. The runbook's duplicated "suite asserts on every run"
  sentence was collapsed while the paragraph was being corrected.
- No resx, no screen, no migration, no snapshot shape (the feature keeps no new bot state).

## Sweep method

A throwaway xUnit harness (ForwardSweepHarness.cs plus a temporary ForwardDemandSweep knob class
and three counter lines in FidelityRun) walked the grid, ran FidelityRun.Play for Normal and Hard
at each point, tested the twelve envelope conditions in code (envelope 2 y1 and path, 3, 4, 5
abatement and offsets, 6, envelope 1 y1 penalty / compliance / shortfall, the whole-tonne
invariant, and Hard no worse than Normal), and wrote a table. Every point is the shipped 242-unit
scenario over three years with the seeded stream; the harness was deleted afterwards and the
engine retains only the two constants. 47 points were measured in three passes (12 + 22 + 13),
about 3-4 s per point on this machine.

### Table 1 - share x discount (last auction only, next vintage, quarter-lot cap)

| Share | Disc | Auction y1/y2/y3 | Vintage 1/2/3 | Offset disc | Normal compliance | MCC | Envelopes |
|---|---|---|---|---|---|---|---|
| 0.05 | 5% | 126.54 / 193.31 / 219.56 | 127.89 / 183.83 / 220.69 | -0.8% | 726/726, 0 penalties | -0.03..36.78 | E3 fails |
| 0.05 | 20% | 126.54 / 193.31 / 219.56 | 127.89 / 183.83 / 220.69 | -0.8% | 726/726, 0 | -0.03..36.78 | E3 fails |
| 0.05 | 40% | 126.54 / 193.31 / 219.56 | 127.89 / 183.83 / 220.69 | -0.8% | 726/726, 0 | -0.03..36.78 | E3 fails |
| 0.15 | 5% | 126.35 / 190.22 / 219.47 | 127.89 / 182.46 / 216.88 | -2.1% | 726/726, 0 | -0.03..36.74 | E3 fails |
| 0.15 | 20% | 126.35 / 190.22 / 219.47 | 127.89 / 182.46 / 216.88 | -2.1% | 726/726, 0 | -0.03..36.74 | E3 fails |
| 0.15 | 40% | 126.35 / 190.22 / 219.47 | 127.89 / 182.46 / 216.88 | -2.1% | 726/726, 0 | -0.03..36.74 | E3 fails |
| 0.30 | 5% | 126.08 / 193.98 / 199.71 | 127.89 / 189.41 / 195.66 | 9.2% | 726/726, 0 | -0.03..35.75 | HOLDS |
| 0.30 | 20% | 126.08 / 192.29 / 199.71 | 127.89 / 186.53 / 194.18 | 6.5% | 726/726, 0 | -0.03..35.71 | HOLDS |
| 0.30 | 40% | 126.08 / 190.04 / 199.71 | 127.89 / 183.10 / 192.56 | 2.7% | 726/726, 0 | -0.03..35.71 | E3 fails |
| 0.50 | 5% | 125.72 / 194.09 / 199.48 | 127.89 / 188.39 / 195.71 | 9.6% | 726/726, 0 | -0.03..35.90 | HOLDS |
| 0.50 | 20% | 125.72 / 192.35 / 199.48 | 127.89 / 185.61 / 194.05 | 6.7% | 726/726, 0 | -0.03..35.75 | HOLDS |
| 0.50 | 40% | 125.72 / 190.04 / 199.48 | 127.89 / 182.09 / 192.36 | 2.5% | 726/726, 0 | -0.03..35.69 | E3 fails |

Forward demand at the 0.30 points: 247 bids, 3.4M t wanted and bid, 2.4M t sold (the forward lot
is 1.76M t an auction, so the fleet's demand is about twice the offer and the lot clears at the
marginal bid rather than unsold at the floor). At 0.05-0.15 the fleet bids only 0.6-1.7M t, less
than the lot, so the forward lots clear at the floor, which is what drags the offset discount
negative.

### Table 2 - structure knobs at share 0.30

| Point | Fwd bids / bid Mt / sold Mt | Auction y1/y2/y3 | Vintage 1/2/3 | Offset disc | Envelopes |
|---|---|---|---|---|---|
| last auction only (reference) | 247 / 3.4 / 2.4 | 126.08 / 193.98 / 199.71 | 127.89 / 189.41 / 195.66 | 9.2% | HOLDS |
| every section, 5% disc | 885 / 7.4 / 5.3 | 114.87 / 126.64 / 196.69 | 118.23 / 127.29 / 188.15 | -12.6% | E3 fails |
| every section, 20% disc | 897 / 7.5 / 5.4 | 135.23 / 125.00 / 196.86 | 136.10 / 125.72 / 187.10 | -2.1% | E2 y1, E3, E4 fail |
| lot cap 2% | 247 / 3.3 / 2.4 | 126.08 / 193.97 / 199.71 | 127.89 / 189.42 / 195.66 | 9.2% | HOLDS |
| lot cap 10% | 247 / 3.4 / 2.4 | 126.08 / 193.98 / 199.71 | 127.89 / 189.41 / 195.66 | 9.2% | HOLDS |
| lot cap 50% | 247 / 3.4 / 2.4 | 126.08 / 193.98 / 199.71 | 127.89 / 189.41 / 195.66 | 9.2% | HOLDS |
| lot cap 100% | 247 / 3.4 / 2.4 | 126.08 / 193.98 / 199.71 | 127.89 / 189.41 / 195.66 | 9.2% | HOLDS |
| every forward vintage | 247 / 3.4 / 2.4 | 126.08 / 193.98 / 199.71 | 127.89 / 189.41 / 195.66 | 9.2% | HOLDS |

The every-section rows are the failure mode the two earlier attempts hit: forward bids placed
while the year's own position is still open clear the forward lots hot and leave the next year's
auction with nothing to buy, which inverts the vintage ordering and takes the offset discount
negative. This time it is measured rather than guessed, and it is why the shipped rule waits.

### Table 3 - refinement around the holding plateau, and the determinism repeat

| Share | Disc | Auction y1/y2/y3 | Vintage 1/2/3 | Offset disc | Normal MCC | Hard (compliance, short, MCC) | Envelopes |
|---|---|---|---|---|---|---|---|
| 0.20 | 5% | 126.26 / 193.88 / 219.22 | 127.89 / 189.63 / 218.68 | 5.4% | -0.03..36.73 | 726/726, 0 t, -0.03..41.14 | HOLDS |
| 0.25 | 10% | 126.17 / 193.47 / 199.92 | 127.89 / 188.62 / 195.01 | 7.9% | -0.03..35.75 | 726/726, 0 t, -0.03..41.07 | HOLDS |
| 0.30 | 5% | 126.08 / 193.98 / 199.71 | 127.89 / 189.41 / 195.66 | 9.2% | -0.03..35.75 | 726/726, 0 t, -0.03..41.03 | HOLDS |
| **0.30** | **10%** | **126.08 / 193.41 / 199.71** | **127.89 / 188.50 / 195.05** | **8.3%** | **-0.03..35.73** | **726/726, 0 t, -0.03..41.01** | **HOLDS - chosen** |
| 0.30 | 10% (repeat) | identical | identical | 8.3% | identical | identical | HOLDS |
| 0.30 | 15% | 126.08 / 192.85 / 199.71 | 127.89 / 187.50 / 194.61 | 7.4% | -0.03..35.71 | 726/726, 0 t, -0.03..40.99 | HOLDS |
| 0.35 | 10% | 125.99 / 193.34 / 199.59 | 127.89 / 188.17 / 194.86 | 8.3% | -0.03..35.71 | 726/726, 0 t, -0.03..40.96 | HOLDS |
| 0.40 | 10% | 125.90 / 193.39 / 199.36 | 127.89 / 187.95 / 194.64 | 8.5% | -0.03..35.85 | 726/726, 0 t, -0.03..40.91 | HOLDS |
| 0.50 | 10% | 125.72 / 193.51 / 199.48 | 127.89 / 187.56 / 194.89 | 8.6% | -0.03..35.85 | 726/726, 0 t, -0.03..40.80 | HOLDS |
| 0.50 | 40% | 125.72 / 190.04 / 199.48 | 127.89 / 182.09 / 192.36 | 2.5% | -0.03..35.69 | 726/726, 0 t, -0.03..40.64 | E3 fails |
| 0.30 | 10%, no lot cap | same as 0.30/10% | same | 8.3% | same | same | HOLDS |
| 0.30 | 10%, every forward vintage | same as 0.30/10% | same | 8.3% | same | same | HOLDS |

The repeat row is byte-identical to its twin, which is the seeded determinism check.

### Closest failing point (for the record)

0.30 / 40%: Normal auction 126.08 / 190.04 / 199.71, vintages 127.89 / 183.10 / 192.56, every
company-year compliant, no penalty, MCC -0.03..35.71 - it fails only envelope 3 (offset discount
2.7% against a 5-25% band). It is the closest point to holding that fails, and it fails on one
envelope with a clean cause: a deeper forward discount pulls the fleet's expected price down and
offsets are priced off it.

## Tests, each seen red first

| Test | Red evidence | Green |
|---|---|---|
| ComplianceBotTests.A_bot_buys_part_of_next_year_s_shortfall_in_the_year_s_last_forward_lot | With the bot change stashed (git stash of ComplianceBot.cs only), the last auction holds no vintage-2 bid: Single() finds no matching element. Volume is asserted at 30% of the expected vintage-2 shortfall, whole tonnes, and the price at 90% of the bot's current-vintage bid in the same auction. | pass |
| ComplianceBotTests.A_bot_takes_forward_cover_in_every_forward_vintage_on_offer | Same stashed run: no bid on vintages 2 or 3. | pass |
| ComplianceBotTests.A_bot_does_not_buy_forward_before_the_year_s_last_auction | Guard: passes with and without the change, by design; it pins the timing decision the sweep forced. | pass |

The red run is quoted in the gate notes below; the tree was restored with git stash pop before the
gate.

## Golden move (deliberate, lesson 12)

Normal difficulty:

| Figure | Before | After |
|---|---|---|
| Auction average price by year | 126.63 / 194.86 / 219.69 | 126.08 / 193.41 / 199.71 |
| Auction volume year 1 | 35,198,632 t | 35,942,074 t |
| Auction sold y1/y2/y3 | 35,198,632 / 27,613,960 / 26,785,541 | 35,942,074 / 29,288,057 / 26,785,541 |
| Average allowance / offset price | 181.26 / 174.19 | 170.28 / 154.62 |
| Offset discount | 7.2% | 8.3% |
| Average price by vintage 1/2/3 | 127.89 / 192.27 / 222.92 | 127.89 / 188.50 / 195.05 |
| Bot cost of compliance | -0.03 to 36.88 | -0.03 to 35.73 |
| BotAction log | 5,654 actions | 5,880 actions (+226 forward bids) |
| Exchange average price y1/y2/y3 | 139.45 / 183.16 / 229.14 | 139.45 / 175.06 / 187.27 |
| Exchange volume y1/y2/y3 | 3,848,793 / 7,846,391 / 13,875,099 | 3,848,793 / 7,214,222 / 12,205,008 |
| Banked y2/y3 | 18,602,110 / 15,183,710 | 19,345,552 / 17,766,172 |

Hard difficulty:

| Figure | Before | After |
|---|---|---|
| Auction average price by year | 173.39 / 196.69 / 200.21 | 173.19 / 195.68 / 199.56 |
| Average price by vintage 1/2/3 | 174.98 / 196.07 / 195.65 | 174.98 / 195.36 / 194.64 |
| Offset discount | -1.3% | -3.3% |
| Bot cost of compliance | -0.03 to 41.38 | -0.03 to 41.01 |
| BotAction log | 5,630 actions | 5,780 actions |

Unchanged in both: 726 of 726 compliant company-years, 0 penalties, 0 shortfall, 242 automated
units, abatement 0.71% of the cap, offsets surrendered 2.99% of the cap, 0 fractional quantities.

The whole-tonne invariant stays at zero because a forward bid goes through PlaceBid, which rounds
the need up and the cash limit down as for any other auction bid.

## What moved on screen (lesson 9)

- The auction screen and the system report now show the forward lot with awards in the year's last
  auction (it used to clear unsold at the floor or sit unbought) and a lower year-3 auction
  average: 219.69 to 199.71 on Normal, 200.21 to 199.56 on Hard.
- The player's price and volume charts read the exchange journal, so years 2-3 show a lower
  exchange average (Normal y2 183.16 to 175.06, y3 229.14 to 187.27) and less exchange volume.
- The leaderboard and top bar read the marginal cost of compliance: the top bot moves from 36.88 to
  35.73 on Normal (41.38 to 41.01 on Hard); the bottom stays -0.03.
- The admin bot log gains about 220 forward-bid entries ("bid N at P (forward vintage 2)"); the
  action digest in the golden moved with them.
- Auction volume year 1 on the results screen rises from 35.20M to 35.94M t.
- Nothing new is rendered and no new wording ships: no resx change, no player or admin screen edit.

## Assumptions

1. A forward tonne is worth this year's price less a fixed 10% (not a per-year-of-wait
   discount). Commented in ComplianceBot beside the constant.
2. Forward buying happens in the year's last auction only. This is a timing rule the sweep forced;
   commented at the call site.
3. The bot buys every forward vintage on offer, at the same discount, rather than only the next
   one. In the seeded run cash means only the next vintage is ever reached, which is why the
   figures equal the next-vintage-only rows.
4. A bot that is already covered for the current year does not buy forward: Bid returns before it
   reaches the forward pass. Nearly every company is short every year in this scenario, so the
   seeded run is unaffected, but the rule is there and is a deliberate simplification.
5. The expected shortfall it reads is the standing shortfall for the later year on what the
   company holds now (offsets included up to that year's usage limit), not a fresh forecast of
   future abatement.

## Left out, and why

- A lot cap. Measured at 2%, 10%, 50% and 100% of the lot: identical figures, because one bot's
  share is far below 2% of a lot. Adding a knob that never binds would be dead code.
- Buying forward in earlier sections. Measured: it breaks envelope 3 and the vintage ordering
  (Table 2), which is the same failure the two earlier attempts hit.
- Making the shipped scenario sell two vintages ahead. The mechanism supports it (Parameters.
  ForwardVintageShares, and a unit test covers it), but the scenario is authored data and the
  brief scoped this lane to the demand side.
- A per-year discount schedule for further vintages. With one forward vintage in the shipped
  scenario it would be unexercised; noted for whoever widens the scenario.

## Gate (through the shared lock, one command at a time, after the last code edit)

| Step | Result |
|---|---|
| dotnet build CarbonSim.sln | 0 warnings, 0 errors |
| dotnet format CarbonSim.sln --verify-no-changes | clean, exit 0 |
| dotnet test tests/CarbonSim.Engine.Tests | 535 passed, 0 skipped, 0 failed (base 532 + the three forward-demand tests) |
| dotnet test tests/CarbonSim.Data.Tests | 33 passed, 0 failed (base 33) |
| dotnet test tests/CarbonSim.Web.Tests | 493 passed + 1 skipped, 0 failed (LoadFullTests, by design; equal to the brief's baseline) |

The gate ran after the last code and document edit; only this table (prose) was written after it.

## Re-score against the recount row

| Item | Before | After |
|---|---|---|
| E10 current and future vintages | PARTIAL (supply offered forward lots; bots bid current-vintage only) | MATCH (bots bid every forward lot on offer in the year's last auction; unit tests for next-vintage, multi-vintage and the timing rule; all envelopes hold; golden re-baselined) |

The supply side was already fixed before this lane (AuctionSchedule sells the calibrated share of
each later vintage, split across the year's auctions). This lane closed the demand side, which is
what the recount row named as missing.

## Notes for the coordinator

- activeContext.md and lessons.md were not edited, per hard rule 7.
- The golden moved, so any other lane's branch that re-baselines from a run will now differ on the
  Normal and Hard figures above. Merge this before or after, but re-run the fidelity tests on the
  merged tree rather than trusting either side's golden.
- The sweep harness, the temporary knob class and the three counter lines in FidelityRun were
  deleted before the gate; rg finds no remnant (ForwardDemandSweep, ForwardWantedVolume,
  ForwardBidCount, ForwardSoldVolume, sweep-e10-harness).
- ComplianceBot.cs is 814 lines, under the 1000-line cap.
