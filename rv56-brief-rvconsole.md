# Brief rvconsole: review the dropped commits in your slice and recommend an action per commit

Output file: `rv56-rvconsole.md`.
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
4bf98c2 Admin #25: redacting in-memory copy of recent log lines
5ba2cf3 Admin #25: the console's server page
8950bed Admin #25: keep database command chatter off the server page; Playwright walk
3a3c1e4 Admin #25: mask a registration PIN set while the host runs (security: check carefully whether main leaks it)
63e7015 Docs: server page in runbook and deployment notes
6d13430 activeContext: #25 server page review
2381e78 activeContext: #25 gate note
6975d61 Setup screen: intensity benchmark, AI distribution, currency per exercise
5a830d9 CurrencyDisplay carries an exercise's own code, sign, rate
874dbe6 Screens and room messages write money in the run's currency (#38)
a55ec1a System info and console run page show benchmark, AI distribution, currency
821ed4c Review: setup applies a scenario's AI share on load; two labels reworded
02d0765 Docs: intensity benchmark, AI distribution, currency on New exercise
b7d6eef Trainer runbook: Batches D and E
7f28708 Tester guide: Batches D and E
1c015ce Handover: Batches D and E
bf10ffa activeContext: docs for D and E review
Note: main's swarm line did its own #25 (server page + SQLite download + guarded restart/reset). Compare the two #25 pages feature by feature.

## Output
`rv56-rvconsole.md`:
1. Summary: counts by class and by action, and the top 3 things to port (one line each).
2. Table, one row per commit: sha | subject | class | action | effort | conflict risk | evidence label | main-side location | note.
3. Detail per DIFFERENT and MISSING commit: what the dropped commit does, what main does, recommendation, the tests to bring over.
4. DECIDE list for the owner.
5. Suggested order to port.

## Last action (mandatory)
When the file is finished, as your very last action run:
herdr agent prompt w3M:p1 "rvconsole finished: N commits reviewed, file rv56-rvconsole.md"
(replace N with the real count; do not use --wait). If you could not finish, still run it with the true state, e.g. "rvconsole finished: partial, file rv56-rvconsole.md".
