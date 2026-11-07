# Bots lane: golden-moving bot rows L6, L8, E10 demand

Worktree C:/Users/tukum/Downloads/csim-swarm/bots, branch swarm/bots, 2026-11-07.
Base: swarm/integration at 974f4e6 (rounds 1-3 merged). Commits on this branch: 6937b10 (L6), f366495 (L8).
E10 was attempted twice, broke the suite both times, and was reverted per hard rule 10 (same bug,
two fix attempts, stop). The tree holds L6+L8 only; the golden is byte-identical to the base.

## L6 - a second offset buy counts the resting one (done, MATCH)

A collar shock re-arms the bot's quoting pass in the same year, and Quote bought the full offset
need again without looking at the book, so after a shock the bot held twice the offsets it can
surrender (400,000 t resting against a 200,000 t usage limit in the test scenario). Quote now
subtracts the company's own resting offset buy volume (Remaining over its own open buy orders for
Product.Offset) from the need. Offsets stay discounted; the allowance side is untouched (out of
this slice).

Files. src/CarbonSim.Engine/Bots/ComplianceBot.cs (Quote, +9/-1); tests in
tests/CarbonSim.Engine.Tests/Bots/ComplianceBotTests.cs (+28 lines).

Tests, each seen red first. A_second_offset_buy_counts_the_one_already_resting: red with resting
400,000 t against a 200,000 t limit after ChangeCollar(140) plus two minutes; green after the fix.
The pre-existing A_short_bot_late_in_the_year_keeps_one_offset_bid_rather_than_two still passes.

Assumption (inline comment). Only the bot's own resting buys count, not the market's: another
company's orders are not cover this bot can surrender.

Moved (lesson 9). Nothing on screen and nothing in the golden: the seeded run never shocks, so
Quote fires once per pass and the subtraction is zero there. All 15 FidelityTests hold with
identical figures (Normal 126.63/194.86/219.69, discount 7.2pct, MCC -0.03..36.88).

Left out. The allowance side double-buys the same way after a shock; the brief scopes this item
to offsets, so it stays as it was.

## L8 - the price estimate is no longer clamped to the auction floor (done, MATCH)

LearnPrices capped the estimate into [floor, ceiling]. The floor clamp is gone: the estimate now
follows the last trade even below the floor (ceiling cap kept), so the exchange can sit below the
floor the way the original's does. The auction itself still refuses bids outside the collar
(Auction.PlaceBid unchanged), and the shock handler still takes a moved collar into the price on
the spot (full clamp kept there: it only fires on a regulator action, and the documented behaviour
is that the new collar is news the bot acts on).

Files. ComplianceBot.cs (LearnPrices, +4/-2); ComplianceBotTests.cs (+29 lines).

Tests, seen red first. The_price_estimate_follows_the_exchange_below_the_floor: a human 91/95 cross
prints a trade at 91 inside the band; red with the estimate stuck at 100, green at 91 after the fix.
The collar-shock tests (quotes move within a month, no crossed book) still pass.

Assumption (inline comment). The ceiling still binds the estimate; only the floor is released.

Moved (lesson 9). Nothing: the seeded run never prints a below-floor trade, so the removed clamp
never bites there. All 15 FidelityTests hold with identical figures.

## E10 demand - bots bid forward-vintage lots (assessed, reverted; stays PARTIAL)

Attempt 1 (no cap). Bid also covered each forward lot from a forecast shortfall: Emissions(v) minus
FreeAllocationFor(v) minus held vintage-v, spread over remaining sections like the current-year need
(full remainder in the last section), priced at the current-lot price less 2pct per year of wait,
floored by the collar. Unit tests seen red first (no vintage-2 bids; forward below current only when
the price sits above the floor, hence the maximumAbatementShare 0.01 variant that forces
penalty-rate WTP) and green after. Envelopes broke: auction y1 146.74 (envelope 2 needs 100-130),
offset discount -12.0pct (needs 5-25), vintage 2 average 124.59 below vintage 1 at 141.25 (needs
above). Mechanism: forward demand (~67M t of bids) against thin forward supply (~6.9M t) clears the
forward lots hot (~250), lifting the y1 average; the banked glut then collapses y2 (124.05).

Attempt 2 (equal-slice cap). Each bot takes no more than its equal slice of the lot on offer
(lot.Volume over companies in its own system), every section including the last; 2pct discount kept.
Normal turned fully green: auction 118.82/159.58/176.51, discount 11.6pct, vintages
119.84/146.55/170.79, 726/726 compliant with zero penalties, abatement 0.71pct, offsets 2.99pct,
MCC -0.03..27.41, whole-tonne invariant holds. But Hard broke: 690/726 compliant, 1.8M t shortfall
(all in year 3), so The_sharper_bot_setting_complies_at_least_as_well fails, and the Hard offset
discount sits at 4.5pct. Unconfirmed hypothesis for the coordinator: capped forward awards go to the
highest-WTP bots, concentrating early cover and leaving low-WTP bots to lose the oversubscribed
year-3 auctions; not diagnosed with a harness. A third variant (smaller take, last-auction-only,
floor pricing) was not tried: that would be a third attempt, barred by the two-attempt rule.

Revert. The E10 code, the two unit tests and the Build helper extension were removed; rg finds no
remnant (ForwardWaitDiscount, forward cover, priced_for_the_wait all absent) and the tree is
byte-identical to the L8 commit outside the two kept items. No golden move: the checked-in golden
is untouched, and lesson 12 needs no doc pass for the same reason (no published number moved).

## Gate (after the last edit, through the shared lock, one at a time)

| Step | Result |
|---|---|
| dotnet build CarbonSim.sln | 0 warnings, 0 errors |
| dotnet format CarbonSim.sln --verify-no-changes | clean, exit 0 |
| dotnet test tests/CarbonSim.Engine.Tests | 532 passed, 0 skipped, 0 failed (base 530 + the L6 and L8 tests) |
| dotnet test tests/CarbonSim.Data.Tests | 33 passed (base 33) |
| dotnet test tests/CarbonSim.Web.Tests | 493 passed + 1 skipped, 0 failed (LoadFullTests, by design; brief baseline said 492+1, no Web file touched in this lane) |

## Re-score against the recount rows

| Item | Before | After |
|---|---|---|
| L6 discount + single buy | PARTIAL | MATCH (discount kept; second buy counts the resting one; unit test) |
| L8 below-floor trading | PARTIAL | MATCH (estimate unclamped below; auction collar intact; unit test) |
| E10 current + future vintages | PARTIAL (supply fixed, bots current-only) | PARTIAL (unchanged: bots still bid current-vintage only; two sized variants measured, neither holds the suite) |

## Notes for the coordinator

- Every bot change is inside the bot's own system: Bid/Quote/Settle read ISystemScope and the
  per-system BotMarkets the fleet hands each bot (SimulationBots.Act looks the markets up per company
  system); the slice cap counts simulation.Companies, which is scope-local.
- ComplianceBot.cs is 656 lines, inside the 1000-line cap.
- No migration, no resx change (no new wording ships; BotAction log strings only), no screen touched,
  no browser check (no UI work). activeContext.md and lessons.md not edited.
- E10 measurements above are the full record of the two attempts for any future lane.
