# Brief fx-leak: close the two OTC price leaks

Worktree: C:\Users\tukum\Downloads\csim-swarm\fx-leak (branch swarm/fx-leak, off main 1963e23). First read C:\Users\tukum\Downloads\csim-copy\fx-common.md (shared rules, gate, output, last action); LANE = fx-leak.

## Items (in this order)
1. **99d4fb7 exchange strip reads only offers the viewer is party to.** See rv56-rvengine.md "### 99d4fb7". Main: `OtcMarket.BestBidFor(Product)` (OtcMarket.cs:60-66) takes the highest pending price in the whole run; caller PlayerSession.cs:749. Change to `BestBidFor(Product product, Company viewer)` over `PendingFor(viewer)`. Rewrite MarketSummaryTests in place with a bystander case (bystander reads null), plus the dropped host test with a third human company (adapt: MekongCompany in TestRunFactory, FakeCompanyRoster in SimulationTestHost). Touch only that line's method in PlayerSession.cs.
2. **213bfbc OTC hub messages reach only their parties.** See rv56-rvreview.md "### 213bfbc". Main: the hub joins only the run group; SimulationRegistry.cs:513,537,556 send OtcOfferReceived/Resolved to `Group(simulationId)`. Add per-company groups (`SimulationGroups.ForCompany`), join/leave them in the hub alongside the run group (company from `_actors.CompanyForAsync`), and send OTC offer/resolve messages only to the seller's and the addressed buyers' groups. Respect main's multi-system groups and `SendOtcOfferToPartners`. Port `OtcBroadcastPrivacyTests` (three-company host test) adapted. Administrators watching the run must still see what they saw before: check the admin OTC views; if they relied on the run-group broadcast, keep an admin route and say so. The TradeExecuted tape is out of scope (pre-existing on both lines; note it, do not change it).

Effort: item 1 S, item 2 M. M = 2.
