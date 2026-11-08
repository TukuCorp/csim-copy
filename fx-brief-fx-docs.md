# Brief fx-docs: port the Batch D/E docs onto the merged code

Worktree: C:\Users\tukum\Downloads\csim-swarm\fx-docs (branch swarm/fx-docs, off swarm/fx-integration, which is main 1963e23 plus the four fx code lanes merged). Output: `fx-docs.md` in the worktree root (committed). Today is 2026-11-08 (Asia/Ho_Chi_Minh). Coordinator pane: w3M:p1.

## Context
csim-copy is a behavioural clone of EDF's CarbonSim (read `CLAUDE.md`, and `lessons.md`, especially rules 1, 9 and 12). On 2026-11-08 a force-push dropped 56 commits from main (tag `backup/origin-main-2026-11-08`). Among them are three docs commits written for the dropped line's Batch D and E code:
- b7d6eef Trainer runbook: Batches D and E (docs/trainer-runbook.md: sections 2.4 carry-over and reserve with a worked year end, 4.1 console menu page by page in both languages, 5.1 player-visible Batch D/E features and open limits)
- 7f28708 Tester guide: checks and known limits for Batches D and E (docs/tester-guide.md section 10)
- 1c015ce Handover: where Batches D and E live and what is still open (docs/handover.md section 5 paragraphs)
- bf10ffa (activeContext record, not to port) holds a found-not-fixed list worth checking.
See rv56-rvconsole.md in C:\Users\tukum\Downloads\csim-copy, section "### b7d6eef, 7f28708, 1c015ce" and "Commits needing no detail".

Main implemented Batch D/E independently, with different choices in places. The owner kept main's: the A5 offset carry-over limit is a volume in TONNES (not a share); the exercise currency comes from the managed currency list (no per-exercise exchange rate); E12 reserve, F3 all-or-none and G3 multi-partner OTC are main's versions. This run also merged fixes now in the code: OTC offers and the strip's top offer are private to the two parties, OTC hub messages go to the parties only, the abatement pill matches the timeline bar, a scenario AI share applies on load (console and loader), per-switch Controls labels, comparison bar labels, the server log copy redacts secrets and keeps EF chatter out. The lane reports are on the branch: `fx-fx-leak.md`, `fx-fx-engine.md`, `fx-fx-web.md`, `fx-log.md`.

## Task
1. Read each dropped docs commit (`git show <sha>`). For every paragraph, decide against the code on THIS branch: KEEP (true as written), ADAPT (rewrite to what this branch does: cite the file), SKIP (describes dropped-line behaviour or is already covered in main's docs: say where).
2. Before adding text, read the target doc on this branch and do not duplicate what is already there; extend or correct the existing passage instead. Keep each doc's existing structure and numbering style.
3. Write the ported sections into docs/trainer-runbook.md, docs/tester-guide.md and docs/handover.md. Use the console's actual labels from `src/CarbonSim.Web/Resources/SharedStrings.resx` (English) and `SharedStrings.vi.resx` (Vietnamese) when you name a button or field.
4. Where the dropped text gave a worked example with numbers, recompute it against this branch's rules (carry-over in tonnes, reserve withholding as coded). Any measured figure (auction prices, compliance counts, leaderboard spread) must be read from `tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md` (lesson 12); never copy the dropped line's figures (100.00/154.17/157.22, 717 of 726 are the dropped calibration and wrong here).
5. Add to the tester guide's Batch D/E checks one short check per fix merged this run (listed above), stating what a tester does and sees.
6. Check the bf10ffa found-not-fixed list against this branch (carry-over removals reaching a screen/report/CSV; new rules in the rules panel and changeable mid-run; AllOrNone vs FillOrKill reading the same "No"; a cancelled all-or-none market order reporting only "Order sent"). For each: STILL OPEN (cite code) or FIXED (cite code). Record the still-open ones as known limits in the tester guide and the handover open list. Do not fix code.

## Evidence rules
Every statement you write about behaviour must be true of this branch's code; in fx-docs.md cite `path:line` for each ADAPT and each found-not-fixed verdict. Label each verdict VERIFIED (read the code) or UNVERIFIED. NOT FOUND is acceptable.

## Hard rules
1. Docs only: change nothing under src/ or tests/, and do not edit activeContext.md or lessons.md. Do not run dotnet build/test (not needed); if you must, use `powershell -File C:\Users\tukum\Downloads\csim-swarm\build-lock.ps1 ...`.
2. Never copy text from carbonsim.org or research/ (lesson 1). Plain English, short sentences; Vietnamese labels exactly as in the resx.
3. Commit on swarm/fx-docs (small commits per doc; last line `Co-Authored-By: Codex swarm lane fx-docs`). Never push, never touch other branches.
4. UTF-8; avoid the dollar sign in shell text sent to herdr. No raw dumps into the terminal.

## Output
`fx-docs.md`: per dropped commit, a table of paragraph -> KEEP/ADAPT/SKIP with reason and citation; the found-not-fixed verdicts; the list of doc sections added or changed; any figures recomputed and their source.

## Last action (mandatory)
As your very last action run (no --wait):
herdr agent prompt w3M:p1 "fx-docs finished: N sections ported, M found-not-fixed still open, file fx-docs.md on branch swarm/fx-docs"
Use the real values. If you could not finish, still send it with the true state.
