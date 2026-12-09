# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
first baseline on the owner's PC, the golden test green on three operating systems, the native run in CI,
the gate in `../tradegame-game`, and the full gate's time before and after. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1,
T4, T5, T8, T9), as the M0 and M1 goals did (`work/m1-rng-ids/questions.md`, A1). (b) Tests that reach into
the sibling repo, call GitHub or assert a real time: they fail on CI runners and for anyone without that
checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): "No engine file names the mod" means no file under the engine's source folder
**Question:** goal.md's "A mod can use it" item ends "No engine file names the mod", but the engine's test
projects already name TestMod (`tests/Economicon.Cli.Tests/TestModTests.cs` and five others) and must, to
test it. Which files does the rule cover?
**Options:** (a) Files under `src/`: the engine a game ships with never knows the mod, and tests are how the
mod is proven. (b) Every file outside `testmods/`: TestMod's tests would have to move into a new test project
inside `testmods/`, which no earlier goal did and which the gate would have to be taught to run.
**Chosen:** (a), checked by a `git grep` recorded in progress.md (T9).
**To change it later:** Move the tests that name TestMod into a project of its own; no engine code changes.

## A3 (plan, 2026-12-09): The tasks that wait on the build checks are left open, and the first one checks
**Question:** Five tasks (T5 to T9) need the `m1-determinism-analyzers` goal on `main`, which it is not yet.
Are they marked blocked now, or when they are reached?
**Options:** (a) Leave them open; T5 merges `origin/main` first and marks itself blocked with the reason
goal.md gives if the analyzers are not there, and the rest depend on T5. Nothing has to be cleared by hand if
the analyzers land while T1 to T4 are built. (b) Mark all five blocked now: someone has to clear five marks
later, and the autopilot would report the goal as waiting while four tasks are still workable.
**Chosen:** (a), as goal.md's *Approach*, step 0 describes. How a later session clears the mark is in
progress.md.
**To change it later:** Nothing to redo.
