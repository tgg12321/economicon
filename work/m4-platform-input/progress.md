# Progress

## Planned 9 tasks (2026-12-09)

Planned from `goal.md` (approved 2026-12-09), `CLAUDE.md`, `docs/agents/workflow.md`, design sections 4.7, 5,
9, 10, 11 and 12, the `m4-platform-2d` epic's *Breakdown*, and the code this goal builds on: `App` and
`PlatformException` on `origin/goal/m4-gpu-spike`, `Allocation.Measure` in `src/Economicon.Testing`,
`EngineSuite`, `BenchCommand` and `EngineAssembly`/`EngineDescription` in `src/Economicon.Cli`, and the
architecture and quality tests in `tests/Economicon.Quality.Tests`.

**Why nine tasks and not six to eight** (plan-goal step 3 asks for the reason): the goal has eleven *Done
when* items and its own seven-step *Approach*, and three of those items wait on other goals' work, so they
cannot be folded into the tasks that precede them (T7, T8, T9). goal.md's *Risks and unknowns* also asks for
the split outright - "Context size. Plan each research step and its implementation as separate tasks" - which
makes the research task (T1) one of its own. The remaining five tasks are the goal's *Approach* steps 2 to 5
as vertical slices: window and pump, keyboard and mouse, gamepads, visibility, then the bench suite with the
shared pieces.

**The order.** The four day-one unknowns go first, in T1: how an injected event enters the pump, how a hidden
window and injected events behave under each build server's video driver, which thread may call SDL's video
and event functions on each OS, and whether the SDL bindings allocate on the frame path. Each could stop the
goal (goal.md *Risks and unknowns*), and T1 needs no code and no package, so it is the one task that can be
worked before `m4-gpu-spike` reaches `main`. The allocation test is written before the pump code in T2, as
*Done when* requires. Every later task extends that one test rather than adding its own.

**What waits, and on what** (goal.md *Approach* 0; blocked reasons are not owner questions):
- T2 to T6: `waits on m4-gpu-spike reaching main`. `main` has no `src/Economicon.Platform` today
  (`git ls-tree origin/main src/`), while the spike's branch has `App.cs`, `PlatformException.cs` and the
  project's public API files, and all eleven of its tasks pass. A session that picks one of these merges
  `origin/main` first and clears `blocked_by` once the project is there.
- T7: `waits on m3-content-packs and m3-defs-binding reaching main` - packs and the layered lookup, then the
  def registry with binding and the pack, file and line errors.
- T8: `waits on m3-inheritance-patching reaching main` - adding, patching and removing a def across packs in
  load order is what a data mod rebinding needs, and the M3 epic puts it in a different child than T7's.
- T9: `waits on m2-commands-events and m2-play-sessions reaching main` - command types with the queue by
  target tick, then the loopback transport and the one-player session.

**Shared with `m4-render-core`** (goal.md *Dependencies*): the presentation bench suite, keeping SDL unloaded
for verbs that do not render, `econ info`'s presentation listing and the architecture test are all in T6, so
one merge of `origin/main` settles whether this lane builds them or reuses what landed. `m4-render-core` has
no branch yet, so this lane expects to build them.

**Gates** are not a task: `finish-goal` runs the full check locally once, confirms CI on the goal branch (the
three OS jobs, the NativeAOT job, the hash comparison once `m1-ci-hash-compare` has added it) and the check
in `../tradegame-game`.

**Owner and open files the tasks expect**, each to be changed as narrowly as possible with a one-line reason
in progress.md when it happens: `src/Economicon.Platform/PublicAPI.Unshipped.txt` (T2 to T5, T7, T9),
`benchmarks/baselines.jsonl` (T6, the `input-frame` baseline for the owner's PC), the architecture test's
list of projects (T6, which also changes `m4-gpu-spike`'s line forbidding `Economicon.Cli` a reference to
`Economicon.Platform`, because the CLI now runs the presentation suite), and `Economicon.slnx` plus a new
test project's settings if T2 adds one. No process file is needed by any task.

Assumptions recorded at planning: `questions.md`, A1 and A2. No owner question is parked.
