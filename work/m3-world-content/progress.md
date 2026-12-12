# Progress

## 2026-12-12 — Planned 9 tasks

Planned from `goal.md` (approved, feature, parent `m3-content-data-mods`, child 7). The ten *Done when* items
are copied verbatim into `plan.json`'s `outcomes`; every task's acceptance criteria trace back to one of them.

**Why 9 tasks and not 8.** goal.md's *Approach* sketches ten steps and its *Risks and unknowns* asks for
registration, the builder, scenarios, references, settings, tunables and the data mod as separate tasks for
context size. Two steps were folded to keep the count at nine:

- content references in stores and components (*Approach* step 4) are already supported types —
  `TableStore` has `ContentRefCode = 3` and `ComponentLayout` accepts `ContentRef`, with
  `tests/Economicon.Sim.Tests/ContentRefInStateTests.cs` covering the round trip and the bytes — so what is
  missing is the state-hash evidence. That is one criterion, not a session, and it rides with T2, the task
  that has a system reading defs by reference anyway;
- the `core-load` budget with settings read from content is measured in T2 (goal.md's *Performance* asks for
  the budget early, with the builder task), leaving T8 the new bench scenario, its first baseline and the
  nightly job.

World settings (T4) and tunable defaults (T5) stay separate tasks even though they are one *Done when* item:
they touch different code (`WorldBuilder`'s settings versus `WorldTunables`' registered defaults, which are
fixed at `Add` time today) and the risk list asks for them apart.

**The state-query item is blocked, as goal.md says.** Checked this session: `work/m2-queries-watches/` holds
only `goal.md` (not planned, not started; the `goal/m2-queries-watches` branch has no work on it), there is no
`work/m2-control-api/` folder at all, and `git ls-tree main src/Economicon.Cli/` has no inspect, query or watch
file. T9 therefore carries `blocked_by` and is ordered last, after every task that needs nothing new
(*Approach* step 0). A blocked task is not an owner question.

**Risks placed early.** The two that could change the shape of everything else sit in T1 and T2. T1 moves def
types onto `IModule` and takes the registry out of `VerbHost` — `econ content validate` has no world, so where
the registration call runs without one is its first decision. T2 hands `WorldBuilder` a database: there are
about 38 `new WorldBuilder` sites (13 in `src/` and `testmods/`, 25 across 24 test files), and goal.md's risk
list says no committed hash trail may move, so T2's last criterion lists anything that does move with its
reason and checks `../tradegame-game` green against this worktree. The scenario format grows in T3, where a
format-2 file still reading as before is a criterion (`ScenarioFile.CheckTheFormat` refuses anything but the
current number today, so accepting both is deliberate work).

**Owner files the plan expects to change**, each narrow and with a one-line reason here when it happens:
`PublicAPI.Unshipped.txt` in `Economicon.Sim` and `Economicon.Content` (T1, T2, T5); the `.verified.*` goldens
for `econ content validate --json` (T1, T4, T5), `econ help --json` and the scenario format (T3),
`econ run --json` (T3) and `econ inspect --json` (T9); `benchmarks/baselines.jsonl` for the new scenario's
first baseline on the owner's PC only (T8); and `.github/workflows/nightly.yml` only if T8's evidence shows
the new scenario does not join the nightly bench job through the `engine` suite it already runs. No task needs
a process file.
