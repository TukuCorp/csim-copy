# Brief rvreview: review the dropped commits in your slice and recommend an action per commit

Output file: `rv56-rvreview.md`.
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
74125c1 Each Controls switch gets its own label (EN and VI)
b0e1425 Comparison bar labels name both sides
13c155f Test hygiene: pin en-US in top bar virtual date test
69dbc71 Test hygiene: skip published-demo restart test off Windows
2a744f6 Console abatement picker describes each project through resources
213bfbc Review G3: OTC offers reach only their two parties over the hub
f4b3545 Review G3: a company never reads taken by another buyer for an offer it took
12ded57 Review G3: OTC form never sends to nobody or a cleared partner
72c5026 activeContext: Batch D adversarial review section (read for findings main may still lack)
b79c376 activeContext: abatement picker note
4c54804 activeContext: Batch E review
1302ea6 activeContext: Batch E adversarial review section (read for findings main may still lack)
Note: the lane rvengine reviews 99d4fb7 and ab1e3f1; you may cite them but do not re-score them.

## Output
`rv56-rvreview.md`:
1. Summary: counts by class and by action, and the top 3 things to port (one line each).
2. Table, one row per commit: sha | subject | class | action | effort | conflict risk | evidence label | main-side location | note.
3. Detail per DIFFERENT and MISSING commit: what the dropped commit does, what main does, recommendation, the tests to bring over.
4. DECIDE list for the owner.
5. Suggested order to port.

## Last action (mandatory)
When the file is finished, as your very last action run:
herdr agent prompt w3M:p1 "rvreview finished: N commits reviewed, file rv56-rvreview.md"
(replace N with the real count; do not use --wait). If you could not finish, still run it with the true state, e.g. "rvreview finished: partial, file rv56-rvreview.md".
