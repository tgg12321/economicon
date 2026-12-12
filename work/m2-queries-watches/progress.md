# Progress

## 2026-12-12 - Planned 10 tasks

`work/m2-queries-watches/goal.md` (approved, size feature, parent `m2-commands-persistence`) planned into ten
tasks in `plan.json`, with its eight *Done when* items copied verbatim as the outcomes.

**Why ten and not eight.** goal.md's *Risks and unknowns* ends with *Context size*: "Plan the query form, live
queries, watches, snapshot queries, `inspect`, `--image` and the budgets as separate tasks." That is seven
pieces before the budget runs on the owner's PC and before the mod proof, which the sibling goals
(`m2-field-images` T9, `m2-snapshots` T9) each kept as their own session because they end in by-hand CLI runs
and a game-repo gate. Live queries also split in two along the shape of the thing queried (a table store's
rows in T2, an entity and a metric series in T3), because one session cannot both build the paging machinery
with its 1,000,000-row test and add the entity and series answers with their refusals inside five criteria.
Ten is the skill's ceiling.

**Order and risk.** The three things goal.md flags as risky are each proved inside the first task that needs
the answer, as the planning skill asks:

- *The snapshot query budget* (a ~36 MB compressed `autosave-load` snapshot against 100 ms) - T5's first
  criterion is the decision record for how a snapshot query learns each store's columns and grid shape, priced
  against that budget, and its last is the measured time plus how much of the file was read. `SavedWorld.ReadFrom`
  reads every chunk into one array today, so T5 is where that either changes or is shown to be fast enough.
- *Attributing a change to a system* - T4's first criterion is the detection decision record with the
  measurements for the 5 % tick budget and the off path.
- *The selector is used by committed scenarios* - T1 proves every committed scenario file still reports the
  same thing, in the task that changes the grammar.
- *Byte-equal JSON live and from a snapshot* - T2 fixes one printer shared with the scenario report and the
  culture equality; T5 then has one test comparing the two JSONs for a table store, an entity and a grid store.

**Files the owner lets this goal change** (goal.md, *Owner files this goal may change*), and where:

- `src/**/PublicAPI.*.txt` - T1 (the query form), and each later task that adds public surface.
- `benchmarks/baselines.jsonl` - T9 only, first baselines for the new scenarios; no existing baseline is
  re-recorded (that is the owner's).
- `.verified.*` goldens - T1, T6, T7, T8 (the `econ help --json` listing) and T6 (the snapshot summary JSON).
- `.github/workflows/nightly.yml` - T9, **only if** needed: the nightly bench job runs
  `econ bench engine --against "$AGAINST" --json` over the whole suite, so a scenario added to `EngineSuite`
  should join it with no file changed. T9 states that evidence rather than assuming it.

No task needs a process file. Six open technical choices are recorded as assumptions A1-A6 in `questions.md`;
none reaches the *Stop for the owner* bar, so no task starts blocked.

### Follow-ups (not tasks)

- `EngineSuite.Scenarios()` is already near the length the build's complexity rule allows; T9 will likely have
  to split it, which is inside T9 rather than a task of its own.
