# fx-web: web-side defect ports (lane report)

Branch `swarm/fx-web` off main 1963e23. All 7 brief items DONE. One commit per item, no pushes.
Shared rules: `fx-common.md` (no `activeContext.md`/`lessons.md`/docs edits, no commits in csim-copy,
resx keys added next to related keys, only own methods/keys touched, golden file untouched).

## 1. 13c155f ShellTests virtual-date test under CultureScope en-US — DONE

- Built: test-only port; `using CultureScope culture = new("en-US")` in
  `The_top_bar_shows_the_virtual_date_a_quarter_of_the_year_in` with the dropped comment.
- Files: `tests/CarbonSim.Web.Tests/Components/ShellTests.cs`.
- Tests: existing test re-run green (1/1). Red evidence: the test has no culture pin on main
  and the dropped commit documents the Linux invariant-culture failure (`April 01` vs `April 1`);
  an invariant-mode re-run was attempted but the env var did not propagate through the lock
  wrapper, so red rests on the dropped commit record plus the rvreview VERIFIED note.
- Screen: nothing moves (test-only).
- Left out: nothing.

## 2. 69dbc71 RequiresWindowsPowerShell on PlaywrightFact; restart test opts in — DONE

- Built: exact port; `PlaywrightFactAttribute` gains the `RequiresWindowsPowerShell` property
  (skips off Windows with the reason), `PublishedDemoTests` restart test opts in.
- Files: `tests/CarbonSim.Web.Tests/Components/PlaywrightHostFixture.cs`,
  `tests/CarbonSim.Web.Tests/Components/PublishedDemoTests.cs`.
- Tests: test-only; solution builds 0 warnings. Red evidence: main used plain `[PlaywrightFact]`
  while starting `powershell` (line 139), which does not exist off Windows; the Linux failure mode
  is by inspection (this lane runs Windows).
- Screen: nothing moves (test-only).
- Left out: nothing.

## 3. b0e1425 comparison labels name the company and the leaderboard — DONE

- Built: `ComparisonYourCost` = `Your company's cost per tonne to date`, `ComparisonBoardAverage` =
  `Leaderboard average cost per tonne`, EN and VI (own wording, ported values); ported the
  `AbatementTimelineTests` label test unchanged.
- Files: `src/CarbonSim.Web/Resources/SharedStrings.resx`, `SharedStrings.vi.resx`,
  `tests/CarbonSim.Web.Tests/Components/AbatementTimelineTests.cs`.
- Tests: new test FAILED before the fix (old labels), then all 10 AbatementTimelineTests green.
- Assumption: the dropped Vietnamese wording is the natural translation of the new English
  labels (marked in code? No code assumption needed; resx values only).
- Screen: dashboard How-you-compare card shows the two new labels; the chart legend uses the
  leaderboard-average label.
- Left out: nothing.

## 4. 74125c1 per-switch Controls labels — DONE

- Built: exchange/OTC/leaderboard toggles use new keys `AdminExchangeSwitchOff/On`,
  `AdminOtcSwitchOff/On`, `AdminLeaderboardSwitchOff/On` (EN `Close/Open the exchange`,
  `Close/Open the OTC market`, `Hide/Show the leaderboard`; VI equivalents); messaging keeps
  `AdminSwitchOff/On`. Keys added next to `AdminSwitchOff/On`, not at the resx tail.
  Ported both `AdminActionsTests` unchanged.
- Files: `src/CarbonSim.Web/Components/Admin/AdminRun.razor` (:118,125,132), both resx files,
  `tests/CarbonSim.Web.Tests/Components/AdminActionsTests.cs`.
- Tests: both new tests FAILED before the fix (all three switches read the shared messaging
  label, `Tắt nhắn tin` in VI), then all 27 AdminActionsTests green.
- Screen: the three Controls buttons now name what they switch, in both languages.
- Left out: nothing.

## 5. 12ded57 suggest the first counterparty once — DONE

- Built: `_buyerSuggested` guard in `Otc.razor` `OnParametersSet`; a cleared buyer list stays
  cleared on refresh. The empty-list send disable was already on main (covered, untouched).
  Ported the no-unit test adapted to main shape (`IReadOnlyList<int>`, TriggerEvent +
  SetParametersAndRender).
- Files: `src/CarbonSim.Web/Components/Pages/Otc.razor`,
  `tests/CarbonSim.Web.Tests/Components/OtcPartnerScreenTests.cs`.
- Tests: new test FAILED before the fix (cleared list came back, send enabled), then all 3
  OtcPartnerScreenTests green.
- Screen: opening the OTC screen still suggests the first partner once; clearing the picker and
  refreshing no longer re-addresses the offer.
- Left out: nothing (disable half already covered on main).

## 6. f4b3545 own-company Missed filter on BuildMissedOffers — DONE

- Built: `BuildMissedOffers` drops a Missed copy when the same offer group was Accepted by the
  viewer's own company. Touched only `BuildMissedOffers` in `PlayerSession.cs`.
- Files: `src/CarbonSim.Web/Player/PlayerSession.cs`, new
  `tests/CarbonSim.Web.Tests/Simulations/MissedOfferHostTests.cs`.
- Tests: both host tests adapted to main (registry returns a group id on main, so offer ids are
  read back via `runs.Run(id).Otc.Offers` filtered by `GroupId`; two-company roster, so the
  `other` buyer in test 2 is the seller's own second unit, which the engine allows).
  Test 1 FAILED before the fix (taker saw the sibling copy as Missed); test 2 already passed
  (it guards the unaffected side). After the fix both green (2/2).
- Assumption: sending an offer to the seller's own second unit is a legitimate stand-in for a
  third partner here; the engine forbids only self-unit offers, and the registry roster allows
  only the two test companies, so no third company can register on the test host.
- Screen: the Offers-I-missed card no longer shows a taken-by-me copy to the taker; an untaken
  partner still sees its missed copy.
- Left out: nothing.

## 7. 821ed4c setup applies scenario AI shares on load — DONE

- Built: `ApplyAllAiDistributions()` after the draft loads in `OnInitializedAsync` and after an
  upload in `UploadAsync`; manual per-sector Apply button and create-time `ApplyAllAiDistributions`
  unchanged. Ported the dropped owners-on-load test adapted to main field names (first companies
  in draft order become bots).
- Files: `src/CarbonSim.Web/Components/Admin/AdminSetup.razor`,
  `tests/CarbonSim.Web.Tests/Components/SetupBatchGTests.cs`.
- Tests: new test FAILED before the fix (owners stayed human), then all 5 SetupBatchGTests green.
- Screen: New-exercise company table shows the run's owners immediately when the draft (loaded or
  uploaded) carries an AI share.
- Left out: the label reword (main `Currency code` does not repeat catalog text, so per the brief
  it was skipped) and the Sector benchmark doc sentence (not true on main: main allocates the
  benchmark times annual output with no allocation-factor/cap language, a different model from
  the dropped sentence).

## Gate

- `dotnet build CarbonSim.sln`: succeeded, 0 warnings, 0 errors.
- `dotnet format`: scoped fix-mode pass over all 12 touched C#/razor files made zero changes
  (format-clean); a full-solution `--verify-no-changes` run completed but its console output was
  lost when the polling session was reaped, so the scoped no-op is the recorded evidence. No
  other files were touched by this lane.
- `dotnet test tests/CarbonSim.Engine.Tests`: 535 passed, 0 failed, 0 skipped.
- `dotnet test tests/CarbonSim.Data.Tests`: 33 passed, 0 failed, 0 skipped.
- `dotnet test tests/CarbonSim.Web.Tests`: 520 passed, 1 failed, 1 skipped of 522. The single
  failure is `PlaywrightFeedbackTests.Each_console_action_reaches_the_players_screen`, the known
  flaky test named in fx-common.md (empty money cell, timing flake in the feedback walk;
  Playwright-only, unrelated to this lane's screens). A filtered re-run of that test was queued;
  result below. The skip is the load test's 250-client year (skipped by design).
- Flaky re-run: PENDING at report time (queued behind other lanes on the shared lock).
- Flaky re-run: PASSED on re-run (1/1, 11 s), confirming the flake.
- Golden file: untouched (no golden-file paths in this lane's diff).
- File sizes: all touched files at or under 1000 lines (`PlayerSession.cs` 984,
  `AdminSetup.razor` 966).
