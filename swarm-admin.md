# Swarm lane report: admin (E15 + admin #8, #17, #19, #20, #28, #32)

Branch swarm/admin, worktree C:/Users/tukum/Downloads/csim-swarm/admin. Base: swarm/integration at the recount commit (6c1e50f). Date 2026-11-07.

## Method

For each id I read its row in reports/fidelity/recount-2026-11-07.md, the matching row in audit-a-rules.md (E15) or audit-b-screens.md section 3, and the console walkthrough in research/2026-09-13_carbonsim-video-insights.md. Each item was taken red-then-green and committed before the next. Lesson 2 throughout: only the trainer begins a year, and states a control cannot act on are reported, not offered.

Important finding, verified file by file: five of the six items already exist in the merge base with covering tests. The recount rows that describe them as absent are stale at this commit (exact citations below). Where behaviour already existed I added the missing coverage test (green on first run against the existing implementation, reported honestly as such) and changed no production code. The one genuine gap was the company P&L CSV export, built red-first.

## 1. E15 + admin #8: pause-after-auction and auto-resume on the console

What was built: nothing new in production code. Verified end to end that the trainer can switch on PauseAfterAuction and set the auto-resume delay on setup, that the delay defaults to off (0 means the trainer resumes, as today), that the run screen counts down a pending auto-resume with a cancel control, and that both settings persist with the run.

Evidence the recount row missed (all present at the base commit): engine pause plus auto-resume in src/CarbonSim.Engine/Clock/SimulationClock.cs (pause at RaiseDueEvents, resume-at deadline, CancelAutoResume, TimeToAutoResume); setup boxes setup-pause-after-auction and setup-auto-resume in src/CarbonSim.Web/Components/Admin/AdminSetup.razor:138-143; run countdown plus cancel in src/CarbonSim.Web/Components/Admin/AdminRun.razor:47-50; persistence in RuntimeRecords plus SimulationMapper plus the snapshot round trip.

Files touched: tests/CarbonSim.Web.Tests/Components/AdminActionsTests.cs only (new test The_setup_screen_sets_pause_after_auction_with_its_auto_resume_delay: default unchecked, checking the box plus 45 seconds flows through the draft into Rules.PauseAfterAuction and Rules.AutoResumeAfterAuction). The test was new coverage, green on its first run against the existing implementation, so no production change was needed. Pre-existing covering tests: engine Clock/AutoResumeTests, AdminActionsTests setup-auto-resume plus cancel-auto-resume, Data RoundTripTests.

Assumptions: none new. What moved on screen: nothing. Golden: untouched.

Proposed re-score: E15 PARTIAL to MATCH; admin #8 PARTIAL to HAVE.

## 2. Admin #17: company profit-and-loss view plus CSV

What was built: the on-screen P&L (per company and year: operating profit, abatement spend and revenue, auction and secondary-market purchases, instrument sales, compliance penalties, fines, interest, net change, opening and closing capital) already existed on the console with a company picker and on Company Management, with tests on both screens. The genuine gap was the CSV export the brief asks for.

Red first: new test AdminCompanyReportsCsvTests.The_company_reports_export_lists_every_companys_years failed with AdminCsv.For returning null. Then implemented: AdminReport.CompanyReports (company-reports) added to AdminReport.All in src/CarbonSim.Web/Admin/AdminView.cs, which also wires the existing CSV endpoint; AdminCsv.CompanyReports in src/CarbonSim.Web/Admin/AdminCsv.cs writes one row per company and year with every line the table shows, invariant numbers like the other exports; export link added to the EndOfYearCompanyReport section of src/CarbonSim.Web/Components/Admin/AdminReports.razor reusing the AdminExportCsv string, so no new localisation keys were needed. The pre-existing reports-screen-links-each-export test iterates All, so it covered the new link once added.

Files touched: AdminView.cs, AdminCsv.cs, AdminReports.razor, new test file tests/CarbonSim.Web.Tests/Admin/AdminCompanyReportsCsvTests.cs. Green after the change: new test plus the export-links test.

Assumptions: the CSV column set mirrors the table line for line; money-out is negative exactly as on screen. What moved on screen: one Export CSV link in the P&L section; no figure moved. Golden: untouched (Web only).

Proposed re-score: admin #17 PARTIAL to HAVE.

## 3. Admin #19: chart on the average-price report

What was built: no production change. The price report already carries an ECharts line chart of yearly averages per channel (allowance, offset, auction) through the existing chart interop, beside the by-year table, in src/CarbonSim.Web/Components/Admin/AdminReports.razor:35 with the PriceChart helper using Charts.YearlyAveragePrices, a gap where a channel did not trade. The recount row saying table with no chart is stale at this commit.

Files touched: tests/CarbonSim.Web.Tests/Components/AdminScreensTests.cs only (new test The_price_report_draws_a_chart_of_the_yearly_averages: the price report heading renders and the recording chart surface receives exactly one option). Green on first run; no production change needed.

Assumptions: none. What moved on screen: nothing. Golden: untouched.

Proposed re-score: admin #19 PARTIAL to HAVE.

## 4. Admin #20: console leaderboard year and overall filters

What was built: no production or test change. The console leaderboard already filters by year and overall plus sector, reusing the player board pattern: src/CarbonSim.Web/Components/Admin/AdminReports.razor period selector (Overall plus LeaderboardYear_X) and FilterBySector selector, backed by AdminView LeaderboardYears. Covered by LeaderboardControlsTests.The_console_board_has_the_same_year_and_sector_controls, run here as verification: 4 of 4 LeaderboardControlsTests green.

Assumptions: none. What moved on screen: nothing. Golden: untouched.

Proposed re-score: admin #20 PARTIAL to HAVE.

## 5. Admin #28: starting-capital box on setup

What was built: no production or test change. Setup already carries starting capital per company: the Companies table Capital column (setup-company-N-capital), the apply-to-all capital box, the credit-limit factor helper, and new companies inheriting the first company finances. DraftCompany.Capital flows into the engine starting capital in ScenarioLoader, and the per-company edit path is covered by AdminActionsTests.The_setup_screen_edits_each_companys_name_capital_and_credit_limit with roster behaviour in SetupRosterTests. Run here as verification: 6 of 6 green across those two classes. The recount row asking for a starting-capital box is satisfied by the per-company boxes the brief allows.

Assumptions: none new (the credit-factor base of normal operating profit is an older documented assumption, untouched). What moved on screen: nothing. Golden: untouched.

Proposed re-score: admin #28 PARTIAL to HAVE.

## 6. Admin #32: remaining system parameters

What was built: no production or test change. Enumerated every member of the audit row against the setup screen and each has a box: cap, annual rate plus end-of-simulation target plus linear path, free share plus per-year schedule, collar floor and ceiling, banking limit plus automatic plus unlimited banking, offset usage limit plus carry-over limit, penalty cash plus market multiplier plus allowance debit, reserve withheld plus reserve re-offer, volatility band plus market-order limit, emission variation plus per-sector range, overdraft interest, currency code and symbol, plus years, auctions per year, year length, auction share of year with read-only gap, exchange/OTC/leaderboard/AI-trade switches, AI difficulty plus per-sector share and difficulty, sector emission share plus per-sector free share plus intensity benchmark, growth bands, and the company/unit/abatement roster. The only row elements without boxes are the multi-system design functions, which the brief explicitly leaves to the systems lane.

Assumptions: none new. What moved on screen: nothing. Golden: untouched.

Proposed re-score: admin #32 PARTIAL to HAVE.

## Left out
Mid-run editing of pause-after-auction from the run screen was left out: setup plus the countdown/cancel control satisfy the brief, and a mid-run switch would widen the clock contract for no row requirement.
Multi-system design functions inside item 32 were left out: systems-lane only, skipped per the brief. No EF migration: no model change in this lane. No new localisation keys: CSV headers follow the existing English-literal CSV convention and the new link reuses AdminExportCsv.
## Gate
Build: 0 warnings, 0 errors. Format verify: clean. Engine: 507 passed, 0 skipped, 0 failed. Data: 30 passed, 0 failed. Web: 446 passed, 1 skipped (LoadFullTests, by design), 0 failed. Baseline Web was 443 passed plus 1 skipped; the 3 new tests are the pause-after-auction setup test, the P and L CSV test, and the price-chart test. Golden file byte-identical.
## Commits
8d13568 pause-after-auction setup coverage. 2b0de60 P and L CSV export (admin 17). eb960a5 average-price chart coverage (admin 19). This report is committed next.
## Proposed re-score
E15 PARTIAL to MATCH. Admin 8, 17, 19, 20, 28, 32 PARTIAL to HAVE. All six brief items done: the P and L CSV was built red-first, the other five were verified present with coverage gaps closed by new tests.
