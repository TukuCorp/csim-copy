# rv56 review: console slice (admin 25, Batch G web, docs)

17 commits reviewed, oldest first. Refs: current main is 1963e23, the dropped
line is tag backup/origin-main-2026-11-08 (dcf1212), merge base is 293c89b.
All comparisons are dropped-sha versus main. Labels: VERIFIED means code or
test on both refs was read; PARTIAL means one side or grep output only;
NOT FOUND means a searched term is absent on main and the search is quoted.

Main did its own 25 (ServerLogStore plus a maintenance page with SQLite
download and guarded restart and reset) and its own Batch G console lane.
The dropped line did the same areas independently, with different rule
choices in places. Nothing below was run: read-only review, no build,
no tests, per the brief.

## 1. Summary

Counts by class: COVERED 0, DIFFERENT 5, MISSING 7, OBSOLETE 5.
Counts by action: PORT 7, DECIDE 4, DROP 6.

Top 3 things to port, one line each:

1. Redact secrets from the server log copy and mask PINs set at runtime:
   main page can show reset codes and PINs verbatim.
2. Keep EF command chatter off the log copy: main has no filter, so the
   200-line ring fills with per-query lines within seconds.
3. Show a scenario AI share in the company table on load and lock those
   owner boxes: main applies shares at create but the screen shows stale
   owners until the trainer clicks Apply.
## 2. Table

| sha | subject | class | action | effort | conflict risk | evidence | main-side location | note |
|---|---|---|---|---|---|---|---|---|
| 4bf98c2 | redacting in-memory copy of recent log lines | MISSING | PORT | M | Low | VERIFIED | main ServerLogStore.cs | No mask, withhold, or secret list on main; see detail |
| 5ba2cf3 | the console server page | DIFFERENT | PORT | M | Medium | VERIFIED | main Components/Admin/AdminServer.razor | Port diagnostics subset onto main maintenance page |
| 8950bed | keep DB command chatter off the server page; Playwright walk | MISSING | PORT | S | Low | VERIFIED, walk PARTIAL | main Program.cs lines 117-119 | No EF filter on main; CSS wrap plus walk included |
| 3a3c1e4 | mask a registration PIN set while the host runs | MISSING | PORT | S | Low | VERIFIED | main Admin/RegistrationPolicy.cs | No pinSet callback on main; fold into the 4bf98c2 port |
| 63e7015 | Docs: server page in runbook and deployment notes; tick 25 | OBSOLETE | DROP | - | - | VERIFIED | main docs/deployment.md, trainer-runbook.md, activeContext.md | Describes the dropped read-only page; main documents its own page |
| 6d13430 | activeContext: 25 server page review | OBSOLETE | DROP | - | - | VERIFIED | main activeContext.md | Dropped-branch record; main console lane note stands |
| 2381e78 | activeContext: 25 gate note after merging main | OBSOLETE | DROP | - | - | VERIFIED | (none) | One-line gate relabel; nothing to carry |
| 6975d61 | Setup screen: intensity benchmark, AI distribution, currency per exercise | DIFFERENT | PORT | M | Medium | VERIFIED | main Components/Admin/AdminSetup.razor | Port auto-apply plus owner lock; rate and growth go to DECIDE |
| 5a830d9 | CurrencyDisplay carries an exercise own code, sign, rate | DIFFERENT | DECIDE | M | Medium | VERIFIED | main CurrencyDisplay.cs | Rate-plus-sign model versus main catalog-plus-decimals model |
| 874dbe6 | Screens and room messages write money in the run own currency | DIFFERENT | DROP | - | - | VERIFIED | main AdminLayout.razor, MainLayout.razor RunCurrency | Threading covered by RunCurrency; rate helpers depend on the 5a830d9 decision |
| a55ec1a | System info and console run page show benchmark, AI, currency | DIFFERENT | PORT | M | Low | VERIFIED | main SystemInfo.razor, Simulations/RunViews.cs | AdminRun part is missing; SystemInfo part extends main |
| 821ed4c | Review: setup applies a scenario AI share on load; labels reworded | MISSING | PORT | S | Low | VERIFIED, labels PARTIAL | main AdminSetup.razor OnInitializedAsync | Main applies at create only, not on screen load |
| 02d0765 | Docs: intensity benchmark, AI distribution, exercise currency | OBSOLETE | DROP | - | - | PARTIAL | main handover.md, trainer-runbook.md | Describes the dropped rate and growth model; main documents its own model |
| b7d6eef | Trainer runbook: Batches D and E | MISSING | DECIDE | M | Low | PARTIAL | main trainer-runbook.md | Reconcile with the rvreview lane before porting |
| 7f28708 | Tester guide: checks and known limits for Batches D and E | MISSING | DECIDE | S | Low | PARTIAL | NOT FOUND in main tester-guide.md | Fold into the same decision as b7d6eef |
| 1c015ce | Handover: where Batches D and E live and what is still open | MISSING | DECIDE | S | Low | PARTIAL | NOT FOUND in main handover.md | Fold into the same decision as b7d6eef |
| bf10ffa | activeContext: docs for Batches D and E review section | OBSOLETE | DROP | - | - | VERIFIED | main activeContext.md | Record only; salvage the found-not-fixed list, see detail |
## 3. Detail per DIFFERENT and MISSING commit

### 4bf98c2 redacting in-memory copy of recent log lines (MISSING, PORT)

Dropped: new Admin/RecentLog.cs, an ILoggerProvider keeping the newest lines
for the server page. Mail written by LoggingEmailSender is withheld whole
(that path carries password-reset codes); configured secret values are masked
longest-first; exceptions show their type only. Tests in
Admin/RecentLogTests.cs.

Main: ServerLogStore.cs is a bounded ring of plain strings (capacity 200).
Its logger logs every Information-plus line verbatim, with no secret list, no
mail withholding, no exception trimming. Grep for Mask, Withheld, SecretsOf,
AddSecret on main Web tree finds only unrelated reserve-withheld rows.

Recommendation: PORT by re-implementing the redaction inside ServerLogStore
(smallest diff, keeps main page and tests working) rather than swapping the
class. Effort M: the mail-category rule and SecretsOf connection parsing need
adapting to main Program.cs wiring. Bring over RecentLogTests, renamed.

### 5ba2cf3 the console server page (DIFFERENT, PORT subset)

Dropped: read-only /admin/server with ServerStatusReader plus
ServerStatusView: database reachability, started-at, uptime, exercises loaded,
version, runtime, OS, environment, database engine and size asked of the
database (SQLite page_count times page_size, PostgreSQL pg_database_size),
and the redacted log as a time/level/category/message table with refresh.
Triple-guarded for administrators: authorize policy on the page, layout
refusal, reader returns null to non-administrators. Tests in
Admin/ServerPageTests.cs and Components/ServerScreenTests.cs.

Main: AdminServer.razor is a maintenance page: health, version, provider,
database file size, live and saved runs, checked-at, plain log list, plus
SQLite download and guarded database-reset and restart actions backed by
Contracts/ServerMaintenanceContracts.cs. Main shows none of uptime,
started-at, runtime, OS, environment, and sizes the database from the file.

Recommendation: PORT the diagnostics subset (uptime/started-at, runtime, OS,
environment, DB-asked size, refresh) and the structured log table onto main
page; keep main download/reset/restart, which the dropped line never had.
Cherry-pick will not apply cleanly, so re-implement on main ServerStatusView
and AdminSession design. Effort M, conflict risk Medium. Bring the
reader-level tests that still fit; main ServerMaintenanceTests stay
authoritative for the maintenance actions.

### 8950bed keep DB command chatter off the server page (MISSING, PORT)

Dropped: logging AddFilter for RecentLog on Microsoft.EntityFrameworkCore at
Warning, a pre-wrap CSS rule for the log cell, a host test asserting EF lines
stay out, and Playwright axe plus phone-width walks covering /admin/server.

Main: Program.cs adds ServerLogStore with no category filter, so
Information-level EF command lines enter the 200-line ring and push the host
own lines out within seconds. NOT FOUND for any EntityFramework filter.

Recommendation: PORT the one-line filter plus the CSS wrap. Effort S,
conflict Low. The Playwright walk addition is PARTIAL (dropped walk file not
compared line by line against main walks); bring it if main walks do not
already visit /admin/server.

### 3a3c1e4 mask a registration PIN set while the host runs (MISSING, PORT)

Dropped: RegistrationPolicy takes an optional pinSet callback reporting every
PIN set from the console; RecentLog.AddSecret masks each one in all later
lines while earlier secrets stay masked. Test: masks a secret learned after
start-up and still masks the old one.

Main: RegistrationPolicy.cs has SetPin with no callback, called directly from
AdminSession; no masking layer exists anywhere on the log path. A PIN set
from the console reaches the log store verbatim, and any INFO line quoting it
is shown on the page. The brief asked to check this leak: VERIFIED, main
leaks it.

Recommendation: PORT together with 4bf98c2 (same change, same tests).
Effort S on top of 4bf98c2, conflict Low.
### 6975d61 Setup screen: intensity benchmark, AI distribution, currency (DIFFERENT, PORT subset)

Dropped: per-sector CarbonIntensityTarget, CarbonIntensityGrowth, AiShare,
AiDifficulty on the draft; Sector.AiCompanyCount helper (nearest whole company,
half away from zero); ScenarioLoader uses the helper; setup gains currency
code/symbol/rate boxes, intensity boxes with an IntensityToday hint, AI share
with a live company count, owner boxes locked for sectors with a share, and
ApplyAiShares re-run on sector change, company add/delete, and draft load.
Tests in SetupBatchGTests (four Facts).

Main: AdminSetup.razor has a currency select from a managed catalog
(AdminCurrencies, setup-currency-code plus ApplyCurrency), an
IntensityBenchmark box with no growth and no today-hint, an AiShare box with
a manual per-sector Apply button, and ApplyAllAiDistributions called only at
CreateAsync. Main has no ExchangeRate, no IntensityGrowth, no AiCompanyCount
(grep NOT FOUND for all three), no owner locking, and no apply on load:
OnInitializedAsync loads the draft without applying, so a scenario arriving
with a share shows stale owners until the trainer clicks Apply (the run
itself is still correct at create).

Recommendation: PORT the screen-honesty mechanics (apply on load and on
company/sector edits, owner locking, AiCompanyCount helper, today-hint) with
their SetupBatchGTests; re-implement on main draft field names
(IntensityBenchmark, not CarbonIntensityTarget). Do NOT port the free-text
code/symbol/rate boxes or the growth box: those belong to the currency-model
and growth DECIDEs below. Effort M, conflict Medium (AdminSetup.razor
diverged). Engine dependency: intensity growth needs rvengine-lane support,
which main Sector lacks.

### 5a830d9 CurrencyDisplay carries exercise code, sign, rate (DIFFERENT, DECIDE)

Dropped: CurrencyDisplay gains Rate, Symbol, IsExercise, and For(rules,
host): the exercise currency where it names one, else the host. An exercise
currency writes its sign before the number and its code after, converts at
its rate, and drops cents when a shown unit is worth a hundredth of an engine
unit or less. The host currency reads as before. Tests in
CurrencyDisplayTests.cs.

Main: CurrencyDisplay.cs has ForExercise(code, symbol, decimals): no rate, no
sign-before and code-after rule, no cents-dropping; decimals come from the
managed currency list (App_Data/currencies.json, removable only when unused).
Conversion stays a host display choice (USD/VND at VndPerUsd); an exercise
currency assumes amounts are already written in it.

Which is closer to CarbonSim: neither is dictated by the research material;
both are owner-model choices. The dropped rate model fits scenarios written
in engine dollars and shown in another currency; main catalog model fits
exercises authored directly in their currency with audited decimal handling.
The owner must choose in one line: keep main catalog model (DROP this
commit), or adopt per-exercise rate conversion (PORT, Effort M, touching
CurrencyDisplay, RunCurrency, and the catalog page).

### 874dbe6 screens and messages in the run own currency (DIFFERENT, DROP)

Dropped: PlayerView and AdminRunDetail carry the run CurrencyDisplay; every
money figure, price box, collar and compliance line goes through it; Display
host-wide Money helpers are removed so no screen can skip the run currency;
the rules panel names the currency with sign and rate. Tests:
ExerciseCurrencyScreenTests plus ExerciseCurrencyHostTests.

Main: the same behavior through a different design: RunCurrency cascading
components in AdminLayout and MainLayout scope Display.Currency (ambient
AsyncLocal) per render, so every screen already reads the run code and
symbol. Main host-wide helpers stay, reading the scoped value.

Recommendation: DROP the structural change (covered, and main design is
deliberate: the Display comment cites threading a currency through every
screen as the avoided alternative). If the 5a830d9 decision goes for the rate
model, port only the rate-aware display helpers (CurrencyName, ExchangeRate,
sign placement) then. Main already has RunCurrencyTests,
ExerciseCurrencyDisplayTests, CurrencyConsoleTests.

### a55ec1a System info and run page show benchmark, AI, currency (DIFFERENT, PORT)

Dropped: RunViews builds a SectorSettingsView per sector (HasBenchmark,
HasAi, benchmark with growth, AI count with difficulty); SystemInfo adds
benchmark and AI columns only where some sector sets them, and names the
exercise currency with its rate; the console run page lists the same among
the run parameters. Tests in SystemInfoBatchGTests plus BatchGHostTests.

Main: SystemInfo shows an IntensityBenchmark column (N2, no growth) only
where set, and currency as code plus symbol in parentheses -- but no AI
column, no growth, no rate. AdminRun.razor shows no benchmark, AI
distribution, or currency at all (VERIFIED: grep for those terms in the file
is empty). RunViews.cs has only YearOf plus Reserve; SectorSettingsView is
NOT FOUND on main.

Recommendation: PORT: the AdminRun parameter rows (missing outright), the AI
column and growth-aware benchmark formatting on SystemInfo, and the
SectorSettingsView plus Display.Benchmark and Display.SectorAi helpers with
SystemInfoBatchGTests. Effort M, conflict Low (additive columns). Growth
display waits on the same engine support as 6975d61.

### 821ed4c setup applies scenario AI share on load (MISSING, PORT)

Dropped: ApplyAiShares after SetupDraftAsync and after scenario load/upload,
so owners show the run result immediately; rewords the currency code and rate
labels away from catalog text; clarifies the Sector benchmark doc (ignores the
allocation factor, not bounded by the cap).

Main: no apply on either load path (VERIFIED at OnInitializedAsync and the
surrounding load code); only the manual button and create-time
ApplyAllAiDistributions. Main labels and Sector doc were not compared line by
line (PARTIAL): main Sector.cs benchmark comment is an allocation assumption
without the ignores-factor/unbounded sentence.

Recommendation: PORT the two ApplyAiShares call sites (the core of top-3 item
3) plus the Sector doc sentence; take the label reword only if main labels
still repeat catalog text. Effort S, conflict Low. Tests: the dropped
SetupBatchGTests addition asserting owners on load.

### b7d6eef, 7f28708, 1c015ce docs for Batches D and E (MISSING, DECIDE)

Dropped: runbook sections 2.4 (carry-over plus reserve with a worked year
end), 4.1 (console menu page by page, both languages), 5.1 (player-visible
Batch D/E features plus open limits); tester-guide section 10 (checks plus
known limits); handover section-5 paragraphs (where the batches live,
assumptions, what is open). The bf10ffa record notes live Playwright
verification and a found-not-fixed list.

Main: PARTIAL comparison only. Main runbook documents carry-over and reserve
inline and its Batch G additions, but grep finds no 2.4/4.1/5.1-style Batch
D/E sections, no section 10 in the tester guide, and no Batch D/E passage in
the handover -- all NOT FOUND by the quoted searches. Whether main covers
the same ground elsewhere was not verified page by page.

Recommendation: DECIDE, owned jointly with the rvreview lane: the docs
describe Batch D/E behavior, so they can only be ported once the lane decides
which Batch D/E code lands. Do not port blindly now. Effort M/S/S
respectively once unblocked.

### Commits needing no detail (OBSOLETE, DROP)

63e7015 documents the dropped read-only server page and ticks 25 in
activeContext. Main documents its own maintenance page and its own 25 state.
The dropped wording would misdescribe main page. DROP.

6d13430 and bf10ffa are activeContext review records of dropped branches;
main lane notes stand in their place. DROP, with one salvage: bf10ffa found-
not-fixed list (carry-over removals reach no screen/report/CSV; new rules
absent from the rules panel and unchangeable mid-run; AllOrNone versus
FillOrKill reading the same No; cancelled all-or-none market order reporting
only Order sent) is still worth checking against main -- hand it to the
owner or the rvreview lane rather than porting the record.

2381e78 is a one-line gate relabel after a merge. DROP.

02d0765 documents Batch G with the dropped model (free-text code/sign/rate,
intensity growth, auto-locking owners). Main documents its own model in
handover, trainer-runbook, and tester-guide. Porting the text would
contradict main screens. DROP.

## 4. DECIDE list for the owner

1. Currency model: keep main managed currency catalog (code, symbol, decimals,
   no conversion) or adopt the dropped per-exercise rate model (free-text
   code, sign, rate with conversion)? One line: catalog means exercises are
authored in their own currency; rate means scenarios stay in engine dollars
and convert at display time.
2. Batch D/E docs trio (b7d6eef, 7f28708, 1c015ce): port after the rvreview
   lane settles which Batch D/E code lands, or drop if main docs already
   cover it -- needs the page-by-page comparison this review did not do.
3. Intensity growth (yearly change in the benchmark): dropped setup and
display assume engine support main Sector lacks. If wanted, task the
rvengine lane; otherwise drop the growth boxes and keep main static
benchmark.

## 5. Suggested order to port

1. 4bf98c2 plus 3a3c1e4 (secret redaction, security first), with RecentLogTests.
2. 8950bed (EF filter plus CSS wrap; confirm the Playwright walk gap).
3. 821ed4c (apply-on-load call sites plus Sector doc sentence).
4. 6975d61 subset (owner locking, company-count hint, AiCompanyCount,
   IntensityToday hint; skip rate and growth boxes pending decisions).
5. a55ec1a (AdminRun rows, AI column, benchmark/AI helpers with
   SystemInfoBatchGTests).
6. 5ba2cf3 subset (diagnostics and structured log table on main page).
7. Owner decisions (section 4) before any currency-rate or docs port.

