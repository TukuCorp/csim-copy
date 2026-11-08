# fx-engine report

Lane fx-engine, branch swarm/fx-engine, off main 1963e23. All 5 items DONE.

## 1. 8a16786 — F3 pinning tests (DONE)

Ported the two dropped all-or-none tests into
tests/CarbonSim.Engine.Tests/Market/AllOrNoneTests.cs (kept the main-side file
name): a triggered stop with no single counterparty is cancelled rather than
partly filled, and a resting order restored from a save is still never partly
filled. Adapted to Capture(simulation, run.Clock, run.Markets, run.Bots) and the
run markets, per the brief.

Both passed at once on main, as the brief predicted. Each was seen to bite:
breaking the stop half of CheckStops turned the stop Filled instead of
Cancelled; forcing AllowPartial in ToOrder turned the small seller Filled
instead of Open. Both breaks reverted, engine file untouched.
Files touched: AllOrNoneTests.cs (+48). No screen movement.
Files touched: AllOrNoneTests.cs (+48). No screen movement.
## 2. 336c9b0 — halt releases a group escrow once (DONE)

Pinned in tests/CarbonSim.Engine.Tests/Market/OtcMultiPartnerTests.cs:
A_halt_releases_a_shared_offer_group_escrow_exactly_once sends one 500 t offer
to two partners, halts, and asserts every copy Cancelled, escrow 0, and the full
10,000 t back exactly once.

Passed at once on main. Seen to bite: releasing per copy instead of per group
threw on the second copy (insufficient instruments), then reverted.
Files touched: OtcMultiPartnerTests.cs (+14). No screen movement.
## 3. ab1e3f1 — pill reads the same moment as the bar (DONE)

Engine: ImplementedAbatement.StatusAt(decimal point) returns the phase the bar
shows there (Building until the exact build end, then Operating or InProfit,
then Expired), plus the doc-comment fix on PhasesThrough that used to accept
the mismatch. Web: PlayerView.PointIn lifts the RunPosition expression to a
shared static; PlayerSession.BuildAbatements takes the point at the call site
and reads StatusAt when one is available. Only BuildAbatements touched in
PlayerSession.cs, per the brief.

Tests: the 5-row theory (points 1.30, 1.49, 1.50, 2.00, 3.99) plus the
in-profit/expired case in AbatementPhaseTests, and the quarter-year host test
in AbatementTimelineHostTests. Red steps: the theory failed to compile before
StatusAt existed; the host test failed with the pill reading Operating at 1.35
while the bar runs to 1.50, then passed after the fix.

Screen figures that move: the dashboard and Abatement page pills, and the
Abatement page per-status counts, now read Building until the build ends and
Expired once a lifetime ends inside a year.
Files touched: ImplementedAbatement.cs, PlayerView.cs, PlayerSession.cs,
AbatementPhaseTests.cs, AbatementTimelineHostTests.cs (+103/-7, same shape as
the dropped commit).
## 4. 441589a — sector aiShare in the loader (DONE)

ScenarioLoader.WithAiOwners applies each sector share right before Build, for
every system: the FIRST companies of the sector in file order become bots, the
rest stay human, rounded with MidpointRounding.AwayFromZero — the same
expression as AdminSetup.ApplyAiDistribution. The rounding is deliberately a
second copy, not a shared helper: sharing would touch the console file other
lanes own. A sector without a share keeps the file owners.

Tests: new AiDistributionTests.cs ports the count case (0.5 over the 60 Power
companies, first 30 AI), the none/all case, and the no-share ownership case.
The share cases failed before the loader change and pass after. The shipped
scenario sets no aiShare, and the golden is byte-identical (fidelity tests
pass, golden test green).

Assumption: WithFirstSector inserts into the first sector in the file, which is
Power. The 60-company count lands 0.5 exactly, so AwayFromZero is pinned by the
formula and the console mirror rather than by a discriminating count.
Files touched: ScenarioLoader.cs, AiDistributionTests.cs (new). No screens:
the console already behaved this way.
## 5. E6 Hard test (DONE)

New test in FidelityTests.cs:
Envelope_six_holds_for_hard_bots_with_a_stated_tolerance reads HardRun.Value:
BotMarginalCostMin in -40..0, BotMarginalCostMax in 5..45. Comment records the
envelope top (+40), the stated tolerance (+5, Hard bots buy dearer cover), and
the measured Hard top +41.01 from the golden. The Normal -0.03 test is
untouched. Red step: failed at a 5..40 top (measured 41.0106), green at 5..45.
The golden must not move and did not (golden test green).
Files touched: FidelityTests.cs (+9). No screen movement.

## Left out

Nothing from the brief was left out. Out-of-brief items (Batch D/E docs,
B12, currency, A5) untouched, per the common rules.

## Gate (through the shared lock, one at a time)

dotnet build CarbonSim.sln: 0 warnings, 0 errors.
dotnet format CarbonSim.sln --verify-no-changes: clean.
tests/CarbonSim.Engine.Tests: 548 passed, 0 failed, 0 skipped.
tests/CarbonSim.Data.Tests: 33 passed, 0 failed, 0 skipped.
tests/CarbonSim.Web.Tests: 515 passed, 0 failed, 1 skipped (the 250-client
load test, skipped by design). No Playwright failures.
Gate: GREEN.
