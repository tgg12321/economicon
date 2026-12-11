# Progress

## Planned 7 tasks (plan, 2026-12-10)

`plan.json` holds the plan: the 7 *Done when* items of goal.md as outcomes, and 7 tasks whose acceptance
criteria trace back to them.

**Why 7 and not the "about five" goal.md sketches**: the `plan-goal` skill asks for 6 to 8, and two of
goal.md's five steps are each two coherent pieces. Its step 1 (the decision record) is not a task of its own
under the skill's rule that a record goes with the behaviour it decides, so the record rides with the one
piece of behaviour that is already settled by the owner's own notation: the shared range reader and the
no-match fix (T1). Its step 4 bundles the tool's output, the mod-pack proof and the unchanged-packs checks,
which is three sessions of work and two different kinds of proof, so it becomes T4, T5 and T6. Steps 2, 3 and
5 are one task each. Nothing is a layer: every task leaves the repo green with behaviour a test can see.

Order and why:

1. **T1** takes the risk goal.md flags first: refusing a range no version could match tightens `gameVersions`,
   a field every committed pack already writes, so it lands alone with a test over every committed `pack.json`
   showing nothing breaks. It also fixes the `m3-content-packs` follow-up and settles the entry form on paper,
   which T2 then builds, so every later task reads one range reader.
2. **T2** is the manifest half of outcome 1: the new entry form, its reading faults and the fuzz target over
   both forms. It ends where the manifest's knowledge ends - a manifest cannot know another pack's version.
3. **T3** is outcome 2: the ordering fault, the no-follow-on cases and the range edges, in the one place the
   other pack's version is known (`PackOrder.PackFaults`).
4. **T4** proves it the way the moddability rule asks, through `PackSet.Open` alone with a committed test pack
   that names the versions it needs. It comes before the tool so the proof does not depend on the CLI.
5. **T5** is outcome 5 and the precise-errors tests of outcome 2: the dependency's range in the JSON and the
   text output, and the version fault in the seeded sets. This is the one change this goal makes to an
   existing expectation, which is why it is a task of its own and why its edits are named here.
6. **T6** is outcome 3, the regression guard: the committed packs load as they did, the six-pack set in all
   720 orders gives the same order with and without ranges, and every other existing test is unedited. It runs
   after T5 because "unedited apart from T5's" is only checkable once T5's are edited.
7. **T7** is outcome 6: the scenario against its budget and baseline, plus the one-off measurement of what the
   new form costs at 200 packs, which goal.md asks for instead of changing the scenario.

Outcome 7 (gates) is confirmed once by `finish-goal`: the full check and CI on the goal branch. T6 carries the
one part of it that belongs to a task, the gate in `../tradegame-game`, because that is where the public API
and the CLI output changes could break a repo this one cannot see.

**Risks and where each is met:** the `econ content` JSON shape (T5, with every edited expectation named); the
no-match fix tightening `gameVersions` (T1, with the run over every committed pack); a later optional or
incompatible declaration (T1's record checks the chosen form against it); the bench fixture race (T7's notes);
a busy PC (T7, re-measured quieter before a miss counts).

**Settings and owner files these tasks will change:** `src/Economicon.Content/PublicAPI.Unshipped.txt` in T1
(the range type's name and the dependency's range), T2 (the entry form's surface) and T3 (the new fault kind),
which goal.md grants under *Owner files this goal may change*. No other owner or process file is needed; if one
turns out to be, that is a question for the owner.
