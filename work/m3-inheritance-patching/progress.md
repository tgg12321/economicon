# Progress

## 2026-12-10: Planned 9 tasks

`work/m3-inheritance-patching/goal.md` is approved and `m3-defs-binding` (with `m3-content-packs`) is on
`main`: `src/Economicon.Content` holds the position tree, the registry, the binder, stage (b) and the
`ContentCheck` seam `ContentLoad.Of` takes its later stages through, and `samples/SampleBasePack` and
`testmods/TestMod` are the synthetic pack and the mod the goal builds on. Tasks 1 to 7 can start at once.

Nine tasks rather than the usual six to eight, for two reasons the goal itself gives: it asks for the research
and its implementation as separate tasks (*Risks and unknowns*, "Context size"), and its *Approach* lists eight
steps of which step 3 holds two coherent pieces of behavior - the operations across packs (T3) and the stage-(c)
errors in the verb with the boundary errors (T4) - which together would be ten acceptance criteria. Twelve
*Done when* items over nine tasks leaves each task one piece of behavior and at most five criteria.

Order and what each task de-risks:

- **T1** decides the operation form and the merge rules with evidence and builds the merge on the position
  tree, with the merge timed alone on the *Performance* shape. First because every later task writes packs in
  the form it settles, and because a merge that could not meet the 600 ms budget has to be found now, not in
  T9 (goal.md, *Performance*).
- **T2** parent resolution, the chain limit, cycles, and the required-field check moving to the resolved form
  for a def that has a parent - the risks "Binding moves after resolution" and "Where the required-field check
  runs". It also retires `m3-defs-binding`'s boundary error for the five reserved names.
- **T3** the four operations across packs, with inheritance resolving after them.
- **T4** the stage-(c) faults in `econ content validate --json` and the boundary errors; merges `origin/main`
  first, because `m3-defs-database` attaches its own checks to stage (c) (risk "Two lanes on stage (c)").
- **T5** per-field provenance through the public API, proving the risk "Positions through merging" on the real
  cases (a grandparent, a patch, a patched parent, a nested record, a replace).
- **T6** the sample data mod with the base-pack defs it needs, and TestMod's def type under all of it.
- **T7** the fuzz runs and the limits, and the local gates including the sibling game repo.
- **T8** and **T9** are blocked "waits on `m3-defs-database` reaching main": references to removed defs, the
  data mod in the database, provenance in its printed def, and the benchmark scenario with its baseline.
  `m3-defs-database` has a goal.md and a branch in flight, nothing on `main` yet.

No question is parked: everything still open is the agents' to decide under the 2026-12-09 delegation, and T1
records those choices as assumptions in questions.md.
