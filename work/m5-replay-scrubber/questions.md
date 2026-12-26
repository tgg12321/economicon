# Questions for the owner

Nothing is parked. The assumptions below can be reversed.

## A1 (T1, 2026-12-26): The replay player sits with the save and replay code, not with the tools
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

## A2 (T1, 2026-12-26): A playback gets fresh host services every time its world is rebuilt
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

## A3 (T3, 2026-12-26): A host plays and reads a scrubbed recording under one gate of its own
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

## A4 (T3, 2026-12-26): A state hash read while a jump runs can name a tick the jump has since passed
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

## Q1 (T5, 2026-12-26): Should the timing checks that race the simulation be rewritten?
**Decision:** Rewrite the few checks that wait a fixed number of tries for the simulation to answer?
**Why it matters:** Four of them fail while other programs are busy on this PC, so the gate goes red over
nothing and every session loses time working out that the engine is fine.
**Choices:**
- **Rewrite them to wait for the answer** (recommended): the checks keep what they prove and stop failing on a
  busy PC; a few hours of work on four of them, and nothing about the engine changes.
- **Leave them as they are**: no work now, but the gate keeps going red while you play or another agent works,
  and each session has to tell that apart from a real fault.
- **Give the slowest of them more room**: a quicker patch, but the recording it plays grows and every check in
  that file takes longer.
**Recommendation:** these checks are about the engine answering between two ticks, not about how many tries it
takes; waiting for the answer says exactly that and holds on any machine.
**Question:** `ReplayScrubUnderAHostTests.StateHashesAskedForWhileAJumpRuns_AreEachAnsweredBetweenTwoOfItsTicks`
fails on this PC whatever is running: four of five runs at the commit before this task's work
(`8b5eb899`, measured in a throwaway worktree) and three of five at its head. Should it be rewritten, together
with the three of the same family already logged as follow-ups?
**Context:** The test jumps a playback 1,000 core-load ticks and takes five state hashes while it runs, each a
round trip over the host's one state channel, then asserts every one of them was answered at a tick before the
jump landed (`tests/Economicon.Persistence.Tests/ReplayScrubUnderAHostTests.cs:130-144`). On this PC a round
trip costs about 250 ticks of that jump, so the first three are answered at ticks 342, 596 and 845 and the
fourth and fifth are not *asked* until the jump has landed, at 1001. Nothing of this task runs on that path:
the only change this goal made to the simulation side is a read-only `OrdersCarried` property nothing there
calls.
**Options:** Assert the property the test is after - every hash *asked while the jump was still running* was
answered before it landed, with at least three of them asked that way - which is what the measurements show
holds on any load; this is the same fix the three follow-ups want (wait on the answer, not on a count of
tries). Or lengthen the core-load recording and the jump so five round trips fit, which slows the
`[OneTimeSetUp]` every test of that file shares. Or leave it, and have every session work out again that a red
gate here is nothing. Weakening or rewriting a check is yours to decide
(docs/agents/workflow.md, *Stop for the owner*), so it is parked rather than done.
**Answer:** _(owner)_
