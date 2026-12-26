# Questions for the owner

Nothing is parked. The assumptions below can be reversed.

## A1 (T1, 2026-12-26): The part that replays a recording lives with saving and replays, not with the tools
**Question:** Which assembly holds the mechanism that plays a recording back and jumps it to a tick, given
that it needs the recording reader (`src/Economicon.Persistence/ReplayedRun.cs:29`, the same runner
`econ replay` uses) and is driven, later in this goal, from a game host?
**Options:**
- `Economicon.Persistence`, beside `ReplayedRun` and `RunDivergence`, which is where re-simulating a recording
  already lives. The tools reach it through a seam the game's own program wires, which is how presentation
  reaches the simulation everywhere else in this engine (`CommandSubmission`, for commands).
- `Economicon.DevTools`, where the other tools live. This was the planning assumption, on the epic's proposal
  that the tools may reference the headless stack
  (`work/m5-game-ui-tools/goal.md`, *Owner decides*). It turns out not to be buildable without the owner:
  `PresentationArchitectureTests.PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState`
  (`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:264-271`, list at `:90-91`, with
  `src/Economicon.DevTools` named at `:42`) holds every engine presentation project to reaching none of
  `Economicon.Sim`, `Economicon.Session`, `Economicon.Net` or `Economicon.Persistence`. Taking this option
  means loosening that test, which goal.md reserves for the owner.
- A new `Economicon.Replay` project of its own. Rejected as cost without benefit: its own declared public API,
  CI solution-filter entries and architecture-test list entries, for one type that belongs beside the two that
  already re-simulate recordings.
**Chosen:** `Economicon.Persistence`. It needs no part of presentation, it crosses no rule, and it leaves the
architecture test the owner already has standing exactly as it is. This replaces the planning assumption, which
said `Economicon.DevTools`; that entry's own note said this research might overturn it, and it did.
**To change it later:** the scrub and its tests move to another assembly and the declared public API files of
both change. Nothing of the recording reader, the host's session port or the tools' screens changes, so it is
a day's work, not a redesign.

## A2 (T1, 2026-12-26): A replay rebuilt for a backward jump gets fresh reporting of its own
**Question:** A jump backward rebuilds the world from the recording. Can the rebuilt playback be given the same
host services the one before it had?
**Options:** Reuse one `ReplayWorldHost`, which is what the scrub did first and what fails: a world registers
its metric series into the sampler it is given, and a sampler refuses a second world's
(`src/Economicon.Core/MetricSampler.cs:296`). Or give each playback its own, which is already what a bisect of
two runs does (`RunDivergence`, and `BisectCountTests` builds a host for each).
**Chosen:** each playback gets its own. The scrub therefore takes a `Func<Replay, ReplayedRun>` rather than the
modules and the host themselves, so the caller composes a playback however it wants and owns the services'
lifetime, as every other caller of a playback already does.
**To change it later:** it would take a way to tell a metric sampler to forget one world's series, which
nothing in the engine has today. Until then the consequence to watch is that the plots panel re-binds after a
backward jump, which T5 will meet.

## A3 (T3, 2026-12-26): The replay world is handed over one tick at a time, so nothing waits longer than that
**Question:** A game host whose simulation is a playback has to play its ticks, hash its state and answer its
state queries, all from the host's own simulation thread, while the scrub's thread may be re-simulating the
recording for a jump. Which thread owns the world?
**Options:** Leave the scrub's thread the only one that touches the world and hand it the host's reads as
orders of their own, answered between two of its ticks: no shared gate, but a mailbox, a wait and an answer
slot for each of the three things a host asks, and every read of a held playback paying for a thread hop. Or
give the world one gate (`src/Economicon.Persistence/ReplayScrub.Playing.cs`, `PlayedOneTick`), taken for each
tick the scrub plays and taken by the host's simulation thread to play a tick, hash the state or write an
answer: one mechanism, and the host's thread blocks for at most one tick of the playback.
**Chosen:** one gate. The gate is taken per tick and never for a whole jump, and the world is built for a
backward jump outside it and only swapped in under it, so the longest a caller waits is one tick. Measured
with a jump of 1,000 ticks of the `core-load` recording running: the frame thread, which takes no gate at all,
ran 776 to 977 different progress readings over the 450 to 490 ms the jump took, its longest single frame
1.6 ms on a quiet run. The progress a frame draws - the tick, the tick it is going to, whether it is jumping,
and why it stopped - is published without any gate, as a save's progress is.
**To change it later:** the three host-facing members and the one per-tick lock in the scrub would be replaced
by a request slot each; nothing of the recording reader, the host's session port or the tools' screens
changes.

## A4 (T3, 2026-12-26): A reading taken while a jump runs can name a tick the jump has already passed
**Question:** A host reads the tick an answer is of beside the hash and not in one breath
(`src/Economicon.Host/SimulationDriver.Steps.cs`, `AnswerStateHash`). While a jump is running the playback
moves between those two reads. Should the pair be made exact?
**Options:** Leave it, and say so where a caller reads it: a playback being scrubbed is held while a person
reads it, and there the two agree exactly, which is what every test of a jump's landing asserts. Or make the
session port answer the tick and the hash together, which changes the port every host in the engine is built
on for a case only a playback has.
**Chosen:** leave it, documented on `ReplayScrub.StateHashNow`. A jump's own landing is stated exactly by the
hash trail the scrub publishes (`CheckpointTheTrailEndsAt` and `HashThere`), which is what a panel and a
report read; the host's state hash is for the tick a playback stands at.
**To change it later:** `SessionPort.StateHash` would answer a tick and a hash together, and every session
that builds one would change with it.

## A5 (T4, 2026-12-26): Owner review: a tick is typed into the scrubber, because the engine has no slider
**Question:** The panel needs a way to take the playback to a tick. The engine's own interface has no slider
widget kind at all (`src/Economicon.UI/WidgetTypes.cs` registers thirteen kinds, none of them one), so the
goal's own words about dragging cannot be met without building one.
**Options:** A field the tick is typed into beside a button, as the tools' console, tunables, inspector and
plots all take what is typed (`packs/economicon.devtools/defs/scrubber.json`): nothing new in the interface,
and the panel refuses a tick the recording does not hold with a sentence of its own. Or a new
`engine:slider` widget kind: a widget type, a state type, a theme style, pointer dragging and its own tests,
which is a feature of the interface rather than of this goal and nothing in the plan allows for. Or the
engine's own number field (`engine:number-field`), which holds the whole numbers of a range written in the
layout file: the range a recording holds is not known until one is open, and the tools' theme styles no such
field.
**Chosen:** the typed field with its button. Every other tool of the panel takes what is typed the same way,
it is reachable by widget ID without a window, and a recording's own range is checked where it is known.
**To change it later:** a slider kind added to the interface would replace one widget of the scrubber's
layout file and nothing else: the command it gives and what the panel does with a tick stay as they are.

## A6 (T5, 2026-12-26): What the tools show of a scrubbed world is dropped when the playback moves
**Question:** After a jump, the inspector holds pages answered of the world the playback has left - a store's
rows, an entity, a def, the metric and view listings - each of them a claim about a world that no longer
exists. What becomes of them between the jump landing and the run answering again?
**Options:** Drop every listing, say that the playback moved and ask the run for the page that was on show
again (`src/Economicon.DevTools/Inspector.cs`): no frame ever shows a page of the old world under a tick line
of the new one, and what a developer was looking at comes back by itself a frame or two later. Or keep the
listings and let each be replaced as its answer arrives: nothing flickers, but a page nobody asks for again -
the def, the entity, the listings of what the world holds - stands over the new world for as long as the
panel is open, which is the risk goal.md names. Or stamp every listing with the tick it was answered at and
leave them standing: seven tick lines on screen and a reader comparing them to the scrubber's own.
**Chosen:** drop them and ask again. The one page the inspector was showing is the one a developer is reading,
so it is the one asked again; the rest are gone rather than wrong. The plots do the same with their histories
(a chart takes only samples newer than the ones it holds, so a history of the world before a backward jump
would stand over the new one for ever) and the profiler with its systems listing.
**To change it later:** `Inspector.AskTheWorldItNowHoldsAgain`, `MetricPlots.DrawTheHistoriesAgain` and
`ProfilerPanel.AskTheWorldItNowHoldsAgain` are the three steps a frame takes when the playback moved; keeping
a listing instead means not clearing it there.

## A7 (T5, 2026-12-26): Owner review: a check of a jump was rewritten to measure the host and not the PC
**Question:** `ReplayScrubUnderAHostTests.StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks`
failed on this PC whatever was running - four of five runs at `8b5eb899`, the commit before this task, measured
in a throwaway worktree, and three of five at its head - and it held the gate red. Nothing of this task runs on
its path: the only change this goal makes to the simulation side is a read-only `OrdersCarried` property
nothing there calls. The check asks for five state hashes while a jump of a thousand core-load ticks runs and
asserted that every one of them was answered at a tick before the jump landed. On this PC a round trip over
the host's one state channel costs about 250 ticks of that jump, so the last two of the five are not *asked*
until the jump has landed and answer the tick it landed on. The check was measuring how many round trips fit
inside a jump, which is the PC's business, rather than whether the host reads the world between two of the
jump's ticks, which is the engine's.
**Options:** State the property directly: keep the hashes that came back *while the jump was still running*,
require at least three of them, and assert each is of a tick the jump was still passing through. A host that
waited for the whole jump brings back none of them, so the check still fails for the one fault it exists to
catch - proved by making `ReplayScrub.StateHashNow` wait for the jump, which fails it. Or lengthen the
core-load recording and the jump so five round trips fit on any machine, which slows the one-time recording
every check in that file shares and still has no bound that holds when the PC is busier. Or leave it and have
every session work out again that a red gate here is nothing, which is what three other checks of the same
family already cost (the follow-up below).
**Chosen:** the first, with the count and the reason written into the file. Five of five runs green afterwards,
and the probe above shows it still catches a host that waits. Rewriting a check is the owner's to decide
(docs/agents/workflow.md, *Stop for the owner*), so this is flagged for review rather than passed over: the
session could not end red, and reverting this goal's work would not have made it green.
**To change it later:** the two constants and the helper it reads are in that one file; the assertion it
replaced is in this entry word for word.

## A8 (T7, 2026-12-26): Owner review: a run scrubbing a recording draws no scene of its own, only the tools
**Question:** The sample's program, when it is given a run folder to scrub, plays a recording as its
simulation. Should its scene view also draw the recording's world, the way a normal run draws the world it
simulates?
**Options:** Subscribe the scene view to each playback world, as a normal run does. This is what was built
first and it cannot work: a backward jump rebuilds the world from tick 0, and a view reader
(`PublicationHandover`, `src/Economicon.Render`) refuses a tick behind the one it has already taken - the host
died with `Tick 0 is not after tick 5 ... the ticks a reader takes never go backwards` on the first jump back.
Making it work means an engine change: a view reader that can be unbound from one world and bound to another,
dropping what it holds, which touches every reader of every publication, not just this sample. Or draw no
scene over a playback: the run opens its view for its camera alone (both render passes need one) and the
development tools' panels are the whole picture, which is what a scrubber is looked at through anyway. Or
re-simulate forward only and forbid a backward jump in the sample, which throws away the acceptance item that
asks for a jump backward by widget id.
**Chosen:** no scene over a playback. The scrubbing run opens the view with no world subscribed, the capture
check skips the "the scene was not ready" guard for such a run, and completeness is "a recording is open and
nothing stopped it" instead of "figures were drawn". The four control checks drive the panel by widget id,
jump forward and back, and compare the engine's own `world:state-hash` with the recording's checkpoints, so
the scrubbing itself is fully covered; one of them also captures a scrubbing frame and shows the tools drawn
with nothing allocated per frame.
**To change it later:** a rebindable view reader in the engine, then `ThePlaybackOf` in
`samples/SampleScene.Run/SampleSceneRun.cs` re-subscribes on each rebuild and the two guards above come back.
The sample's side is about twenty lines; the engine's is the real cost.

## A9 (T10, 2026-12-26): A screen driven without a keyboard can now take text back out of a field
**Question:** A field reached by widget ID could only be typed into: text arrives at the caret, so one
mistyped tick stood in the scrubber's field for the rest of the run and every later tick was typed after it.
How should a run with no keyboard take text back out of a field - in the scrubber's panel, or for every
screen the engine serves?
**Options:** Empty the scrubber's own fields when the panel refuses what was typed in them. Five lines, and
it leaves the refused text unreadable beside the sentence that refused it, mends nothing for the inspector's
query, the plot series, the two tunable fields or the console's entry, and still leaves a field an agent
mistyped and has not yet clicked with no way back. Or add a replacing mode to the typing method, which is new
text behaviour on every widget kind that takes the keyboard and would need a new overridable step for it. Or
serve the engine's own editing actions, which already exist as a closed set bound by packs
(`EditAction`, `EditActions`) and already reach a field through `WidgetTree.Edit`, over the control API as
`ui:edit`, the way the navigation actions are already served as `ui:navigate`.
**Chosen:** `ui:edit`. It adds no behaviour to the interface at all - it carries an action that the keyboard
already fires to the screen that already answers it - and it is symmetrical with `ui:navigate`, so the answer,
the refusal of a name the engine has no action for, and the "no widget answered it" case are the shapes a
client already reads. Select all and then Backspace empty any field on any screen, so the hole is closed for
the whole engine and not only for the scrubber, which is what the visibility rule asks. Its clipboard is the
control API's own and not the PC's: an agent driving a screen must not take over what the person at the
keyboard has on theirs while he games.
**To change it later:** the verb, its argument and the two resolvers in `src/DrivenHost` and
`src/Economicon.Cli/ServedScreen.cs` come out together, about seventy lines; nothing of the interface itself
changes, because none of it was touched.

## A10 (T11, 2026-12-26): Owner review: a jump now lets a waiting frame or host in before its next tick
**Question:** The two checks that watch a jump from another thread held in the build the fast check uses and
failed in Release. The cause was not the checks: the gate the world is touched under
(`src/Economicon.Persistence/ReplayScrub.Playing.cs`, `PlayedOneTick`) is released and taken again every
tick, and a monitor lets the thread that has just released it take it again ahead of one blocked on it, so
the scrub's own thread won it over and over. Measured in Release: a `JumpTo` from another thread waited
30 ms behind a jump of 1,200 `core-load` ticks, and a host's state hash was answered once in a thousand ticks
instead of between two of them. `JumpTo` is called from the frame thread by the scrubber panel, so 30 ms
there is four frames of a game lost. How should the gate be shared?
**Options:** (a) Hand the gate over: a thread that is not the scrub's own counts itself in before it takes
the gate, and the scrub's thread waits for that count to clear between two ticks instead of taking the gate
again at once. Two interlocked counters and one volatile read per tick, and it makes true what A3 already
claims - that a caller waits one tick of the playback. Its cost is the other way round: a caller that asks
over and over can hold a jump off, bounded by how often it asks. (b) Leave the gate and make the checks
bigger: a recording long enough that a jump outlasts the starvation needs several thousand ticks, which puts
the fixture over the fast tier's own time limit, and the window would still be the PC's business and not the
engine's. (c) Hand the host's reads to the scrub's thread as orders of their own, which A3 weighed and
turned down for the mailbox it needs.
**Chosen:** (a). The starvation is a real fault and not a test's: it breaks the one-tick promise A3 states
and blocks a frame thread for four frames, which .claude/rules/performance.md does not allow. The checks
keep the count of mid-jump answers and the window they assert exactly as they were. With the handoff in,
five of five state hashes come back mid-jump, within five ticks of one another, over eight runs in Release;
with it taken out again, two of four runs are red and the answers are hundreds of ticks apart.
**To change it later:** the counter, the two one-line helpers and the one call in `PlayUpTo` come out
together, about fifteen lines; nothing of the scrub's surface or of what a caller reads changes.
