# Progress

## Planned 10 tasks (2026-12-10)

Planned from `goal.md` (approved), `CLAUDE.md`, `docs/agents/workflow.md`, design sections 3, 9, 10 and 11, and
what `m4-gpu-spike` shipped on `main` (`src/Economicon.Platform/App.cs`, `src/Economicon.Render`,
`src/Economicon.RenderSmoke`, `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`, and its
`progress.md` and `questions.md` records).

**Why 10 tasks, not 6 to 8** (plan-goal, step 3). The goal has 10 *Done when* items, and nine of them need
tests of their own: targets and their size limit, the pass sequence, the camera, sprites and materials, sort
order and batching, uploads off the frame thread, frame time and the frame report, the bench scene with its
baseline, and the mod assembly. Beyond those, goal.md itself asks for two tasks that are not one of its items:
*Approach* 1 wants the upload-and-batching measurement as its own step "before the public surface is built"
(and *Risks* says the limit must be known before the API is fixed), and *Approach* 7 keeps the swapchain last
because it waits on `m4-platform-input`. Folding any pair together would put more than five acceptance
criteria in one task. The order is the one *Approach* gives, with one change: the frame report (T5) comes
after sprites (T3) and the camera (T4), because the report's draw-call, batch and sprite counts and the
heavy-GPU frame-time test all need something drawn to count.

**What `m4-gpu-spike` already settled**, so this goal does not decide it again: frame time is taken where a
frame's fence signals (its A10; SDL_gpu has fences and nothing else); compiled shaders are committed and only
a PC that has the tool rebuilds them (A13); `Economicon.RenderSmoke` is kept, because on macOS it is the only
thing that can draw (A9); the presentation project order `Platform` then `Render` is in effect (its Q1,
answered option 1). Its three owner questions are all answered, so no task here is blocked on a shader
compiler (goal.md *Approach* 0, *Risks*).

**Starting state.** The branch is `goal/m4-render-core` at `626860e`, its own worktree. `m4-platform-input` is
not on `main` (its worktree is at `cc01f4a`), so T10 starts `blocked_by` "waits on `m4-platform-input`
reaching main"; every other task can be worked.

Follow-ups and notes from planning:

- The full gate's time before this goal is not yet measured here; T9 records it before and after (goal.md
  *Performance*, developer loop).
