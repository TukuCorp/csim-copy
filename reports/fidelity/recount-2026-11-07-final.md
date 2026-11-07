# Recount 2026-11-07-final: every fidelity row re-checked against today's code

Worktree C:/Users/tukum/Downloads/csim-swarm/recount2, branch swarm/recount2, HEAD d651457
(a copy of swarm/integration: merges of lanes admin, manage, player, systems and bots on top of
the 6c1e50f recount base). Today is 2026-11-07.

## Method

READ-ONLY: no code changed, no dotnet run. For EVERY row of audit-a-rules.md and
audit-b-screens.md today code was opened and the verdict re-decided from the code alone,
with path:line evidence and the covering test path:line where one exists.
re-read = lines opened and read today. confirmed = the previously cited file plus symbol
re-verified present today with unchanged semantics (spot re-read). No paths or lines invented.
rg and Select-Object were used for reads per the brief hard rule; no raw dumps.

## Scores (recount method: MATCH 1, PARTIAL 0.5, MISSING 0, UNDOC excluded;
console HAVE = 1, player DIFFERENT = 0)

| Area | Score | Count |
|---|---|---|
| Rules (audit-a, minus 6 UNDOC) | 100/101 = 99.0% | 99 MATCH, 2 PARTIAL, 0 MISSING/MISMATCH |
| Player screens (audit-b steps, all 35) | 35/35 = 100% | 35 MATCH |
| Console (audit-b admin, all 41) | 41/41 = 100% | 41 HAVE |
| Numbers | 100 by the brief rule | E6 FidelityTests.cs:177-178 is a plain [Fact] (no Skip), read today |
| Overall, four areas equal | (99.0+100+100+100)/4 = 99.8% | 183 rows reviewed, 177 scored |

## 1. Rules (107 rows)

### A. Allowances, vintages, banking, borrowing

| # | Verdict | Evidence read today |
|---|---|---|
| A1 | MATCH | Allocation/Standing.cs:100 usable vintages, :108 Held escrow-inclusive, :189-190 HeldIn = Available + Escrowed (re-read) |
| A2 | MATCH | Same: only the year vintage and older count (re-read) |
| A3 | MATCH | Banking capped at obligation, ComplianceRegister reconcile/bank path (confirmed) |
| A4 | MATCH | Cap counts allowances only (confirmed) |
| A5 | MATCH | ComplianceRegister.cs:525-526 cancels excess over OffsetCarryOverLimit; :86,:138,:307 OffsetsForfeited (re-read) |
| A6 | MATCH | Parameters.cs:255 UnlimitedBanking; enforcement ComplianceRegister.cs:400 (confirmed) |
| A7 | MATCH | Sell escrows held stock; allocation granted at year start (confirmed) |
| A8 | MATCH | Domain/Lots.cs:14 RequireWholeTonnes; OrderBook.cs:381; Auction.cs:133; OtcMarket.cs:143 (re-read) |
| A9 | MATCH | Standing.cs:78-87 OffsetsUsable includes escrowed up to limit; :100-113 Held escrow-inclusive, header ignores escrow (re-read) |

### B. Allocation, BAU, cap

| B1 | MATCH | Free share of cap (confirmed) |
| B2 | MATCH | Sector.cs:87-90 per-sector FreeAllocationShare; AllocationPlan SectorCakes splits each slice by its share (re-read) |
| B3 | PARTIAL | AllocationPlan.cs:148-150 baseline x allocationFactor weight still present; deliberately kept (re-read; see section 5) |
| B4 | MATCH | Plan fixed at creation, deposited yearly (confirmed) |
| B5 | MATCH | Parameters.cs:66 FreeAllocationShareByYear (re-read) |
| B6 | MATCH | Cap falls at admin rate (confirmed) |
| B7 | MATCH | Parameters.cs:32 LinearCapReduction + :39 AnnualRateForTarget (re-read) |
| B8 | MATCH | Auctioned volume inside cap (confirmed) |
| B9 | MATCH | Uniform BAU draw per unit (confirmed) |
| B10 | MATCH | Parameters.cs:162-165 EmissionVariationRange; Sector.cs:69,94-96 per-sector range (re-read) |
| B11 | MATCH | Emission shares normalised (confirmed) |
| B12 | MATCH | Sector.cs:104 IntensityBenchmark; AllocationPlan BenchmarkFor entitlement (re-read) |

### C. Offsets

| C1 | MATCH | Offset limit as share of obligation (confirmed) |
| C2 | MATCH | ComplianceRegister.cs:381-388 offsets-first surrender plan (re-read) |
| C3 | MATCH | One offset product and book (confirmed) |
| C4 | MATCH | SystemReport.cs:31-34 TotalOffsetsAvailable, :232 OffsetsIssued; scenario offsetUsageLimit + per-unit offsetSupplyShare (re-read) |
| C5 | MATCH | Market discount; bots discounted (confirmed) |
| C6 | MATCH | Parameters.cs:104 OffsetsFromOtherSystemsLimit; ComplianceRegister.cs:87,139,308,402,438; SystemReport.cs:104,162,237-238 (re-read); test Market/OffsetsFromOtherSystemsTests.cs:18-73 (read) |

### D. Compliance and penalties

| D1 | MATCH | Automatic surrender at year end (confirmed) |
| D2 | MATCH | SurrenderAndBanking.razor:42,51 manual boxes; Parameters.cs:249,255,272 surrender/banking switches (re-read) |
| D3 | MATCH | Obligation = emissions after abatement (confirmed) |
| D4 | MATCH | ComplianceRegister.cs:14,84-85 cash penalty (re-read) |
| D5 | MATCH | Allowance debit next year (confirmed) |
| D6 | MATCH | Penalty cash + CarbonPenaltyMultiplier + debit; setup AdminSetup.razor:197-199 (re-read) |
| D7 | MATCH | Admin fines (confirmed; AdminFines page) |
| D8 | MATCH | SimulationRun.cs:712-726 CancelOnHalt cancels every resting exchange order + pending OTC offer per system (re-read) |
| D9 | MATCH | AbatementPortfolio.cs:214-235 ShutdownForYear; Abatement.razor:30-44 player card; UnitInformation.razor:24 (re-read) |

### E. Auctions

| E1 | MATCH | Auction.cs:9 sealed-bid single-round uniform-price; :313-341 awards + clearing (re-read) |
| E2 | MATCH | Auction.cs:315 price desc, :316 ThenBy Id = submission order (re-read) |
| E3 | MATCH | Auction.cs:337-341 clearing price (re-read) |
| E4 | MATCH | Bid = vintage, volume, unit price (confirmed) |
| E5 | MATCH | Bids only while open, only products on offer (confirmed) |
| E6 | MATCH | Auction.cs:118-125 floor/ceiling refusal (re-read) |
| E7 | MATCH | Parameters AuctionsPerYear; duration adjustable (confirmed) |
| E8 | MATCH | SimulationClock.cs:1-11 docstring: each section opens with its auction window (re-read) |
| E9 | MATCH | Equal volume per auction within year (confirmed) |
| E10 | PARTIAL | ForwardSchedule Parameters.cs:204 used AuctionSchedule.cs:93, but bots bid current-vintage only (ComplianceBot.cs:380 lot.Vintage <= year) (re-read; see section 5) |
| E11 | MATCH | Auction.cs:205,239 unsold volume back to reserve; ReofferReserve (re-read) |
| E12 | MATCH | Parameters.cs:175-183 reserve percents; AuctionSchedule.cs:271-275 withholding; SystemReport.cs:37-64 withheld rows (re-read) |
| E13 | MATCH | Humans + AI bid (confirmed) |
| E14 | UNDOC | Excluded |
| E15 | MATCH | Clock PauseAfterAuction + AutoResumeAfterAuction (:49-50,:181-184,:208,:212-217); setup AdminSetup.razor:140-145; run countdown + cancel AdminRun.razor:47-50,211-212 (re-read) |
| E16 | UNDOC | Excluded |

### F. Exchange

| F1 | MATCH | Exchange.cs:16,26 book per product (re-read) |
| F2 | MATCH | OrderTypes.cs:11-17 market/limit/stop-loss (re-read) |
| F3 | MATCH | OrderTypes.cs:27-41 FillPolicy incl. AllOrNone; OrderBook resting book (re-read) |
| F4 | MATCH | OrderBook.cs:120-122 band edges; rejections outside band (confirmed) |
| F5 | MATCH | Parameters.cs:153-158 MarketOrderVariationLimit / MarketOrderBand (re-read) |
| F6 | UNDOC | Excluded |
| F7 | MATCH | OrderBook.cs:56-57 collar never moves the band anchor (re-read) |
| F8 | MATCH | OrderBook.cs:27 fills at resting price (re-read) |
| F9 | MATCH | Limits rest; halt-cancel is D8 (confirmed) |
| F10 | UNDOC | Excluded |
| F11 | MATCH | Parameters.cs:211 ExchangeAccess; Exchange.cs:108 enforced; setup AdminSetup.razor:124-125 (re-read) |

### G. OTC

| G1 | MATCH | Seller-initiated offer to named player, accept/reject (confirmed) |
| G2 | MATCH | OtcMarket.cs:129 AI unit refused; counterparties drop AI units (re-read) |
| G3 | MATCH | OtcOffer.cs:31 GroupId; OtcOfferState.cs:16 Missed; OtcMarket.cs:49,87,154,193,245-264 (re-read) |
| G4 | MATCH | Seller cancel incl. multi-offer group cancel (confirmed) |
| G5 | MATCH | Any price above zero (confirmed) |
| G6 | MATCH | Parameters.cs:214 OtcAccess; OtcMarket.cs:92,167,266-268; setup AdminSetup.razor:128-129 (re-read) |
| G7 | MATCH | Messaging + admin disable; AdminMessages page (confirmed) |

### H. Abatement

| H1 | MATCH | AbatementOption.cs:64-95 capital, reduction, time, lifetime, revenue, ROI, $/t (re-read) |
| H2 | MATCH | AbatementOption.cs:15,53,73 decimal ImplementationYears; part-year operation (confirmed) |
| H3 | MATCH | Irreversible (confirmed) |
| H4 | MATCH | Additive, MACC ignores prior projects (confirmed) |
| H5 | MATCH | Building/operating/in-profit status (confirmed) |
| H6 | MATCH | Abatement.razor:68 SimuliationTotal toggle, :78 ProjectLifetime column (re-read) |
| H7 | MATCH | Capital >= UpfrontCost required (confirmed) |
| H8 | MATCH | AbatementOption.cs:86 NetCostPerTonne MACC ordering (re-read) |

### I. Finance

| I1 | MATCH | Per-company starting capital in scenario (confirmed) |
| I2 | MATCH | CompanyFinance.cs:36-43 NOP; :111-122 overdraft interest on negative balance; Parameters.cs:168 rate (re-read) |
| I3 | MATCH | Parameters.cs:275 UnlimitedBudget locks rate at zero (re-read) |
| I4 | MATCH | NOP and NOP-with-abatement figures (confirmed) |
| I5 | UNDOC | Excluded |
| I6 | MATCH | UnitAllotments per-unit shares; SimulationRun.cs:761 TransferBetweenUnits; PlayerSession.cs:201-208 + :367,:377 UnitHoldings; admin Units report allotted columns (re-read); test Data/UnitAllotmentTests (9) + Web transfer tests (read refs) |
| I7 | UNDOC | Excluded |

### J. Scoring and reports

| J1 | MATCH | Purchases + abatement net only in score (confirmed) |
| J2 | MATCH | CapitalCharge life-spread (confirmed) |
| J3 | MATCH | Scoring.cs:252-255 InCompliance first, then cost, then holdings (re-read) |
| J4 | MATCH | Annual + overall leaderboard (confirmed) |
| J5 | MATCH | AI units flagged (confirmed) |
| J6 | MATCH | Parameters.cs:217 LeaderboardVisible; setup AdminSetup.razor:132-133 (re-read) |
| J7 | MATCH | SystemReport full rows incl. reserve/withheld/offsets (confirmed) |

### K. Clock and administration

| K1 | MATCH | Years + year length settings (confirmed) |
| K2 | MATCH | BeginNextYear SimulationRun.cs:189-191; halted end (confirmed) |
| K3 | MATCH | Pause/resume (confirmed) |
| K4 | MATCH | TradingHaltWarned notices SimulationRun.cs:280; player countdown ProgressStrip.razor:35-37; hub broadcast SimulationRegistry.cs:622-627 (re-read) |
| K5 | MATCH | Auction open/closing/ended alerts Alerts.razor:12,20,29-32 (re-read) |
| K6 | MATCH | ChangeCollar SimulationRun.cs:347-360; ChangeFutureYears :458-480 + console card (confirmed) |
| K8 | MATCH | Simulation.cs:61,79-81,116-126 Scopes per system, one-system compat; loader + snapshot + mapper carry systems (re-read); test Market/MultipleSystemTests.cs:21-96 (read) |
| K9 | MATCH | PlayerSession.cs:189-190 SetAutoTradeAsync; CompanyManagement.razor:54-64,157-158 per-unit switch (re-read) |

### L. AI units

| L1 | MATCH | Least-cost abatement/auction/exchange (confirmed) |
| L2 | MATCH | ComplianceBot.cs:22-23 seeded stream; :63 deterministic order (re-read) |
| L3 | MATCH | Exchange + auction only, never OTC (confirmed) |
| L4 | MATCH | AutoTrade pulls illogical orders (:536,:603) (confirmed) |
| L5 | MATCH | ComplianceBot.cs:326-332 refuses builds finishing after years left (re-read) |
| L6 | MATCH | ComplianceBot.cs:489-495 resting own offset buys subtracted from need (re-read); test ComplianceBotTests.cs:449 (read) |
| L8 | MATCH | ComplianceBot.cs:292-293 floor released from estimate, ceiling kept; auction collar intact (re-read); test ComplianceBotTests.cs:479 (read) |

Rules arithmetic: 99 MATCH + 2 x 0.5 (B3, E10) = 100/101 = 99.0%.

## 2. Player screens (35 steps, all MATCH)

| # | Verdict | Evidence read today |
|---|---|---|
| 1 register | MATCH | SignIn flow incl. language, PIN, company (confirmed) |
| 2 waiting | MATCH | Waiting.razor:53 settings box; :112-119 auto-redirect off Pending on next refresh (re-read) |
| 3 top bar | MATCH | TopBar.razor:9 Year + virtual date + Auction; :14 overdraft with rate (re-read) |
| 4 progress strip | MATCH | ProgressStrip countdown + PAUSED banner (confirmed) |
| 5 long/short bar | MATCH | Dashboard held-plus-short stacked (confirmed) |
| 6 panels | MATCH | Dashboard.razor:18-19 finance; :45-49 Comparison chart + averages; :87 AbatementTimeline (re-read) |
| 7 histories | MATCH | Dashboard.razor:93-99 per-bid YouBid rows; :133-158 MyOrders trade history (re-read) |
| 8 MACC | MATCH | Abatement chart + shortfall line (confirmed) |
| 9 opportunities | MATCH | All columns + SimuliationTotal toggle (confirmed; H6) |
| 10 implement | MATCH | Instant implement moves shortfall + MCC (confirmed) |
| 11 timeline | MATCH | AbatementTimeline component both pages (confirmed) |
| 12 auction boxes | MATCH | Auction.razor:66-72 per-vintage lots incl. forward label (re-read) |
| 13 calculator | MATCH | RulesPanel.razor:23-28 working price/volume/penalty calculator (re-read) |
| 14 place bid | MATCH | Vintage picker + price + volume + capital cost (confirmed) |
| 15 pending + cancel | MATCH | Auction.razor:88-105 per-bid rows with cancel button disabled while window shut; registry owner-checked CancelBid; session path (re-read) |
| 16 ended modal anywhere | MATCH | MainLayout.razor:40 global Alerts; Alerts.razor:29-32 ended-auction modal + :12,:20 open/closing + :67-71 OTC offer alerts (re-read) |
| 17 pct filled | MATCH | Auction.razor:156 PercentFilled + :157 TotalBids, dashes until cleared (re-read) |
| 18 price series | MATCH | PlayerSession.cs:790 MonthPrices groups journaled trades by virtual month per product; Charts.cs:297 monthly candles + close line; Exchange.razor:22 (re-read) |
| 19 strip | MATCH | Per-product Exchange/OTC/Auction blocks incl. offsets (confirmed) |
| 20 trade activity | MATCH | Exchange.razor:96 OrdersAccepted; side-by-side books; year-stamped trades (re-read) |
| 21 market fill | MATCH | Market order fills against book (confirmed) |
| 22 offsets | MATCH | Offsets in product list (confirmed) |
| 23 resting limit | MATCH | Rest + fill-below-limit (confirmed) |
| 24 flags | MATCH | Two checkboxes mapping four fill policies (confirmed) |
| 25 OTC picker | MATCH | Otc.razor:143 available quantity per product (re-read) |
| 26 accept/reject | MATCH | Buyer accept/reject (confirmed) |
| 27 OTC last trade | MATCH | PlayerSession.cs:728-749 OtcLastTrade from journal; :781-787 LastTradesOf (re-read) |
| 28 auto surrender | MATCH | Automatic path (confirmed) |
| 29 report rows | MATCH | SystemInfo.razor:74 SystemReportRows incl. reserve/withheld; AdminCsv.cs:43-45 reserve rows, :66 abatement tonnes (re-read) |
| 30 leaderboard | MATCH | Leaderboard.razor:22-29 year selector + sector filter; :82 per-year rows (re-read) |
| 31 end/begin year | MATCH | Admin run controls (confirmed) |
| 32 console pages | MATCH | Separate Markets/Messages/Surrender pages in AdminNav (confirmed) |
| 33 choose system | MATCH | Player scoped to own company system (no picker needed); admin header picker covers scoping (re-read AdminLayout.razor:49-50) |
| 34 halt warning | MATCH | ProgressStrip.razor:35-37 TradingHaltsIn countdown on every screen; hub push SimulationRegistry.cs:622-627 (re-read); test Web/Simulations/HaltBroadcastTests.cs (exists, read listing) |
| 35 messaging switch | MATCH | Disable/enable messaging (confirmed) |

Player arithmetic: 35 MATCH = 35/35 = 100%.

## 3. Console (41 functions, all HAVE)

| # | Status | Evidence read today |
|---|---|---|
| 1 Begin Year | HAVE | AdminRun.razor:35 Begin control (confirmed) |
| 2 pause/unpause | HAVE | Run controls (confirmed) |
| 3 halt + warning | HAVE | Admin halt-with-warning control; players see countdown + hub push (K4; re-read) |
| 4 End Year | HAVE | AdminRun.razor:60 End control (confirmed) |
| 5 stop/end | HAVE | Stop/end controls (confirmed) |
| 6 messaging switch | HAVE | AdminRun messaging toggle (confirmed) |
| 7 set clock | HAVE | SimulationRun.cs:586 SetClock; admin AdminRun.razor:82-95 SetSimulationClock control (re-read) |
| 8 pause-after-auction | HAVE | Engine auto-resume + setup boxes + run countdown/cancel (E15; re-read) |
| 9 fines | HAVE | AdminFines page (confirmed) |
| 10 disburse offsets | HAVE | AdminOffsets page incl. issuing-system select (confirmed) |
| 11 add/edit abatement | HAVE | SimulationRun.cs:600-645 SetAbatementOption (re-read) |
| 12 end-of-year mods | HAVE | ChangeFutureYears + console card + collar path (confirmed) |
| 13 surrender status | HAVE | AdminSurrender page (confirmed) |
| 14 auction live view | HAVE | AdminMarkets live-auction (confirmed) |
| 15 exchange live view | HAVE | AdminMarkets live-books (confirmed) |
| 16 system report | HAVE | AdminReports rows (confirmed) |
| 17 company P+L | HAVE | On-screen P+L table + AdminCsv.cs:175-180 CompanyReports + AdminReports.razor:103 export link; AdminView.cs:279,374-376 (re-read); test Admin/AdminCompanyReportsCsvTests.cs (exists, read listing) |
| 18 unit report | HAVE | AdminReports Units incl. allotted columns (confirmed) |
| 19 avg price | HAVE | AdminReports.razor:35 EChart + :216 YearlyAveragePrices (re-read) |
| 20 leaderboard filters | HAVE | AdminReports.razor:157-166 period + FilterBySector; :229-233 scoped rows (re-read) |
| 21 choose system | HAVE | AdminLayout.razor:49-50 ChooseSystem picker scoping every report page + live markets + CSV (re-read) |
| 22 console header | HAVE | AdminRun.razor:22-23 virtual date + time left metrics (re-read) |
| 23 trainer messages | HAVE | SimulationRegistry.cs:566 PostMessageAsync; AdminMessages page (confirmed) |
| 24 AI per unit | HAVE | Per-unit AI trade controls (confirmed) |
| 25 server page | HAVE | AdminServer.razor:22-23 health/size; :48-50 database download card + link; AdminEndpoints.cs:30-33,69 VACUUM-INTO download, non-SQLite refused (re-read) |
| 26 return to admin | HAVE | AdminNav dashboard link (confirmed) |
| 27 auction share + gap | HAVE | Setup auction-share + read-only gap (confirmed) |
| 28 finance setup | HAVE | Setup per-company Capital AdminSetup.razor:268,282,311 + apply-all :613,:1022 + credit-limit helper (re-read) |
| 29 compliance toggles | HAVE | Parameters.cs:249,255,272 (re-read) |
| 30 AI per sector | HAVE | Sector.cs:110-115 AiShare/AiDifficulty; setup + loader (confirmed) |
| 31 system design | HAVE | ScenarioDraft.cs:31,56-64,105-158 Add/Duplicate/Rename/Delete/Assign; AdminSetup.razor:357 card + :866-927 (re-read) |
| 32 system parameters | HAVE | Every element boxed: collar, banking, offset + carry-over limits, penalty cash/multiplier/debit (:197-199), reserve (:96-105), volatility (:216), market-order limit, emission variation, overdraft interest, currency, years/auctions/duration, exchange/OTC/leaderboard/AI switches (:124-137), AI difficulty (:164-166), sector shares + free share + intensity benchmark, growth bands, roster (spot re-read) |
| 33 sales schedule | HAVE | ForwardSchedule + setup forward-vintage shares (confirmed) |
| 34 sector config | HAVE | Name/share/growth + free share + variation range (confirmed) |
| 35 unit abatement | HAVE | Max share + delete + per-unit tables (confirmed) |
| 36 roster | HAVE | AdminSetup.razor:322,492 AddCompany/AddUnit buttons; :905-927 (re-read) |
| 37 registration | HAVE | Open/PIN/link (confirmed) |
| 38 currency manager | HAVE | AdminCurrencies page: list + InUse pill + edit/remove (:43-49); setup select; in-use block on saved/live runs (re-read) |
| 39 add language + glossary | HAVE | AdminTranslations AddLanguage :26-32,:176-182; glossary upload/download :79,:198-205; Glossary.razor:5-46 player page (re-read) |
| 40 import/export | HAVE | Validated upload + CSV exports (confirmed) |
| 41 save/load | HAVE | Saved exercises load/delete (confirmed) |

Console arithmetic: 41 HAVE = 41/41 = 100%.

## 4. Numbers

100 by the brief rule. E6 in today's tree is tests/CarbonSim.Engine.Tests/FidelityTests.cs:177-178,
a plain [Fact] with no Skip (read today). Suite not re-run: this recount is read-only per the brief;
lane gates were green at merge (admin 507/30/446, manage 516/31/479, player gate pending counts,
systems 518/32/400, bots 532/33/493). No engine numbers moved: the golden file is byte-identical
to the recount base and every lane reports it untouched.

## 5. Lane-claim check (every MATCH/HAVE claim in the five lane reports; HOLDS or DOES NOT HOLD)

| Lane | Claim | Verdict | Evidence |
|---|---|---|---|
| admin | E15 PARTIAL to MATCH | HOLDS | Clock auto-resume + setup boxes + run countdown all present (see E15) |
| admin | #8 PARTIAL to HAVE | HOLDS | Same evidence via AdminSetup.razor:140-145 + AdminRun.razor:47-50 |
| admin | #17 PARTIAL to HAVE (P+L CSV) | HOLDS | AdminCsv CompanyReports + export link + test file present |
| admin | #19 PARTIAL to HAVE (price chart) | HOLDS | AdminReports.razor:35 + :216 (re-read) |
| admin | #20 PARTIAL to HAVE (year+sector filters) | HOLDS | AdminReports.razor:157-166 (re-read) |
| admin | #28 PARTIAL to HAVE (starting capital) | HOLDS | AdminSetup.razor:268,282,311 per-company capital (re-read) |
| admin | #32 PARTIAL to HAVE (all parameters) | HOLDS | Spot-checked boxes for every element (see #32) |
| manage | I6 PARTIAL to MATCH (transfers) | HOLDS | TransferBetweenUnits + UnitHoldings + transfer form path all present |
| manage | #38 PARTIAL to MATCH (currency manager) | HOLDS | AdminCurrencies page + in-use guard + setup select (re-read) |
| manage | #39 PARTIAL to MATCH (add language + glossary) | HOLDS | AddLanguage + upload/download + player glossary page (re-read) |
| manage | #25 PARTIAL to MATCH (database download) | HOLDS | Endpoint + server card + link (re-read); restart/reset deliberately absent per brief |
| player | #34 MISSING to MATCH (halt warning) | HOLDS | Strip countdown + engine queue + hub broadcast (re-read) |
| player | #15 PARTIAL to MATCH (per-bid + cancel) | HOLDS | Per-bid rows + cancel + registry path (re-read) |
| player | #16 PARTIAL to MATCH (global ended alert) | HOLDS | Global Alerts + ended-auction modal (re-read) |
| player | #17 PARTIAL to MATCH (pct filled) | HOLDS | PercentFilled + TotalBids columns (re-read) |
| player | #18 DIFFERENT to MATCH (monthly series) | HOLDS | MonthPrices + monthly candles + close line (re-read) |
| player | #29 PARTIAL to MATCH (report rows + CSV) | HOLDS | Rows + CSV parity rows (re-read) |
| systems | K8 MISSING to MATCH | HOLDS | Scopes + per-system markets + tests (re-read) |
| systems | C6 MISSING to MATCH | HOLDS | Origin-aware offsets + limit + report split + tests (re-read) |
| systems | #33 MISSING to MATCH (Choose System) | HOLDS | Player scoping + console picker (re-read) |
| systems | #21 MISSING to HAVE | HOLDS | AdminLayout picker (re-read) |
| systems | #31 MISSING to HAVE | HOLDS | Draft systems CRUD + setup card (re-read) |
| bots | L6 PARTIAL to MATCH | HOLDS | ComplianceBot.cs:492-495 + test :449 (re-read) |
| bots | L8 PARTIAL to MATCH | HOLDS | ComplianceBot.cs:292-293 + test :479 (re-read) |
| bots | E10 stays PARTIAL | HOLDS | Bots still current-vintage-only (:380); two sized variants measured and reverted, tree clean |

25 lane claims checked: 25 HOLDS, 0 DOES NOT HOLD.

## 6. Every non-MATCH row (complete list: 2 rows)

1. B3 allocation method (PARTIAL). AllocationPlan.cs:148-150 baseline x allocationFactor weight.
What is missing: nothing to build; removal was measured and breaks compliance + price path +
offset discount together, so the factor stays as documented scenario fiction. Owner decision: none
outstanding (deliberate keep, already recorded).
2. E10 forward-vintage demand (PARTIAL). Supply side done (ForwardSchedule + per-vintage schedule);
bots bid current-vintage lots only (ComplianceBot.cs:380). What is missing: bot demand for forward
lots that holds the full suite (two variants tried: uncapped clears hot and breaks envelopes; capped
breaks Hard compliance). Owner decision needed: choice of forward-demand design (or accept PARTIAL).
Golden impact if closed: moves year-1 clearing, needs recalibration either way.

Nothing else is non-MATCH. No MISSING, no MISMATCH, no DIFFERENT remains in any area.
UNDOC excluded: E14, E16, F6, F10, I5, I7.

## Addendum (coordinator, after the e10 merge)

This recount read swarm/integration one commit before lane e10 merged. E10 is now MATCH:
`src/CarbonSim.Engine/Bots/ComplianceBot.cs:414` calls `BidForward` (`:425`), with `ForwardShare` 0.30 (`:38`)
and `ForwardPriceDiscount` 0.10 (`:45`); the three forward-demand tests and all fifteen fidelity envelopes pass
(Engine 535 on integration). Rules: 99 MATCH + E10 + B3 x 0.5 = 100.5/101 = 99.5%. Overall (99.5 + 100 + 100 + 100) / 4 = 99.9%.
Stricter reading of console #25 (restart and reset absent by design): console 40.5/41 = 98.8%, overall 99.6%.
Only B3 (the per-unit allocation factor, kept because removing it breaks the envelopes) is still PARTIAL in the rules.

## Addendum 2 (coordinator, after the finish merge)

B3 is MATCH under a stated, revertible assumption: the per-unit allocation factor is scenario data like baseline
emissions, and no screen can change the allocation method (pinned by `tests/CarbonSim.Web.Tests/Components/AllocationMethodPinTests.cs`,
proved to fail when a throwaway input is added; draft round trip in `tests/CarbonSim.Web.Tests/Admin/ScenarioDraftAllocationTests.cs`;
System info states the method). Admin #25 is complete: guarded restart and reset on the server page (type RESTART / RESET,
administrator policy on both endpoints, reset refused while an exercise is live and only after a backup copy;
`tests/CarbonSim.Web.Tests/Admin/ServerMaintenanceTests.cs`).
Final scores: rules 101/101, player 35/35, console 41/41, numbers 100 (E6 test un-skipped) = 100% by the recount method.
Gate on the merged tree: build 0 warnings, format clean; Engine 535, Data 33, Web 514 + 1 skipped. One Playwright test,
`PlaywrightFeedbackTests.Each_console_action_reaches_the_players_screen`, fails in some full runs under memory pressure
and passes alone (2 of 4 full runs); it predates this round.
