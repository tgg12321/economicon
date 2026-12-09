# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the ten *Done when* items of goal.md as outcomes, and 10 tasks whose acceptance
criteria trace back to them. The branch starts from `main` at `f706ea8`, which has both lanes this goal waits
on (`m1-world-schedule`, `m1-table-stores-hashing`) and the six determinism analyzers with the typed log
generator, so no task starts out blocked.

**Why 10 and not 6 to 8.** goal.md has ten *Done when* items, asks for the spike first (*Approach*, step 1)
and asks that the spike and each mechanism's research and implementation be separate tasks (*Risks*, "Context
size"). Folding further would put two mechanisms with a decision record each into one session: the two
candidates were the command buffer (T4 and T5) and the hash trail with declared access (T6 and T7), and each
pair already carries nine or ten acceptance criteria.

Order and why:

1. **T1** is the spike, a task of its own because its risk can stop the goal: keeping 100,000 rows in entity
   ID order under 1,000 spawns and 1,000 removals a tick, with every store hashed, inside 1 ms. It fixes the
   layout, the lookup, the table order and the chunking `m1-jobs` needs before any public surface exists.
   Prototypes are throwaway (questions.md, A4).
2. **T2, T3** build the storage: registration with the duplicate-ID check across every store, archetype
   tables, then the query in ID order and the lookup (items 1 and 2).
3. **T4, T5** build command buffers (item 3): recording and applying first, then each ordering rule test
   first, as *Approach* step 3 asks.
4. **T6, T7** put components and the allocator in the hash trail, then the access check and the value pinned
   on the three CI machines (items 4 and 5, and item 10's three OS jobs).
5. **T8** is the `entity` log field (item 6). It depends on nothing, so it is the task to work if a question
   parks the storage chain.
6. **T9** is `engine:entity-load` with its baseline, allocation test and JSON report (items 7 and 8, and item
   10's NativeAOT job, which reaches the entity code through the scenario). It comes after T8 so the baseline
   is recorded on the tick the goal ends with.
7. **T10** is TestMod and the gates that need the whole goal (items 9 and 10).

What the code already has, found while planning (so no task rebuilds it):

- `World` owns one `EntityIdAllocator` (`World.Entities`, built from `WorldBuilder.MaximumLiveEntityIds`).
- A module's system in `ApplyStructuralChanges` already fails the world build
  (`Schedule.cs`, tested by `WorldBuilderSystemErrorTests`); a part's engine step may take that phase
  (`WorldPartBuilder.AddStep`). See questions.md, A5.
- `WorldStores`, `SystemStoreAccess` and `HashTrail` are typed to `TableStore`, not `IStateStore`: T6 widens
  them, T2 only needs the one ID space for its duplicate check.
- `SystemContext` carries `Tick`, `Seed` and `System` only; T4 adds the command buffer and T8 the log scope.
- `EngineSourcesNameNoModTests` already fails if a file under `src/` names the mod.
- `quality/Economicon.props` sets `IsAotCompatible`, so a generic type made at run time is a build error in
  `Economicon.Sim`: the component API must not need one (T2).
- Baselines live in `benchmarks/baselines.jsonl`; world scenarios report through `Systems` and `StateHashes`
  on `BenchmarkScenario`, and a count through `Counts` (as `hash-load` does).

Nothing is parked for the owner. Five assumptions are in questions.md (A1 to A5).

**Follow-up (plan, 2026-12-09): the fast check's 1 s per-test limit trips under load.** Four runs of
`scripts/check.ps1` on this docs-only change, with other lanes running: red (9 tests over 1 s), green, red
(2 tests over 1 s), green. Every test named was one this goal does not touch (the analyzer tests,
`EngineSources_NameTheStandInModNowhere`, `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread`,
`Measure_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing`), and none failed an
assertion. Nothing was changed for it: marking a test slow or raising the limit is the owner's.
