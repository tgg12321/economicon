# Handoff: orchestration session of 2026-12-05 to 2026-12-07

For the next orchestrating session. Read this, then `docs/handoff/2026-12-06-m0-complete.md` (still accurate
for everything before it), `CLAUDE.md` and `docs/agents/workflow.md`.

## Where things stand

- **On `main`:** M0 (`m0-build-guarantees`, `m0-diagnostics`), `m1-measurement` (allocation-test helper,
  `econ bench` with baselines) and `build-modes` (a referenced engine builds in the parent's configuration;
  development runs use `TieredCompilation=false`; games ship NativeAOT; CI runs the `diag-load` benchmark as a
  NativeAOT binary). Each goal folder's `summary.md` lists its follow-ups.
- **In progress:** `bench-ab` (worktree `economicon--bench-ab`, branch `goal/bench-ab`): `econ bench --against
  <commit>` judges a slowdown by interleaved A/B runs; 9 of 14 tasks passed on 2026-12-07 09:10. It has one
  parked question, Q1: four renamed tests need four lines in `quality/approved-exceptions.txt`, which only the
  owner may add (the lines are in Q1). Its autopilot ran as a background command of the orchestrating session;
  if that session has ended, restart it (command below) and it resumes from `plan.json`.
- **Next:** the M1 children in `work/m1-core-sim-runtime/goal.md` (approved epic, provisional budgets), starting
  with `m1-fixed-math`. Each child needs its goal.md drafted from the epic's Breakdown; the owner delegated
  approval of children that follow the approved epic.

## How to run a goal now

From the main checkout, after `pwsh scripts/worktree.ps1 new <goal>` and committing its goal.md on the branch:

```
ANTHROPIC_MODEL=opus CLAUDE_CODE_PRINT_BG_WAIT_CEILING_MS=3600000 pwsh scripts/autopilot.ps1 <goal>
```

- `ANTHROPIC_MODEL=opus`: the owner's default model (Fable) hit its usage limit on 2026-12-06 (resets
  2026-12-07 12:00 Chicago); the owner said to continue on Opus. Drop the variable to go back to the default.
- `CLAUDE_CODE_PRINT_BG_WAIT_CEILING_MS`: a backstop; `work-task` now tells sessions to do their task
  themselves and never end with a helper running.
- A hang watchdog: `bash %TEMP%/econ-watch/watchdog.sh <worktree> 45` (outside the repo; recreate if gone).
- Merge rule the owner approved: adversary SHIP and CI green on the head, then fast-forward `main`. Merge
  `origin/main` into the goal branch first if `main` moved. Never edit a worktree while its autopilot runs,
  except committing an answer to `questions.md` with `git commit -- <that file>`.

## Owner decisions since the M0 handoff (2026-12-06/07)

- Logging: typed log calls beside the `ILogger` API; a generator for them in M1 (design §9).
- M1 epic approved: breakdown and order as drafted; economy-scale sizes to 10^18 minor units; speed budgets
  provisional (agents settle them by measurement; only loosening needs the owner).
- Many worlds: 8 in one process, not 64; no many-worlds speed target until `econ sweep` (M2).
- Diagnostics cost is budgeted for the whole process per tick, never per world; zones only while a capture is
  on; metrics published every N ticks; tick-path logging rate-limited (design §9; work in `m1-jobs`).
- Games ship NativeAOT; development JIT settings live in `quality/Economicon.props` (done in `build-modes`).
- **Agents share the PC with the owner's games.** `scripts/autopilot.ps1` enters a Windows job
  (`scripts/agent-job.ps1`): affinity to the CCD without the 3D V-Cache (processors 16-31 on this 9950X3D),
  BelowNormal priority, no shared build servers. Never design a check that needs an idle PC.
- **Native Windows only:** no containers, Docker or WSL. The VS "Desktop development with C++" workload was
  installed for NativeAOT; agent sessions put the VS installer folder on PATH (the owner's PATH was not changed;
  an attempt was blocked by the auto-mode classifier).
- The owner wants status reports in plain words, without task ids or internal names.

## Workflow fixes made in this session

- `work-task`: an autopilot session does its task itself (Opus sessions had delegated to background helpers
  that the CLI killed after 10 minutes).
- `autopilot.ps1`: a planned task may gain a dependency on a task added since planning (it used to stop the run).

## Open items for a workflow-hardening goal

- A fast test near the 1 s limit trips on GitHub's Linux runner when run inside a nested gate (seen once on
  2026-12-07, passed on re-run).
- Remaining items from `docs/handoff/2026-12-06-m0-complete.md`: session wall-clock cap, analyzer-settings
  assertion in shared props, guard hook and `git mv`/`git restore`, CI `timeout-minutes`.
- Proving the agent job protects a real game: PresentMon frame capture with agents idle / unconfined / confined
  needs the owner and a repeatable game scene.

## Crucible (separate repo)

Agent board deployed and published (2026-12-06): server, desktop daemon (watching `crucible`, `economicon`,
`tradegame-game`), phone build `0.1.0+c136988` ("basil"). Phone and daemon renew their 30-day sign-in on their
own; the home screen has pull-down refresh, a "Signed out" banner and word names for builds. The X3D
power-plan question was researched and left unchanged: no primary AMD source; the owner's plans have the same
parking settings.
