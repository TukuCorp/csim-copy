# Verify 2026-11-07: E10, B3, admin #25 closures

Worktree `C:/Users/tukum/Downloads/csim-swarm/verify`, branch `swarm/verify`, HEAD `853d468`. Today is 2026-11-07. READ-ONLY for code: no source file changed; tests run one at a time through the shared `build-lock.ps1` wrapper. Ranges read, not dumped. The two addenda, `swarm-e10.md` and `swarm-finish.md` were not trusted; every claim below was re-read in today's tree.

## E10 - current and future vintages in each auction

Requirement (audit-a-rules.md:139): `| E10 | Current and future vintages in each auction (Deck s19; Demo [07:11], [14:16]; DR Fig. 26; Cat ForwardAuction) |`. At audit time the clone offered 20% of next year in the last auction only and bots bid current-vintage only (MISMATCH).

Code read today. Supply: `src/CarbonSim.Engine/Market/AuctionSchedule.cs:107-131` builds forward slices per schedule entry and splits each forward vintage evenly across every auction of the year, so each auction offer list carries the year own lot plus a slice of each scheduled forward vintage. Demand: `src/CarbonSim.Engine/Bots/ComplianceBot.cs:38` (ForwardShare 0.30), `:45` (ForwardPriceDiscount 0.10), `:414` calls BidForward only when one section is left, and `:425-454` buys Shortfall * 0.30 in every forward lot on offer at price * 0.90 clamped to the collar, whole-tonne, cash-trimmed via PlaceBid. Current-vintage splitting (`:394-408`) is unchanged, so no tonne is bid twice. Earlier auctions deliberately carry forward supply the bots leave alone: `:406-413` documents the measured reason (a fleet that buys forward early clears the forward lots hot and collapses next year price).

Tests (one at a time through the lock): Engine `FullyQualifiedName~ComplianceBot` 25/25 passed, including the last-forward-lot test (`tests/CarbonSim.Engine.Tests/Bots/ComplianceBotTests.cs:324`: forward bid about shortfall * 0.30, whole tonnes, 10% under the same auction current-vintage price), the no-early-forward test (:353, pins the last-auction-only shape), and the every-forward-vintage test (:367, lots [1,2,3] all bid). Engine `FullyQualifiedName~Fidelity` 15/15 passed, so the fifteen calibrated envelopes still hold with forward demand on.

Verdict: MATCH. The in-each-auction wording is met on the supply side (every auction offers forward slices) with bot demand proven in the last auction for every forward vintage on offer; humans may bid any auction (E13, unchanged). A stricter demand-in-every-auction reading would contradict the pinned refusal test and the price-collapse measurement, and is not what the row sources require.

## B3 - the method of allocation cannot be adjusted

Requirement (audit-a-rules.md:90): `| B3 | The method of allocation cannot be adjusted (Gloss Allocation p1); DR S8 proposes benchmarking/grandfathering as future modules | ... | PARTIAL |`. The weight at issue is `AllocationPlan.cs:148-150`: each unit share of its sector cake is BaselineEmissions * AllocationFactor over the sector weight, mean-preserving per the comment at `:145-147`. The factor lives in scenario data: `src/CarbonSim.Engine/Domain/Unit.cs:18` (optional allocationFactor, default 1) and `:114` (AllocationFactor get).

No console screen can change it. `tests/CarbonSim.Web.Tests/Components/AllocationMethodPinTests.cs:27-83` renders every console page (Setup, Runs, Server, Run, Reports, Surrender, Markets, Currencies, Fines, AutoTrade, Abatement, Messages, Modifications, Offsets, Shocks) and fails on any input/select/textarea whose id/name contains allocationfactor or allocationmethod (AdminTranslations excluded: it edits display words, not scenario data). The player side states the method as fixed text: `src/CarbonSim.Web/Components/Pages/SystemInfo.razor:26` renders #system-allocation-method from the AllocationMethodFixed string, pinned in both languages by AllocationMethodDisplayTests in the same file. The draft round trip preserves the factor untouched (`tests/CarbonSim.Web.Tests/Admin/ScenarioDraftAllocationTests.cs:15-27`), like baseline emissions.

Tests: `FullyQualifiedName~AllocationMethodPinTests` 1/1 passed; `FullyQualifiedName~ScenarioDraftAllocationTests` 1/1 passed.

Verdict: MATCH under the stated, revertible assumption: the per-unit factor is scenario data (like baseline emissions) and the method means no administrator or player control can adjust it - proved by construction (the pin test fails if a throwaway bound input is added). A stricter reading would delete allocationFactor from the scenario schema, loader, and Unit entirely so no JSON can set it either. That removal was measured to break compliance, price path and offset discount together (recount S6): a fidelity trade, not a missing control. Reversal path is documented: delete the pin test, bind DraftUnit.AllocationFactor in AdminSetup.

## Admin #25 - server admin

Requirement (audit-b-screens.md:174): `| 25 | Server Admin (cat ServerHealth, RestartServer, CurrentLogs, DownloadDatabase, ResetDatabase) | Saved exercises load/delete | PARTIAL |`. At recount time only download plus save/load existed; restart and reset were deliberately absent.

Code read today. `src/CarbonSim.Web/Components/Admin/AdminServer.razor:22-36` shows health/size plus live/saved counts; `:38-47` recent-logs card; `:49-53` download link to /api/admin/database; `:54-66` reset card (type RESET, names the backup); `:67-79` restart card (type RESTART). UI is administrator-gated (`:11-16`). Endpoints (`src/CarbonSim.Web/Endpoints/AdminEndpoints.cs:31-50`): download, POST reset, and POST restart all require the AdministratorPolicy (`src/CarbonSim.Web/HostAuthorization.cs:7`); reset keeps a consistent SQLite VACUUM INTO backup first, refuses live runs with 409 and non-SQLite providers with 400 (`src/CarbonSim.Web/Admin/AdminSession.cs:475-514`, backup via `src/CarbonSim.Web/Infrastructure/DatabaseBackup.cs:17-56`); restart checks the word then stops through DeferredStopLifetime after the response is sent (:157-176, session gate at AdminSession.cs:521-532).

Tests: `FullyQualifiedName~ServerMaintenance` 14/14 passed - refusal tests (player 403 and anonymous 401 on both endpoints, wrong word changes nothing, live-exercise reset refused with state reported), reset-takes-backup-first (exactly one backup file, runs list empty after), restart session tests (right word stops the host once; wrong word and player never stop it).

Bypass attempts (all fail closed): wrong word (lowercase, Ordinal compare at AdminSession.cs:479,526) gives 400 with nothing deleted or stopped; player role gives 403; anonymous gives 401; live exercise gives 409 naming the count, backup not taken, nothing deleted (count checked before backup at :488-493); backup at :496-497 precedes the delete loop at :499-510, so a failed backup throws before any delete; restart checks run synchronously before only the physical stop is deferred, and a wrong word never arms the deferral. Non-SQLite providers are refused for download and reset. Nothing tried gets past.

Verdict: HAVE (complete: health, logs, download, guarded reset, guarded restart).

## Overall score (recount method, other rows as they stand)

Recount S1-S5 stand: rules 99 MATCH + 2 PARTIAL = 100/101; player 35/35; console 41/41; numbers 100 (E6 a plain [Fact], `tests/CarbonSim.Engine.Tests/FidelityTests.cs:177-178`). This lane moves both PARTIAL rules rows to MATCH and confirms the #25 HAVE already counted in console 41/41: rules 101/101 = 100%, player 35/35 = 100%, console 41/41 = 100%, numbers 100, overall (100 + 100 + 100 + 100) / 4 = 100%. The addendum stricter console reading (40.5/41) is now moot: the guards exist and are tested, so 41/41 holds without qualification.
