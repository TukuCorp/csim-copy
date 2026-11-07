Batch G console lane: intensity targets, AI distribution, server page, currency per exercise.

Branch swarm/console. All four brief items built, gate green, golden untouched.

1. B12 + admin 32 intensity targets.

Built: an optional per-sector benchmark in tCO2e per unit of output. Where a sector sets
one, each of its units takes benchmark times annual output as free allocation instead of a
cake share; other sectors split the share-based cake as before. Setup edits the benchmark
per sector and the output per unit; System info shows the currency and a benchmark column;
the dashboard shows an intensity card with a gauge where the sector sets a benchmark.

Engine, loader, snapshot, records, mapper, migration ConsoleBatchG, draft, both sessions,
both views, AdminSetup, SystemInfo, Dashboard, Charts.IntensityGauge, resources EN and VI.

Tests: IntensityTargetTests (5), BatchGLoaderTests (7), SetupBatchGTests (4),
DashboardIntensityTests (2), Data round-trip. Engine reds were compile-time (new APIs);
loader reds were thrown errors; Web setup/dashboard tests passed on first render.

Assumptions: benchmark replaces the cake share; output constant across years; leftover cake
shared pro-rata; loader refuses benchmarks that leave no auction volume in any year;
dashboard actual is forecast emissions over total output, shown only where every unit has
an output.

Movement: none with defaults; no golden change. New: setup boxes, System info currency
line and benchmark column, dashboard card and gauge.

2. Admin 30 AI distribution within a sector.

Built: per-sector AI share and difficulty, from setup through the loader into the run and
its saves. Setup Apply hands the first companies in draft order to the bots; creating also
applies any share that was set but never applied. Sector bots play at the sector difficulty;
other companies keep the fleet baseline (first bot without a sector override, else the
exercise difficulty; kept bots are never re-tuned).

Tests: SectorDifficultyTests (3), loader AI cases, setup Apply case. One detour: the first
Refresh cut broke FleetRefreshTests (explicit fleet difficulty), reconciled as above; old
and new green together.

Assumptions: draft order is id order; a share that does not divide rounds to the nearest
whole company. Screens: setup gains share, difficulty and Apply; nothing else moves.

3. Admin 38 currency per exercise.

Built: code and symbol travel with the run (Parameters, defaults USD and dollar sign),
chosen on setup with empty boxes prefilled from the host display currency, persisted, and
used by every money formatter on run pages through RunCurrency, which scopes
Display.Currency anew on every render in both layouts. Run-less pages keep the host currency.
Amounts are already in the exercise currency, so nothing converts; VND host conversion stays
for dollar runs. CSV uses invariant numbers and is unchanged.

Tests: ExerciseCurrencyDisplayTests (3), RunCurrencyTests (2, one needed the scope to cover
deferred child renders: set in the fragment, released in OnAfterRender), setup currency case.

Left out: no currency manager UI; the row also names add/edit/exchange-rate verbs that stay
unbuilt by design in this lane.

4. Admin 25 server page.

Built: read-only console page at /admin/server (nav entry): host health, build version,
database provider and file size, recent log lines from a bounded in-memory store wired into
logging, live and saved run counts. No download, reset or restart controls, by design.
Player sessions get null from the verb and a denied page; covered by test.

Tests: ServerPageTests (2, admin sees fields, player turned away).

Left out: database download, reset and restart controls (security, per brief).

Gate (after the last edit, one at a time through the lock):

dotnet build CarbonSim.sln: 0 warnings, 0 errors.
dotnet format CarbonSim.sln --verify-no-changes: clean.
tests/CarbonSim.Engine.Tests: 477 passed, 1 skipped (E6 envelope, by design).
tests/CarbonSim.Data.Tests: 27 passed.
tests/CarbonSim.Web.Tests: 386 passed, 1 skipped (LoadFullTests, by design).
New tests in lane: 18 engine, 2 data (1 new, 1 extended), 13 web.

Re-score proposal: B12 MATCH (was MISSING); admin 32 intensity element MATCH, row stays
PARTIAL (it spans the whole parameter set); admin 30 MATCH (was MISSING); admin 25 stays
PARTIAL, upper end (health, version, size, logs, counts present; restart, download and reset
deliberately absent); admin 38 brief scope done, row stays PARTIAL (no currency manager).

Notes for the coordinator: the ConsoleBatchG migration is additive with defaults (USD, $,
nulls) so other lanes merges stay mechanical; FreeCakeFor is now benchmark-aware, which lane
E future-year changes inherit automatically; RunCurrency renders no markup of its own, so
existing page assertions are unaffected.
