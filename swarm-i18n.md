# swarm-i18n: translations and glossary (admin #39) and localisation completeness

Branch `swarm/i18n`. All four items done. Today is 2026-11-07.

## Item 1 - every user-visible string through the resources

What was built: the bypass sweep. The console abatement picker (`cost`, `t/yr`), the `t` tonne-unit suffix on seven screens (RulesPanel, Auction, Exchange, SystemInfo, Waiting, AbatementTimeline), the `h m s` duration clock in `Display.Duration`, and the 404 page now read from `SharedStrings.resx` with placeholders for the figures.

New keys, in one block: `AbatementOptionLabel`, `TonnesShort`, `DurationHours`, `DurationMinutes`, `NotFound`, each with a Vietnamese value.

Files touched: the seven `.razor` files above plus `Routes.razor` and `Components/Shared/Display.cs` (the clock now formats resource strings via `ResourceManager` for the current UI culture; English renders byte-identical).

Tests added: `LocalizationScanTests` fails on any literal English text node in any `.razor` outside an (empty) allow-list, plus a `.cs` guard against rebuilt clock/rate/option literals; and `VietnameseCompletenessTests` (see item 2). Both were seen red first: the scan listed the six `t` suffixes, `(cost, t/yr)`, the clock literals and the 404 sentence; the parity test went red when the English-only keys landed.

Calibrating the scanner took several rounds: it now blanks comments, directives, at-code blocks, control-flow statements (including bare `else` continuations and statement lines inside control-flow bodies), and every at-expression before cutting text nodes, so lambdas and comparisons never split a node. No false positives remain; the allow-list is empty by design.

Assumptions: Vietnamese writes the clock units out while English keeps the symbols; `TonnesShort` reads `t` in both languages (unit abbreviation, allow-listed in the parity test); the scan's statement-line heuristic is documented in the test.

On screen: English renders identically (same words, same clock); Vietnamese gains the option sentence, worded durations, and a translated 404 page. Golden: untouched.

Left out: nothing for this item.

## Item 2 - Vietnamese completeness

What was built: `VietnameseCompletenessTests` pins that every English key exists in `SharedStrings.vi.resx`, non-empty, and not identical to the English unless allow-listed (proper nouns, loanwords, codes, self-named languages, the `t` unit). Baseline was already 546/546 with five allow-listed identicals; the test went red on the new English-only keys, green again with their Vietnamese values.

All new keys (item 1 plus item 3's page strings and glossary strings) ship with natural Vietnamese ETS wording consistent with the existing file. One identical pair needed: `GlossaryTerm_Otc` stays `OTC` in both (international code, allow-listed with a comment after the full suite caught it).

Files touched: both `.resx` files (one appended block per item), the new test. Golden: untouched.
## Item 3 - admin #39 translations console page and player glossary

What was built: an admin-only console page `/admin/translations` (linked from the console nav) listing every resource key with its English and Vietnamese values, a search box, and per-key Save/Clear for a host-level override; and a player page `/glossary` (linked from the player menu) defining the 22 domain terms from CLAUDE.md in both languages, in our own words.

Storage: a JSON override file in the app data folder (`App_Data/translation-overrides.json` under the content root, or the path in the new `CarbonSimHostOptions.TranslationOverridesFile`). Picked over a database table as the simplest thing the brief allowed. Overrides take effect without a restart: `OverrideStringLocalizer` wraps the shared localiser and the service re-reads the file whenever its length or timestamp changes. A mistyped override with bad placeholders reads as written rather than taking its screen down.

Files touched: new `src/CarbonSim.Web/Localization/TranslationOverrideService.cs` (plus `TranslationEntry`) and `OverrideStringLocalizer.cs`; `Components/Admin/AdminTranslations.razor`; `Components/Pages/Glossary.razor`; `Program.cs` (two registrations); `CarbonSimHostOptions.cs` (one property); `AdminNav.razor` and `NavMenu.razor` (one link each); `docs/trainer-runbook.md` (translations bullet, config-table row).

Tests added, all seen red first (as build errors for the missing types, then as behaviour failures while wiring): `TranslationOverrideTests` (9: round-trip, entries, clear, validation, external-file pickup without restart, default path), `TranslationPageTests` (list/save/clear/search) plus `GlossaryPageTests` (both languages). Wiring fixes on the way: a bUnit context of our own because the shared admin fixture seals DI in its constructor; `Input` (not `Change`) for the `oninput` search box.

Assumptions: `OTC` stays untranslated as a term label; banking is worded generically (within the banking limit); the bot mark in `Display.Mark` still reads the raw `ResourceManager` and bypasses overrides (one edge, documented).

On screen: two new pages plus one link in each menu. The player nav count moves 11 to 12 (`ShellTests` updated with the reason). Golden: untouched.

Left out: `AddLanguage` and `UploadGlossary` from the recount row's category list (only English and Vietnamese ship, no upload UI — a bigger feature needing a resx-compilation story); and database storage for overrides (JSON file chosen as simplest).
## Item 4 - culture switch on every page

What was built: `CultureSwitchTests` renders all 11 player screens plus Waiting and Glossary, and all 12 console screens plus Runs/Setup/Translations, under `vi-VN` and `en-US`, asserting the page's own title key reads Vietnamese (and no English fallback) under a Vietnamese culture. `CultureCookieTests` pins the integration side: `/sign-in` reads English with no cookie and Vietnamese with the culture cookie (including `lang="vi"`), and a trainer override shows on the same host without a restart (set, assert, clear, assert).

Wiring fixes on the way: renamed a `Console` helper (clashed with `System.Console`); special-cased the three console pages that declare their own run parameter instead of inheriting the base page; scoped the no-fallback check to the heading for the translations page (its table lists every English value by design); HTML-encoded expected Vietnamese in the sign-in assertions (the endpoint encodes output).

Files touched: new `Components/CultureSwitchTests.cs`, `CultureCookieTests.cs`. Golden: untouched.

## Gate

Through the shared lock, one at a time: `dotnet build CarbonSim.sln` (0 warnings, 0 errors), `dotnet format CarbonSim.sln --verify-no-changes` (clean), then Engine (459 passed + 1 skipped E6, no engine changes in this lane), Data (26 passed, no data changes), Web (421 passed + 1 skipped LoadFullTests by design). Baseline before Batch D was Engine 441+1, Data 25, Web 337+1; the rest is Batch D plus this lane's 48 new tests. The full Web run caught two lane issues after the filtered runs were green (ShellTests nav count, OTC parity); both fixed and re-run green.

## Proposed re-score

- Item 1 (no recount row; Batch A leftover): MATCH - no bypassing string remains, proven by the scan test.
- Item 2 (no recount row): MATCH - every key translated, proven by the parity test.
- Item 3 against recount row admin #39 (was MISSING): PARTIAL - the management UI and both-language glossary exist and overrides work, but `AddLanguage`/`UploadGlossary` (new-language upload) are not built.
- Item 4 (no recount row): MATCH - all 27 screens follow the culture cookie, proven per page plus integration.
