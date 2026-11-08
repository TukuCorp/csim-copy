# Brief fx-log: stop secrets and noise reaching the server log copy

Worktree: C:\Users\tukum\Downloads\csim-swarm\fx-log (branch swarm/fx-log, off main 1963e23). First read C:\Users\tukum\Downloads\csim-copy\fx-common.md (shared rules, gate, output, last action); LANE = fx-log.

## Items (in this order)
1. **4bf98c2 redact the in-memory log copy.** See rv56-rvconsole.md "### 4bf98c2". Main: `ServerLogStore.cs` is a 200-line ring of verbatim Information+ lines shown on AdminServer.razor. Re-implement the redaction INSIDE ServerLogStore (keep main's page and its tests): withhold whole any line from the mail-sender category (LoggingEmailSender carries password-reset codes), mask configured secret values longest-first (connection-string passwords, admin and registration PINs, whatever the dropped `SecretsOf` read; adapt to main's Program.cs wiring), show exceptions by type only. Port RecentLogTests, renamed to ServerLogStore redaction tests.
2. **3a3c1e4 mask a registration PIN set while the host runs.** See rv56-rvconsole.md "### 3a3c1e4". Main's `RegistrationPolicy.SetPin` has no callback. Add a way for a newly set PIN to join the store's secret list (callback or the store as a dependency, whichever is simpler on main), so later lines mask it and earlier secrets stay masked. Port the test "masks a secret learned after start-up and still masks the old one".
3. **8950bed keep EF command chatter out.** See rv56-rvconsole.md "### 8950bed". Add a logging filter so Microsoft.EntityFrameworkCore categories enter ServerLogStore only at Warning and above (main Program.cs around 117-119), plus the pre-wrap CSS rule for the log cell on AdminServer. Port the host test that asserts EF lines stay out. Do not port the Playwright walk (no Playwright runs this swarm); say whether main's walks already visit /admin/server.

M = 3.
