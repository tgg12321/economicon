# Progress: m5-sample-screen

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main`. Every screen here is a layout file in the sample's pack; read
  `work/m5-layout-files/summary.md`, `work/m5-charts/summary.md` and `work/m5-ui-control/summary.md` first.
- Other goals change the samples, the host and the control service at the same time: `m7-idle-game`, `window-settings`,
  `engine-audio`, `crash-reports`, `m5-devtools-console`. Keep edits to shared files small and commit them on their own.
- Every `dotnet build` and `dotnet test` you run takes `-m:8`: each one otherwise starts a helper per processor and six agents
  together run this PC out of memory (owner, 2026-12-24).
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. No two tasks may depend on each other in a circle. A task that proves too big stays open with a progress entry
  that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## 2026-12-24 - Planned 10 tasks

The goal's eight *Done when* items became ten tasks. **Why ten and not eight** (plan-goal, step 3): four items
each need a proof of their own across Windows, Linux and macOS (the size references, the modded references,
the five injected inputs, the native publication), and item 1 names six widget groups that each need their
own layout data, binding, module-side synthetic data and test. Eight tasks would have put two CI matrices or
three widget groups in one session. T5 (two criteria) and T3 (three) are small and sit next to the tasks in
their own area, so a session may pair either with its neighbour (workflow doc, *Spend context on the task*).

**Order** follows goal.md's *Approach*: the program and an empty screen from a pack (T1), one widget group per
task through the control API (T2-T5), then the sizes and the references (T6, T7), then the data mod (T8), then
the native build (T10). T9 (input on the next frame) depends only on the button and the table, so it can be
taken as soon as T3 and T4 pass rather than waiting for the references.

**What is already there, and what this goal adds.** Everything under *Dependencies* is on `main`. The engine
has every widget kind this screen needs (`src/Economicon.UI`: tabs, list, table, line and bar charts, button,
checkbox, tooltip, text and number fields), screens as pack data opened by `pack:name`
(`ScreenLibrary.Load.cs`), bindings to published view models, the six `ui:*` control methods, and the
reference-picture machinery the scene sample uses (`.github/sample-capture.ps1`,
`.github/sample-comparison.ps1`, `econ compare-pictures`, `.github/sample-references/`). What is missing is a
game-shaped program that puts a real screen in a real window: `work/m5-ui-control/questions.md` A11 says the
engine's own check screen is laid out and served but never drawn, and "a window waits on the sample screen".
So the tasks are mostly the sample's own pack data, its tier L module and its program, not engine work.

**Engine gaps go in the engine** (goal.md, *Approach*). A task that finds a missing engine piece adds it to
`Economicon.UI`, `Economicon.Host` or the renderer with its own test there, never a workaround in the sample,
and lists the addition in its progress entry. That is the one way a task here touches `src/`.

**Risks, and why neither needs a spike.** Text rasterizing differently per system is already answered by the
scene sample, whose committed references are exact-pixel per system and include drawn glyphs
(`work/m4-sample-ci/summary.md`); this goal reuses that comparison and tolerance unchanged, and T7's first
criterion forbids raising it. Software rendering being slow in CI is handled inside T7, whose first criterion
measures the screen's capture time and records which cases get a full-resolution render.

**Settings, CI and golden files these tasks will change**, each with its reason at the time (workflow doc,
*Settings and test changes are yours*): `Economicon.slnx` and every `.github/*.slnf` (T1, the new projects);
`PublicAPI.Unshipped.txt` of any engine project a gap is filled in; `.github/workflows/ci.yml` and the capture
and comparison helpers beside it (T7, T8, T9, T10); and new committed reference pictures with their provenance
(T7, T8). No task needs a process file.

**Two assumptions were taken at planning**, both marked for owner review in questions.md: the screen is a new
program beside the scene sample rather than a second mode of it (A1), and its reference pictures are kept the
way the scene sample's are (A2). No question is parked: nothing here is a creative choice or a guardrail.

**Outcome 8** (the full gate, CI on three systems and `tradegame-game`'s gate) is confirmed once, at the end,
by `finish-goal`; no task re-runs gates. T1 keeps the solution and its filters whole so the gate stays green
from the first commit.
