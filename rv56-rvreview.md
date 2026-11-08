# rv56 review: dropped Batch D / Batch E web-review commits (lane rvreview)

Lane: rvreview (Batch D and Batch E review fixes on the web side, G3 web reviews, test hygiene).
Refs: dropped line under tag backup/origin-main-2026-11-08 (tip dcf1212); current main is 1963e23; merge base 293c89b.
Method: git show on each dropped commit, git grep / git show on main, diff 293c89b..main where useful. No diffs pasted below.
Date: 2026-11-08. Evidence labels: VERIFIED (read code/tests on both refs), PARTIAL (one side only), CLAIMED (message only), NOT FOUND (searched, absent).

## 1. Summary

12 commits reviewed: 5 MISSING, 2 DIFFERENT, 1 COVERED, 4 OBSOLETE. Actions: 7 PORT, 5 DROP, 0 DECIDE.

Top 3 things to port:
1. 213bfbc hub OTC privacy: main still broadcasts every offer price and outcome to the whole run (PORT, M).
2. f4b3545 own-company Missed filter: main rebuilt the cards and still shows a taken offer as missed to the taker (PORT, S, adapted).
3. 74125c1 per-switch Controls labels: main still reads Switch messaging off/on for exchange, OTC and leaderboard (PORT, S).

## 2. Table

74125c1 | Each Controls switch gets its own label (EN and VI) | MISSING | PORT | S | medium (resx tail + AdminRun.razor diverged) | VERIFIED | AdminRun.razor:118,125,132 | main still uses AdminSwitchOff/On for all three
b0e1425 | Comparison bar labels name both sides | MISSING | PORT | S | low (two resx value lines) | VERIFIED | SharedStrings.resx:596-597 both languages | old wording still on main
13c155f | Pin en-US in top bar virtual date test | MISSING | PORT | S | none (test-only) | VERIFIED | ShellTests.cs date test, no CultureScope | invariant-culture hosts print April 01
69dbc71 | Skip published-demo restart test off Windows | MISSING | PORT | S | none (test-only) | VERIFIED | PlaywrightHostFixture.cs no RequiresWindowsPowerShell; PublishedDemoTests plain PlaywrightFact + powershell | Linux CI fails without it
2a744f6 | Console abatement picker through resources | COVERED | DROP | - | none | VERIFIED | AdminAbatement.razor:30-33 via AbatementOptionLabel, resx:627 both languages | main already localises; only key name and EN wording differ
213bfbc | OTC offers reach only their two parties over hub | MISSING | PORT | M | medium (registry + hub diverged) | VERIFIED | SimulationRegistry.cs:513,537,556 Group broadcast; SimulationHub.cs no ForCompany | price hole still open on main
f4b3545 | Company never reads taken-by-another-buyer for offer it took | DIFFERENT | PORT | S | low (one predicate, adapted) | VERIFIED | PlayerSession.cs:856-862 BuildMissedOffers, no same-company filter | same bug in rebuilt MissedOffers card
12ded57 | OTC form never sends to nobody or cleared partner | DIFFERENT | PORT | S | low (one guard flag) | VERIFIED | Otc.razor:63 disabled covered; :180-182 still re-suggests | disable half covered, guard missing
72c5026 | activeContext: Batch D adversarial review | OBSOLETE | DROP | - | none | PARTIAL | main activeContext has Batch D review, not this section | findings cross-ref in section 3
b79c376 | activeContext: abatement picker note | OBSOLETE | DROP | - | none | VERIFIED | finding already covered via AbatementOptionLabel | superseded one-liner
4c54804 | activeContext: Batch E review | OBSOLETE | DROP | - | none | PARTIAL | main has RulesOffsetCarryOver/GovernmentReserve/OtcMultiPartner migrations | engine relanded independently
1302ea6 | activeContext: Batch E merge + adversarial review | OBSOLETE | DROP | - | none | PARTIAL | main lacks this section; findings map to 213bfbc/f4b3545/12ded57 + engine F3 | findings cross-ref in section 3

## 3. Detail per DIFFERENT and MISSING commit

### 74125c1 (MISSING, PORT S)
Dropped: AdminRun.razor exchange/OTC/leaderboard toggles use new keys AdminExchangeSwitchOff/On, AdminOtcSwitchOff/On, AdminLeaderboardSwitchOff/On (EN Close/Open the exchange, Close/Open the OTC market, Hide/Show the leaderboard, plus VI); messaging keeps AdminSwitchOff/On. Tests: AdminActionsTests Each_market_switch_names_what_it_switches_in_English and _in_Vietnamese.
Main: AdminRun.razor:118,125,132 still reads AdminSwitchOff/AdminSwitchOn for all three, so all three read Switch messaging off/on. NOT FOUND for AdminExchangeSwitchOff on main. VERIFIED.
Recommendation: re-implement on main (cherry-pick conflicts: main resx tail has AbatementOptionLabel at :627, AdminRun.razor diverged). Bring both bUnit tests unchanged.

### b0e1425 (MISSING, PORT S)
Dropped: ComparisonYourCost becomes Your company's cost per tonne to date, ComparisonBoardAverage becomes Leaderboard average cost per tonne, both languages; both are Scoring.Overall with plain-mean average. Test: AbatementTimelineTests The_comparison_labels_say_the_company_s_cost_per_tonne_and_the_leaderboard_average.
Main: SharedStrings.resx:596-597 still Your cost per tonne to date / Average across all companies (VI equivalents). No such test on main. VERIFIED.
Recommendation: port values plus bUnit test. Dropped wording names the unit and the leaderboard that the old labels omit.

### 13c155f (MISSING, PORT S)
Dropped: ShellTests virtual-date test runs under CultureScope en-US; assertion unchanged; comment explains Linux invariant-culture April 01 failure.
Main: date test The_top_bar_shows_the_virtual_date_a_quarter_of_the_year_in has no CultureScope and asserts April 1. VERIFIED.
Recommendation: port the two-line test-only change.

### 69dbc71 (MISSING, PORT S)
Dropped: PlaywrightFact gains RequiresWindowsPowerShell (skip off Windows with reason); restart test opts in; still runs on Windows CI.
Main: PlaywrightHostFixture.cs has only the browsers-installed skip; PublishedDemoTests.cs uses plain PlaywrightFact and starts powershell. VERIFIED.
Recommendation: port as-is; test-only.

### 213bfbc (MISSING, PORT M)
Dropped: SimulationGroups.ForCompany; hub Join/Leave also joins per-company groups via SimulationRegistry.CompanyOfAsync (on _actors.CompanyForAsync); OtcOfferReceived/Resolved go to seller + addressed buyer groups only. New OtcBroadcastPrivacyTests (three-company host test).
Main: hub joins only the run group; SimulationRegistry.cs:513,537,556 send OTC messages to Group(simulationId), i.e. every watcher. Main has _actors.CompanyForAsync (SimulationRegistry.cs:182,191,811), so CompanyOfAsync is a thin wrapper away. NOT FOUND for ForCompany/OtcBroadcastPrivacy on main. VERIFIED.
Recommendation: re-implement (main registry/hub diverged: multi-system groups, SendOtcOfferToPartners). Bring OtcBroadcastPrivacyTests whole. Highest-value port: rival companies can currently read offer prices.

### f4b3545 (DIFFERENT, PORT S adapted)
Dropped (tag cards: OffersToAnswer + OffersReceived + MyOffers): BuildOffersReceived drops a Missed copy when same GroupId was Accepted by the same company; renamed host test One_offer_to_two_units_of_one_company... plus new Only_a_partner_that_did_not_get_the_offer_sees_it_missed.
Main (rebuilt cards: OffersToAnswer + MyOffers + MissedOffers, PlayerSession.cs:359, PlayerView.cs:85): BuildMissedOffers :856-862 lists every Missed copy with no same-company-accepted filter, so the taker still sees the sibling copy under Offers I missed. Main OtcPartnerScreenTests.cs:39 covers single-partner missed (unaffected). VERIFIED both sides.
Recommendation: port predicate adapted onto BuildMissedOffers; port both host tests adapted to the MissedOffers card.

### 12ded57 (DIFFERENT, PORT S)
Dropped: send disabled when _buyerUnitIds empty plus _buyerSuggested flag so first-partner suggestion happens once and a cleared list stays cleared; test With_no_unit_chosen_nothing_can_be_sent.
Main Otc.razor: :63 already disables on empty buyer list (IReadOnlyList shape), so that half is COVERED; :180-182 still re-suggests the first counterparty on every parameter set, so a cleared list comes back on refresh. Tag OtcSeveralPartnersTests.cs absent on main; multi-partner send covered in OtcPartnerScreenTests.cs but no no-unit test. VERIFIED.
Recommendation: port only the _buyerSuggested guard plus the no-unit test adapted to main shape.

### 2a744f6 (COVERED, DROP)
Dropped: picker option text moves into AdminAbatementOption_X_Y_Z_W (EN cost/cuts t a year; VI chi phi/moi nam). Test: The_abatement_picker_describes_each_project_in_the_trainer_s_language (vi-VN).
Main: AdminAbatement.razor:30-33 already renders via Strings AbatementOptionLabel with Display.Money/Tonnes; resx:627 has both languages (EN cost/-t/yr; VI chi phi/tan/nam). A vi-VN render already satisfies the dropped assertions. VERIFIED both sides.
Recommendation: DROP. Only key name and EN phrasing differ; behaviour is covered.

### 72c5026 and 1302ea6 (OBSOLETE prose; findings cross-ref, do not port text)
72c5026 Batch D adversarial: BestBidFor viewer filter and StatusAt/PointIn are engine-lane items (rvengine owns 99d4fab/ab1e3f1; main OtcMarket.cs:65 still whole-run, main has no StatusAt) - not this lane. Switch labels = 74125c1 MISSING port; comparison = b0e1425 MISSING port; hygiene = 13c155f + 69dbc71 MISSING port; no-change checks need no action.
1302ea6 Batch E adversarial: hub privacy = 213bfbc port; Missed copy = f4b3545 port adapted; OTC form = 12ded57 guard-half port; F3 extra coverage (triggered stop AllOrNone cancelled; restored order never partly filled) is rvengine lane (main has AllOrNoneTests.cs + OrderOutcomeTests.cs AllOrNone coverage; exact-case parity is for rvengine). TradeExecuted tape carrying OTC price/names to all watchers is pre-existing on both sides (main SimulationRegistry.cs:634,677,753), left as-is. PARTIAL.

## 4. DECIDE list for the owner
None. Only taste item is dropped cuts t a year vs main -t/yr EN wording (2a744f6), behaviourally covered, no decision needed.

## 5. Suggested order to port
1. 13c155f date pin (S, test-only). 2. 69dbc71 PowerShell skip (S, test-only). 3. b0e1425 comparison labels (S). 4. 74125c1 switch labels (S; after 3 to touch resx once). 5. 12ded57 re-suggest guard (S). 6. f4b3545 Missed filter adapted (S). 7. 213bfbc hub privacy (M, last: touches the channel 5 and 6 test against). Do not port: 2a744f6 (covered); 72c5026/b79c376/4c54804/1302ea6 prose (obsolete).

