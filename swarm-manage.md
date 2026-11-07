# Lane manage: I6 transfers, admin #38, #39 tail, #25 tail

Worktree C:\Users\tukum\Downloads\csim-swarm\manage, branch `swarm/manage`, 2026-11-07.
Four items, each committed on its own (`2201d62`, `60874b0`, `5391bb2`, `30345b9`). The golden did
not move: `tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md` is untouched and
`The_seeded_run_still_matches_the_golden` passes.

## 1. I6 - transfers between a company's units

**Which reading, and why.** The brief offers two: per-unit holdings with per-unit compliance, or a
per-unit allocation of the company's holdings used at surrender. The engine keeps every balance at
company level (`Market/AllowanceLedger.cs` keys on `(CompanyId, Product)`; `Allocation/Standing.cs`
computes a company's obligation; `Compliance/ComplianceRegister.cs` plans and settles per company),
so the first reading would rewrite the ledger, allocation, auction settlement, exchange, OTC and
compliance. The second fits with no change to any figure: each unit is **allotted** a share of what
its company holds, and the year end draws its surrender out of the units that hold it.

**What was built.**

- `Engine/Market/UnitAllotments.cs`: the per-unit share, with `Allotted(unit|company, product)`,
  `For(company)` for screens, `Unallotted(company, product)`, `Allot`, `Move` and `DrawDown`. The
  assumption is stated in the class comment: the original's Company Management moves instruments
  between a company's units; the clone keeps compliance at company level, so the smallest change is
  the allotment the surrender is drawn against, and tonnage a company buys outside a year's
  allocation stays unallotted and covers whichever unit needs it.
- `AllowanceLedger.GrantFreeAllocation` allots each unit its `FreeAllocationFor(unit, year)` and its
  `OffsetSupplyFor(unit, year)`. A penalty debit is spread across the units by the same fraction, and
  a rounding remainder stays with the company, so allotments can never exceed what the company holds.
- `ComplianceRegister` draws the surrendered offsets, allowances, forfeits and over-limit offsets
  down out of the units in company order. The amounts are untouched, so the year end, its reports and
  the golden are exactly what they were.
- `SimulationRun.TransferBetweenUnits(from, to, product, volume)`: refuses two companies
  ("one company's own units"), more than the unit holds ("holds only N"), a settled year, no year
  under way, and a zero or fractional tonne.
- Persistence: `UnitAllotmentsSnapshot` on `SimulationSnapshot` (an optional `init` property, so an
  older save reloads with no allotments), a `UnitAllotments` table (record + configuration in
  `Data/Persistence/AllotmentRecords.cs`), mapper both ways, migration `20261107092812_UnitAllotments`.
- Player: `PlayerView.UnitHoldings` (init-only, empty for a one-unit company and before year 1),
  built in `PlayerSession.BuildUnitHoldings`, and the Company Management card with each unit's
  obligation, allotted allowances, allotted offsets, held, and a transfer form (product, from unit,
  to unit, volume) that goes through `IPlayerSession.TransferHoldingsAsync` to
  `SimulationRegistry.TransferHoldingsAsync`, which refuses a unit of another company.
- Admin: the console's Units report gains **Allowances allotted** and **Offsets allotted** columns
  (`AdminUnitView.AllowanceAllotted`/`OffsetAllotted`).

**Tests** (each seen red before it passed):

- `Engine.Tests/Compliance/UnitAllotmentTests.cs` (9): first run was red (compile: no
  `Simulation.Allotments`, no `TransferBetweenUnits`), then 8/9 with the snapshot test red on a
  fixture that has no offset supply, fixed to move allowances; 9/9 green. Covers the free-allocation
  split, the offset split, a transfer moving nothing out of the company, the three refusals, the
  fractional/zero refusal, the surrender drawing the units down, and the save/reload round trip.
- `Data.Tests/UnitAllotmentRoundTripTests.cs` (1): red twice on its own inline scenario (a sector
  with no abatement option, then a company with no overdraft limit), green after the scenario was
  fixed; asserts the transferred tonnage is still on the second unit after a real SQLite save/load.
- `Web.Tests/Components/UnitTransferScreenTests.cs` (3) and
  `Web.Tests/Simulations/PlayerRuleVerbsTests.A_player_moves_holdings_between_their_own_units_and_not_to_another_companys`
  (1): written after the engine was green and green on their first run (they compile against the
  finished API, so there was nothing left to fail first). They cover the card, the form's default
  from/to and the sent volume, the one-unit company, the host-level transfer and the
  `UnauthorizedAccessException` for another company's unit.

**Assumptions.** Compliance stays at company level (above). A transfer moves the from-unit's share
only, so a company that has sold everything and bought fresh tonnage cannot move the purchase
between units until a new year allots it. Transfers are allowed when the year is paused, halted or
running and refused once it is settled.

**What moved on screen.** A new Company Management card for companies with two or more units. The
shipped scenario has one unit per company (242 units in 242 companies), so the demo shows nothing
new; the console's Units report gains two columns whose values equal the unit's free allocation at
the start of a year and drift apart as units trade.

**Left out.** Bots do not transfer (they never did; no bot reads the split). Nothing moves to a
company that has one unit.

## 2. Admin #38 - currency manager

**What was built.** `Web/Currency/ExerciseCurrencyCatalog.cs`: the currencies an exercise can be set
to (code, sign, decimals), kept in `App_Data/currencies.json` (options override
`CarbonSim:CurrenciesFile`), re-read when the file changes, with dollars ($, 2) and dong (0) as the
list a host that has never configured one offers. `AddAsync`, `UpdateAsync` and
`RemoveAsync`; removal is refused while a saved or live run plays in the currency, and the last
currency can never go. Codes are 2-8 letters, signs at most 4 characters, decimals 0-4 (the engine's
own limits).

- Console page `/admin/currencies` (`Components/Admin/AdminCurrencies.razor`, link on the nav): the
  list with an **In use** pill, an editable sign and decimals per row with Save and Remove, and an add
  form. A player sees the access-denied message.
- `IAdminSession`/`AdminSession`: `CurrenciesAsync` (null for a non-admin), `AddCurrencyAsync`,
  `UpdateCurrencyAsync`, `RemoveCurrencyAsync`; the in-use set is every live run's
  `Parameters.CurrencyCode` plus every saved run's (the repository's summary now carries it).
- The setup screen's currency box is now a select over the list (`#setup-currency-code`), and picking
  one takes its sign; a draft carrying a code the list no longer has still shows that code.
- `CurrencyDisplay.ForExercise` takes the catalog's decimals and `Price` uses them; `RunCurrency`
  looks the catalog up through `IServiceProvider`, so a render without one keeps the old rule
  (dollars two places, dong none).

**Tests.** `CurrencyCatalogTests` (7) and `CurrencyConsoleTests` (5) were written first and were red
on their first run: the list came back empty (a file-stamp sentinel that never loaded) and `zz` was
accepted as a language; both fixed (sentinel `long.MinValue`, the code checked against the machine's
culture set), then green. `SetupDepthTests.The_currency_picker_offers_the_console_list_and_takes_the_sign_of_the_one_chosen`
was red for the same empty list, then green. The gap caught here is real: without the first-run red
the manager would have shipped an empty picker.

**What moved on screen.** The setup's currency code is a select rather than free text (the sign box
stays editable); per-tonne prices use the currency's decimals. With the shipped list nothing else
changes: dollars stay two places.

**Left out.** The decimals shape prices only; whole amounts keep `N0`/`N2` as before, so a
zero-decimal currency still writes a whole amount the same way.

## 3. Admin #39 tail - add a language, upload a glossary

**What was built.**

- `Localization/ExerciseLanguages.cs`: the host's languages, English and Vietnamese plus added ones,
  with the very list object the localization middleware holds (`Program.cs` configures
  `RequestLocalizationOptions` from `ExerciseLanguages.Cultures`), so a language added on the console
  is accepted by the culture cookie on the next request without a restart.
- `TranslationOverrideService`: `Languages()` (English, Vietnamese, then the cultures in the override
  file, which is what says an added language exists) and `AddLanguageAsync(code)` (2-3 letters, a
  culture this machine knows, not already there) writes a full set of overrides from the English
  wording; `SetAsync` now accepts any of the host's languages.
- Translations page: a **Language to edit** select, an **Add language** box, and one editable value
  column for the chosen language (English is edited by choosing it; the shipped English is always
  shown beside it). Ids stay `#translate-<culture>-<key>` so the Vietnamese column keeps its old id.
- `Localization/GlossaryService.cs` + the page's **Glossary file** card: Download writes JSON of each
  language's `{term, definition}` list (the uploaded file where there is one, otherwise the shipped
  vocabulary with the trainer's overrides), through the existing `carbonsimDownload` helper; Upload is
  size-capped (256 kB) and validated (a language the host offers, 1-200 terms, term 1-80 characters,
  definition 1-800, no duplicate term), listing every problem at once and leaving the old file alone.
- `Components/Pages/Glossary.razor` shows the uploaded terms for the reader's language, and the
  shipped vocabulary where the file has none.
- `LanguageSwitch` loops the host's languages: English and Vietnamese through their own resource
  keys, an added one through its culture's own name.

**Tests.** `TranslationOverrideTests` (+3), `TranslationPageTests` (+2), `GlossaryServiceTests` (7),
`LanguageSwitchTests` (2) and the culture-switch page lists. The glossary tests were red on their
first run - the JSON came back with empty terms - fixed first by case-insensitive/camel-case
options, then by reading the file with `JsonDocument` (exact field reads, either capitalisation),
after which all seven pass. The `zz` language test was red while unknown codes were accepted. The
two full-suite failures this lane caused (`LocalizationTests`, `ShellTests` expecting exactly two
languages) came from adding languages to a static list; the list is now per host
(`ExerciseLanguages`, registered as a singleton), and those tests pass again.

**What moved on screen.** The translations table edits the chosen language (default Vietnamese) and
shows the shipped English beside it; the switch is built from the host's list (the same two links by
default); the server page and nav gain their cards/links.

**Left out.** No "remove language" control (a code nothing uses is harmless, and clearing its keys
leaves English); no per-language glossary deletion beyond uploading a new file; the glossary upload
replaces the whole file rather than merging.

## 4. Admin #25 tail - database download

**What was built.** `GET /api/admin/database` behind the administrator policy
(`Endpoints/AdminEndpoints.cs`), backed by `Infrastructure/DatabaseBackup.cs`: a `VACUUM INTO` copy
beside the host (SQLite's online copy, the same drill `Data.Tests/SqliteBackupRestoreTests` proves is
readable while the host writes), streamed as `application/vnd.sqlite3` and deleted when the download
closes (`FileOptions.DeleteOnClose`). A non-SQLite host gets 400 with "The database download needs
the SQLite store; this host runs on ...". The server page's new card carries the link and one line
saying restarting the server and resetting the database are deliberately not offered.

**Tests.** `AdminEndpointTests` (+3): an administrator downloads a file that starts with
`SQLite format 3` and is not empty; a player gets 403; an anonymous caller gets 401; and
`DatabaseBackup.RefusalFor` names the SQLite store for Postgres. `ServerPageTests` (+1) checks the
link and the note. The player test was red on its first run because another test in the class had
already claimed that company (409); both now accept either registration outcome before signing in.

**What moved on screen.** A download card on /admin/server.

**Left out.** Restart and reset, as the brief says; the page says so in one line.

## Gate (after the last edit)

Run one at a time through `build-lock.ps1`:

| Command | Result |
|---|---|
| `dotnet build CarbonSim.sln` | 0 warnings, 0 errors |
| `dotnet format CarbonSim.sln --verify-no-changes` | exit 0 |
| `dotnet test tests/CarbonSim.Engine.Tests` | 516 passed, 0 skipped, 0 failed |
| `dotnet test tests/CarbonSim.Data.Tests` | 31 passed, 0 failed |
| `dotnet test tests/CarbonSim.Web.Tests` | 479 passed, 1 skipped (LoadFullTests, by design), 0 failed |

Baseline on `swarm/integration` was Engine 507, Data 30, Web 443 + 1 skipped; this lane adds 9
engine, 1 data and 36 web tests. The golden is unchanged.

## Re-score against the recount rows

| Item | Recount row | Was | Now |
|---|---|---|---|
| I6 transfers between units | "company-level holdings, no step" | PARTIAL | **MATCH** |
| Admin #38 currency manager | "per-run currency; no manager UI by design" | PARTIAL | **MATCH** |
| Admin #39 add language / upload glossary | "no AddLanguage/upload" | PARTIAL | **MATCH** |
| Admin #25 database download | "Saved exercises load/delete" | PARTIAL | **MATCH** |

Console arithmetic if these four are counted: 34.0 -> 36.0 of 39 (87.2% -> 92.3%). The I6 row moves
rules to 97.0/99 + 1 = 97.0 of 99 (98.0%).

## Notes for the coordinator

- Migration `20261107092812_UnitAllotments` is the only schema change; the snapshot was regenerated
  off `swarm/integration`'s model, so a snapshot reconciliation across lanes should treat it as one
  new table and no column changes.
- `SimulationSummary` (Data) gained an optional `CurrencyCode` (default "USD"), and
  `AdminSession`'s constructor gained an optional trailing `ExerciseCurrencyCatalog`, so existing
  call sites and tests compile unchanged.
- `docs/trainer-runbook.md` gained 2.4 (languages and glossary) and two recovery bullets (the
  exercise's currency, the database copy).
- Files touched in this lane that another lane may also touch: `Program.cs` (three registrations),
  `CarbonSimHostOptions.cs` (three file paths), `SharedStrings.resx`/`.vi.resx` (30 keys),
  `Components/Admin/AdminNav.razor` (two links), `tests/.../AdminFixture.cs` (stub currencies),
  `tests/.../ScreenFixture.cs` (stub transfer). Keep them additive on merge.
