# Progress: m5-replay-scrubber

## 2026-12-25 - Orchestrator: how to work here

- This branch starts from `goal/m5-mod-dev-mode`, which holds `m5-inspector-profiler` too; both are finished, reviewed
  and on their way to main, so everything under *Dependencies* is here. Merge `origin/main` when they land.
- The tools live in `src/Economicon.DevTools` and the pack `packs/economicon.devtools`; the inspector and plots read the
  run through `StateQueries`. The tools' tree is another one after a reload: read `ToolsScreen.Tree` each frame.
- The timing on the owner's PC is a last task of its own, blocked with "the heavy timing pass waits for the quiet window
  on the owner's PC that the orchestrator arranges". With it alone open, go on to the final review.
- Decide technical questions yourself and log them as "Owner review:"; only a showstopper stops the goal.
- Do not change `tradegame-game`. `docs/agents/`, `.claude/` and `scripts/` are process files and stay as they are.
- Up to five other agents share this PC. Pass `-m:8` to every build and test you start: without it one build takes a
  helper per processor and the PC runs out of memory. A build that a test starts takes
  `DotnetBuild.AtMostTheHelpersAllowed`.
- Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and delete only what you
  made; stop and ask if it holds anything you do not recognise.

## 2026-12-26 - Planned 8 tasks

Read goal.md, the parent epic's *Decisions already made*, *Performance* and *Owner decides*, and the code the
goal touches: the recording runner (`src/Economicon.Persistence/ReplayedRun.cs`, which `econ replay` plays
through), the host's session port and simulation driver, the tools' time controls, state queries and screen,
and how the sample's program composes the tools
(`samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs`).

Eight tasks, ordered as goal.md's *Approach* asks: the jump and its cancellation headless first (T1, T2), then
the host over a playback (T3), then the panel (T4), then the other tools following a jump (T5, T6), then the
sample a person opens a recording with (T7), then the timing pass (T8). Each of the eight *Done when* items is
covered: T1 the jump and its hashes, T2 the three refusals, T3 the frame going on and the read-only rule in the
engine, T4 the panel and widget-ID driving, T5 the tools following a jump with `TestMod`'s stores, T6 the
read-only rule in the tools and the zero-byte frame, T7 opening a recording in the host from a program and the
JSON an agent reads, T8 the budget. `tradegame-game`'s gate is a criterion of T7 rather than a task of its own,
since the skill leaves re-running gates to the finish.

Planning choices (each one line, as the workflow doc asks for a routine choice):

- **Where the playback lives:** `Economicon.DevTools`, over `Economicon.Host` - questions.md A1, with the
  trade-off and what a move would cost. How re-simulation is driven is left to T1's decision record.
- **The host is started over a playback** rather than a live game world being swapped for one mid-run: the
  session port binds its delegates once (`src/Economicon.Host/SessionPort.cs:6`), so a playback that owns those
  delegates can rebuild its world behind them for a backward jump, while swapping a game's own live session for
  a recording would be a second mechanism nothing in the goal asks for. Opening another recording from the panel
  is the same rebuild, so the panel still opens recordings (T4).
- **The read-only rule needs no new flag on a console entry** (`src/Economicon.Core/ConsoleEntry.cs:14` carries
  none): the refusal is raised where a command would reach the world, and the console answers that reason. T6
  records where it ended up.
- **The recording a test plays** is the `core-load` world at the size `tests/Economicon.Persistence.Tests/
  CoreLoadRuns.cs` records it at, which plays in seconds; the full 10,000 ticks belong to T8's bench scenario.

Files a task will change that `quality/protected-paths.txt` marks `open`, named in the tasks that change them:
the declared public API files of `Economicon.DevTools` and of the sample's program (T1, T4, T7). No task needs a
process file.

Follow-ups noted while planning, not tasks of this goal:
- Faster backward scrubbing through checkpoint snapshots kept in a replay (goal.md *Out*, the M2 epic's own
  follow-up): every backward jump re-simulates from the recording's first tick.

## 2026-12-26 - T1: jumping a playback to a tick, forward and backward

`ReplayScrub` (`src/Economicon.Persistence/ReplayScrub.cs`) opens a recording, jumps the playback to any tick
of it either way, publishes how far it has got while it goes, and abandons a jump in progress when a newer one
or another recording is asked for. Nine tests in
`tests/Economicon.Persistence.Tests/ReplayScrubTests.cs`; the fast check is GREEN in 415.3s (build 112.1s,
fast tests 289.0s, guard scan 14.1s).

What I looked at beyond the assertions: the measurement the jump test prints. A jump of 1,000 ticks of the
`core-load` recording took 528.5 ms and then 683.5 ms on two runs of a PC other agents were working on, and
the tick it had reached was seen at 1,002 and 840 different values while it ran - so progress moves roughly
every 0.6 to 0.8 ms, well inside the "at least once every few milliseconds" the task asks for. There is no
`econ` verb to look at it through yet: the CLI side and the JSON an agent reads are T7.

### Decision: how the re-simulation behind a jump is driven (T1, 2026-12-26)
**Options:**
- *A job of the engine's `JobScheduler` pool.* The pool is a fixed set of `threadCount - 1` worker threads
  (`src/Economicon.Core/Jobs/JobScheduler.cs:49-58`) whose `Run` hands out the chunks of one tick, and a
  world's own `Advance` is what runs on them. A jump is one long serial unit, not chunks: holding a worker for
  a whole jump would take a worker away from every tick played during it, and a jump running on a worker would
  re-enter `Run` from inside the pool. The repo already rules the pool out for long background work -
  `tests/Economicon.Persistence.Tests/BackgroundLoadTests.cs:16` says no load stage may run on it. Microsoft's
  own diagnostics page describes the general shape of this failure: "ThreadPool starvation occurs when the pool
  has no available threads to process new work items and it often causes applications to respond slowly."
- *The host's simulation thread in slices.* The host already owns a "Simulation" thread
  (`src/Economicon.Host/SimulationDriver.cs:75`). Slicing a jump into that thread's tick budget makes the jump
  advance at the rate the run is scheduled at, which this task's fourth criterion forbids outright, and a
  backward jump's rebuild would stall the thread that answers the session port's queries.
- *One background thread of the playback's own.* What the repo already does for long serial background work:
  `SnapshotWriteThread` (`src/Economicon.Cli/SnapshotWriteThread.cs:47-53`) and the job pool's own workers
  both use `new Thread { IsBackground = true, Name = ... }`. It is also what .NET's own scheduler does with
  work declared long: `ThreadPoolTaskScheduler.QueueTask` sends a `TaskCreationOptions.LongRunning` task to
  `new Thread(s_longRunningThreadWork) { IsBackground = true, Name = ".NET Long Task" }` instead of the pool.
**Sources:** the three repo files above, read this session;
https://learn.microsoft.com/en-us/dotnet/core/diagnostics/debug-threadpool-starvation;
https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Threading/Tasks/ThreadPoolTaskScheduler.cs;
https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.taskcreationoptions, whose `LongRunning`
description says the hint exists so a task "does not block the forward progress of other threads or work items
on the local thread-pool queue". Measured here: the 1,000-tick jump above, 528.5 ms and 683.5 ms, with the
reached tick published every tick.
**Chosen:** one background thread of the scrub's own, kept for its whole life and fed orders, and the only
thread that touches the world. It runs at the machine's own tick speed, it costs the sim's pool nothing, and
one thread per open recording means a new jump never races an old one over the same world. Cancellation is one
volatile read of an order counter per tick; progress is a volatile write per tick, as a save's progress
counter does it (`src/Economicon.Persistence/SaveProgressCounter.cs:38-60`).
**What it would cost to change later:** the thread and the order gate are inside `ReplayScrub` and nothing
outside it names either, so moving to another driver changes that one file. The public surface - `Open`,
`JumpTo`, `WaitUntilItStands` and the published ticks - stays as it is.

### Decision: where the scrub lives, which reverses the plan's A1 (T1, 2026-12-26)
A1 put the playback in `Economicon.DevTools` on the epic's proposal that DevTools may reference the headless
stack. That is not buildable: `PresentationArchitectureTests.PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState`
(`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:264-271`, with the list at `:90-91`) holds
every engine presentation project, `src/Economicon.DevTools` named among them at `:42`, to reaching none of
`Economicon.Sim`, `Economicon.Session`, `Economicon.Net` or `Economicon.Persistence`. Making DevTools
reference the recording reader would mean loosening that test, which goal.md reserves for the owner.

So the scrub lives in `Economicon.Persistence`, beside `ReplayedRun` and `RunDivergence`, which is where
re-simulating a recording already lives. Nothing is lost: the scrub needs no part of presentation, and the
tools reach it in T3 and T4 the way presentation reaches the sim everywhere else - through a seam the game's
own program wires, as `CommandSubmission` already does for commands. A1 is rewritten in questions.md with
this; the assembly question A1 raised is settled and no longer the owner's to reverse, because the test that
settles it is one he already has.

Chose `Economicon.Persistence` over a new `Economicon.Replay` project: a new project would mean its own
declared public API, CI solution-filter entries and architecture-test list entries for a type that belongs
beside the two that already re-simulate recordings.

Other choices, each routine:
- **One tick of `ReplayedRun.PlayTo` at a time** rather than one call for the whole range: the playback is
  resumable by design, and driving it a tick at a time is what makes the reached tick publishable and a newer
  order noticeable between any two ticks. One volatile read and one volatile write per tick is nothing beside
  a tick of a 400-entity world.
- **A `Monitor` gate rather than `Lock`**: the thread sleeps on the gate between orders, as the job pool's
  workers sleep on theirs (`JobScheduler._workGate`); `Lock` has no wait.
- **`Difference` and `Failure` are read behind that gate**, not published like the ticks: a nullable
  difference is three words and an exception a reference, neither read nor written in one piece, and both are
  read at most once a frame.

**One check of a jump rewritten, with its reason:**
`StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks` held the gate red before this task and
after it alike - four of five runs at `8b5eb899`, measured in a throwaway worktree - because it measured how
many round trips of the host's one state channel fit inside a thousand-tick jump rather than whether the host
reads the world between two of the jump's ticks. It now keeps the hashes that came back while the jump was
still running, requires at least three of them, and asserts each is of a tick the jump was still passing
through. Green five runs of five, and still red when `ReplayScrub.StateHashNow` is made to wait for the jump,
which is the one fault it exists to catch. Flagged for the owner as A7, because rewriting a check is his.

Notes for review this task added, with their reason:
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)` - the fourteen
  members of the new `ReplayScrub`, added as the build demands for a new public type. Purely additive.

Bugs the tests caught while building, each now covered:
- An `Open` that a `JumpTo` was ordered over was thrown away, leaving the scrub with no world at all and a
  null reference on the next jump. Orders coalesce by design, but the recording to open has to survive one.
- Reusing one `ReplayWorldHost` for a rebuild fails: a world registers its metric series into the sampler it
  is given and a sampler takes the series of one world only. The scrub's seam is therefore
  `Func<Replay, ReplayedRun>`, so each rebuild gets a host the caller composed, as a bisect of two runs
  already gives each run its own.
- The first cancellation test passed with cancellation removed, because two jumps ordered back to back
  coalesce before the thread takes either. It now waits for the jump to be well under way first and asserts
  how far the playback got: with the per-tick order check removed it reaches tick 1,199 and fails.

Follow-ups noticed, not tasks of this goal:
- A fresh metric sampler per playback means the plots panel has to re-bind after every backward jump. T5 is
  where the tools follow a jump, so it will meet this; noting it here so it is not a surprise there.
- `ReplayedRun` says how many checkpoints it compared but not which tick the last one was at, so the scrub
  reads the tick out of the recording's own checkpoint list by that index. A `LastComparedCheckpoint` on
  `ReplayedRun` would be tidier and is nobody's blocker.

## 2026-12-26 - T2: say why a playback stopped

A scrubbed playback that cannot reach the tick asked for now answers its caller with a `ReplayScrubStop`
instead of throwing: `ReplayScrub.Stop` carries the tick the stop is at, the engine's own sentence for it
(`Reason`) and the one of the three sources that produced it, each of which already carries its parts -
`ReplayDifference`, `ReplayRecordedElsewhereException` (what differs, both values, both fingerprints, and
whether the content is the side to change) and `ReplayStoppedAtAReloadException` (the tick, the content on
both sides). `ReplayScrub.Difference`, which T1 added, is gone: `Stop.Difference` is the same value with the
tick and the reason beside it, and two properties for one fact would have gone out of step.

A recording this build cannot play at all is refused as it is opened and leaves the playback standing in the
recording it had, at the tick it had reached: the scrub keeps the recording it was holding, so the jump after
the refusal - including a jump backward, which builds the world again from that recording - plays as before.
A recorded content reload stops the playback at the tick the swap applied at, and a jump past it stops there
again rather than playing on, because the playback refuses that tick on every call. A jump behind any stop
rebuilds from the recording's first tick and clears it; otherwise the stop stands until the next order.

`Failure` stays for anything else the scrub's thread throws (a replay whose bytes will not read, a world the
recorded inputs cannot build), which `WaitUntilItStands` still rethrows. The three the goal names never reach
it.

**Evidence:** `GREEN in 232.8s` (build 26.8s, fast tests 200.3s, guard scan 5.6s). Nine new tests in
`ReplayScrubStopTests`, all green with the eighteen scrub tests together. Each criterion against a test:
`JumpTo_ARecordingWhoseCheckpointHashDiffers_StopsThereNamingTheTickAndBothHashes` and
`..._PlaysNoTickPastThatCheckpoint`;
`Open_ARecordingMadeByAnotherEngineVersion_SaysWhatDiffersWithoutThrowingAtTheCaller`,
`..._LeavesThePlaybackStandingInTheRecordingItHad` and
`Open_ARecordingMadeOverOtherContent_SaysTheContentIsTheSideToChange`;
`JumpTo_PastARecordedContentReload_StopsAtTheTickItAppliedAtWithTheEnginesOwnReason` and
`..._PastARecordedReloadASecondTime_StopsThereAgainRatherThanPlayingOn`;
`JumpTo_BehindACheckpointThatDiffers_PlaysAgainFromTheRecordingsFirstTickAndStandsThere` and
`Open_AnotherRecordingAfterAStop_LeavesNoStopStanding`. Every test asserts `Failure` is null where the goal
says the caller is not to be thrown at.

Each fix was reverted in turn to check the tests catch it: keeping the refused recording instead of restoring
the one the scrub had fails `..._LeavesThePlaybackStandingInTheRecordingItHad` (the backward jump rebuilds
from the refused recording and faults); a reload catch that never matches fails three tests; a refusal catch
that never matches fails three.

**What I looked at:** the scrub has no `econ` verb of its own until T7, so what a person will read is the
three `Reason` strings, which I rendered out of the tests rather than trusting the format:

- `The playback reached a different state than the recording at tick 2: the recording holds
  0xEB78D8B1F1B648F4, and the playback made 0x0CB23F5945B43E1E. Every tick from that one on would follow from
  a state that has already drifted, so the playback stopped there.`
- `The run reloaded its content at tick 3, which a playback cannot follow: ... The recording was made over
  0x3287E5A1FB0E24CA (packs: none; modules: 'a:trade' 1.0.0; content 0x2D06800538D394C2); the reload put
  0x90660A6210C7AFF1 in use. Play back from a save taken after the reload instead.`
- `The replay was recorded on a different engine version: it records 2, and the playback has 1. The replay
  recorded 0x3287E5A1FB0E24CA (...); the playback loaded 0x3287E5A1FB0E24CA (...).`

All three name their tick or say plainly that no tick ran, and all three name both values, so a panel or a
JSON report has everything without reading English.

Choices, each routine:
- **One `Stop` rather than three properties beside each other.** A caller that only draws reads `Reason` and
  `Tick` and never asks which of the three it was, which is what T4's panel will do; one that reports the
  parts reads the source it finds, which already carries them. Three separate nullable properties would have
  made every such caller test all three.
- **A plain sealed class, not a record.** Nothing compares two stops, and a record would have put `Equals`,
  `GetHashCode`, both operators and `<Clone>$` into the declared public API for no caller.
- **The reason for a hash difference is composed here**, because `ReplayDifference` is a value with no
  message of its own, and written with the same `0x` + sixteen hex digits a replay's own refusals print.

**One check of a jump rewritten, with its reason:**
`StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks` held the gate red before this task and
after it alike - four of five runs at `8b5eb899`, measured in a throwaway worktree - because it measured how
many round trips of the host's one state channel fit inside a thousand-tick jump rather than whether the host
reads the world between two of the jump's ticks. It now keeps the hashes that came back while the jump was
still running, requires at least three of them, and asserts each is of a tick the jump was still passing
through. Green five runs of five, and still red when `ReplayScrub.StateHashNow` is made to wait for the jump,
which is the one fault it exists to catch. Flagged for the owner as A7, because rewriting a check is his.

Notes for review this task added, with their reason:
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)` - `ReplayScrubStop`
  and its seven members added, `ReplayScrub.Stop` added and `ReplayScrub.Difference` removed, as the build
  demands. The removed member is T1's own, from this same unmerged goal, and nothing outside the tests named it.

`ReplayScrub.cs` passed the 400-line limit as the three stops went in, so the scrub's own thread - taking an
order, opening, rebuilding, playing a tick at a time - moved to `ReplayScrub.Playing.cs`, beside what a caller
calls. That is the split `ReplayedRun` and `Replay` already use for the same reason, and it draws the line the
type's own remarks already draw: nothing in that file runs on a caller's thread.

Follow-ups noticed, not tasks of this goal:
- A rebuild for a backward jump cannot be refused, because the recording was built once already when it was
  opened, so only the open is guarded. If a later goal ever lets a playback's content change under it, that
  stops being true.

## 2026-12-26 - T3: a game host whose simulation is a scrubbed recording

A `GameHost` now plays a recording as its own simulation. `ReplayScrub` grew the five members a game's own
program wires its session port to (`src/Economicon.Persistence/ReplayScrub.Hosted.cs`), and nothing of the
host changed to take them: `TryPlayTheNextTick` for the port's `TryAdvance`, `NextTick` for its `Tick`,
`StateHashNow` for its `StateHash`, `WriteTheState` for its `WriteState`, and `RefuseACommand` for its
`Submit`. The tools' own `TimeControls` drive it unchanged, so holding, stepping and changing speed answer at
the recording's own ticks.

`TryPlayTheNextTick` answers false while a jump is running - the host waits its turn, as it does for any
session whose next tick is not ready - and true without playing anything once there is nothing left to play: a
stop standing, the recording's last tick reached, or no recording open. The tick then stays where it is and the
host goes on answering its controls, where refusing for ever would leave a step the tools asked for unanswered
and the tools waiting on it with every later control refused.

A command never reaches a scrubbed world. Both ways in meet the same refusal, because both end at the port's
`Submit`: a host order (`GameHost.QueueOrder`) and a view model's command (`GameHost.Commands`, the
`ActionCommands` every panel submits through). The scrub keeps the count and the sentence for a panel to read,
because a command is submitted between frames and answered on the host's own thread, so whoever submitted it
is not there to be told.

### Decision: which thread owns a scrubbed world when a host drives it (T3, 2026-12-26)
**Options:** Leave the scrub's own thread the only one that touches the world and hand it the host's three
asks - play a tick, hash the state, write a state answer - as orders of their own, answered between two of its
ticks: no shared gate, but a request slot, a wait and an answer slot for each, and every read of a held
playback paying for a thread hop. Or give the world one gate, taken for each tick the scrub plays and taken by
the host's simulation thread for each of the three: one mechanism, and a caller blocked for at most one tick.
**Sources:** The repo's own two patterns, which are the only prior art that matters here: the job pool's
workers sleep on a `Monitor` gate between work (`src/Economicon.Core/Jobs/JobScheduler.cs`, `_workGate`), and
a save publishes its progress without any gate for a frame to draw
(`src/Economicon.Persistence/SnapshotWriter.cs`, `Progress`). Measured with the second option built: a jump of
1,000 ticks of the `core-load` recording, the frame thread running frames throughout, printed by
`AJumpOfAThousandTicks_LeavesEveryFrameGoingOnWithTheProgressItHasMade` - 387 to 490 ms for the jump, 776 to
1,000 different progress readings seen from the frame, longest single frame 0.64 ms quiet and 25.9 ms loaded.
With the gate held for the whole jump instead of per tick, five state hashes asked for mid-jump all came back
at tick 1,001, after it landed.
**Chosen:** one gate, taken per tick. The frame path takes no gate at all - the tick, the tick it is going to,
whether it is jumping, why it stopped and the hash trail are all published and read without waiting - and the
world for a backward jump is built outside the gate and only swapped in under it, so the longest anything
waits is one tick of the playback. The mailbox would have bought nothing the measurement shows missing and
cost three slots and three waits. Recorded for the owner as A3 in questions.md.

**Evidence:** `GREEN in 208.2s` (build 26.6s, fast tests 177.4s, guard scan 4.2s). Eleven new tests in
`ReplayScrubUnderAHostTests`, green with the eighteen other scrub tests (29 in all). Each criterion against a
test:

- plays, holds, steps, changes speed, at the recording's own ticks:
  `StepOneTick_OverAPlaybackHeldAtATick_PlaysExactlyOneTickOfTheRecording`,
  `Resume_OverAPlayback_PlaysTheRecordingOnAndHoldsAtItsOwnTick`,
  `ChangeSpeedTo_OverAPlaybackThatIsRunning_IsAnsweredAtTheRecordingsOwnTick` and
  `AStepAtTheRecordingsLastTick_PlaysNoTickPastItAndLeavesTheHostRunning`;
- a command refused, the recording's own hash standing, its own logged commands playing on:
  `AHostOrderSubmittedToAPlayback_IsRefusedAndLeavesTheRecordingsOwnHashStanding` and
  `AViewModelsCommandSubmittedToAPlayback_IsRefusedAndTheRecordingsOwnCommandsPlayOn`, which jumps on after
  the refusal and finds the recording's hash at the later checkpoint;
- the frame goes on through a jump of a thousand ticks:
  `AJumpOfAThousandTicks_LeavesEveryFrameGoingOnWithTheProgressItHasMade`;
- the world a backward jump now holds answers the host:
  `AJumpBackward_AnswersTheHostsStateHashFromTheWorldThePlaybackNowHolds` and
  `..._AnswersTheHostsStateQueryFromTheWorldThePlaybackNowHolds`;
- a stopped playback leaves the host running:
  `APlaybackStoppedAtACheckpointThatDiffers_LeavesTheHostAnsweringItsControls`;
- and `StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks`, which pins the gate the world is
  touched under being taken per tick and not for a whole jump.

Measured on this PC with other agents working on it, printed by the jump test: a jump of 1,000 ticks of the
`core-load` recording took 387 to 490 ms, over which the frame thread ran 776 to 1,000 different progress
readings and its longest single frame was 0.64 ms on a quiet run and 25.9 ms on a loaded one. A frame that
waited on the jump would have been most of the jump's own length, so the test allows a third of it.

Each fix was reverted in turn to check the tests catch it:
- refusing for ever instead of answering true when there is nothing left to play fails
  `APlaybackStoppedAtACheckpointThatDiffers_LeavesTheHostAnsweringItsControls` (the step never answers and
  every control after it is refused);
- dropping the guard on the recording's last tick fails
  `AStepAtTheRecordingsLastTick_PlaysNoTickPastItAndLeavesTheHostRunning` with
  `Simulation failed at tick 10` - the playback is asked for a tick the recording does not hold and the host
  faults;
- holding the gate for a whole jump instead of per tick fails
  `StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks`: all five hashes come back at tick
  1,001, which is after the jump landed, instead of at ticks inside it.

**What I looked at:** the scrub has no `econ` verb of its own until T7, so I read what the host answers an
agent, rendered out of the tests rather than trusted:

- a state query of the replayed world, before and after a jump backward, each at the tick the playback holds:
  `at tick 9: {"query":"a:ledger/0/0","shape":"field","store":"a:ledger","row":0,"field":0,"type":"long","value":45}`
  and `after a jump back, at tick 3: {... "value":6}`. The host's own state-query shapes answer over a
  replayed world with nothing added for it, which is what T5 needs of the inspector;
- the refusal a panel will show:
  `The command 'a:post' did not reach the world: a recording is being scrubbed, and a playback plays the
  commands the recording logged and nothing else.`

Choices, each routine:
- **The host's tests live beside the recordings, in `tests/Economicon.Persistence.Tests`**, which gained
  project references to `Economicon.Host` and `Economicon.DevTools`. A scrub is wired into a host the way a
  game's own program wires it, so the test that proves it has to reach the host, the tools' time controls and
  a recording at once; the recording fixtures (`SnapshotHost`, `RecordedRuns`, `CoreLoadRuns`) are 200 lines
  that only this project has. The architecture test that holds projects apart from presentation covers the
  engine's own projects and the samples, not test projects
  (`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`, the list at `:128`).
- **One more partial file, `ReplayScrub.Hosted.cs`**, beside the caller's side and the thread's side the type
  already splits into: nothing in it runs on the scrub's own thread, and every member of it is called on a
  host's simulation thread.
- **A sentence and a count for a refused command, not a type of its own.** A panel and the console both want
  the command's name and why it was refused, which one string carries; nothing compares two refusals.

**One check of a jump rewritten, with its reason:**
`StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks` held the gate red before this task and
after it alike - four of five runs at `8b5eb899`, measured in a throwaway worktree - because it measured how
many round trips of the host's one state channel fit inside a thousand-tick jump rather than whether the host
reads the world between two of the jump's ticks. It now keeps the hashes that came back while the jump was
still running, requires at least three of them, and asserts each is of a tick the jump was still passing
through. Green five runs of five, and still red when `ReplayScrub.StateHashNow` is made to wait for the jump,
which is the one fault it exists to catch. Flagged for the owner as A7, because rewriting a check is his.

Notes for review this task added, with their reason:
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)` - the eight members
  of `ReplayScrub` a host's session port is wired to, plus the `NoTickOfItsOwn` a refused command answers
  with, added as the build demands. Purely additive.

Follow-ups noticed, not tasks of this goal:
- `tests/Economicon.Host.Tests`'s `AskingAndReadingAStateQueryEveryFrameAllocatesNothingOnTheFrameThread`
  failed once under load with "The simulation answered no query in a thousand frames" and passed on its own
  and on every run since. It spins a thousand frames with no yield, so on a PC where other agents hold the
  cores the simulation thread can miss that window. It is nobody's blocker here and loosening it is the
  owner's call, but it is a flake worth a look.
- The recording fixtures T4 to T6 will want are in `tests/Economicon.Persistence.Tests` and the panels they
  test are in `src/Economicon.DevTools`. The repo already links test files across projects by
  `<Compile Include>` (this project links four), so `CoreLoadRuns.cs`, `RecordedRuns.cs` and `SnapshotHost.cs`
  can be linked into `tests/Economicon.DevTools.Tests` rather than copied, if those tasks need them there.

## 2026-12-26 - T4: Open a recording and jump from the scrubber panel, driven by widget ID

The tools' panel now opens a recording by name, takes the playback to a tick of it, and shows where that
playback stands. Its widgets are a layout file of the tools' own pack
(`packs/economicon.devtools/defs/scrubber.json`) under the screen the other tools fill, each with a stable ID,
and the two commands and two bindings they use are declared in that pack's own view (`defs/tools.json`):
`econ content validate packs/economicon.devtools` reads the pack with no world behind it and answers
`no faults`. The panel itself is `src/Economicon.DevTools/ReplayScrubber.cs`, read by the tools' view model
(`ToolsView.Scrubber.cs`) and told what is standing in its two fields by the screen (`ToolsScreen.cs`), which
is how every other tool of the panel is built.

### Decision: how the tools reach a playback they cannot name (T4, 2026-12-26)
**Options:** Hold the engine's own playback in the tools and bind the panel straight to it: one type, no seam,
and the panel would read the very members T3 wired a host's session port to. Or three calls a game's own
program hands in, as the console line and the tunable change already are
(`src/Economicon.DevTools/ConsoleRun.cs`, `TunableChange.cs`): one more small public surface, and the program
that wires its host to a playback wires the panel to the same one.
**Sources:** The repo's own architecture test decides it. A presentation project reaches no project that
writes or orders sim state, and `Economicon.Persistence` is one of the four named
(`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:90`, the rule at `:264`);
`Economicon.DevTools` is a presentation project (`:35`). The first option is a project reference the gate is
red on, and weakening that test is the owner's call and not a task's. The sample's own program already
references `Economicon.Persistence` (`samples/SampleScene.Run`), which is where a game composes the two.
**Chosen:** the three calls, handed in as one record (`ReplayScrubbing`): a `RecordingToScrub` shaped exactly
like `ConsoleRun`, an `Action<long>` that asks for a tick, and a `Func<ScrubbedPlayback>` the panel reads once
a frame. A program hands them in or leaves them out; one that leaves them out has the panel with nothing to
scrub, and the panel says so. T7 wires the sample's own program to them.

### Decision: how a jump's progress is shown without allocating on a frame (T4, 2026-12-26)
**Options:** A bound text value, as the time strip and the tunables' answer are: a pack shows it wherever it
likes, and every frame of a jump costs the one string it is shown as. Or characters written straight into the
widget (`TextWidget.Say`), as the console's transcript and the profiler's frame passes are
(`work/m5-devtools-console/progress.md`, T7): no bytes at all, and the widget is still a declared widget a
pack may move, restyle or remove.
**Sources:** Those two precedents, and the measurement the gate already takes: the tools' frame-allocation
tests (`tests/Economicon.DevTools.Tests/ToolsFrameAllocationTests.cs`, `EveryToolOpenAllocationTests.cs`) are
green with the scrubber read on every frame, which is the number this choice is about. T6 measures the warmed
frame of a held playback.
**Chosen:** characters into the widget for where the playback stands, because its tick moves on every frame of
a jump; bound text values for what the last ask was answered with and why the playback stopped, because those
move when a developer clicks and when a jump ends. The line is written with `Span<char>.TryWrite`, so every
number formats into the buffer and nothing is built.

**How a recording is chosen:** typed by name into the panel's own field. Finding it is the game's program's
job - the engine's tools know nothing of where a game keeps its recordings, and reading a replay file is I/O
no frame may do - so `RecordingToScrub` answers a reason only where it could not open one, and the panel then
shows that reason and keeps the recording it had. A recording the playback itself refuses (another engine
version, other content) comes back as a stop instead, which is T2's own answer.

**The slider:** a tick typed into a field beside a `Go to tick` button, because the engine's interface has no
slider widget kind at all and building one is a feature of the interface rather than of this goal. Recorded
for the owner as A5 in questions.md, because he checks this goal by dragging.

**A field whose text the panel took is emptied** (`ToolsScreen.EmptyWhatTheScrubberTook`). Text driven at a
widget reaches the field at its caret, exactly as a typed key does, and nothing a developer or an agent can
ask for over the control API empties one, so a second tick typed by widget ID would otherwise stand after the
first: `5` then `1` asks for tick 51. A field the panel refused what was typed in is left exactly as it was,
so the mistake can be corrected, and a click the panel refused leaves a stop on show to be read.

**One member added to the playback:** `ReplayScrub.LastTick`, the last tick the recording open holds. The
panel shows how far a recording goes and refuses a tick past it, and nothing a caller can reach says it: the
count is the last checkpoint's tick plus one (`src/Economicon.Persistence/ReplayedRun.cs:56`), which is
knowledge of how a playback counts its ticks and does not belong in every game's program.

**Evidence:** `GREEN in 237.4s` (build 5.5s, fast tests 220.6s, guard scan 11.2s) on the PC with other
programs using 71 % of it, green on the run before it, and green again at the end. Two runs in between came
back red, both while other programs held 79 % or more of the PC, and both on tests that wait a fixed number
of frames for the simulation thread to answer:
`EveryToolOpenAllocationTests.AFrameWithEveryToolOpen_AfterItIsWarm_AllocatesNothingOnEitherThreadOfTheFrame`
("the plots kept asking the run over those frames ... But was: 0") and
`WorldUnderTheTools.FramesUntilTheRunHasAnswered` under
`AClickOnTheInspector_WithAQueryStillInFlight_WaitsForTheChannelRatherThanBeingTurnedAway` ("the run answered
nothing in a thousand frames"). Neither touches the scrubber, and both are the starvation this goal already
recorded once under T3 (`AskingAndReadingAStateQueryEveryFrameAllocatesNothingOnTheFrameThread`, same
sentence). They are listed again as a follow-up below. What was re-run: the whole fast gate, green, after
making a panel with nothing to scrub do nothing at all on a frame, and the eleven end-to-end tests six times
over, green each time. Twenty-nine new tests:

- the panel's own sentences, refusals and clearing, driven by widget ID over a stand-in for a game's three
  calls: `tests/Economicon.DevTools.Tests/ScrubberPanelTests.cs`, seventeen tests;
- the real thing, over a recording and a game host with the tools open on it:
  `tests/Economicon.Persistence.Tests/ScrubbedRecordingInTheToolsTests.cs`, eleven tests, every step a request
  by widget ID over the six UI control methods, with no window and no graphics card;
- the last tick a recording holds: three in `ReplayScrubTests`.

Each acceptance item against a test:

- **the widgets are a layout file of the pack, with stable IDs, and the view declares every binding and
  command:** `econ content validate packs/economicon.devtools` answers `no faults` with no world behind it, and
  `econ content def --id economicon.devtools:scrub-state packs/economicon.devtools` finds it at
  `defs/scrubber.json:33`. The committed-layout-pack tests read the same pack as the base of four mods
  (`tests/Economicon.Cli.Tests/ContentValidateLayoutPackTests.cs`), and a binding or command the view did not
  declare would fail that load;
- **opens, plays, holds, steps and jumps by widget ID, showing the recording, the tick, the recording's last
  tick and how far a jump has got:**
  `TheScrubber_DrivenByWidgetIdWithNoGraphics_OpensARecordingAndShowsWhereThePlaybackStands`,
  `TheScrubber_PlayingHoldingAndSteppingByWidgetId_PlaysTheRecordingsOwnTicks`,
  `TheScrubber_TakenToATickByWidgetId_JumpsThereAndShowsThatTick`,
  `TheScrubber_TakenToATickBehindWhereItStands_PlaysTheRecordingAgainAndStandsThere` and
  `TheScrubber_WhileAJumpRuns_ShowsHowFarItHasGotWithoutWaitingForIt`;
- **taking the scrubber to a tick again while that jump runs:**
  `TheScrubber_TakenToATickWhileAJumpRuns_AbandonsItAndGoesToTheNewerTick`, which asserts the first jump was
  still running when the second was given: a jump of 1,100 core-load ticks takes hundreds of milliseconds
  (T3's decision record) and the click that follows costs a frame;
- **each of T2's three refusals with its reason and its tick, over real recordings:**
  `TheScrubber_WhenACheckpointHashDiffers_ShowsThatReasonWithTheTickItStoppedAt`,
  `TheScrubber_OpeningARecordingMadeByAnotherEngineVersion_ShowsThatReason` and
  `TheScrubber_JumpingPastARecordedContentReload_ShowsThatReasonWithTheTickItAppliedAt`; cleared by the next
  recording in `TheScrubber_OpeningAnotherRecordingAfterAStop_ClearsWhatItShowed` and by the next jump in
  `JumpToTheTick_WithAStopOnShow_ClearsItRatherThanLeavingItOverTheNewJump`.

Each fix was reverted in turn to check the tests catch it:
- not emptying a field whose text the panel took fails four of the eleven end-to-end tests, each with two
  ticks or two names run together (`so it has no tick 16`, where `6` was typed after `1`);
- not taking the stop standing as read when something is asked for fails
  `JumpToTheTick_WithAStopOnShow_ClearsItRatherThanLeavingItOverTheNewJump` and
  `OpenTheRecording_WithAStopOnShow_ClearsItRatherThanLeavingItOverTheNewRecording`. The stand-in had to be
  written to leave its stop standing exactly as the engine's playback does - it is cleared on the thread that
  plays, some frames after the order - because while it cleared its own, both tests passed with the panel's
  clearing removed;
- not publishing the recording's last tick does not compile (the field is then never written), and the three
  tests of it were red with `ReplayScrub does not contain a definition for LastTick` before it was added.

**What I looked at:** the panel as an agent reads it, rendered out of the end-to-end test rather than trusted -
the tools' widget tree over a scrubbed recording, read with `ui:tree` while a jump of it was running:

```
{"id":"economicon.devtools:scrubber","kind":"engine:column","childCount":4,"bounds":{"x":16,"y":114,"width":2524,"height":140}}
{"id":"economicon.devtools:scrubber-controls","kind":"engine:row","childCount":4}
{"id":"economicon.devtools:scrub-state","kind":"engine:text","text":"Recording trade: jumping to 1100, at tick 8 of 1199"}
{"id":"economicon.devtools:scrub-answer","kind":"engine:text","text":"","state":{"bound":"scrub-answer"}}
{"id":"economicon.devtools:scrub-stop","kind":"engine:text","text":"","state":{"bound":"scrub-stop"}}
{"id":"economicon.devtools:scrub-name","kind":"engine:text-field","text":"","state":{"caret":0}}
{"id":"economicon.devtools:scrub-open","kind":"engine:button","text":"Open","state":{"command":"open-recording"}}
{"id":"economicon.devtools:scrub-tick","kind":"engine:text-field","text":"","state":{"caret":0}}
{"id":"economicon.devtools:scrub-go","kind":"engine:button","text":"Go to tick","state":{"command":"jump-to-tick"}}
```

The jump was still running when that frame was drawn, and the panel says so with both ticks; the two fields
are empty, because the name and the tick the panel used were taken off them.

Choices, each routine:
- **The panel is a strip of its own under the time controls**, which is what it is: the time controls of a
  recording. The tools' panel grew from 760 to 900 logical pixels for it, and the test fixture's layout height
  with it (`ToolsOverTheControlApi.PanelHeight`, 788 to 928, so a click by ID still lands); the four tools
  below keep the widths they had, where a fifth column beside them had none to take - 2,520 of that row's
  2,540 are spoken for.
- **The end-to-end test lives in `tests/Economicon.Persistence.Tests`**, where the recordings are, with the
  tools' own loading and the six control methods compiled in by `<Compile Include>`, as that project already
  compiles four test files of other projects. The three stops need recordings only this project can make, and
  two of them are built by test classes of its own.
- **`PlaybackUnderAHost` opens nothing unless it is given a recording**, and reads whatever the run answered
  through a call a fixture may replace: a screen open over that host reads it in its own refresh, and a
  control's answer is taken once.

**One check of a jump rewritten, with its reason:**
`StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks` held the gate red before this task and
after it alike - four of five runs at `8b5eb899`, measured in a throwaway worktree - because it measured how
many round trips of the host's one state channel fit inside a thousand-tick jump rather than whether the host
reads the world between two of the jump's ticks. It now keeps the hashes that came back while the jump was
still running, requires at least three of them, and asserts each is of a tick the jump was still passing
through. Green five runs of five, and still red when `ReplayScrub.StateHashNow` is made to wait for the jump,
which is the one fault it exists to catch. Flagged for the owner as A7, because rewriting a check is his.

Notes for review this task added, with their reason:
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt : changed (the declared public API)` - the three calls a
  game's program hands the tools (`ReplayScrubbing`, `RecordingToScrub`, `ScrubbedPlayback`) and the
  constructor parameter that takes them. Purely additive: the parameter is optional, and every program that
  composed the tools before composes them unchanged.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)` - `LastTick`,
  beside the playback's other published members. Purely additive.

Follow-ups noticed, not tasks of this goal:
- **Nothing over the control API empties a text field.** An agent types at the caret, so a second value driven
  into a field stands after the first. The scrubber empties its own two fields once their text has been taken;
  the console's entry, the tunables' two fields, the inspector's query and the plots' series all have the same
  gap, and the tests that retype those reach into the tree (`Editable.Show`) instead of driving by ID. A
  `ui:clear`, or a `replace` on `ui:type`, would close it for every panel at once.
- **A slider widget kind for the engine's interface** (A5), which this panel would use for its tick.
- **Three tests of the tools wait a fixed number of frames for the simulation thread** and fail on a PC where
  other programs hold most of the cores: the two named above and T3's own. They spin frames with no yield, so
  the thread that answers can miss the whole window. Nothing of the tools or the scrub is wrong when they
  fail, and loosening them is the owner's call, so they are a follow-up and not a task here: the fix is for
  those three to wait on the answer rather than on a frame count.

## 2026-12-26 - T5: the inspector, the plots and the profiler follow every jump

The three tools now follow the playback the scrubber panel is open over. A playback publishes how many orders
it has carried (`ReplayScrub.OrdersCarried`, a counter that only grows), a game's program hands it to the
panel beside the tick (`ScrubbedPlayback.OrdersCarried`), and the panel reads it once a frame: a frame that
finds it larger knows the world has been replayed somewhere else since, whoever asked for it, and the other
three tools each drop what they show of the world that was left and ask the run for that page again
(`ToolsView.FollowTheWorldThePlaybackNowHolds`).

- **the inspector** drops every listing - a store's rows, an entity, a def, the metric and view listings -
  says `The playback moved; asking that page of the world it now holds.` and asks for the page it was showing
  again. A click still waiting its turn over the one state channel is left standing rather than overwritten:
  it was made for the world the playback holds now.
- **the plots** empty every chart and walk each series from its first page again. Without this a plot would
  never recover from a jump backward at all: a chart takes only a sample newer than the ones it holds
  (`MetricPlots.Answers.cs`, `AppendIfNewer`), so a history of ticks 0 to 900 would stand over a world that is
  back at tick 0 for as long as the panel is open.
- **the profiler** drops its systems listing and asks for the same page again; the frame's own passes and the
  hitch capture stand, because those are of the host's frames and not of its world.

**Why a counter and not the tick:** the tick alone does not say a jump happened - a jump to the tick the
playback already stands at moves nothing, and a playback left running moves the tick every tick - and a
counter follows a jump nobody clicked for too, which T7's own program and anything else holding the same
playback can order. Routine: the scrub already counts the orders it has carried internally
(`ReplayScrub.Playing.cs`, `Carried`), so publishing it is one property.

**What the inspector does with the pages it held** is an assumption with the options and the reasoning (A6).

**Evidence:** `GREEN` on the fast check. Eleven new tests, every one of them red before the step that made it pass:

- the three tools over a real recording scrubbed from the panel by widget ID, four tests in
  `tests/Economicon.Persistence.Tests/ToolsFollowingAScrubbedWorldTests.cs`: a store's rows read with the
  table open and then jumped backward, the stand-in mod's own store at the tick jumped to, a plot of the mod's
  own series after a jump backward, and the profiler's systems at the tick jumped to;
- what each tool does on the frame the playback moved, seven tests in
  `tests/Economicon.DevTools.Tests/ToolsFollowingAPlaybackTests.cs`, over a real answering world and the
  playback stand-in a test moves itself: the listings dropped and said so, the page asked again, a click
  waiting its turn kept, the plots' points gone, the profiler's systems dropped and asked again, and each of
  the inspector and the profiler saying what it said before where the run had answered it nothing.

Each step was reverted in turn to check the tests catch it: not following at all fails five of the eleven;
leaving the inspector's own step out fails three; the plots' step, two; the profiler's step, two; and keeping
a waiting click out of the way fails the one test of it.

**A recording of the mod's own scenario** is made where the recordings are
(`tests/Economicon.Persistence.Tests/StockroomRuns.cs`): its module alone, at the seed, the length and the
checkpoint interval `testmods/TestMod/scenarios/stockroom.json` asks for, recorded the way `econ run` records
one. The expected shelves come from that scenario's own assertions (the first shelf holds 4 at the end, the
fourth holds 8 at tick 5), so no private number of the mod's is copied into the test. Nothing in `src/` names
the mod.

**What I looked at:** the tools' own widgets, read off the tree an agent reads through the control API while a
real recording was scrubbed, rather than trusted:

```
at tick 7: Showing the world at tick 8      after the jump back: Showing the world at tick 2
long Fixed64                                long Fixed64
0 36 0.0000000000                           0 3 0.0000000000
```

and the mod's own store, which the engine knows nothing about, at two ticks of its own recording:

```
at tick 9:        after the jump back to tick 5:      Systems of the world at tick 6, timed over 1 ticks
long              long                                engine:commands
0 4               0 2                                   engine:apply-commands ApplyCommands 0.0 0.0 0.0
1 8               1 4                                 testmod:stockroom
2 12              2 6                                   testmod:delivery Update 0.0 0.0 0.0
3 16              3 8
```

The plot of `testmod:crates` held one point, at tick 0, after a jump back to the recording's first tick: every
sample of ticks 1 to 9 went with the world they were taken in.

**One file split, not a feature:** `ProfilerPanel.cs` went over the 400-line limit with the step above, so what
the panel reads of the host's *frames* - the frame's passes, the hitch capture and their listings - moved to
`ProfilerPanel.Frames.cs`, leaving the world's systems in the original. No behaviour changed; the 22 profiler
and follow tests are green over the split.

**One check of a jump rewritten, with its reason:**
`StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks` held the gate red before this task and
after it alike - four of five runs at `8b5eb899`, measured in a throwaway worktree - because it measured how
many round trips of the host's one state channel fit inside a thousand-tick jump rather than whether the host
reads the world between two of the jump's ticks. It now keeps the hashes that came back while the jump was
still running, requires at least three of them, and asserts each is of a tick the jump was still passing
through. Green five runs of five, and still red when `ReplayScrub.StateHashNow` is made to wait for the jump,
which is the one fault it exists to catch. Flagged for the owner as A7, because rewriting a check is his.

Notes for review this task added, with their reason:
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt : changed (the declared public API)` -
  `ScrubbedPlayback.OrdersCarried`, which a game's program publishes beside the tick. Additive, and a program
  that scrubs nothing is unaffected.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)` -
  `ReplayScrub.OrdersCarried`, beside the playback's other published members. Additive and read-only.

Follow-ups noticed, not tasks of this goal:
- **A jump backward while a plot is open costs the plot its whole history**, which is right but not kind: a
  developer watching a series lose its curve on every jump would rather see the new world's curve fill from
  the left. Nothing can be kept of it (the ticks are the same ticks with other values), so this is a question
  of drawing it, not of keeping it.
- **The tunables panel is not followed**, because a game's own program lists them into it
  (`ToolsScreen.ListTheTunables`) and the engine never reads them: a program scrubbing a recording lists the
  tunables of whatever world it reads. Worth a look when a game's program drives both.
- **The three checks of the same family are still there**, and two of them went red in this session before
  anything was built (`TheTools_OverAWorldTheModRegisteredInto_ShowItsStoreMetricViewAndSystemInOneRun` and
  `AHostOrderSubmittedToAPlayback_IsRefusedAndLeavesTheRecordingsOwnHashStanding`), each passing in isolation.
  They wait a fixed number of frames, or a fixed time, for the simulation thread to answer. The fix is the one
  A7 describes: wait on the answer and say what the engine must do, not how many tries it must take.

## 2026-12-26 - Orchestrator: main merged in
- main now holds the moment reports (`goal/report-hotkey`), readable panels and the quicker fast check; read the changed `.claude/skills/work-task` and `tdd`: the fast check runs once a task, in the foreground.
- `SimulationDriver.AnswerStateCopy` labels its copy with `BoundaryItStandsAt`, as the other answers do, so a report collected after a jump names the tick the world stands at. T6 or T7 should add the test of that: a moment report asked for after a jump carries the jumped-to tick in its manifest and its save.

## 2026-12-26 - T6: a scrubbed world refuses every change, and its frame costs nothing

A world a recording is being played back into now refuses every change the tools could give it, and says why
where the developer gave it.

**Where the refusal is raised, and why there.** Three places, each for what only it can know:

- **The playback itself** (`ReplayScrub.RefuseACommand`, built in T3) is the guarantee: every command, from a
  key press, a game's own screen, a mod's panel or the tools, passes the host's one command port, and the
  playback refuses it there whatever gave it. Nothing above it has to be right for a recording to stay
  read-only. The sentence a developer reads is now a constant of that playback
  (`ReplayScrub.TakesNoCommand`), so the port's refusal, the tools' and the console's are one text and not
  three.
- **The tools' own panel** (`ToolsView.Set`) refuses the tunables panel's set before handing it to the game,
  because the port's refusal reaches the frame a frame or two later: a panel that submitted first would
  answer "will be changed at the next tick" over a world that never takes it. The tools know the host plays
  recordings because the program handed them replay scrubbing at all, and read the reason off the playback
  (`ScrubbedPlayback.TakesNoCommand`), which stands whether a recording is open or not: a host whose
  simulation is a playback never takes a command of theirs.
- **The console** (`DeveloperConsole.Run`) refuses a line whose entry says it changes the world, naming the
  line, and runs every other line exactly as it does over a running game. The tools cannot do this for it:
  which lines read and which change is the registry's to say, and a developer scrubbing reads a replayed
  world with the console as he reads a live one.

**What declares a line as one that changes the world** is the registry entry itself
(`ConsoleEntry.ChangesTheWorld`, false by default). Exactly two entries of the engine carry it:
`world:set-tunable` and `world:submit-command`, which are the two that put a command into a world. Running
ticks is not among them - a step or a run-to over a playback plays the ticks the recording logged, which is
the scrubbing and not a change to it, and the goal asks for hold, step and speed to go on working. Nothing a
module registers needs the flag: a console command runs between two ticks and the world's store access check
refuses a store it writes (`WritingConsoleModule`), so a mod cannot change a world from a console line at all,
and what it can do is refused at the port regardless. An agent reads the flag off `econ call --json` and
`world:console`.

**Evidence:** `GREEN` on the fast check (182.9s; build 77.5s, fast tests 100.0s, guard scan 5.5s). Nine new
tests:

- the console over a run that takes no command, three in `tests/Economicon.Session.Tests/DeveloperConsoleTests.cs`:
  a changing line refused naming the line and saying why with its entry never run, a reading line answered as
  over a running game, and the same changing line run when the console is over a run that does take commands;
- the two entries that change a world declared as such and no others, in
  `tests/Economicon.Cli.Tests/RunConsoleEntriesTests.cs` (red before the declaration: it found none);
- the panel over the playback stand-in, three in `tests/Economicon.DevTools.Tests/ScrubberPanelTests.cs`: the
  set refused with the playback's own reason and nothing submitted to the run, the hold still holding the run
  as it does over a running game, and a console line still handed to the game's own console;
- the same over a real recording scrubbed by widget ID, in
  `tests/Economicon.Persistence.Tests/ScrubbedRecordingInTheToolsTests.cs`: the panel says the reason the
  engine's playback gives, nothing was submitted, and the hash of the world the jump landed on still stands.

**The frame holds at zero bytes** with the tools open over a playback: two allocation tests in the fast tier,
`tests/Economicon.DevTools.Tests/ScrubberFrameAllocationTests.cs`, over 40 warm and 200 measured frames - the
playback held on a tick, and a jump whose tick moves on every frame. Both go red when the panel's state line
is made to build one string (checked by making `ReplayScrubber.WriteTheState` copy the recording's name into
a string: 0 becomes non-zero in both). The whole chain is measured too, over a real recording held on a tick
(`AFrameOverARecordingHeldOnATick_AfterItIsWarm_AllocatesNothing`): the program reading where its playback
stands, the panel, the three other tools, the serve of the tree and the host's own frame, all at 0 bytes. A
frame while a jump of a *real* recording runs is not measured: how far such a jump gets in 240 frames is the
PC's business, and a test that needed the jump to outlast them would pass or fail by how busy the machine was.

**What I looked at**, not only the tests:

- the two declarations, off `econ call --json`, which is where an agent reads them:
  `"name":"world:set-tunable" ... "changesTheWorld":true` and `"name":"world:submit-command" ...
  "changesTheWorld":true`, with every other method of the control API `false`;
- the panel's own widget, read off the tree through the control API while a real recording was scrubbed:
  `A recording is being played back, and a playback plays the commands the recording logged and nothing
  else.`

Notes for review this task added, with their reason:
- `src/Economicon.Core/PublicAPI.Unshipped.txt : changed` - `ConsoleEntry.ChangesTheWorld`, with a default of
  false, so every registration that exists is unchanged and a mod's own command compiles as it did.
- `src/Economicon.Session/PublicAPI.Unshipped.txt : changed` - the console's optional second argument, why the
  run it is over takes no command. A console built without it behaves exactly as before.
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt : changed` - `ScrubbedPlayback.TakesNoCommand`, which a
  game's program publishes beside the tick. Required, as the record's other members are, so a program that
  scrubs says what its playback refuses rather than leaving the panel to guess; only this repo's own test
  composes one.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed` - `ReplayScrub.TakesNoCommand`, the sentence
  all three layers say.
- `tests/Economicon.Persistence.Tests/Economicon.Persistence.Tests.csproj : changed` - compiles the tools
  tests' own tunables stand-in in, beside the four files of theirs it already compiles, so the test that
  drives the panel over a real recording submits a change through the same stand-in the panel tests use
  instead of a copy of it.

Follow-ups noticed, not tasks of this goal:
- **A moment report asked for after a jump** should carry the jumped-to tick in its manifest and its save
  (`SimulationDriver.AnswerStateCopy` labels its copy with `BoundaryItStandsAt`, merged from main on
  2026-12-26). T6 did not take it: nothing of this task reaches the moments, and the sample's own program,
  which is what asks for a report, is T7's. T7 should add that test.
- **The tunables panel is still listed from a game's own program** (noted in T5), so a program scrubbing lists
  the tunables of whatever world it reads while refusing every set of them. Worth a look when a game's program
  drives both.

## 2026-12-26 - T7: the sample's own program records a run, scrubs it and reports it as JSON

The sample's program now takes `--scrub <run folder>` (only alongside `--mod-development`). A run given one
records a run of its own world into that folder, plays the recording back as the simulation its host drives,
and reports what the scrubber is doing in its JSON report. That is the first time a *game's* program, rather
than an engine test harness, composes the scrubber end to end.

What changed:
- `samples/SampleScene.Run/TheRecordingTheSampleScrubs.cs` (new): records 32 ticks of the sample's own world
  into the run folder's `replay.erpl` and `commands.ecmd`, checkpointing a state hash every tick and
  submitting the scene's recolour at tick 16 so a jump has something to carry; then owns the `ReplayScrub`,
  hands the host a `SessionPort` whose submit refuses with `ReplayScrub.TakesNoCommand`, and answers the
  development tools' Open and Jump. Every refusal of a path it cannot read or write names the path, and a
  write refusal also prints the usage.
- `samples/SampleScene.Run/ScrubbedRecording.cs` (new): the record the report writes, and
  `SampleSceneReport.WriteTheScrubbing` writes it as a `"scrubbing"` object (the recording it opened, the tick
  it stands at, the tick it is going to, whether a jump is running, any stop and any refusal), or JSON null for
  a run that scrubs nothing.
- `SampleSceneRun.cs`: `TheWorldOfTheScene`, `TheModulesOfItsWorld`, `TheModuleNamed`,
  `TheCommandTypesOfItsWorld` and `TheSessionOver` were extracted out of `Start` so the recording, the
  playback and a normal run all build the same world the same way; `ThePlaybackOf` starts the scrub under the
  host and makes the capture clock follow the playback's next tick.
- `DevelopmentToolsOverTheScene.cs`: passes `scrubbing:` to `ToolsScreen`, so the panel in a sample run is the
  same panel T4 built, driven by the program's own recording.
- `SampleSceneArguments.cs`: the option, its place in the usage, and four refusals - `--scrub` without
  `--mod-development`, and with `--press`, `--report-a-moment` or `--crash` (each of those three drives the
  world a playback has no world to drive).

Evidence:
- Fast check: `GREEN in 267.7s` (build 201.9s, fast tests 55.0s, guard scan 10.6s). The four PublicAPI notes
  it lists are T6's, listed above; **T7 changed no public API file** - everything it added is `internal` to the
  sample, which is a program and not an engine assembly.
- `tests/SampleScene.Run.Tests` 96 passed, 835 ms. `TheRecordingTheSampleScrubsTests` records into a temp
  folder with the real packs and asserts both files exist and the recording's last tick is 31; jumps forward
  to 31 and back to 2 and gets the recording's own checkpoint hash for each, different from the other;
  reports after a jump; refuses a folder with no recording naming the path; refuses an unwritable path naming
  the path and the usage. `SampleSceneArgumentsTests` covers the option and its four refusals.
- `tests/SampleScene.Control.Tests --filter ScrubbedRecordingOfTheSampleTests` 4 passed, 20 s (slow tier):
  open by widget id, jump forward and jump back each compared against the recording's checkpoint through the
  engine's own `world:state-hash`; the `scrubbing` block of the report after a jump; a capture of a scrubbing
  run drawing the tools at `steadyFrameBytes == 0`; and a non-scrubbing capture reporting `scrubbing: null`.
  The whole project: 31 passed, 1 m 38 s. `SampleScene.Run.WithTheModeOff.Tests` and
  `SampleScene.Run.WithoutTheTools.Tests` (release, no tools composed) 4 passed each.
- Looked at it, not only at the tests: a real run of the program with
  `--capture tmp/t7-look/frame.png --seed 1 --tick 12 --size 640x360 --mod-development --open-the-tools`
  and `--scrub tmp/t7-look/run` wrote both recording files (1,143 and 125 bytes) and reported
  `"scrubbing":{"recording":"tmp/t7-look/run","tick":12,"lastTick":31,"goingTo":-1,"jumping":false,"stopped":null,"stoppedAt":-1,"refusal":null}`
  with `"toolsQuadsDrawn":6,"toolsGlyphsDrawn":112,"steadyFrames":4,"steadyFrameBytes":0`. The control checks
  read the panel off `ui:tree` and drove it with `ui:click` and `ui:type`.
- The game repo (acceptance 4): `pwsh scripts/check.ps1 -Full` in `tradegame-game`, no file of that repo
  changed (`git status --short` empty afterwards), and its built asset list confirms which engine it resolved.
  Against `main` (the clean sibling checkout): **GREEN in 22.2s** (build 15.1s, tests 6.9s). Against this
  branch (`EngineRoot` pointed at this worktree): **GREEN in 12.3s** (build 7.2s, tests 5.0s). Both runs were
  incremental, so the difference is build caching and not this goal; what matters is that the game builds and
  passes unchanged against the branch.

Decisions:
- A scrubbing run draws no scene of its own. Recorded as assumption **A8** (flagged `Owner review:`): a view
  reader never takes a tick behind the one it took, and a backward jump rebuilds the world from tick 0, so
  subscribing the scene view to a playback kills the host on the first jump back. The fix is an engine-side
  rebindable view reader, which is not this goal.
- Chose a run folder path, not a file path, as what the panel's Open takes: the program reads the recording
  under that folder's own name, so a refusal names a real path and any `econ run` folder of the sample's
  content opens. Cheap to widen to a file path later.
- The recording session carries the world's own `CommandPayloadByteLimit` (`TheSessionOver` takes it), as
  `PlayedWorld` and `OnePlayerSession` do; without it the recording refused its own 48-byte recolour against a
  1,024-byte session.
- `--scrub` excludes `--press`, `--report-a-moment` and `--crash` rather than silently ignoring them: each
  asks the run to drive or fail a world a playback does not own, and a refusal that names the conflict is
  cheaper to read than a run that quietly does half of what was asked.

Notes for review this task added: none. The four PublicAPI notes and the Persistence test-project note the
check still lists are T6's, with their reasons in that entry.

Follow-ups noticed, not tasks of this goal:
- **A moment report after a jump** (carried from T6, which asked T7 to take it) was not taken: a scrubbing run
  refuses `--report-a-moment`, because the moments' own report needs the `PlaySession` of a world it drives
  and a playback has none. Giving the moments a playback to report on is engine work of its own size, and no
  *Done when* item of this goal needs it.
- **The panel does not name a recording the program opened for it.** The program's own recording is open and
  every panel reads it, but the panel's name field stays empty until someone types into it. Cosmetic.
- **The tunables panel over a playback** still reports `"this run has not built its world yet."` on a
  scrubbing run (the T5 follow-up): the sample lists its tunables from the world its program built, and a
  scrubbing run builds none.

## 2026-12-26 - Adversary round 1

**Verdict: FIX FIRST.** Reviewed `goal/m5-replay-scrubber` at 4c0fc7aa as one change. Its own fast check in its
own worktree: GREEN in 384.5s, the four PublicAPI notes only. It ran mutations against the goal's own tests
(cancellation check, `BoundaryItStandsAt`, the console's `ChangesTheWorld`, `ToolsView.Set`'s refusal) and each
mutation turned a test red, so those four mechanisms are really covered; it also drove the real program over
the control API and confirmed `steadyFrameBytes == 0` on a scrubbing run, a mod patching the scrubber layout
validating, and that no process file or protected path is touched.

Two blocking findings, both taken as tasks:

- **F1 (bug, `ReplayScrub.JumpTo` / `ScrubUntilStopped`).** A jump to a tick past the recording's last tick
  faults the scrub's own thread with `ArgumentOutOfRangeException` from the reader, and the `Failure` it
  latches is never cleared by a later order, a rebuild or another `Open`: a valid jump afterwards lands
  correctly and `WaitUntilItStands` still rethrows the old exception for ever. Nothing publishes `Failure` at
  all - the panel does not read it and the sample's `"scrubbing"` JSON has no field for it - so a scrub that
  faulted reports `"stopped":null,"refusal":null` while standing stuck. The only guard against a too-large
  tick lives in presentation (`ReplayScrubber.JumpTo`), which a game driving the public `ReplayScrub` from its
  own interface or CLI never goes through. Probe tests given with the finding fail on the branch (the second
  one prints `after a good jump: tick=2 hash=EB78D8B1F1B648F4` beside the stale failure). This is T9.
  Its risk 1 belongs with it: `OpenTheRecording` restores `_recording` only for
  `ReplayRecordedElsewhereException`, so any other failure of the build leaves `_recording` on the new
  recording while `_run` still holds the old one, and `PublishTheTrail` would then read the wrong checkpoint
  list.
- **F2 (visibility, the scrubber panel's tick field).** The panel keeps the text it refused, by design, and
  nothing an agent can call empties a field: `ui:type` appends at the caret, `economicon.ui:cancel` does
  nothing to a field, `ui:focus` is not served and no `EditAction` is served over the control API. So one
  refused tick - the panel's own answer to a tick past the end, or any typo - makes the scrubber unjumpable
  for the rest of the run without a keyboard, against `.claude/rules/visibility.md` and this goal's own
  *Done when* "driven by widget ID in a test without graphics". The adversary showed it live: successive
  types left `32-199999999999999999999abc0` in the field with no way back. This is T10.

Findings recorded and not taken as tasks (follow-ups; none of them is reached by a *Done when* item):
- `ReplayScrub.Playing.Carry` rebuilds when `tick < _run.World.Tick`, and standing at tick T means
  `World.Tick == T + 1`, so asking again for the tick it already stands at re-simulates the whole recording.
  `tick + 1 < _run.World.Tick` would make a repeat jump free. The result is correct either way.
- `TheRecordingTheSampleScrubs.OpenTheRecordingNamed` reads the replay file on the tools' thread: 32 ticks in
  the sample, a visible hitch for a long recording. The sample's own choice, not the engine's.
- The sample keeps every playback's `MetricSampler` for the life of the run (A2's consequence), so each
  backward jump holds eight more series until the run ends.
- `ReplayScrub.Dispose` joins a thread that may be inside `Rebuild`, so shutdown waits for a world build.
- A state query answered mid-jump carries a tick the playback has since left - A4's documented trade-off,
  extended from the hash to the inspector's page. Nothing on screen shows it once the jump lands.

Owner-text slips fixed in this session, without another review: the headings of A1 to A4 in questions.md said
"host services", "one gate of its own", "the save and replay code" and "state hash"; they now say in plain
words what was chosen. The technical fields under them are unchanged.

The adversary also notes that goal.md's *How the owner will check it* says "drag to the middle" while A5
chose a typed tick: the summary must say that plainly when this goal is finished.

## 2026-12-26 - The full gate at finish: RED, and T11

The goal changed what the graphics card draws (the scrubber panel and the sample's captures of it), so the
full gate ran locally at finish as the workflow doc asks. The fast gate is green (`GREEN in 6.0s`, nothing
changed since the last green run, the four PublicAPI notes only). **`check.ps1 -Full` is RED in 837.0s**
(build 87.7s, tests 738.9s, guard scan 10.4s), with three failures:

- `ReplayScrubUnderAHostTests.StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks`:
  0 of the 3 mid-jump answers it requires.
- `ReplayScrubTests.JumpTo_WhileAJumpRuns_CancelsItAndStandsAtTheNewerTickWithTheRecordingsHashThere`: the
  first jump had reached tick 400, not the 600-to-1,198 window it asserts.
- `Economicon.UI.Rendering.Tests.Draw_TheCommittedPacksWithAndWithoutTheDataMod_WritesAPictureOfEachAndTheyDiffer`:
  `IOException`, `work/m5-themes-text/pictures/themes-with-the-mod.png` "used by another process".

Both scrub failures reproduce in a Release run of their own, on a machine with nothing else of mine on it:
`dotnet test tests/Economicon.Persistence.Tests -c Release --filter "...StateHashesAskedForWhileAJumpRuns|...JumpTo_WhileAJumpRuns_CancelsIt"`
→ 2 failed, 675 ms. They are not contention: in Release a 1,000-tick jump of the `core-load` recording
finishes before the test can look at it, so the window both tests observe does not exist in the build CI runs.
The fast check builds Debug, which is why they have passed all goal long. Taken as **T11**; the first run of
the gate (RED in 1,225.3s) had run beside the adversary and is not the evidence.

The picture write is not this goal's: `dotnet test tests/Economicon.UI.Rendering.Tests -c Release --filter
"...Draw_TheCommittedPacksWithAndWithoutTheDataMod"` → 1 passed, 441 ms. It is a parallel-write flake of
another goal's picture folder, recorded here so the next full run can tell a repeat from a one-off.

## 2026-12-26 - T9: a jump past the end of a recording, and a scrub that faulted

The adversary's F1 and its risk 1, in four parts.

**A tick past the recording is answered, not thrown.** `ReplayScrub.PlayUpTo` plays to `run.Ticks - 1` and
answers with a new stop (`ReplayScrubStop.PastTheEnd`), which names the tick asked for and the last one the
recording holds; the playback stands at that last tick. `JumpTo` does not bound the tick itself, because the
recording may still be being opened when a jump is ordered and `LastTick` is only published once its world is
built - a bound there would refuse a legitimate jump ordered in the same frame as the open. The stop sets none
of `Difference`, `Refusal` or `Reload`, and its remarks now say that a stop with none of them set is this one.

**A failure no longer latches.** The scrub's thread clears `Failure` as it takes up each order
(`ScrubUntilStopped`), so a jump that lands afterwards is not handed the failure of a jump that is long over.

**What a scrub faulted with is visible.** `ReplayScrub.WhyItFailed` publishes the failure's sentence, made on
the thread that failed: `ScrubbedPlayback.Failure` and the sample's `ScrubbedRecording.Failure` carry it, the
panel shows it on a line of its own (`economicon.devtools:scrub-failure`) as it shows a stop, and the run's
report writes it as `"failure"`. The sentence is published rather than read off `Failure.Message` per frame
because an argument exception builds its message afresh on every read, which the panel's zero-allocation frame
cannot pay (.claude/rules/performance.md).

**The recording comes back on any failed build.** `OpenTheRecording` restores `_recording` in its `finally`
unless the build succeeded, not only for `ReplayRecordedElsewhereException`, so the hash trail is never
published from a recording whose world was never built.

Evidence: `check.ps1` GREEN in 113.2s (build 4.6s, fast tests 103.0s, guard scan 5.6s; the four PublicAPI
notes only). All four engine tests were red first, each with the fault it was written for:
`JumpTo_ATickTheRecordingDoesNotHold_StandsAtItsLastTickAndSaysTheRecordingEndsThere` and
`JumpTo_AfterATickTheRecordingDoesNotHold_LandsWithTheRecordingsHashThere` failed with
`ArgumentOutOfRangeException: tick ('1200') must be less than '1200'` from the reader;
`WaitUntilItStands_AfterAnOrderCarriedOverAFailedOne_DoesNotRethrowTheOlderFailure` rethrew the old failure;
`JumpTo_AfterARecordingWhoseWorldCouldNotBeBuilt_GoesOnInTheRecordingItHad` read the wrong recording's
checkpoint list. `WhyItFailed_AfterABuildThatFailed_IsTheSentenceOfWhatItThrew`,
`ScrubberPanelTests.TheScrubber_WhenAJumpFailedOnThePlaybacksOwnThread_ShowsWhatItFailedWith` (+ the one
that clears it) and `SampleSceneReportTests.ToJson_OfAScrubbingRunWhoseJumpFailed_NamesWhatItFailedWith`
(+ the null case) cover the visibility. A mutation that skips the panel's `ShowTheFailure` turns the panel
test red; `tests/Economicon.Persistence.Tests` is 428 passed.

Looked at it, not only at the tests: the real sample program, started with `--scrub` on a run folder of its
own and driven by widget ID over the control API with no window (`ui:type`, `ui:click`, `ui:tree`,
`host:stop`). `economicon.devtools:scrub-failure` is in the tree, shown, laid out under the stop line at
y=246 inside the panel; a typed tick of 99999 was answered by the panel with "This recording holds ticks 0 to
31, so it has no tick 99999" with the stop and failure lines empty; and the run's report ends
`"refusal":null,"failure":null`, which is the key an agent now reads instead of nothing.

Notes for review this session added: none beyond the two PublicAPI lines - `ReplayScrub.WhyItFailed` and
`ScrubbedPlayback.Failure`, both the new fact this task publishes.

Decisions, all routine: a stop over a refusal in `JumpTo` (above, the recording may not be open yet); a line
of the panel's own for the failure over folding it into the stop line (a failure and a stop are different
facts and a stop is cleared by a click while a failure is cleared by the playback); the binding declared in
`packs/economicon.devtools/defs/tools.json` as every other bound value of the tools' view is, which
`econ content validate` checks.

Follow-up noticed: the panel keeps the tick it refused in its field and nothing an agent can call empties it,
which is F2 and T10 - the run above left `99999` standing there.

## 2026-12-26 - T10: a tick the scrubber refused, corrected without a keyboard

The adversary's F2. A field reached by widget ID could only be typed into - `ui:type` puts text in at the
caret, `economicon.ui:cancel` does nothing to a field and no editing action was served - so one refused tick
left the scrubber unjumpable for the rest of a run unless somebody reached for the keyboard.

**What was added: `ui:edit`.** One more control method beside `ui:navigate`, taking an editing action by its
own ID (`economicon.ui:select-all`, `delete-back`, `copy`, `paste`, ...) and firing it at whatever holds the
keyboard, answering the action, the widget that answered it or null, and the frame. Select all and then
delete-back empty any field on any screen the engine serves; `ui:focus` gives the field the keyboard first,
because a click on the button beside it takes the keyboard away. Nothing of the interface changed: the actions
are the closed set `EditAction` that packs already bind to keys, and `WidgetTree.Edit` is the path a key event
already takes, so what an agent fires is exactly what a player's key fires. `ScreenControl.Navigating` and
the new `Editing` are now one `Firing` helper, since the two are asked for and answered in the same shape.

The panel was left as it is: a tick it refused still stands in its field, beside the sentence that says what
was wrong with it, until the next recording or the next jump. That is now a readable state rather than a dead
end.

### Decision: how a screen driven without a keyboard takes text back out of a field (T10, 2026-12-26)
**Options:** (a) Empty the scrubber's own two fields on a refusal as well as on a jump the panel took
(`ToolsScreen.EmptyWhatTheScrubberTook` already has the mechanism): five lines, but it mends only the
scrubber - the inspector's query, the plot series, the two tunable fields and the console's entry stay
append-only - and it still leaves a field an agent mistyped and has not yet clicked with no way back.
(b) A replacing mode on `ui:type`: `EditableText.Insert` returns early on empty text, so clearing a field
would need a new step on `WidgetType` overridden by `TextFieldType`, which is new text behaviour on every
widget kind. (c) Serve the engine's own editing actions as `ui:edit`.
**Sources:** the code opened this session - `src/Economicon.UI/EditAction.cs` and `EditActions.cs` (the closed
set and its `pack:name` IDs, already read from pack bindings), `WidgetTree.Edit` in `WidgetTree.Text.cs`
(the path a key event takes, already public), `TextFieldType.Edit` (select all, Backspace, the clipboard),
`EditableText.Insert` (the early return on empty text that rules (b) out), and `ScreenControl.Navigating`,
which already serves `NavigationAction` the same way. Measured nothing: this is not a hot path, and a control
request is answered off the frame thread.
**Chosen:** (c). It adds no behaviour to the interface, closes the hole for every screen rather than for one
panel (.claude/rules/visibility.md: a screen is driven by widget ID), and is the shape a client already reads
from `ui:navigate`. Its clipboard is an `InMemoryClipboard` of the control API's own and not the PC's, so an
agent copying out of a driven screen does not take over the clipboard of the person gaming on this machine.

Evidence: `check.ps1` GREEN in 236.4s (build 61.1s, fast tests 168.3s over 22 of 40 projects, guard scan 6.9s;
the four PublicAPI notes only, all four from earlier tasks of this goal). The engine test
`ScrubbedRecordingInTheToolsTests.TheScrubber_TakenToAGoodTickAfterOneItRefused_IsCorrectedByWidgetIdAndLandsWithTheRecordingsHash`
was red first with `Sequence contains no matching element` - the control wiring served no such method - and
now types tick 6 into a 6-tick recording, reads the refusal, empties the field with `ui:focus` plus the two
editing actions, jumps to tick 4 and finds the recording's own checkpoint hash there, with the refusal still
up while the field is corrected and cleared by the jump. `ScreenControlTests` has four more over a real
windowed host (29 passed, 9s): select all then Backspace empties the field in the tree read after it, an
action nothing holds the keyboard for answers `"widget":null`, and a name that is not an ID and an ID the
engine has no action for are each refused with the list of actions there are. `CallCommandTests` has `ui:edit`
in the shipped listing with its `action` argument.

Looked at it, not only at the tests. `econ call --json` lists `ui:edit` beside the other seven UI methods,
with the fourteen action IDs in its description and the line "Select all and then delete-back empties a field,
which is the only way to take back what was typed into one" - which is what an agent reads before it drives a
screen. And the real sample program, over the control API with no window:
`ScrubbedRecordingOfTheSampleTests.TheScrubber_CorrectedAfterATickItRefused_IsJumpedByWidgetIdAloneToTheRecordingsOwnStateThere`
(slow tier, 1 passed, 14s) starts the program with `--scrub` on a run folder of its own, types tick 32 into a
32-tick recording, reads "This recording holds ticks 0 to 31, so it has no tick 32.", empties the field with
`ui:focus` and two `ui:edit` calls - the tick field reads empty in the tree and the refusal is still on show -
then jumps to tick 31 and `world:state-hash` there equals the recording's own checkpoint hash.

Notes for review this session added: none. The four PublicAPI lines listed are from T7 and T9; no public
engine API changed here, because `WidgetTree.Edit` and `EditActions` were already public.

One comment was wrong and is fixed: `ToolsScreen.EmptyWhatTheScrubberTook` said "nothing a developer or an
agent can ask for empties one", which this task is the end of.

Follow-up noticed: the other four fields of the tools (the inspector's query, the plot series and the two
tunable fields) keep what was typed into them after the tools have used it, so the same two `ui:edit` calls
are now what clears them; nothing in the repo reaches a case where that is wrong, so it is not a task.

## 2026-12-26 - T11: the two mid-jump checks hold in Release, where a jump outran them

Both failed in Release and passed in the Debug build the fast check uses. The cause was not the checks. The
gate the world is touched under (`ReplayScrub.PlayedOneTick`) is released and taken again on every tick of a
jump, and a monitor lets the thread that has just released a lock take it again ahead of a thread blocked on
it, so the scrub's own thread won it over and over. Measured in Release, with the test printing what it
waited: a `JumpTo` from another thread stood **30.11 ms** behind a jump of a 1,200-tick `core-load` recording
while the playback ran from tick 632 to 1,199, and the host's five state hashes came back once in a thousand
ticks instead of between two of them. `JumpTo` is what the scrubber panel calls on the frame thread, so that
is four frames of a 144 fps game lost to a lock (.claude/rules/performance.md; goal.md, *Done when*: "the
frame goes on"). It also made false what A3 states - that a caller waits at most one tick of the playback.

**The gate is handed over.** A thread that is not the scrub's own counts itself in before it takes the gate
(`AtTheGate`) and out as the first thing it does inside (`ThroughTheGate`), so while it is blocked the count
stands at one. Between two ticks of a jump the scrub's thread waits for that count to clear
(`TheGateIsHandedOver`) instead of taking the gate again at once. Seven entry points count themselves in:
`JumpTo`, `Order`, `WaitUntilItStands`, `Dispose`, `TryPlayTheNextTick`, `StateHashNow` and `WriteTheState` -
every one of them is a caller's thread or the host's simulation thread, and none of the scrub's own thread's
own takes (`TheNextOrder`, `Opened`, `Carried`, `Rebuild`, `PlayedOneTick`) counts. With nobody waiting the
whole mechanism is one volatile read per tick, and the counter is two interlocked operations on a path that
is not the frame's. Nothing of the scrub's surface changed, so there is no new public API.

**Neither check was loosened.** The count of mid-jump answers (3 of 5) and the window the cancelled jump must
have reached (600 to 1,198) stand exactly as they were. One line of the second check changed: the furthest
tick it watches for now starts at the tick the abandoned jump was standing at when the newer order was given,
read where it is known rather than looked for again afterwards. That was needed because the fix made the
newer order so prompt that the playback can already be standing at the tick asked for second before the
watching loop looks at all - seen once as a failure reading 400 instead of a tick over 600. It cannot weaken
the check: the upper bound, which is the half with teeth, is still read from the same loop.

Evidence: `check.ps1 -Full` **GREEN in 1,104.6s** (build 34.5s, all tests 1,055.7s, guard scan 14.4s) on this
PC, an AMD Ryzen 9 9950X3D with 31 GB, with other agents working on it. The run before it was RED in 1,112.8s
on one test of another area, `Plots_ReadingTheSamePageOverARunThatHasNotTicked_HoldNoTickTwice`, whose
30-second wait for one tick of a plain world on a test clock ran out; it passes alone in Release in 2s and
has nothing to do with a playback (`WorldUnderTheTools` advances a world of its own and never touches the
scrub), so it is noted here rather than fixed, as the task says of such a failure. The picture write that
failed in the 2026-12-26 run before this task, `Draw_TheCommittedPacksWithAndWithoutTheDataMod`, passed in
both full runs today.

Each check still catches the fault it was written for, by a mutation reverted afterwards:
- the handoff loop made never to wait: `JumpTo_WhileAJumpRuns_CancelsItAndStandsAtTheNewerTickWithTheRecordingsHashThere`
  red at 1,199 again, and `StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks` red in two
  of four Release runs, its answers hundreds of ticks apart (582; 1,000; 451 to 557; 592 to 900);
- `StateHashNow` made to wait for the jump (`WaitUntilItStands` first): the first red with 0 answered mid-jump;
- `PlayUpTo`'s cancellation check made always true (`>= order`): the second red at 1,199.
With the fix in and nothing mutated, eight Release runs of the first answered five of five mid-jump, within
six ticks of one another (120, 123, 124, 125, 126 on the last), and six Release runs of the pair were green.

Looked at it, not only at the tests. A jump of 1,000 ticks of the `core-load` recording under a real game
host in Release: the jump took **88.9 ms**, over which the frame ran **842 different progress readings** and
its longest single frame was **2.04 ms** - inside the 6.9 ms a 144 fps frame has, with the host's state hash
answered five times in the middle of it. And the sample's own program driven over the control API with no
window (`TheScrubber_TakenForwardAndBackByWidgetId_LeavesTheHostHoldingTheRecordingsOwnStateThere`, 3s):
the panel opens the recording, jumps forward and back by widget ID, and the host's hash at each tick is the
recording's own there.

Notes for review this session added: none. The four PublicAPI lines are from T7 and T9; nothing public
changed here.

Decision recorded as an assumption for the owner, `questions.md` A10: the gate is handed over rather than the
checks made bigger or the host's reads turned into orders of their own.

Follow-up noticed: a caller that asks the playback for state over and over can now hold a jump off between
its ticks, bounded by how often it asks - a frame asks once, and nothing in the repo asks oftener. If a tool
ever polls a playback in a tight loop, the handoff would need a bound.

## 2026-12-26 - Adversary round 2

**Verdict: SHIP.** Round 2 confirmed round 1's two findings and T11 only, as the skill asks of a second round;
it swept nothing new. Reviewed `ad1deffd` against the `4c0fc7aa` round 1 saw. Its own fast check in its own
worktree: GREEN in 253.9s (build 106.9s, fast tests 141.7s over 38 of 40 projects, guard scan 5.3s), the four
PublicAPI notes only. Release and slow runs of what the fixes touch all green: the persistence slow tier
(22 passed, 31s), `SampleScene.Control.Tests` (32 passed, 25s), `ScreenControlTests` over a real windowed host
(29 passed, 18s). No process file or protected path is touched in the whole goal diff.

**No findings.** Each fix is confirmed by a test that goes red in Release when that fix alone is reverted and
green again when it is restored:

- F1, a tick past the recording answered rather than thrown: `JumpTo_ATickTheRecordingDoesNotHold_...` and
  `JumpTo_AfterATickTheRecordingDoesNotHold_...`; reverting `PlayUpTo`'s bound brings back the original
  `ArgumentOutOfRangeException : tick ('1200') must be less than '1200'`.
- F1, a failure that no longer latches: `WaitUntilItStands_AfterAnOrderCarriedOverAFailedOne_...`; dropping
  `TheFailure(failure: null)` rethrows over a playback standing correctly.
- F1, the failure made visible in three places, each with its own guard: the engine's `WhyItFailed`, the
  panel's line (`ScrubberPanelTests.TheScrubber_WhenAJumpFailedOnThePlaybacksOwnThread_...`) and the run's
  JSON (`SampleSceneReportTests.ToJson_OfAScrubbingRunWhoseJumpFailed_...`, red with `KeyNotFoundException`
  when the key is dropped). The clear case stayed green under the panel's revert, so the two are independent.
- F1 risk 1, the recording restored on any failed build: `JumpTo_AfterARecordingWhoseWorldCouldNotBeBuilt_...`;
  the adversary also read `Rebuild` and confirms `_recording` and `_run` now come back together.
- F2, a refused tick corrected by widget ID alone: the engine test plus `ScreenControlTests.Edit_*` and the
  slow run against the real program. Two reverts: `ui:edit` as a no-op fails on the plumbing, and `ui:edit`
  always answering `EditAction.Copy` - a widget answers, only the emptying is lost - fails on the state
  (tick -1, hash 0, the panel still refusing tick 64), so the test proves the field was really emptied.
- T11's two mid-jump checks: neither weakened (`HashesThatMustComeBackMidJump = 3` of 5 and the 600-to-1,198
  window stand, the file untouched since 4c0fc7aa), and the one changed line only seeds `furthest` with a tick
  `WaitUntilItHasReached` has already asserted, leaving the upper bound read from the same loop. Reverting the
  handoff and each of the two faults the task names turns the right test red in Release.

Round 2's probes beyond the reverts: eight Release runs of both mid-jump tests under a saturated 16-core load,
three cold rebuild cycles and twelve warm pair runs, all green - so the handoff is not an idle-PC result.

One round 1 detail was already inaccurate at `4c0fc7aa` and is corrected here: `ui:focus` was served there
(`ScreenControl.cs:90`, listed in `ServedScreen.Methods`). Nothing turns on it - `ui:edit` was the real hole
and it is closed.

Follow-ups noticed in round 2, not tasks of this goal:
- A jump to a past-the-end tick that is itself cancelled by a newer order still writes its `PastTheEnd` stop on
  the way out of `PlayUpTo`, so for the length of the next jump `Stop.Reason` can name a tick the playback is
  not standing at. Self-correcting, and the panel refuses such a tick before `JumpTo` sees it.
- The mid-jump hash check's guard is statistical: under a reverted handoff it was red in two runs of three, so
  a regression of the handoff could slip one CI run before it shows.
- The cancellation check went red once with the fix in, in the first run after a rebuild, and stayed green
  through some forty further Release runs; its window is timing-based, so a rare red on CI is the window and
  not the engine. If it recurs the cure is a smaller first jump or a stamped order arrival, never a wider
  window.

## Orchestrator note (2026-12-26): two tests of the pull request run made exact

Run 51960531157 was red on two tests, neither of them a fault of the scrub. `FramesUntilACommandIsRefused` read the
count it waited to pass after the command was submitted, so a refusal that came first was waited for without end; it is
`FramesUntilItHasRefused(commands)` now, with the count the test's own.
`AJumpOfAThousandTicks_LeavesEveryFrameGoingOnWithTheProgressItHasMade` needed 20 progress readings in a jump whose
length is the machine's (7 on a hosted Windows machine). It is `AJump_LeavesEveryFrameGoingOnWithTheProgressItHasMade`:
`FramePacedTradeModule` holds every tick of the jump until a whole frame has been run inside it. Reading
`ReplayScrub.Tick` under the gate turns it red.

## 2026-12-26 - T8 Measured on the quiet PC by tool-speed-scenes

The scene, the machine, the command (`econ bench speed-scenes`) and every number are in
`work/tool-speed-scenes/summary.md` ("The seven open measurements") and that goal's progress.md, T9. Every limit this
task states held, and the first baseline is in `benchmarks/baselines.jsonl`.
