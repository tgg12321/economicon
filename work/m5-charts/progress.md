# Progress

## Orchestrator note (2026-12-22): what this builds on, and lanes beside it
**What this builds on.** `m5-layout-tree` is on `main`. This branch also holds the batch that is on its way to `main`
(0580877f: the mod loader, the mod SDK, and `m4-d3d12-frame-budget`, which split `Renderer.cs` into several files), so
line drawing is written against the code it will merge with. Merge `main` in once that batch is there.

**What waits.** Tooltip and pointer work wait for `m5-widgets` on `main`; binding waits for `m5-data-binding`, which
itself waits for `m5-widgets`. Plan them as late tasks and mark them blocked with "waits on `<child>` reaching main".
Everything else can be done now.

**Performance.** The PC has been quiet since 22:00 on 2026-12-22, so a timing run while you develop is fine, one at a
time, noting how busy the PC was. Recording baselines and adding `chart-load` to the presentation suite still wait for
`m4-frame-bench` to reach `main`: keep them as the last task, blocked with that reason, never counted as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Online checks.** From this branch on, GitHub runs the full check on the finished goal's pull request and not on
each push. A branch push starts nothing; that is intended. The local checks carry the work until then.

**Who owns what, so the lanes do not collide:**
- `m5-widgets` owns the widget registry, pointer routing, tooltip and widget files: use them after it merges.
- `m4-frame-bench` owns the presentation bench and its suite; `m7-idle-rules` owns the idle sample;
  `m6-code-fingerprint` owns the content fingerprint. Keep line code in new files in `src/Economicon.Render`.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

## Planned 10 tasks (2026-12-22)

**Why ten and not the eight goal.md sketches.** The approach's eight are kept as written; three of them are
split or stand alone because three different outside things gate them, and a single blocked task would park
work that can go on. `chart-load` with its allocation test and counts is its own task (T6) because it needs
both chart kinds finished. The tooltip (T8, waits on `m5-widgets`), binding (T9, waits on `m5-data-binding`)
and the held measurements (T10) each carry their own `blocked_by`, so whichever dependency lands first
unblocks only its own task. Everything through T7 can be worked now.

**What is on `main` and what is not.** `m5-layout-tree` is there: `WidgetTree` with `KindFor`/`IdOfKind`, a
payload per widget, `UiDrawList` (quads, then glyph runs, each under a clip index), `UiDrawer`, `UiScale`,
`TextLayout`/`TextDrawer`. `m5-widgets` (3 of 9 tasks) and `m5-data-binding` (6 of 9) are live branches, not
on `main`; `m4-frame-bench` is 1 of 10. Publications are on `main` and already carry what T7 needs:
`ViewLease.Tick` is the version marker that stops the same point being appended twice.

**Order and risk.** The two risky parts come first and inside the task that uses the answer, as the plan
skill asks. T1 opens with the reduction decision (1.6 million points read per frame if a full pass is kept).
T3 opens with the line-form decision and the shader-tool question; it needs no spike of its own, because
goal.md already names the fallback if `shadercross` cannot be built (one upright rectangle per pixel column,
no new shader) and that fallback cannot stop the goal.

**Files outside src/ these tasks will touch, each the agent's own change with a reason.** T3:
`src/Economicon.Render/PublicAPI.Unshipped.txt`, `EngineShaders`, and - only if the shader form wins -
three new committed files per shader stage under `Shaders/Compiled` (`.dxil`, `.spv`, `.msl`, the Metal file
keeping its trailing blank line). T1, T2, T4, T5: `src/Economicon.UI/PublicAPI.Unshipped.txt`. T7 and T9:
a `PublicAPI.Unshipped.txt` of its own in `testmods/TestMod.Presentation`. No process file is needed by any
task.

**Where the gate's "before" number comes from.** T1 records the full gate's time on this branch before any
chart code lands, so the summary can state it before and after. No task re-runs the gates or waits on CI:
`finish-goal` confirms the full check and CI once, at the end.
