# Progress

## Orchestrator note (2026-12-22): this goal may run performance tests, and what it builds on
**Performance runs are allowed.** The owner's PC has been quiet since about 22:00 on 2026-12-22. Up to four other
lanes still build and test on it, so:
- Timing runs while you develop are fine. Run one at a time and note how busy the PC was; a missed limit on a busy
  PC is re-run before it is treated as a fault. Never loosen a limit.
- **Recording first baselines needs an exclusive window that the orchestrator gives.** Put the recording and the
  final owner-PC acceptance run in one task of their own, as late as the plan allows. When everything it needs is
  ready, commit the exact commands and mark it blocked with "waits on the orchestrator's exclusive recording
  window". That is a wait, not an owner question, and it never counts as passed. Existing entries are never replaced.
- Stored entries are matched on the number of processors the run may use. The presentation entries were taken with
  16, which is what an autopilot session gets; a run on all 32 reports them as missing.
- Leave `SDL_GPU_DRIVER` unset (Direct3D 12 on Windows).

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**What this builds on.** This branch already holds `m4-d3d12-frame-budget` merged with `main` (0d97bbc5), which is on
its way to `main` separately. Read that goal's summary.md, Follow-ups. Measured on this merge with the other lanes
paused, 16 processors, Direct3D 12, two runs each, all eight rows passing:

| Rows | Median | Worst p99 | Worst frame |
|------|--------|-----------|-------------|
| host-10, host-20, host-40, host-paused | 0.039-0.041 ms | 1.99 ms | 4.26 ms |
| mesh-load, mesh-upload | 0.95-0.99 ms | 3.38 ms | 5.95 ms |
| text-load, text-load-refill | 0.83-1.19 ms | 2.11 ms | 2.50 ms |

**Who owns what, so the lanes do not collide:**
- `m4-sample-ci` owns the sample's CI captures and is editing the CI workflow file: put the nightly jobs late, and
  merge `main` before that task. `m5-widgets` owns the widget files and adds a `widgets-load` scenario.
  `m6-mod-loader` (merging) and `m6-mod-sdk` own mod loading. `m7-idle-rules` owns the idle sample.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
