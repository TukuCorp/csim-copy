# Swarm lane finish: B3 and admin #25 (restart and reset)

Branch `swarm/finish`, worktree `C:\Users\tukum\Downloads\csim-swarm\finish`. Both brief items are done, gate is green, two commits plus this report are on the branch. Nothing was pushed.

## Item 1 - B3: the method of allocation cannot be adjusted

Conservative reading built: the per-unit `AllocationFactor` stays exactly as it is (engine untouched, golden untouched) and is pinned as scenario data, like baseline emissions - not an administrator control. The setup screen and every console page offer no control that edits a unit's allocation factor or the allocation method; System info states the method as fixed text; the scenario notes and handover say the same in our own words.

What was built:

- `AllocationMethodPinTests` (bUnit): renders AdminSetup plus AdminRuns, AdminServer, AdminRun, AdminReports, AdminSurrender, AdminMarkets, AdminCurrencies, AdminFines, AdminAutoTrade, AdminAbatement, AdminMessages, AdminModifications, AdminOffsets, AdminShocks, and fails if any `input`/`select`/`textarea` has an id or name matching allocation-factor or allocation-method. AdminTranslations is deliberately out of the scan: it is a generic editor of display words for every resource key, so it trivially contains inputs named after the new labels; it edits no scenario data and no ETS behaviour.
- `ScenarioDraftAllocationTests`: a download-then-upload round trip (`Parse` -> `ToJson` -> `Parse`) keeps 0.9444, 1.5, and absent factors unchanged, and the round-tripped JSON still loads in `ScenarioLoader`.
- `AllocationMethodDisplayTests`: System info shows the fixed allocation-method line, in English and (under `vi-VN`) in Vietnamese.
- SystemInfo.razor gained one row (`AllocationMethod` label, `AllocationMethodFixed` value, element id `system-allocation-method`).
- `scenarios/vietnam-2024.json` `notes` gained one sentence stating the factor is scenario fiction (one-line diff, JSON re-validated).
- `docs/handover.md` gained the fixed-allocation paragraph and the Server page sentence now describes the guarded reset/restart.

Files touched: `tests/CarbonSim.Web.Tests/Components/AllocationMethodPinTests.cs` (new), `tests/CarbonSim.Web.Tests/Admin/ScenarioDraftAllocationTests.cs` (new), `src/CarbonSim.Web/Components/Pages/SystemInfo.razor`, `src/CarbonSim.Web/Admin/ScenarioDraft.cs` (assumption comment only), `scenarios/vietnam-2024.json` (notes only), `docs/handover.md`, `src/CarbonSim.Web/Resources/SharedStrings.resx` + `SharedStrings.vi.resx` (4 allocation keys plus the reworded download hint).

Red first: the pin test was proved biting by adding a throwaway `throwaway-allocation-factor` input to AdminSetup (test failed), then removing it (test passed). The display tests fail without the SystemInfo row (`#system-allocation-method` missing). The draft round trip passes as a characterisation pin; the behaviour it pins already held.

Assumption (one code comment, in `ScenarioDraft.cs` on `DraftUnit.AllocationFactor`, reversible): the factor is scenario fiction like baseline emissions, not an administrator control. If the owner later wants it editable, delete the pin test and bind the field in AdminSetup.

Screen/golden movement (lesson 9): System info gained one row; nothing else on screen moved; the golden did not move (no engine or numeric change; the Engine suite with its golden comparisons is green).

Left out: no migration (no model change); AdminTranslations excluded from the scan for the reason above.

## Item 2 - admin #25: guarded restart and reset

Both live on the existing server page and endpoints, admin only, guarded by confirmation words.

What was built:

- Reset (`POST /api/admin/database/reset`, `IAdminSession.ResetDatabaseAsync`): the word must be RESET (case-sensitive, 400 otherwise, nothing changed). It refuses with 409 while any live exercise is on the shelf, reporting the count (`AdminBusyException`, lesson 2). Otherwise it takes a consistent backup first (`DatabaseBackup.CopyToFolderAsync`, the existing `VACUUM INTO` copy, now into `App_Data/backups/` with a timestamped `carbonsim-backup-*` name) and returns the file name, then deletes every saved exercise; the runs list is empty afterwards. Non-SQLite providers are refused with the existing `RefusalFor` message.
- Restart (`POST /api/admin/server/restart`, `IAdminSession.RequestRestartAsync`): the word must be RESTART (400 otherwise). The session calls `StopApplication` on the lifetime it is handed; the endpoint hands it a `DeferredStopLifetime` so the host stops only after the response is sent. The page says to start the host again with `scripts/run-demo.ps1` or the service manager.
- `AdminServer.razor` gained two cards (word box + button + beside-the-box message each). Wrong words show the mismatch line; a blocked reset reports the live count; a reset names its backup file; a restart names the way back up. All copy is resx-keyed in both languages.
- `scripts/run-demo.ps1` now loops: a clean host exit (a console restart) starts the host again in the same data folder; Ctrl+C, a crash (non-zero exit), or a `stop-host` file in the data folder ends the script (the file is deleted as it stops). Documented in `docs/deployment.md`.
- `DatabaseBackup.CopyAsync` keeps its signature and behaviour; the copy core moved into `CopyToFolderAsync`.

Files touched: `src/CarbonSim.Web/Admin/IAdminSession.cs`, `AdminSession.cs`, `AdminView.cs` (`ResetDatabaseResult`, `AdminBusyException`), `Endpoints/AdminEndpoints.cs`, `Infrastructure/DatabaseBackup.cs`, `Contracts/ServerMaintenanceContracts.cs` (new), `Components/Admin/AdminServer.razor`, resx both languages (10 server keys plus reworded `DownloadDatabaseHint`, which no longer claims reset/restart are absent), `scripts/run-demo.ps1`, `docs/deployment.md`, `docs/handover.md`, `tests/.../AdminFixture.cs` (stub session methods plus a stub host lifetime), `tests/.../ServerPageTests.cs` (refreshed stale expectation), `tests/.../Admin/ServerMaintenanceTests.cs` (new), `tests/.../Components/ServerMaintenancePageTests.cs` (new).

Tests added, each seen red first:

- `ServerMaintenanceRefusalTests` (7): player 403 and anonymous 401 for both endpoints; wrong reset word 400 with nothing changed; wrong restart word 400; reset with a live exercise 409 naming the live state with nothing changed. Red as compile errors (`RequestRestartAsync` missing) before the implementation existed.
- `ServerMaintenanceResetTests` (1, own temp-SQLite host): correct word returns 200 with a backup file name, exactly one `*.sqlite` backup exists in `App_Data/backups`, the repository is empty, and the runs list no longer names the exercise. Red first: 409 in development, which exposed that the test host boots with its demo exercise on the shelf - the test now unloads the shelf first, as a trainer would.
- `ServerRestartSessionTests` (3, fake `IHostApplicationLifetime`): right word calls `StopApplication` once; wrong word throws and never stops; a non-admin throws and never stops. Red as compile errors before the session method existed.
- `ServerMaintenancePageTests` (6, bUnit): boxes and buttons present; reset names the backup; wrong words report beside their own box; live-run refusal reports the count; restart reports the way back up.

Assumptions: reset refuses on ANY live run, including a Pending demo exercise on the shelf (strict reading of "loaded and running"; the message reports the count so the trainer unloads first). Backup folder is `App_Data/backups/` under the content root. A correct-word restart over HTTP is covered at session level, not end to end (stopping the shared test host would kill the suite).

Screen/golden movement (lesson 9): server page gained two cards; download hint reworded; run-demo banner names the stop file. The golden did not move.

Left out and why: no end-to-end correct-word restart over HTTP (would stop the test host); no unload-all button on the server page (unloading stays in Saved exercises, one control per state); Postgres reset refused with a message (`VACUUM INTO` is SQLite-only); no migration (no model change).

## Gate (through the build lock, one at a time)

- `dotnet build CarbonSim.sln`: 0 warnings, 0 errors.
- `dotnet format CarbonSim.sln --verify-no-changes`: clean (exit 0; the fixer reordered imports in the new pin test, amended into its commit).
- `dotnet test tests/CarbonSim.Engine.Tests`: 535 passed, 0 skipped (baseline 535 + 0).
- `dotnet test tests/CarbonSim.Data.Tests`: 33 passed (baseline 33).
- `dotnet test tests/CarbonSim.Web.Tests`: 514 passed, 1 skipped, 0 failed (baseline 493 + 1; +21 new tests, all mine; the known memory-pressure Playwright test passed in this run).

## Proposed re-score

- B3 (rules): PARTIAL -> MATCH. The method of allocation cannot be adjusted anywhere in the product now; the factor remains as scenario data by measurement (removing it breaks the envelopes), pinned by tests, with the assumption marked for owner review.
- Admin #25 (console): PARTIAL -> MATCH. The server surface now has health, version, database size, logs, run counts, database download, guarded database reset (backup first, refused while live), and guarded server restart (stop after response, documented restart path).

## Commits on swarm/finish (not pushed)

- `33329e9` B3 allocation method pinned as scenario fiction (finish lane)
- `f9276e1` Admin 25 guarded restart and reset on the server page (finish lane)
- this report follows as its own commit.
