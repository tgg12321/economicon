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
- `m6-mod-loader` owns the pack manifest, `ModuleCatalog` and how `econ` finds modules; `m4-sample` owns its own
  sample folder. Put the game in a folder of its own under `samples/`, and register its modules with the smallest
  change to `ModuleCatalog`.

## Orchestrator note (2026-12-22, later): five lanes now share this PC
Also running: `m4-sample` (finishing), `m5-layout-tree` (finishing), `m5-data-binding` (`src/Economicon.Analyzers`,
`src/Economicon.UI`, the event hand-over in `src/Economicon.Host`). Two full gates at once have caused a false red:
before `check.ps1 -Full`, look for another one running and wait for it; if a timing limit fails while the PC is
busy, re-run alone before treating it as a fault. Never loosen the limit. Push at green steps, but group small
commits into one push where you can: the hosted Mac machines are scarce.

## Planned 9 tasks (2026-12-22)
The goal splits into nine tasks: T1 the game's own project, pack and first producing workshop; T2 the goods
chain worked in parallel jobs; T3 the market; T4 the spending commands; T5 restart and the shipped scenario
`econ run` plays; T6 the test pack and the public-API-only check; T7 the two bots under invariants; T8
continuing from a save and catching missed time up; T9 the large world's timing on the owner's PC.

**Why nine and not eight.** Two of them are fixed by the goal itself rather than by how the work splits: T9 is
the owner-PC timing run that goal.md's *Performance* requires to be "a separate, last task" the goal can merge
without, and the orchestrator note above makes it blocked; and T8's save-continuation and catch-up could not be
folded into T7 without putting seven acceptance criteria in one session. T1 to T7 are the seven slices of the
game, each playable and green on its own.

**Risk first.** goal.md's *Risks and unknowns* is that idle numbers grow fast. T1's first acceptance criterion
is the decision record for the output, cost and price curves with the headroom they leave inside `long` over a
100,000-tick greedy run, T2 makes negative and overflowing counts an invariant failure, and T7 checks the
greedy bot's largest figures against the headroom T1 promised. Nothing in the plan waits on a spike.

**Files outside `samples/` a task may change,** each with the smallest change and a reason here when it happens:
`Economicon.slnx` and `src/Economicon.Cli/ModuleCatalog.cs` (T1, registering the game's module), the
repository's `scenarios/` folder (T5 and T6, appended), `PublicAPI.Unshipped.txt` of whichever engine assembly
falls short (T6, appended), and a benchmark scenario in its own partial file (T9). No task needs a process file.

**Routine choices, one line each.** The game lives in `samples/IdleGame` with its test pack beside it and tests
in `tests/IdleGame.Tests`, following `samples/SampleBasePack` and `samples/SampleDataMod` rather than extending
them (goal.md's *Approach* rejects extending the sample pack, and the lane note puts the game in a folder of its
own). *Done when* item 4's threads, systems, JIT-versus-native, replay and peer checks are earned by putting the
shipped scenario in the repository's `scenarios/` folder, which the peer, replay and native sweeps already walk,
plus an in-process thread sweep at 1, 2, 8 and 32 in T2; no new CI job. Coins, stock and workshops reach the
report as registered metric series, since a scenario has no watch list.

**Assumptions logged:** A1 (the game's mechanics and numbers, for your review) and A2 (catch-up is built in the
game's code over the public API). No question is parked; every task but T9 can start.
