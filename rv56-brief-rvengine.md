# Brief rvengine: review the dropped commits in your slice and recommend an action per commit

Output file: `rv56-rvengine.md`.
Folder: this folder (C:\Users\tukum\Downloads\csim-copy). Throwaway files go in `_rv56/`. Today is 2026-11-08 (Asia/Ho_Chi_Minh).

Context: On 2026-11-08 the owner force-pushed local `main` (now 1963e23, the merge of `swarm/integration`) over GitHub's `main`. That dropped 56 commits (PRs #2-#7, made 2026-11-04 by cloud Claude sessions and a teammate) from `main`. They are kept under tag `backup/origin-main-2026-11-08` (dcf1212); merge base with current main is 293c89b. Both lines implemented many of the same items (Batch D review fixes, Batch E A5/E12/F3/G3, Batch F E6, Batch G B12/#30/#38, admin #25) independently. The owner wants to know, commit by commit, what in the dropped line is worth bringing back onto current `main`, and how. Read CLAUDE.md and lessons.md first for project rules and vocabulary.

Three lanes split the non-merge commits; stay on yours:
- `rvengine`: engine/data/scenario commits (A5, E12, F3, G3 engine, F3 review tests, Batch F E6 scenario + docs + record, B12, #30, #38 engine, data persistence, migration BOM).
- `rvreview`: Batch D and Batch E review fixes on the web side, G3 web reviews, test hygiene.
- `rvconsole`: admin #25 server page, Batch G web (setup, currency display, system info), docs and activeContext commits.

## Method for each commit
1. `git show --stat <sha>` then `git show <sha>` (read the diff; do not print whole diffs into files).
2. Find whether current `main` already has the same behaviour: `git grep -n <term> main -- <path>`, `git show main:<path>`, read its tests. Compare `git diff 293c89b main -- <path>` where useful.
3. Classify: COVERED (main has the same behaviour), DIFFERENT (main has the feature with a different behaviour or rule choice: describe both and say which is closer to CarbonSim per research/ or the acceptance envelopes), MISSING (main lacks it), OBSOLETE (notes/docs superseded by main's own).
4. Action: PORT (say how: cherry-pick likely clean / re-implement on main's design; effort S/M/L; conflict risk; tests to bring), DROP (why), or DECIDE (the owner must choose; state the choice in one line).
5. For DIFFERENT, name the exact files and test names on both sides.

## Evidence rules
- Evidence is the code and tests on the two refs. Cite `ref:path:line` for every claim.
- Label every claim: VERIFIED (you read the code/test on main and on the tag), PARTIAL (read one side only), CLAIMED (commit message only), NOT FOUND (searched, not on main: give the search), UNVERIFIED. NOT FOUND is an acceptable answer; never guess that main has something.

## Hard rules
1. Read-only. Do not commit, checkout, switch branch, stash, reset, edit tracked files, or create worktrees in this folder. Use `git show`, `git grep`, `git diff`, `git log` on refs only. Only write your output file and files under `_rv56/`.
2. Do not run `dotnet build` or `dotnet test` (the machine has about 2 GB free RAM and other agents share it).
3. Do not paste raw diffs or large file dumps into the output; short quoted lines (under 5) are fine.
4. UTF-8; avoid the dollar sign in shell text. Write in plain English.

## Your commits (oldest first)
c43644e A5 offset carry-over limit
1c61387 E12 government reserve withheld
a7b39e8 F3 non-partial order rests until fillable whole
336c9b0 G3 one OTC offer to several partners (engine, data, web parts: review all)
99d4fb7 Review: OTC top open offer reads only offers the player is party to (engine part; web part too)
ab1e3f1 Review: abatement status pill reads same moment as timeline bar (engine part)
8a16786 Review F3: triggered stop and restored resting order tests
f25ccc3 Batch F: re-author the scenario so E6 leaderboard spread holds (note: main also re-baselined the golden; compare scenarios/ and the golden)
a705b7c Batch F docs: quote the re-baselined golden
e6428bf Batch F record: E6 sweep table
b89246f B12 per-sector intensity target
441589a #30 sector AI share and difficulty
bdd1e10 #38 exercise currency (engine)
ca2c9ac Data: save/load intensity target, AI distribution, currency
3d4a2ba Migration files: drop byte order mark

## Output
`rv56-rvengine.md`:
1. Summary: counts by class and by action, and the top 3 things to port (one line each).
2. Table, one row per commit: sha | subject | class | action | effort | conflict risk | evidence label | main-side location | note.
3. Detail per DIFFERENT and MISSING commit: what the dropped commit does, what main does, recommendation, the tests to bring over.
4. DECIDE list for the owner.
5. Suggested order to port.

## Last action (mandatory)
When the file is finished, as your very last action run:
herdr agent prompt w3M:p1 "rvengine finished: N commits reviewed, file rv56-rvengine.md"
(replace N with the real count; do not use --wait). If you could not finish, still run it with the true state, e.g. "rvengine finished: partial, file rv56-rvengine.md".
