# Brief fx-web: correct the web-side defects

Worktree: C:\Users\tukum\Downloads\csim-swarm\fx-web (branch swarm/fx-web, off main 1963e23). First read C:\Users\tukum\Downloads\csim-copy\fx-common.md (shared rules, gate, output, last action); LANE = fx-web.

Each item has a section in rv56-rvreview.md ("### <sha>"), or rv56-rvconsole.md for 821ed4c, with main-side file:line and the tests to bring.

## Items (in this order)
1. **13c155f** ShellTests virtual-date test runs under CultureScope en-US (test-only).
2. **69dbc71** `RequiresWindowsPowerShell` on PlaywrightFact (skip off Windows with a reason); the published-demo restart test opts in (test-only).
3. **b0e1425** ComparisonYourCost and ComparisonBoardAverage labels name the company's cost per tonne to date and the leaderboard average cost per tonne, EN and VI, our own wording; port the AbatementTimelineTests label test.
4. **74125c1** the exchange, OTC and leaderboard switches in AdminRun.razor (:118,125,132) get their own keys (AdminExchangeSwitchOff/On, AdminOtcSwitchOff/On, AdminLeaderboardSwitchOff/On; messaging keeps AdminSwitchOff/On), EN and VI; port both AdminActionsTests (English and Vietnamese).
5. **12ded57** Otc.razor (:180-182): suggest the first counterparty once only (a guard flag) so a cleared buyer list stays cleared on refresh; port the no-unit-chosen test adapted to main's shape.
6. **f4b3545** PlayerSession.BuildMissedOffers (:856-862): drop a Missed copy when the same offer group was accepted by the viewer's own company; port both host tests adapted to main's MissedOffers card (one offer to two units of one company; only a partner that did not get the offer sees it missed). Touch only BuildMissedOffers in PlayerSession.cs (other lanes edit other methods).
7. **821ed4c** AdminSetup.razor: apply the scenario AI shares when the draft loads (OnInitializedAsync, after the draft is set up) and after a scenario load or upload, so owners show the run's result at once; keep the manual Apply button and create-time ApplyAllAiDistributions. Add the Sector benchmark doc sentence only if it is still true on main. Skip the label reword unless main's labels repeat catalog text. Port the dropped SetupBatchGTests case that asserts owners on load, adapted to main's field names (on main the FIRST companies in draft order become bots).

M = 7.
