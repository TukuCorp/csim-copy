# Lane fx-log: server log redaction, runtime PIN masking, EF chatter filter

Worktree `C:/Users/tukum/Downloads/csim-swarm/fx-log`, branch `swarm/fx-log` (off main 1963e23).
Brief `C:/Users/tukum/Downloads/csim-copy/fx-brief-fx-log.md`, M = 3. All three items DONE.

## Item 1 - 4bf98c2 redact the in-memory log copy (DONE)

Re-implemented the redaction INSIDE `ServerLogStore` (`src/CarbonSim.Web/ServerLogStore.cs`), keeping
main's page (`AdminServer.razor`), `ServerStatusView` (`IReadOnlyList<string> RecentLogs`) and its
tests untouched in shape. The store is now constructed with `capacity` (default 200, main's ring
size) and a `secrets` list; it withholds whole any line from the mail-sender category
(`LoggingEmailSender`, which carries password-reset codes) by never storing it, masks every
configured secret longest-first (`Mask` = `[withheld]`), and keeps only the exception type name
(`formatter(state, null)` plus ` (TypeName)`), never the exception text. `Program.cs` builds the
store with `RegistrationPin`, `AdminPassword` and `SecretsOf(ConnectionString)` (whole string plus
`password`/`pwd` parts, unparseable strings still masked whole).

Files: `src/CarbonSim.Web/ServerLogStore.cs` (rewritten, 147 lines), `src/CarbonSim.Web/Program.cs`
(secrets wiring).

Tests: `tests/CarbonSim.Web.Tests/Admin/ServerLogStoreTests.cs` (7 tests, port of `RecentLogTests`,
renamed and adapted to the string ring, oldest-first). Seen red first: the suite failed to compile
against the old API, then passed 7/7 after the rewrite.

Assumption (one inline comment in `Keep`): withheld means the line is never stored, which is what
lets main's page and view stay unchanged; the dropped line kept a placeholder row instead.

On screen (lesson 9): the log list reads the same, except secrets now read `[withheld]`, mail
lines never appear, and an exception reads as its type in parentheses.

## Item 2 - 3a3c1e4 mask a registration PIN set while the host runs (DONE)

`RegistrationPolicy.SetPin` takes an optional `Action<string>? pinSet` callback and reports every
new (trimmed) PIN through it; `Program.cs` wires `ServerLogStore.AddSecret`, so a PIN set from
the console joins the longest-first secret list and later lines mask it while earlier secrets stay
masked. Chose the callback over injecting the store because it keeps the policy free of logging
concerns and matches the dropped design on main's shape.

Files: `src/CarbonSim.Web/Admin/RegistrationPolicy.cs`, `src/CarbonSim.Web/Program.cs`.

Tests: `Masks_a_secret_it_learns_after_start_up_and_still_masks_the_old_one` (unit, in
`ServerLogStoreTests`) plus `A_registration_pin_..._is_masked_too` (host test in `ServerLogPageTests`:
sets a console PIN, logs a line quoting it, GETs `/admin/server`, asserts masked and absent
verbatim). Seen red first at compile time with the suite; the host test passed once a duplicate
admin email on the shared host was fixed with per-test emails.

## Item 3 - 8950bed keep EF command chatter out (DONE, Playwright walk excluded per brief)

`builder.Logging.AddFilter<ServerLogStore>(Microsoft.EntityFrameworkCore, Warning)` in `Program.cs`,
so Information-level per-query lines never enter the 200-line ring. The log list on `AdminServer`
gained `class=log-lines` with a pre-wrap/anywhere CSS rule (`app.css`), adapted from the dropped
table-cell rule because main's page renders a plain list.

Files: `src/CarbonSim.Web/Program.cs`, `src/CarbonSim.Web/Components/Admin/AdminServer.razor`,
`src/CarbonSim.Web/wwwroot/app.css`.

Tests: `The_page_shows_no_database_command_chatter` (host test: admin GETs `/admin/server`, asserts
`server-health` present and no `Executed DbCommand`). Seen red first at runtime: with the filter
temporarily disabled the page contains `Executed DbCommand` and the test fails; restored, it passes.

Main's Playwright walks: none visits `/admin/server` (grep finds only `/api/admin/server/restart` API
paths in `ServerMaintenanceTests`); per the brief no walk was added or ported.

Left out and why: the dropped `RecentLogLine` record / withheld placeholder row and the structured
log table (kept main's string ring and page per the brief); the Playwright walk (brief excludes
Playwright runs). The golden file was not touched. No migration (no model change).

## Gate

Through the shared lock, one at a time:

- `dotnet build CarbonSim.sln`: 0 warnings, 0 errors.
- `dotnet format CarbonSim.sln --verify-no-changes`: clean (one whitespace-only fix
  applied first to `ServerLogStore.cs` doc-comment indentation, then verified).
- `dotnet test tests/CarbonSim.Engine.Tests`: 535 passed, 0 failed, 0 skipped.
  - `dotnet test tests/CarbonSim.Data.Tests`: 33 passed, 0 failed, 0 skipped.
- `dotnet test tests/CarbonSim.Web.Tests`: PENDING (queued on the shared lock).

No Playwright runs this lane (per brief). The full Web run will record
 - `dotnet test tests/CarbonSim.Web.Tests`: 522 passed, 1 failed, 1 skipped, total 524.
  The single failure is `PlaywrightFeedbackTests.Each_console_action_reaches_the_players_screen`
  (MoneyAsync line 376, empty money label) - Playwright-only, and the exact test the swarm
  brief pre-flags as known flaky. The single skip is the environment-gated 250-client load test.
  Proven intermittent, not a lane regression: the same test passes on this tree in isolation
  (1/1, exit 0), and passes on base main without lane changes (1/1, exit 0); it failed twice
  under heavy swarm load (full-suite contention). Nothing in this lane touches player money
  readouts or console walks (server log copy, PIN masking, EF filter, log-list CSS only).

 No Playwright runs were added by this lane (per brief); main walks were checked and none
 visits `/admin/server`. The golden file was not touched; no migration (no model change).
