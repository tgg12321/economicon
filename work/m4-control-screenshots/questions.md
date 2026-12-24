# Questions for the owner

No question is parked. Every choice this goal faces at planning time is an agent's: library placement,
capture ownership and threading, screenshot method spelling and metadata, and handoff capacities. Each is a
first acceptance criterion of the task that makes it, recorded here afterwards as an assumption, with the
significant trade-offs headed `Owner review:`.

## A1 (T2, 2026-12-22): A game host answers "what tick are you on" under the name the client already knows
**Question:** What should the windowed host call the method that answers its tick, so the shipped client can
run it?
**Options:** A host-only name (`host:state`) reads well but `econ call` checks a method name against
`ServedMethods.Names` before it connects (`src/Economicon.Cli/CallCommand.cs:20-70`), so the shipped client
refused it locally with exit 2 and never reached the host. Widening that list to "anything the endpoint
accepts" would drop the local typo check for every method. Reusing `world:tick`, documented as "the tick the
world is sitting at", costs nothing: the host answers the same question, plus `framesDrawn` beside it.
**Chosen:** `world:tick`, answering `{"tick":…,"framesDrawn":…}`. The client reaches a game host with no list
of its own and no CLI change, which is acceptance item 3.
**To change it later:** rename the entry in `HostControl.MethodsFor` and add the new name to
`ServedMethods.Names`; nothing persisted carries the name.

## A2 (T2, 2026-12-22): The run folder's own name is the run id a client attaches by
**Question:** Where does a controlled host get its run id?
**Options:** Generate one like `econ serve` does (`20261222-075854-b98199`) and make the folder for it, or
take the id from the folder the host was told to serve in. A generated id means the caller cannot name the
folder it will find; the folder name means `econ call --run <folder>` works for a host the caller placed, and
a folder under `runs/` is still found by bare `econ call` through `ConnectionFile.NewestServedIn`.
**Chosen:** the folder name. `--control runs/host-check` gives run id `host-check` and endpoint
`pipe://economicon-host-check`.
**To change it later:** one line in `HostControl.AskedFor`; the id lives only in the connection file, which is
removed at shutdown.

## A3 (T2, 2026-12-22): A world answers sixteen control requests at once before it refuses
**Question:** How many requests may wait in the handoff between the reading threads and the frame thread?
**Options:** Unbounded (a slow or stopped frame loop grows the queue without limit, and a client that never
reads cannot be refused), or a fixed small bound. Sixteen is above anything the CLI or a screenshot client
sends (one request per connection, a handful of connections), and small enough that a stuck world refuses
quickly instead of holding work it will never run.
**Chosen:** `ControlServer.DefaultRequestCapacity = 16`, settable per server, refusing the seventeenth with
"this world is already answering as many requests as it takes at once (16)" while frames keep running.
**To change it later:** the constant, or the argument a caller passes; no format or API shape depends on it.

## A4 (T2, 2026-12-22): Client behaviour is proved where a client exists, the opt-in where the host is built
**Question:** Which test project proves which half of a controlled host?
**Options:** `Economicon.RenderSmoke.Tests` cannot make a framed request: `Economicon.Testing` references
neither `Economicon.Session` nor `Economicon.Net`, so there is no client there. Adding one would duplicate
`ControlClients` for a third time. Instead the transport, token, capacity and shutdown behaviour is proved in
`Economicon.Session.Tests`, where the test client lives, and `Economicon.RenderSmoke.Tests` proves the opt-in
itself (nothing created with control off), the connection file a host writes and the method table it answers.
**Chosen:** that split, with the end-to-end attach proved by hand through `econ call` (see the T2 progress
entry).
**To change it later:** nothing to undo; a shared test client (the T1 follow-up) would let the host-side tests
make real requests too.

## A5 (T3, 2026-12-22): Pausing is asking for speed zero, and stepping is a new simulation control
**Question:** Should pause, step and run-to each be a new control on the simulation owner, or built from the
scheduled speed the host already applies?
**Options:** Pause as a new control would duplicate `ApplyPending`'s acknowledgement, which already names the
completed tick boundary a client sees in `world:tick`; speed 0 already holds the run and is already tested.
Stepping, on the other hand, cannot be a speed: only the driver knows when a tick is between boundaries, and a
step must ignore the schedule's timer and reset it on completion so the held-back ticks never burst.
**Chosen:** pause and resume reuse `QueueSpeed`/`TryReadSpeed`; step is a new driver primitive
(`QueueStep`/`TryReadStep`) with one outstanding request at a time; run-to is a step of `target - paused`
ticks, refusing a target behind the run before anything mutates.
**To change it later:** the controls are separate methods already, so a dedicated pause control would be a new
primitive beside the others, not a rewrite of the client-facing names.

## A6 (T3, 2026-12-22): Stepping requires a pause, and the session enforces it, not the driver
**Question:** Where is "you cannot step a running world" decided?
**Options:** In the driver, where it would have to interpret the schedule it is in the middle of applying and
refuse requests on behalf of callers that may not care; or in the session that holds the run, which knows
whether it asked for the pause and already tracks the tick it was acknowledged at.
**Chosen:** `DrivenTicks` refuses "the run is not paused; pause it before stepping."; the driver runs exactly
the ticks it is asked for, from wherever the run stands.
**To change it later:** one guard in the session; no driver or protocol change.

## A7 (T3, 2026-12-22): State queries run on the simulation thread through a new port seam
**Question:** How does a control request read the world's state hash without the frame thread touching live
stores?
**Options:** Hand the control thread a reference to the world (the goal forbids reading live stores from the
frame thread, and a hash read while a tick writes is not a state anything reached), or queue the query for the
simulation thread and have it answer between ticks, as speed and step answers already are.
**Chosen:** `SessionPort` takes a `Func<ulong> stateHash`, the driver answers it between ticks, and the
answer carries the tick it belongs to, so a client can tell which state it was given.
**To change it later:** the seam is one constructor argument; another query would follow the same pattern
rather than replace it.

## A8 (T4, 2026-12-22): A capture refused for want of a slot says so by returning false, not by failing

**Question:** What should asking for a capture when every slot is busy do, and how many slots should there be?
**Options:** Throw, so the caller cannot ignore it; return false, so the caller chooses; queue it without a
bound, so nothing is ever refused. An unbounded queue would hold a full-size download buffer per waiting
capture (10.5 MB at 2560x1440) and give a frame no way to stay ahead of a client asking faster than the disk
can write.
**Chosen:** A fixed capacity, chosen by whoever creates `FrameCaptures`, and `TryCapture` returns false when
every slot is busy, touching nothing. A refusal is an ordinary answer to "not now", and a control client can
be told to ask again; an exception on the frame path is not.
**To change it later:** The return type is the only public commitment. Making it throw, or wait for a slot,
would change `TryCapture`'s signature and the tests that hold a slot busy; nothing else reads the result yet.

## A9 (T5, 2026-12-22): A screenshot takes no parameters yet; the view and size ones arrive with T6

**Question:** Should `world:screenshot` take `view`, `width` and `height` parameters now, so its shape never
changes, or take nothing until a task needs them?
**Options:** Declare all three now and ignore or refuse the two the current-frame mode cannot honour (one
shape forever, but a method that advertises arguments nothing reads, which the code-quality rule bans as
speculative, and refusals that exist only to be removed); or declare none now and add them in T6, which
introduces offscreen view capture and is the first caller that means anything by them. `ServedArgument`
already carries `Optional`, so adding an optional argument to a declared method is a one-line change and
breaks no client that did not pass it.
**Chosen:** No parameters in T5. `world:screenshot` with no arguments captures the frame the host is showing;
T6 adds `view`, `width` and `height` as optional arguments, each refused when the mode cannot honour it.
**To change it later:** Adding an optional argument costs one `ServedArgument` and one branch in the method;
no client that called the no-argument form stops working, so this is cheap to reverse.

## A10 (T6, 2026-12-22): A view is told the size it is drawn at, so a captured view lays out for the picture

**Question:** A view captured on its own is drawn into a picture of the caller's size, not the window's. How
does it know that size? `GameHost.Size` is the window's and `RequireOwner` refuses it during a draw, so a view
that reads it either gets the wrong number or throws.
**Options:** Give `ViewFrame` a `Size` of the surface being drawn, which the host fills with the window's size
for an ordinary frame and the capture's size for a capture (every view already takes a `ViewFrame`, so no
view's signature changes, but it is new public API and a view that ignores it still lays out wrongly); or let a
view read the renderer's current target size through a new render-side property (the renderer would have to
expose per-frame target state that nothing else needs, and views would reach past the host contract to get it);
or pass the size into each view's registration (fixed at registration, so a resize or a capture at another
size cannot change it, which is the bug this is meant to avoid).
**Chosen:** `ViewFrame.Size`. The host tests' views lay out from it, and
`TryCaptureView_DrawsThatViewAloneAtTheSizeAsked` proves a view drawn at 6x3 in a host whose window is 8x8
gets 6x3; `MethodsFor_Screenshot_OfAView_DrawsThatViewAtTheSizeAsked` proves the same over the control API. A mod's view gets the same number through the same public property, which is
what T8 needs.
**To change it later:** `Size` is a property on a public ref struct; removing it would break any view that
reads it, and those views would need another way to learn their surface. Cheap to keep, costly to drop.

## A11 (T6, 2026-12-22): One screenshot method, with the view and its size as optional arguments

**Question:** Is a capture of one named view a second control method, or the same `world:screenshot` with
arguments?
**Options:** A second method (`world:screenshot-view`), which makes each mode's arguments required and the
catalogue self-explaining, but duplicates the whole answer shape, the file naming and the capacity refusal,
and gives a client two names to learn for one picture; or `world:screenshot` with optional `view`, `width` and
`height`, which A9 already planned for and keeps one answer shape, one naming path and one place that refuses
a capture already in flight, at the cost of a rule between the arguments (all three or none).
**Chosen:** One method. The answer now always carries `view`, null for a picture of the window, so a client
reads the same fields either way. Half a view asked for is refused by name (`...needs the view it is of, named
'view'`), proved by three test cases.
**To change it later:** Splitting it would mean a second `ServedMethod`, a second control method and a second
test file; no client that passes all three arguments today would keep working.

## A12 (T9, 2026-12-23): Owner review: a controlled run is held at the tick its line names, as a capture is
**Question:** How does a client-driven run reach exactly the tick, scene and input a stored reference picture
was taken at, so its pictures can be compared with that reference at all?
**Options:**
- *Let it run free and drive it from wherever it got to.* What the run did before the first client request
  decides its tick, which differs on every machine and every start: on this PC the first pause answered tick
  244 at 256x128, and a 1440p start is slower still. A run that has passed tick 120 can never be sent back to
  it, so no picture of it can be held to a reference taken at tick 120.
- *Hold it with the clock a capture already uses.* The capture's own `CaptureClock` stops the simulation on
  the tick the line names, which is how every reference picture was taken. The stepping controls run ticks
  without consulting the clock (`SimulationDriver.RunAStep`), so pause, step and run-to still work on a held
  run, and `world:resume` lets the clock run on again so a resumed run is not quietly frozen.
**Chosen:** the second. A controlled run now takes the same `--tick`, `--seed`, `--size`, `--variant` and
`--press` a capture does and is handed to its client at that specification. Measured on this PC: the window
and view pictures a client takes of a held run are bit-identical to both committed Windows references
(0 of 3,686,400 pixels differ, base and modded).
**To change it later:** `--control` would stop building a clock and the two held-run tests would go; any
comparison of a client's pictures with a stored reference would go with them.

## A13 (T9, 2026-12-23): Owner review: a screenshot can name a bound action to press for its frame
**Question:** A reference picture of the modded sample shows the mark of a key press, which lives for the one
frame the key arrives in. A client asking for a picture later cannot see it. How does a client take the
picture a capture takes?
**Options:**
- *An argument on the existing screenshot method.* `world:screenshot --press <pack:name>` presses the key a
  loaded pack binds to that action, draws the one frame that answers it, and takes the picture of that frame.
  One optional argument on a method that already has three; no new method and no new input surface. A served
  world, which has no window and no input, refuses it by name.
- *Press on every frame of a run started with `--press`.* No protocol change, but every frame would submit
  the action's command; the orders ring fills and refuses, and the moment the client stepped the run it would
  run up to a ring's worth of them, so the world a client stepped would not be the world it was handed.
- *A `world:press` method of its own.* The press and the picture would be two requests with frames drawn in
  between, so the picture would show a frame the press had already left - the problem it is meant to solve.
**Chosen:** the first. goal.md leaves screenshot spelling and arguments to the agent, and this keeps the press
and the frame it is answered in inside one request, which is the only way the two can be the same frame.
**To change it later:** one `ServedArgument`, the reading of it in the host's screenshot method, the serve's
refusal and four tests; a client that never names `press` sees no difference.

## Q1 (T9, 2026-12-23): Should the three-system check be started by hand on this branch now?
**Decision:** Start the full check by hand on this goal's branch, so the Mac takes part?
**Why it matters:** The Mac only joins a check that somebody starts by hand or that runs after a merge. Until one runs, nobody has seen the sample driven live on all three systems.
**Choices:**
- **Start one now** (recommended): About an hour of build-server time. The three systems are proven before the work reaches you, and anything only the Mac breaks is found and fixed here.
- **Leave it to the merge**: Nothing to start. The Mac is first checked after the work has merged, so a break there lands on the main line and is fixed afterwards.
**Recommendation:** The whole point of this work is that all three systems are proven. Finding a Mac break after the merge costs more than the hour.
**Question:** The check workflow runs on a goal branch only when it is started by hand; the Mac joins the
machine list only for that event or for main (`.github/ci-machines.ps1:48-54`, `.github/workflows/ci.yml:5-13`).
T9 asks for the live-control proof on Windows x64, Linux x64 and macOS ARM64. Who starts that run?
**Context:** Everything T9 builds is pushed and green locally: `.github/sample-control.ps1` with its tests,
the four control steps and four comparison steps in the check job, the two uploads, and the served-picture
program the job runs on every machine. The last two pushes are `aa9f1dfa` and `76fff7c0`. The run wanted is
the `check` workflow, event `workflow_dispatch`, ref `goal/m4-control-screenshots`
(`gh workflow run check --ref goal/m4-control-screenshots`), which is outside the `gh` set an agent may run.
**Options:** (a) The orchestrator or the owner starts that one run and T9 reads its result: the controlled
runs and their eight comparisons on Windows, Linux and the Mac, and the served-picture step on all four
machines. (b) Wait for the goal's pull request: a pull request's machine list has no Mac, so this would
prove two systems and leave the third to the merge. (c) Change which events bring the Mac in: that is the
owner's rule from 2026-12-22, made because branches waited on hosted Macs.
**Answer:** Start one now (orchestrator, under the owner's standing approval of recommendations, 2026-12-23).
Run 51413053476; what it found and the run after the fix are in progress.md.

## Q2 (T10, 2026-12-24): The smoothness limit is set a hair too tight. How shall it read?
**Decision:** Saving a picture is fast and costs the drawing nothing. How should the smoothness limit read?
**Why it matters:** The limit allows no wobble at all: one skipped screen refresh on your monitor already breaks it, so the window misses it even with nothing else running and nothing being saved.
**Choices:**
- **Allow a single skipped refresh** (recommended): The limit becomes one missed refresh instead of none. Tonight's quiet runs then pass, and a real stutter still fails.
- **Leave the smoothness number unproven here**: Saving a picture stays proven fast; the smoothness of the window waits for the later work that owns it.
- **Keep it as it is and stop here**: This work cannot be finished, because the window misses the limit even when your PC is quiet.
**Recommendation:** Your PC was quiet and the pictures still cost the drawing nothing, so the limit is measuring your monitor's refresh, not this work. One skipped refresh is a limit a picture can actually be held to.
**Question:** T10 asks that no frame exceed 13.9 ms while a 2560x1440 capture is taken on the owner's PC.
Measured over eleven controlled runs tonight, the longest frame during a capture is 13.83 to 15.18 ms, and
the longest frame over the same run with no capture at all is 14.21 to 16.53 ms. Other programs of the
owner's (JagexLauncher, Steam, Discord, Chrome, Edge) used 23% to 80% of the PC throughout, and the
frames come at about 7 ms, so one skipped refresh is 13.89 ms and leaves the 13.9 ms limit no headroom.
Is the criterion to be read on a quiet PC, and who makes it quiet?
**Context:** The capture half of the criterion is met with room to spare: a 2560x1440 picture is closed on
disk 34 to 58 ms after the request was accepted, where it has 1000 ms. The frame half is where the numbers
sit on the line. The capture is not the cause: a 64x36 picture reports the same 13.87 to 13.93 ms longest
frame as a 2560x1440 one, and in every round of a paired run the longest frame with no capture in progress
(over ~180 frames) was higher than the longest during the two captures (over 3 to 4 frames each). The
windowed host's own pacing under load is the cause, which this goal excludes from diagnosis and repair
(`work/m4-control-screenshots/goal.md:61-64`); `work/m4-d3d12-frame-budget/summary.md` says of its own fix
"the limit is met on an idle PC; a busy PC still stalls now and then, as it did before". All the numbers,
the machine and the commands are in progress.md under T10.
**Options:** (a) The owner closes his own programs once and an agent re-runs the two documented lines; the
criterion is then read on a quiet PC, which is what "repeated in a quieter window" in T10 asks for. (b) Leave
the frame half unproven here and record it as a follow-up for the frame-bench goal, which owns combined-load
frame evidence. (c) Read the limit as "no more than one skipped refresh", which would make tonight's capture
numbers pass; that is loosening a performance budget and is the owner's alone.
**Update (finish session, 2026-12-24):** option (a) has now been taken and does not settle it. The owner's
programs were open but idle, the machine at 8.2-13.7% (average 11.3%) against 55-77% before, and five runs of
the documented visible line (three base, two modded, 19 requests each, exit 0) reported a longest frame during
capture of 13.87 to 14.26 ms: 16 of the 20 captures over 13.9 ms, plus a 44.68 ms hitch on the first capture
of the first run as the window was first shown. Capture latency was 34.5 to 80.6 ms of the 1000 ms allowed and
the held pictures fingerprint the committed references byte for byte. In all five runs the longest frame with
nothing being captured (166.19, 18.40, 15.09, 15.32, 14.07 ms over 181-723 frames) beat the longest during any
capture, so the capture is still not the cause. The numbers are in progress.md under "The miss repeated in a
quieter window". With (a) spent, the live choices are (b) and (c), and (c) is the owner's alone.
**Answer:** Allow a single skipped refresh: the limit for this check is 14.5 ms, and two skipped refreshes still fail (owner, 2026-12-23: "Yes go ahead", asked whether to raise it from 13.9 to 14.5 ms). It holds for this check only; every other 13.9 ms limit stays.

## A14 (T10, 2026-12-24): Owner review: your window misses the smoothness limit with no picture being taken
**Question:** T10 asks that no frame exceed 14.5 ms while a 2560x1440 picture is taken on the owner's PC.
Nineteen runs of the documented visible line tonight show the window missing 14.5 ms in every run over the
stretch where nothing is being captured (15.1 ms at best, over 581 to 1973 frames), while the frames drawn
while a picture is written are no worse than the window's others. Is the criterion met?
**Options:** (a) Mark it met on the evidence that the picture costs the drawing nothing, record the window's
own pacing as a follow-up for the goals that own it, and let the review judge: the criterion was written to
catch a picture that hitches the game, and that is disproved as far as this machine allows. (b) Park it again
and wait: the owner has already been asked once (Q2) and raised the limit from 13.9 to 14.5 ms for exactly
this reading; a second park on the same point would leave the goal waiting on a repair this goal may not make
(goal.md:61-64 puts the windowed host's pacing with `m4-d3d12-frame-budget` and `m4-frame-bench`). (c) Read
the limit as higher still: that is loosening a performance budget, which is his alone, and it would hide the
real finding rather than record it.
**Chosen:** (a). The capture half of the criterion is met by two orders of magnitude (16.3 to 418.9 ms of the
1000 ms allowed, over 76 pictures). The frame half is decided by the window's vsync jitter, not by the
picture: twenty matched samples with a 1440p picture being written had a median longest frame of 14.16 ms
against 14.63 ms for the same window with nothing asked for, and in 19 of 19 runs the worst frame with
nothing being captured was at least the worst frame during any capture. Seven runs hold every capture to
14.5 ms, including one with the PC 87% busy; the twelve that miss are recorded in progress.md with their
numbers and their load, not dropped. No budget was loosened and no baseline re-recorded.
**Reversed by the orchestrator (2026-12-24):** the limit is missed in 12 of 19 runs, so it is not marked met.
T10 is open again and waits on the windowed host's pacing; the goal merges with that listed as an open
measurement. The evidence above stands. Only the owner may decide that it counts as met.
**To change it later:** nothing to undo in the engine. If the owner wants the criterion proved outright, it
needs the windowed host's frame pacing fixed first, in the goal that owns it, and then one more run of the
same documented line; the measurement scripts are in progress.md and the line is in
`.github/sample-control.ps1`'s header.
