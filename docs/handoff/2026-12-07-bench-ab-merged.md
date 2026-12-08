# Handoff: bench-ab merged, m1-fixed-math ready to start (2026-12-07 evening)

For the next orchestrating session. Read this first, then `docs/handoff/2026-12-07-orchestration.md` (how
autopilots are run, the merge rule, the owner's earlier decisions; still accurate except where this file
says otherwise), `CLAUDE.md` and `docs/agents/workflow.md`.

## Where things stand

- **On `main` (`403702b`):** M0, `m1-measurement`, `build-modes` and now **`bench-ab`** (`econ bench <suite>
  --against <commit>`: old and new builds measured side by side, judged on the median of paired ratios).
  bench-ab took 24 tasks and four adversary rounds; round 4 said SHIP, CI was green on all four jobs, and
  `main` was fast-forwarded. PR #7 shows as merged. Its worktree is removed; the branch is kept.
- **Ready to start: `m1-fixed-math`** (worktree `economicon--m1-fixed-math`, branch `goal/m1-fixed-math`,
  up to date with `main`, fast gate green). Its goal.md is approved (child of the approved M1 epic, under
  the owner's delegation) and has no plan yet; the autopilot plans it first. Start it with:

  ```
  cd economicon
  ANTHROPIC_MODEL=opus CLAUDE_CODE_PRINT_BG_WAIT_CEILING_MS=3600000 pwsh scripts/autopilot.ps1 m1-fixed-math
  bash %TEMP%/econ-watch/watchdog.sh <path to economicon--m1-fixed-math> 45
  ```

  Check whether the owner wants Opus or the default model (Fable's limit reset 2026-12-07 12:00 Chicago).
- **After it:** the rest of the M1 Breakdown in `work/m1-core-sim-runtime/goal.md`, in order
  (`m1-rng-ids` next). Draft each child's goal.md from the epic; the owner approves children that follow the
  epic by delegation, but any choice the epic lists under *Owner decides* for that child is asked first.

## Owner decisions on 2026-12-07 (this session)

- **`Fixed64` rounding:** to nearest, ties to even, for every inexact result.
- **`DMath` in M1:** `Abs`, `Sign`, `Min`, `Max`, `Clamp`, `Floor`, `Ceiling`, `Round`, `Truncate`, `Sqrt`,
  `Exp`, `Log`, `Pow`. Not trig (a later goal adds it when needed).
- **bench-ab Q2:** owner-approved lines for `quality/approved-exceptions.txt` go on `main` directly (the
  orchestrator commits them), then `main` is merged into the goal branch. A goal branch that changes that
  file at all is red, by design.
- **bench-ab Q3:** an `--against` comparison is judged on the tolerance and the zero-byte rule only; time
  budgets are reported, not failed on. The plain `econ bench` still fails on budgets.
- **After a third adversary round with real findings:** the owner chose to fix them and run a fourth round
  rather than merge with follow-ups. The orchestrator added the fix tasks (T23, T24) to `plan.json` with the
  owner's decision in their notes and restarted the autopilot; it worked them and ran round 4.

## Lessons for running autopilots

- `/clear` in the orchestrating session does not stop its background autopilot. Check running processes
  (`Get-CimInstance Win32_Process`, look for `autopilot.ps1 <goal>`) before restarting one.
- The adversary works in a sibling worktree `<goal worktree>--adversary`; the old watchdog only watched the
  goal worktree and raised false hang alarms during reviews. `%TEMP%/econ-watch/watchdog.sh` now watches
  both (outside the repo; recreate from this note if gone).
- Don't run two autopilots at once while one is taking timing measurements: both share processors 16-31.

## Waiting on the owner (from bench-ab's summary)

- `engine:diag-load`'s 2 ms maximum broke at 4.87 ms once under game load in round 4; a red plain
  `econ bench engine` while he plays may be load, not code.
- A throwaway branch with a deliberate 20 % slowdown is on the public remote: `spike/t1-slow`. Delete it
  with `git push origin --delete spike/t1-slow` if he agrees.
- `docs/design/2026-12-04-engine-design.md:371` and `:434` describe the stored baseline failing a run, which
  `--against` no longer does. The design doc is his.
- The rest: `work/bench-ab/summary.md`, *Follow-ups*, and the earlier handoff's *Open items for a
  workflow-hardening goal*.
