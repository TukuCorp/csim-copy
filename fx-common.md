# fx swarm: shared rules (all lanes)

Today is 2026-11-08 (Asia/Ho_Chi_Minh). Coordinator pane: w3M:p1.

## Context
csim-copy is a from-scratch behavioural clone of EDF's CarbonSim ETS training game (.NET 10, C# 14, Blazor server, EF Core SQLite, xUnit + FluentAssertions + bUnit). Read `CLAUDE.md` (project law) and `lessons.md` (every rule applies, especially 1, 2, 9, 10, 12). Do not read the whole of `activeContext.md`.

On 2026-11-08 the owner force-pushed `main` (1963e23). That dropped 56 commits, kept under tag `backup/origin-main-2026-11-08` (dcf1212; merge base 293c89b). Three review reports in `C:\Users\tukum\Downloads\csim-copy` compared them with main, commit by commit: `rv56-rvengine.md`, `rv56-rvreview.md`, `rv56-rvconsole.md`. Read the section for each SHA you own: it says what the dropped commit did, what main does, and which tests to bring. Read the dropped code with `git show <sha>` and `git show backup/origin-main-2026-11-08:<path>`.

The owner decided:
- Fix every leak and correct every defect the reports found (the items below).
- Keep main's managed currency list (no per-exercise exchange rate; 5a830d9, 874dbe6 and the ExchangeRate part of bdd1e10 are NOT ported).
- Keep the A5 offset carry-over limit in tonnes (c43644e not ported).
- E6: accept Normal's -0.03 margin and add a Hard-difficulty test (lane fx-engine).
- Port the Batch D/E docs afterwards (a later lane; do not touch them now).
Out of scope this run: B12 intensity growth / profit base (b89246f), setup owner locking and the IntensityToday hint (6975d61), System info / run page columns (a55ec1a), the server diagnostics subset (5ba2cf3), the E6 sweep record. Do not start them.

Four lanes run in parallel, each in its own worktree and branch off main (1963e23):
- `fx-leak` (C:\Users\tukum\Downloads\csim-swarm\fx-leak): OTC price leaks (99d4fb7 strip, 213bfbc hub groups).
- `fx-log` (...\fx-log): server log redaction and PIN masking (4bf98c2, 3a3c1e4), EF chatter filter (8950bed).
- `fx-web` (...\fx-web): web defects (74125c1, b0e1425, 13c155f, 69dbc71, f4b3545, 12ded57, 821ed4c).
- `fx-engine` (...\fx-engine): engine defects and tests (ab1e3f1, 8a16786, 336c9b0, 441589a, E6 Hard test).
Stay on your slice. `PlayerSession.cs` and `SharedStrings*.resx` are touched by more than one lane: keep edits to your own methods/keys, add resx keys next to related keys rather than rewriting blocks, so the coordinator can merge.

## Hard rules
1. MEMORY: the machine has about 2 GB of free RAM shared by four lanes. EVERY `dotnet build`, `dotnet test`, `dotnet format` and `dotnet ef` call goes through the shared lock, from PowerShell:
   `powershell -File C:\Users\tukum\Downloads\csim-swarm\build-lock.ps1 dotnet test tests/CarbonSim.Web.Tests --filter "FullyQualifiedName~MyTests"`
   Use filtered runs while iterating; full test projects only at the gate. Never two dotnet commands at once. Never `dotnet run`, never a web server, never Playwright runs.
2. Red/green TDD: write or port the failing test first, run it, see it fail (say so in your report), then implement the minimum. Seed every random source. Re-implement on main's design; do not cherry-pick blindly (the reports say most will conflict).
3. Never copy text, code or assets from carbonsim.org or `research/` into shipped files (lesson 1). New strings get our own wording, English and natural Vietnamese, in `src/CarbonSim.Web/Resources/SharedStrings.resx` and `SharedStrings.vi.resx` (a parity test and a no-literal-English scan test exist).
4. The golden file must not move unless your brief says so. If it moves, stop that item and report.
5. Where the meaning is unknown, pick the most conventional reading, leave ONE inline comment marking the assumption, list it in your report.
6. EF migration only if your item needs one, named after your lane (e.g. `FxEngineSomething`), generated through the lock.
7. Do NOT edit `activeContext.md`, `lessons.md` or the docs under `docs/` (the docs lane comes later). Do not commit anything in C:\Users\tukum\Downloads\csim-copy.
8. Each code file at 1000 lines or fewer.
9. Commit on your branch as you finish each item (small commits, clear message, last line `Co-Authored-By: Codex swarm lane LANE`). Never push, never touch main or other branches, never rebase.
10. If the same bug survives two fix attempts, stop that item, write down what you tried, move on.
11. No raw dumps of large files, diffs or logs into the terminal; filter and limit output.
12. Avoid the dollar sign in shell text you send to herdr. UTF-8 for all files.

## Gate (before the report)
Through the lock, one at a time: `dotnet build CarbonSim.sln` (0 warnings, 0 errors), `dotnet format CarbonSim.sln --verify-no-changes`, then `dotnet test` on tests/CarbonSim.Engine.Tests, tests/CarbonSim.Data.Tests, tests/CarbonSim.Web.Tests. Record passed/skipped/failed for each. Playwright tests skip or fail without a host; report which failed and whether they are Playwright-only. Known flaky: `PlaywrightFeedbackTests.Each_console_action_reaches_the_players_screen`.

## Output
Write `fx-LANE.md` in your worktree root and commit it. Per item: SHA, what was built, files touched, tests added or ported (and that each was seen red first), assumptions, what moved on screen (lesson 9), what was left out and why. Then the gate results with counts. Label each item DONE, PARTIAL or NOT DONE truthfully.

## Last action (mandatory)
As your very last action run (no --wait):
herdr agent prompt w3M:p1 "LANE finished: N of M items done, gate GREEN-OR-RED, file fx-LANE.md on branch swarm/LANE"
Replace LANE, N, M and GREEN-OR-RED with the truth. If you could not finish, still send it with the true state.
