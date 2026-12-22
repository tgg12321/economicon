# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

Lanes run in parallel. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- Put a new bench scenario in its own partial file.
- `m4-control-screenshots` owns the control server and works in `src/Economicon.Host`; `m4-sample` owns its sample folder
  and draws text through `src/Economicon.UI`. Keep edits to `GameHost` small.
- `m5-table-spike` is already in this branch: it was finished and green when this goal started.

## 2026-12-22 — Planned 10 tasks

The eight *Done when* items are the outcomes, copied verbatim. The order follows goal.md's *Approach*, and
every risk under *Risks and unknowns* is settled inside the first task that uses its answer:

| Task | Approach item | Outcomes it proves |
|------|---------------|--------------------|
| T1 kinds, rows and columns, explicit-stack descent | 1 | nested layout |
| T2 grow, shrink, minimum and maximum, alignment | 1 | nested layout |
| T3 logical units to pixels, three resolutions | 2 | three resolutions agree |
| T4 cached layout and invalidation with counters | 3 | only what changed |
| T5 clip, scroll containers, hit testing | 4 | scrolling, clipping and hit testing |
| T6 the table on the general tree | 5 | the table lives in the tree |
| T7 the Ui pass drawn, clipped and batched | 6 | the table is drawn |
| T8 both scenes at reduced size, allocation tests | 7 | the frame path allocates nothing |
| T9 the mod's table, the game repo's full gate | 7 | a mod lays out its own table; the gates |
| T10 held: bench registration and owner-PC timings | 8 | the budgets (deferred, never passed) |

**Why ten tasks and not eight** (the skill asks for a reason above eight). *Done when* item 1 alone is the
whole of measure and arrange — fixed sizes, padding, gaps, grow, shrink, both alignment axes, minimum and
maximum, three error cases and a 1,000-deep tree — which is two sessions of work, not one, so it is T1 and T2.
The other extra is T9: the mod's table and the other repo's gate are small and sit outside `src/`, and
`finish-goal` covers only this repo's full check and CI, so the `tradegame-game` run in *Done when* item 8
needs a task. T10 is the held task goal.md's *Performance* asks for.

**Risks, each inside the task that uses the answer.** Rounding at 4/3 is T3's first criterion (a decision
record with worked numbers) and is settled before anything is drawn. Re-layout spread is T4's second and third
criteria, with the counters arriving with the first cached layout. Clips breaking batches is T7's first
criterion, with draw calls counted in a many-clip scene before the mechanism is chosen — the same record says
whether the compiled shaders under `src/Economicon.Render/Shaders/Compiled` must be regenerated, which is the
compiled-shader risk. Glyph page refills are T7's last criterion, as a second picture. Real monitors stay a
follow-up, as goal.md says. No risk could stop the goal before it starts, so none earns a spike of its own.

**Files outside `src/` and `tests/` the plan expects to change**, each the agent's to make with a one-line
reason (workflow doc, *Settings and test changes are yours, with a reason*):
`src/Economicon.UI/PublicAPI.Unshipped.txt` (T1, T2, T3, T5, T6), the same file for `Economicon.Host` and
`Economicon.Render` (T7), `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` (T9), the `presentation`
suite's scenario list and `benchmarks/baselines.jsonl` by appending (T10). No process file is touched and no
project is added, so the shared solution filters stay as they are. Public API files conflict with the
`m5-data-binding` lane by text only: keep both sides.

**The guard scan is red on this branch, from its topology, not from this goal.** The branch was cut from
`goal/m5-table-spike`, so it carries that goal's 36 commits including `work/m5-table-spike/goal.md`, and the
guard exempts only the branch's own goal statement (scripts/check.ps1:265). That is parked as Q1: only the
owner can clear it, by merging the spike's open pull request (#63) to `main`, after which `git merge
origin/main` here makes it green. Build and the fast tests are green; this is the one violation. The planning
commit is not its cause — `git show --stat ca0764f1` touched only `work/m5-layout-tree/`.

**One question is parked (Q1, above).** No *Done when* item needs a creative decision or crosses a
guardrail; the parked question is the branch's red guard scan. Two open choices
are the agent's and are logged as `Owner review:` assumptions when they are made: the player multiplier's
range (T3, goal.md asks for it by name) and the clip mechanism if it would mean regenerating compiled shaders
(T7).
