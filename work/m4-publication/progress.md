# Progress

## Planned 8 tasks (2026-12-11)

`work/m4-publication/plan.json` holds the goal's eight *Done when* items verbatim as its outcomes and eight
tasks over them, one task per item. Each task is a vertical slice that leaves the repo green: the hand-over,
then the float boundary, then publications over table stores, then subscriptions with previous values, then
the proofs that publishing changes nothing, then the mod, then entities, then the scenario and its budget.

**No task is blocked.** `origin/main` at `4ecb488` already carries every lane this goal waits on
(goal.md, *Waiting on other lanes*):

- `m1-table-stores-hashing`: `TableStore`, `IStateStore`, `SystemStoreAccess` with declared reads and writes,
  and `HashTrail` are all in `src/Economicon.Sim`. Items 3 to 5 are free to start.
- `m1-entities`: `EntityTables`, `ArchetypeTable`, `EntityQuery`, `EntityRows`, `Component<T>` and
  `EntityCommands` are there too, and `Component<T>.Read(EntityRows)` already gives one contiguous
  `ReadOnlySpan<T>` per archetype table in ascending entity ID order. Items 6 and 7 are free to start.
- `m1-acceptance`: `CoreLoadModule` is on `main` with `ScenarioEntities = 100_000`, four archetypes and
  1,000 spawns and removals a tick, and `EngineSuite.CoreLoad.cs` already runs it as `engine:core-load`. So
  `publish-load` (T8) publishes components of `core-load`'s own entities rather than building the shape
  itself; the decision record in T8 names which components.

So `blocked_by` is null on every task and the first session starts at T1.

**Where the risky parts sit** (goal.md, *Risks and unknowns*):

- Torn reads and memory ordering are T1, the first task: its 100,000 hand-over stress test is a fast test, so
  the three OS jobs (Windows x64, Linux x64, macOS ARM64) run it on every push from the first commit of the
  goal, and ARM64's weaker ordering is checked before anything is built on the scheme.
- The float boundary under ECON0100 is T2, the second task, as *Approach* step 2 asks. Read this session,
  `src/Economicon.Analyzers/FloatingPointInSource.cs` and `FloatingPointType.cs` say what the rule admits: an
  explicit conversion operator's own declaration passes and nothing else does, and `float` or `double` is
  caught wherever it is named, as an array element, a pointer target or a type argument, and in any struct
  that holds one. A type parameter is not, which is what makes a hand-over generic over the reader's own
  element type the shape to try first. If no shape fits, T2 parks the owner question and T3 to T8 go on with
  unconverted values.
- Copy cost at 100,000 rows with previous values is measured in T5, before entities land in T7, so the 0.5 ms
  budget is known to be reachable before the scenario is written (*Approach* step 3).
- Previous values when ticks are skipped and buffer growth are T4 and T7 respectively, each with the test the
  goal names.

**Files outside src and tests these tasks expect to touch**, each the agent's to change with a one-line
reason here when it happens (workflow doc, *Settings and test changes are yours, with a reason*):
`src/Economicon.Core/PublicAPI.Unshipped.txt` and `src/Economicon.Sim/PublicAPI.Unshipped.txt` (declared
public API), `Economicon.slnx` and a new `testmods/TestMod.Presentation/PublicAPI.*.txt` (T6), and
`benchmarks/baselines.jsonl` (T8's first baseline, a new scenario's line and no existing one re-recorded).
No task needs a process file.

Two planning assumptions are logged in `questions.md` (A1, A2).
