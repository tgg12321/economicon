# Progress

## Planned 7 tasks (plan, 2026-12-08)

`plan.json` holds the plan: the seven *Done when* items of goal.md as outcomes, and 7 tasks whose acceptance
criteria trace back to them.

Order and why:

1. **T1** is the spike goal.md's *Approach* asks for, and everything else stands on it: the analyzer project
   building under the shared settings, reaching every project that sets a tier through
   `quality/Economicon.props` here and in `../tradegame-game`, the compiler package version read from the
   pinned SDK and seen loading on all three CI machines, how a rule learns the tier, and the IDs for all six
   rules at once so each later rule lands without renumbering. It carries a real rule rather than a throwaway
   one: `async` in sim code is the only one of the six with no boundary to design. If no form of the two
   granted build files passes the build guards, that is a question for the owner with the exact lines needed
   (goal.md *Risks*), and every other task waits on it.
2. **T2 to T5** add the other five rules, from the subtlest boundary to the one most likely to touch existing
   code, and make `Economicon.Core` and `testmods/TestMod` clean under each as it lands: `float`/`double` with
   the presentation boundary (T2), the two call-site rules, `GetHashCode()` and culture-dependent parsing and
   formatting, which share their plumbing (T3), unordered enumeration, which needs the enumerated
   expression's type (T4), and mutable statics (T5). T5 also carries the one build that shows all six IDs,
   which can only exist once all six rules do.
3. **T6** is the typed log generator, which needs only T1's wiring, so it can be worked ahead of the later
   rules if one of them is ever blocked: the attribute, the generated call compared byte for byte with the
   hand-written typed call, the boundary diagnostic, and the zero-byte allocation test.
4. **T7** is the mod-facing proof and the measured numbers: TestMod's own generated log method through the
   public API, `diag-load` in Release on the owner's PC against its stored baseline, the gate's time before
   and after the analyzers, and the gate in `../tradegame-game`.

The spike is a task of its own because its risk can stop the goal (a new kind of project under owner-controlled
build settings whose guards flag analysis settings); every other piece of research sits inside the task that
uses its answer, as the first acceptance criterion of that task.

The only owner files any task touches are the three goal.md grants: `quality/Packages.props` (the compiler
packages, T1), `quality/Economicon.props` (the reference that reaches every tier build, T1) and
`src/**/PublicAPI.Unshipped.txt` (the log attribute and any public member the tests or TestMod need, T6).
