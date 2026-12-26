# Jumping around inside a replay

## For the owner
**What changed for you:**
- Open a recorded game and jump to any moment in it
- Every inspection tool follows the moment you pick
- The picture stays smooth while it works its way there

**Before you merge:**
- You pick a moment by typing its number, not by dragging: there is no slider yet
- One speed measurement is still waiting for a quiet window on your PC
- The choices listed below are yours to reverse if you want any of them another way

## Details

### What was built

A recording can now be opened as the simulation a running game drives. `ReplayScrub`
(`src/Economicon.Persistence`) plays a recording tick by tick on one background thread of its own and takes
orders between ticks: open, jump to a tick, rebuild. A forward jump plays on from where the playback stands; a
backward jump rebuilds the world from the recording and plays up to the tick asked for, as M2 chose. A new jump
cancels one in progress without its caller waiting. At every checkpoint tick the playback passes, the world's
hash equals the recording's; where it does not, the playback stops at that checkpoint and says the tick, the
recorded hash and the played one.

Three refusals are answered to the caller rather than thrown at it: a hash that differs, a recording made over
other content or by another engine version, and M3's stop at a recorded hot reload. A jump to a tick the
recording does not hold is answered the same way, standing at the recording's last tick.

The host drives a playback through the time controls it already had (play, hold, step, speed), and refuses
every command while one is being scrubbed - host orders, the tools' view-model commands, the tunables panel's
set, and the console's changing lines - each with the reason that a recording is being scrubbed. The
recording's own logged commands still play. The frame thread never waits on a jump: it reads the tick, the tick
being gone to and the progress without taking any lock.

The scrubber panel is a layout file of the `economicon.devtools` pack (`packs/economicon.devtools/defs/scrubber.json`)
with stable widget IDs, so a mod can patch it and a test without graphics can drive it. The inspector, the
metric plots and the profiler view all follow each jump, `TestMod`'s own published stores included. A warmed
frame allocates exactly 0 bytes both while the playback is held on a tick and while a jump is running.

The control API now serves the engine's own editing actions as `ui:edit` (with `ui:focus`), so an agent can take
text back out of any field - the hole that made one mistyped tick leave the scrubber unjumpable without a
keyboard.

### How to see it working

```
# the sample program records a run of its own and scrubs it, in a window
dotnet run --project samples/SampleScene.Run -- --mod-development --scrub <run folder>

# the same with no window: the recording opened, the tick it stands at, the tick it is going to,
# how far a jump has got, any refusal, any stop and anything it failed with, as JSON
dotnet run --project samples/SampleScene.Run -- --mod-development --scrub <run folder> --report

# the editing actions an agent drives a field with
dotnet run --project src/Economicon.Cli -- call --json

# the pack validates with no world behind it
dotnet run --project src/Economicon.Cli -- content validate
```

### The final review

**Adversary round 1: FIX FIRST** at `4c0fc7aa`, two blocking findings, both taken as tasks and done:
a jump past the recording's last tick faulted the scrub's thread and latched a failure nothing ever cleared or
published (T9), and no field of a driven screen could be emptied by widget ID, so one refused tick made the
scrubber unjumpable without a keyboard (T10). The full gate at finish then found two Release-only failures of
the goal's own mid-jump checks, taken as T11.

**Adversary round 2: SHIP** at `ad1deffd`, no findings. Each fix was confirmed by reverting it and watching the
named test go red in Release and green again on restore, including the harder revert of `ui:edit` that answers
but does not empty. Neither mid-jump check was weakened. No disagreements with either round; nothing of either
round is left open.

One round 1 detail was inaccurate and is corrected in progress.md: `ui:focus` was already served at
`4c0fc7aa`. Nothing turned on it.

### Assumptions (reverse any of them)

- **A1** The part that replays a recording lives with saving and replays (`Economicon.Persistence`), not with
  the tools, because the tools may not reach the simulation stack.
- **A2** A replay rebuilt for a backward jump gets fresh reporting of its own.
- **A3** The replay world is handed over one tick at a time, so nothing waits longer than that.
- **A4** A reading taken while a jump runs can name a tick the jump has already passed.
- **A5** *(owner review)* A tick is typed into the scrubber, because the engine has no slider widget at all;
  goal.md said "drag to the middle", and a slider would be a feature of the interface rather than of this goal.
- **A6** What the tools show of a scrubbed world is dropped when the playback moves.
- **A7** *(owner review)* A check of a jump was rewritten to measure the host and not the PC it runs on.
- **A8** *(owner review)* A run scrubbing a recording draws no scene of its own, only the tools.
- **A9** A screen driven without a keyboard can now take text back out of a field.
- **A10** *(owner review)* A jump now lets a waiting frame or host in before its next tick, rather than the
  checks being made bigger.

### Decisions on the record

- How the re-simulation behind a jump is driven: one background thread of the scrub's own, kept for its whole
  life and fed orders, over host-thread slices and a job of the pool.
- Where the scrub lives: `Economicon.Persistence`, reversing the plan's own assumption, which would have meant
  loosening an architecture test the owner reserved.
- Which thread owns a scrubbed world when a host drives it: one gate taken per tick, with the frame path
  taking no gate at all.
- How the tools reach a playback they cannot name: three calls handed in as one record (`ReplayScrubbing`).
- How a jump's progress is shown without allocating on a frame: characters written into the widget rather than
  a bound text value.
- How a screen driven without a keyboard takes text back out of a field: the engine's own editing actions
  served as `ui:edit`, over emptying the scrubber's two fields or a replacing mode on `ui:type`.

### Notes for review from the gate

Four, all the same kind, each with its reason in progress.md:

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: the console entry carries what a changing line is
  refused with (T6).
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt` changed: the scrubber panel's own surface and the playback
  record the game's program wires (T4, T7, T9).
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed: `ReplayScrub`, its stop type and the published
  failure sentence (T1, T2, T9).
- `src/Economicon.Session/PublicAPI.Unshipped.txt` changed: the refusal a scrubbed session answers a command
  with (T3).

No test was removed, skipped, renamed or loosened; no budget was raised; no suppression, analyzer setting,
package version, CI step or golden file changed; no process file or protected path is touched anywhere in the
goal diff. Round 2 swept the whole diff for all of these.

### Still open

- **T8 is not done**, and deliberately so: the heavy timing pass (jump to tick 9,000 of a 10,000-tick
  `core-load` recording on eight threads, budget no frame over 13.9 ms and the playback's tick median within
  10 % of `core-load`'s own) waits for the quiet window on the owner's PC, under the 2026-12-22 pause on heavy
  performance runs. goal.md's *Performance* section allows the goal to merge without it. Its command is
  `econ bench --json` over that scenario, and its first baseline is recorded when it runs. What stands instead:
  a 1,000-tick jump under a real host in Release took 88.9 ms, over which the frame read 842 different progress
  values and its longest single frame was 2.04 ms, inside the 6.9 ms a 144 fps frame has.
- Nothing is parked as a question.

### Follow-ups (one line each, none of them a task of this goal)

- A repeat jump to the tick the playback already stands at re-simulates the whole recording; the result is
  correct either way.
- The sample reads a replay file on the tools' thread, a visible hitch for a long recording; the sample's own
  choice.
- The sample keeps every playback's metric sampler for the life of the run, so each backward jump holds eight
  more series.
- Disposing a scrub joins a thread that may be inside a rebuild, so shutdown waits for a world build.
- A state query answered mid-jump carries a tick the playback has since left (A4's trade-off), now extended to
  the inspector's page.
- The tools' other four fields keep what was typed into them; the same two `ui:edit` calls are what clears them.
- A caller that asks a playback for state in a tight loop can now hold a jump off between its ticks; nothing in
  the repo asks oftener than once a frame.
- A past-the-end stop written on the way out of a cancelled jump can name a tick the playback is not standing
  at until the next jump lands; self-correcting, and the panel refuses such a tick first.
- Faster backward scrubbing (snapshots inside recordings) stays out of scope, as goal.md says.

### The check

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 6.7s** (guard scan only; nothing changed since the last
green run), the four declared-public-API notes above. `pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN
in 1,104.6s** (build 34.5s, all tests 1,055.7s, guard scan 14.4s) on the owner's PC with other agents working
on it, run at finish because the goal changed what the graphics card draws. The adversary's own independent
fast check in its own worktree: GREEN in 253.9s over 38 of 40 test projects. CI has not run on the branch yet;
the pull request's own run is what must be green before it merges.
