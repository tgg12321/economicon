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
