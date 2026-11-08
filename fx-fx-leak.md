# fx-leak: the two OTC price leaks, closed

Branch `swarm/fx-leak`, off main 1963e23. Two items, both done; gate green.

## Item 1 - DONE - ce87ebd - the exchange strip reads only offers the viewer is a party to

**What was built.** `OtcMarket.BestBidFor` now takes the viewing company as well as the product and
reads `PendingFor(viewer)` instead of every pending offer in the run, so the strip's top open offer is
private to the seller and the unit the offer names. The single caller in `PlayerSession` passes the
company whose books are being built. The doc comment is rewritten to state the new meaning instead of
documenting the whole-run reading as an assumption.

**Files touched.**
- `src/CarbonSim.Engine/Market/Otc/OtcMarket.cs` (the method and its comment)
- `src/CarbonSim.Web/Player/PlayerSession.cs` (one line, the strip's `OtcBestBid`; nothing else in the file)
- `tests/CarbonSim.Engine.Tests/Market/MarketSummaryTests.cs` (rewritten in place)
- `tests/CarbonSim.Web.Tests/Simulations/MarketSummaryHostTests.cs` (new three-company host test)
- `tests/CarbonSim.Web.Tests/Simulations/SimulationTestHost.cs` (roster gains the third company)
- `tests/CarbonSim.Web.Tests/Simulations/TestRunFactory.cs` (the `MekongCompany` constant)

**Tests, each seen red first.**
- `MarketSummaryHostTests.The_otc_top_open_offer_counts_only_offers_the_player_is_a_party_to` (new; ported
  from the dropped commit): Delta offers Vintage 1 to Red River at 125. The seller reads 125, the buyer
  reads 125, and Mekong, a third human company in the run, must read nothing. Seen red against the old
  engine: "Did not expect a value because another company's private offer must not leak, but found 125M."
  Green after the change.
- `MarketSummaryTests.The_otc_best_bid_is_the_highest_price_among_the_open_offers_the_viewer_is_a_party_to`
  (rewritten from `..._still_open_for_that_product`): the same fixture now adds a bystander company and
  asserts it reads null, that the seller sees its own offers, and that an answered offer drops out. This
  one could not be run red on its own, because the new signature does not compile against the old engine;
  the host test above is the red proof for the same defect, taken before any code changed.

**What moved on screen (lesson 9).** The exchange screen's strip has one top open offer figure per product
(`ProductBookView.OtcBestBid`). Before: the highest asking price of any pending OTC offer in the run, so a
company that was party to nothing saw another pair's private price. After: blank unless the viewer is the
seller or the addressed buyer; a seller still sees its own asking prices. No other screen reads this
figure. The lists a player acts on (Offers to answer, My offers, Offers I missed) already read only the
player's own offers on main and do not change.

**Assumption (inline in `OtcMarket.cs`).** The strip is called "best bid" but the OTC desk has no bids, so
it shows the highest price still asked among the offers the company can see, and a seller counts as able
to see its own offer.

**Left out.** Nothing.

## Item 2 - DONE - 418972e - OTC hub messages reach only their parties

**What was built.** Each connection now joins a per-company group inside the run as well as the run group.
`OtcOfferReceived` and `OtcOfferResolved` go to the seller's and the addressed buyer's groups only, so a
rival company hears neither the offer nor its price nor how it ended. With a multi-partner send, each
partner hears only its own copy, and a partner whose copy an acceptance overtook now receives its own
"Missed" resolution instead of learning of it on the next screen refresh.

Concretely:
- `SimulationGroups.ForCompany` names the per-company group; `JoinSimulation` adds the caller's company
  group (from `_actors.CompanyForAsync`, through the new `SimulationRegistry.CompanyOfAsync`) and
  `LeaveSimulation` removes it again, both beside the existing run group.
- `SimulationRegistry` gained `Parties` (the two companies an offer copy is between), `PendingCopies` and
  `AnnounceCopiesAsync` (the sibling copies one answer settled), and routes the three OTC sends through
  them.
- The three OTC methods no longer use the single-system shortcut `run.Otc`, which throws on a run with
  more than one trading system: the send reads the seller's desk, the answer reads the buyer's desk, and
  the cancel searches every desk with the caller's own offer preferred, because offer ids are numbered
  per desk and a multi-system run can repeat one. Main's multi-system markets and
  `SendOtcOfferToPartners` are untouched otherwise.

**Files touched.**
- `src/CarbonSim.Web/Simulations/SimulationHub.cs` (the group name, join, leave)
- `src/CarbonSim.Web/Simulations/SimulationRegistry.cs` (the three OTC methods, four helpers)
- `tests/CarbonSim.Web.Tests/Simulations/OtcBroadcastPrivacyTests.cs` (new; ported three-company hub test)

**Tests, each seen red first.** `OtcBroadcastPrivacyTests`, ported whole and adapted to main's single-id
return from `SendOtcOfferAsync` and to reading the copies from the run's own desk:
- `An_offer_reaches_only_the_seller_and_the_unit_it_is_addressed_to`: red with "Mekong is not a party ...
  but found at least one item" (the bystander heard both OTC events). Green after the change.
- `Each_partner_hears_only_its_own_copy_and_only_the_one_who_missed_it_hears_it_missed`: red with
  "Expected Ids(RedRiver, OtcOfferReceived) to be equal to {1L}, but {1L, 2L} contains 1 item(s) too many"
  (a partner heard its rival's copy). Green after the change.

**Regression caught and fixed in the same item.** The first ownership-checked lookup turned another
company's attempt to withdraw someone else's offer into "no such offer"
(`MarketActionTests.A_company_cannot_withdraw_an_offer_another_company_made` went red in the full run), so
the lookup keeps main's refusal: an offer that exists is found and the ownership check reports
`UnauthorizedAccessException`. Re-run green.

**What moved on screen (lesson 9).** Nothing visible on the Blazor screens, which are server-rendered and
read the run through the player's session: the price a rival could see was already filtered there, and the
strip fix in item 1 is what a player actually reads. What changes is the SignalR channel: a company no
longer receives another pair's `OtcOfferReceived` / `OtcOfferResolved`, and the buyer of a copy that was
overtaken gets its "Missed" resolution pushed as it happens rather than on the next refresh.

**Administrators.** Checked, and left as they were, because nothing they use relied on the broadcast: the
admin console has no OTC offer view at all (`AdminRun` shows only the OTC access switch; the reports read
aggregate prices), and every admin screen reads the run server-side rather than off the hub. No browser
client subscribes to these events today. An administrator connection resolves to no company, so it joins
only the run group: it keeps everything the console shows and loses only a push nothing consumes.

**Assumptions.**
- An offer's parties are its seller's company and the buyer unit's company, and one company group serves
  both. Inline comment on `Parties`.
- The group key is the company name, which `ScenarioLoader` forces to be unique within a run.
- Offer ids restart on every OTC desk, so a cancel resolves the caller's own offer first when two desks
  hold the same id. Inline comment in `CancelOtcOfferAsync`.

**Left out, as instructed.** The `TradeExecuted` tape still goes to the whole run group
(`SimulationRegistry.cs` lines 688, 731 and 807 in the committed tree); it is pre-existing on both
lines and was not touched.
The multi-partner filter for the Offers I missed card (f4b3545) and the OTC form re-suggestion guard
(12ded57) belong to other lanes and were not started.

## Gate (final tree, after the last edit)

- `dotnet build CarbonSim.sln`: Build succeeded, 0 warnings, 0 errors.
- `dotnet format CarbonSim.sln --verify-no-changes`: exit 0, no changes.
- `tests/CarbonSim.Engine.Tests`: 535 passed, 0 skipped, 0 failed.
- `tests/CarbonSim.Data.Tests`: 33 passed, 0 skipped, 0 failed.
- `tests/CarbonSim.Web.Tests`: 517 passed, 1 skipped, 0 failed. The skip is
  `Load.LoadFullTests.Two_hundred_and_fifty_clients_run_a_full_twenty_minute_year`, a `[LoadFullFact]` that
  only runs when the load suite is asked for; it is not a Playwright test. The known-flaky
  `PlaywrightFeedbackTests.Each_console_action_reaches_the_players_screen` passed in this run.

Note: `src/CarbonSim.Web/Player/PlayerSession.cs` was already 1110 lines on main, over the 1000-line rule.
This lane changes exactly one line of it and leaves that split to whoever owns the file.
