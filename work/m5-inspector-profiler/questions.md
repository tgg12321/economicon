# Questions for the owner

Nothing is parked. The assumptions below were made while planning; each can be reversed.

## A1 (T3, 2026-12-24): Owner review: the tools ask the game host for state, not the tools' own way in
**Question:** Where does the mechanism that answers a tool's query at a tick boundary live?
**Options:**
- In `Economicon.Host`, beside the queued step and state hash the host already answers between ticks
  (`src/Economicon.Host/GameHost.Steps.cs:1`, `src/Economicon.Host/SimulationDriver.Steps.cs:9`): one request
  posted from the frame thread, answered on the simulation thread at a boundary, read back once, never waited
  on. Every tool and any game screen can use it, and the headless stack is untouched.
- In `Economicon.DevTools`, private to the tools. Smaller, but it would be a second path into the world that
  only the tools have, against goal.md's *Decisions already made* ("the tools get no private way in"), and a
  game screen that wants the same would need it built again.
**Chosen:** the host. It is the pattern the host already uses for everything the simulation answers between
ticks, it keeps `Economicon.DevTools` out of the mechanism, and it makes T3's proof ("the frame thread reads
no sim state and never waits") a property of the host rather than of the tools.
**To change it later:** the queue and its answer buffer move to another assembly; the tools' calls change
name. The tests that prove the boundary and the no-waiting rule move with it. Nothing in the simulation or
the UI changes.

## A2 (T5, 2026-12-24): Owner review: a module's inspector view is declared data and rows, never widgets
**Question:** What does a module register when it registers an inspector view, given that no simulation
assembly may reference the UI (the epic's architecture test, `.claude/rules/determinism.md`)?
**Options:**
- A declaration in `Economicon.Sim` - a stable `pack:name`, a title and what writes its rows as JSON -
  rendered by the tools, exactly as a console command is declared
  (`src/Economicon.Sim/ModuleBuilder.Console.cs:30`, `src/Economicon.Core/ConsoleEntry.cs:14`). The same
  declaration answers the control API, so an agent reads every view without a window.
- Widgets built by the module. It would let a mod lay its view out freely, but a simulation assembly cannot
  reference `Economicon.UI` at all, so only a presentation assembly could register one and a headless agent
  could not read it.
**Chosen:** the declaration. It is the path the console registry already proved, it keeps tier L and A free
of the UI, and it satisfies the visibility rule for free. A mod that wants its own widgets still adds a panel
through `TestMod.Presentation`'s path (T9).
**To change it later:** the registration call and the rows it writes change shape; every registered view and
the tools' renderer follow. The engine would also need a presentation-side registry it does not have today.

## A3 (T2, T4, 2026-12-24): The inspector reads what an agent reads, so both answers grow together
**Question:** Do the two answers the inspector needs that state queries do not yet give - a merged metric
sample's span, and the pack each def field's value came from - go into the state query answer, or into a path
the tools alone use?
**Options:**
- Into the state query answer (`docs/formats/state-query.md`, `src/Economicon.Sim/WorldStateJson.Series.cs`,
  `WorldStateJson.Content.cs`). The pack per field is already loaded and dropped when the answer is written
  (`src/Economicon.Content/PrintedDefField.cs:27` carries `Where.Pack`, and `econ content def` prints it),
  so it costs the writer and the format document, nothing more.
- A tools-only answer. Nothing documented changes, but the inspector would show what `econ inspect` cannot,
  against `.claude/rules/visibility.md`.
**Chosen:** the state query answer. It is one change for both readers, and it keeps the rule that an agent
can see whatever the inspector shows.
**To change it later:** the format document and the writers revert; the inspector would need its own path.
Readers that have come to rely on the new fields would have to be found first.

## A4 (T2, 2026-12-25): A series answer skips a merged point that covers ticks its samples still hold
**Question:** The merged levels overlap: a point of a level covers ten points of the level below, including
points the level below still holds. Which of them does one series answer read?
**Options:**
- Every point of every level, each in the answer. `total` would count the same tick several times over, at
  several coarsenesses, and a reader plotting the answer would draw the same ticks two and three times. It
  reaches furthest back, since no point is ever left out.
- Only the points older than everything the level below reaches back to (chosen). The answer is one run of
  ticks from oldest to latest, each read once, which is what a plot draws and what the page promise of
  `docs/formats/state-query.md` ("sees every one of them exactly once") already says. Where the levels do not
  line up, the ticks between one level's oldest point and the next level's newest read point are in no sample
  of the answer, which the spans either side of the gap say.
**Chosen:** the second. Measured on a served world of the engine's core-load scenario at tick 2507, the answer
was the point of ticks 1000 to 1999, the point of ticks 2490 to 2499 and the sample of tick 2506: three
samples reaching back 1,500 ticks on a sampler holding one. The cost is that a point whose span runs up to
the latest tick sampled is left out until the run moves past it; a run's own sampler keeps the latest tick
alone (`src/Economicon.Cli/ScenarioRun.cs:24`), so at a tick that is a round multiple of ten its newest
merged point is one of those. Nothing reads a series that way today, and the alternative would double-count
every tick for every reader.
**To change it later:** the walk in `src/Economicon.Core/MetricSampler.History.cs` and the paragraph in
`docs/formats/state-query.md`; the answers a reader has stored would hold a different `total` for the same
run, and anything plotting them would need a rule for which coarseness to draw.

## A5 (T2, 2026-12-25): Only a running world answers a series, so a snapshot's refusal is unchanged
**Question:** T2 asks that `econ inspect` and the control API answer the same bytes for a series. `econ
inspect` reads a snapshot, and a snapshot holds no samples. What proves the two readers agree?
**Options:**
- Write the sampler into snapshots so `econ inspect` can answer a series too. That is a save-format change
  this goal does not name, and `SavedWorldStateJsonTests.Write_AQueryOfAMetricSeriesOfASnapshot_` says the
  refusal is deliberate: answering from the world a snapshot is read into would report an empty series as the
  snapshot's own.
- Leave the refusal and prove the agreement where both readers do reach a live world (chosen): the control
  API writes its answer with `Economicon.Sim`'s own writer
  (`src/Economicon.Cli/ServedWorld.Queries.cs:57`), the same call `econ inspect` makes of a snapshot's world,
  so there is one answer and not two.
**Chosen:** the second. `ServedQueryTests.Query_OfAMetricSeriesPastTheFinestLevel_` reads the merged points
out of a served world through `world:query`, and `WorldStateJsonTests.Write_AMetricSeriesWhoseOlderSamples-
HaveMerged_` fixes the exact bytes the writer gives; the snapshot refusal keeps its own test, unchanged.
**To change it later:** the save format would have to carry a sampler, and the refusal's test would go.

## A6 (T3, 2026-12-25): A host answers one state query at a time, into a buffer sized when it starts
**Question:** How many queries may a tool have outstanding, and how is the answer handed to the frame thread?
**Options:**
- *One at a time, into one buffer the host holds, handed over as a span read once.* Queueing and reading
  allocate nothing, so a tool may ask every frame for the whole run; a second query queued before the first
  is read is refused by name, and an answer longer than the buffer is refused with the byte limit. A tool
  that wants two pages at once asks for them one after the other.
- *A ring of queries, as orders and speed controls use.* Several outstanding at once, but every slot costs
  its own answer buffer for the whole run, and nothing in this goal asks two questions before reading the
  first: the inspector shows one page, the plots read one series at a time.
**Chosen:** one at a time. It is the smallest thing the goal's screens need, it is the shape the queued step
and the state hash already have (both are one outstanding answer, read once), and the refusals say which of
the two limits was reached instead of dropping a query.
**To change it later:** the four-state slot in `SimulationDriver.Queries.cs` becomes a ring of them, and the
buffer becomes one per slot. The host's two methods keep their names and meaning; a caller that read one
answer at a time still works.

## A7 (T3, 2026-12-25): Writing an answer costs the simulation thread a few hundred bytes, and the frame none
**Question:** The zero-byte rule - does it cover the JSON the simulation thread writes for a query?
**Options:**
- *The frame path is zero and the answer is bounded.* Queueing, reading and the frames around them allocate
  nothing at all, measured; the answer itself goes through a `Utf8JsonWriter` the engine's public query API
  makes per call, measured at 451 bytes an answer, on the simulation thread between two ticks. This is the
  stance the repo already takes for a query (`src/Economicon.Cli/EngineSuite.LiveQuery.cs:27`, measured there
  at 5,376 bytes a query, and `ServedWorld.Queries.cs`: "a tool path's allocation between two ticks, not a
  tick's").
- *Zero everywhere.* It would need the engine's query API to take a writer the caller reuses and to stop
  turning IDs into strings per answer - a change across every part of `WorldStateJson`, which this task does
  not touch and no budget in goal.md asks for.
**Chosen:** the first, with both numbers measured and a test that fails if an answer ever costs more than a
kibibyte, which is what would happen if the host's one buffer started growing per answer.
**To change it later:** a writer-taking overload of the engine's query API, and the host passing its own
writer. Nothing about the queueing, the boundary or the refusals changes.


## A8 (T4, 2026-12-25): The inspector shows a page of any store as text, not as a table of fixed columns
**Question:** The inspector must browse any store of any module or mod. Does it show a store's page in the
engine's own table widget, which lays out only the rows it shows, or as a text listing of the page?
**Options:**
- A text listing of the page. Fits a store of any number of columns of any type, is the same text `econ
  inspect` prints, and the page is the whole of what exists in the tree, so nothing outside it is laid out or
  drawn.
- The table widget (`engine:table`). It virtualizes rows, but its columns are fixed at compile time by a row
  struct whose every field must be a whole number or an exact fraction
  (`src/Economicon.Analyzers/ViewModelMembers.cs:199-236`), and a store may hold content references and
  entity IDs in any number of columns. One table would fit one store's shape.
**Chosen:** the text listing, with the inspector asking for sixteen rows at a time. A test pages through a
store of a million rows and shows the rows widget laid out the page's sixteen lines and nothing more.
**To change it later:** the listing widgets in the pack become tables and the view model gains a row type per
shape of store, or the table widget would have to take columns a source decides at run time.

## A9 (T4, 2026-12-25): The tools' four panels sit side by side, so a window of a game's height shows them all
**Question:** The tools' panel was a column of three; the inspector is a fourth, and a column of four is
taller than the window a game runs at, which leaves the console's own buttons out of reach.
**Options:** two columns side by side under the time strip (1500 by 712 in all); a taller panel the window
scrolls, where a widget scrolled out of sight cannot be clicked by ID either; tabs, where only one tool is
open at a time and the goal asks for a frame with every tool open.
**Chosen:** side by side. It is a change to the pack's layout file alone, every tool stays open and reachable
at once, and it fits the window height of any machine this engine targets.
**To change it later:** the layout file; no code reads the panel's shape.

## A10 (T5, 2026-12-25): A view's row is a name and a value in text, written when someone looks
**Question:** goal.md leaves the shape of an inspector view to agents. What does a module hand the engine
when it is asked for a view's rows, and in what form?
**Options:**
- A label and a value, both text, added one row at a time to a sink the engine hands in, which keeps only the
  rows of the page asked for and counts the rest. One shape fits every module's listing, it pages and bounds
  like every other answer, and the engine never learns the shape of a mod's state.
- A typed row struct per view, as the engine's table widget needs. Every field would have to be a whole
  number or an exact fraction (`src/Economicon.Analyzers/ViewModelMembers.cs:199-236`), which no listing of
  names, IDs and ranges fits, and a view would need a type in the engine per shape of mod state (A8 refused
  the same thing for a store's rows).
- Spans rather than strings, so a module formats into a buffer of its own and allocates nothing. Measured:
  it puts `System.Memory` into every mod assembly's reference set, which the mod-boundary test
  (`tests/Economicon.Cli.Tests/TestModTests.cs:91`) holds to the engine's assemblies and the framework ones a
  mod really needs.
**Chosen:** a label and a value in text, at most 4096 rows a view. A view is asked for only when a developer
looks or an agent calls, never in a tick or on a frame, so a string a row costs nothing that matters, and the
bound stops a runaway loop in a mod rather than letting it fill the host's answer buffer. A test shows a view
past the bound refused naming it, and a warmed frame with a view's rows on show allocates 0 bytes.
**To change it later:** `InspectorRows.Add` would take spans again and every view would be rewritten; the
answer's JSON (`label`, `value`) would not change.

## A11 (T6, 2026-12-25): A plot draws a merged point as the least and greatest it kept, not its average

**Question:** How does a plot draw a point of a metric series that covers a span of ticks rather than one,
when a chart's points are a value at a tick?

**Options:** the least at the first tick of the span and the greatest at the last, two points, which draws the
range the series still knows over that span; the average alone at one tick inside the span, one point, which
draws a smooth line and loses the extremes the merging exists to keep; all three, which needs a third tick
inside the span to put the average at and still invents the order of the two extremes.

**Chosen:** the least and the greatest, at the first and last tick the point covers. The chart's own reduction
keeps a pixel column's lowest and highest point and drops everything between them, so the two extremes are
exactly what the chart would have kept of the samples that were merged: feeding it the average as well would
add a point the reduction discards unless it is itself an extreme. The order of the two inside the span is
made up either way, since a merged point says nothing about when its least and greatest were sampled; the
average is still read exactly, by asking the series itself through the inspector or `econ inspect`.

**To change it later:** the two lines that write the points would change, and the plots' own test of a merged
series; nothing in the engine or in the answer's JSON would.

## A12 (T6, 2026-12-25): A chart series written with no binding is one the game fills itself

**Question:** How does a layout file declare a chart whose history does not come from a view model property?

**Options:** leave the series' binding out, so a series with no binding follows nothing and is the game's own
to fill; or bind every plot to a whole-number property the tools never move, which satisfies the required
field and leaves thirty-two dead properties on the view model; or build the plots' widgets in code, which the
tools' own rule forbids (every widget they show is a def of their pack).

**Chosen:** the binding is optional. A plot's points come from a metric series answer, so they are of ticks no
publication carried and arrive at the speed the run answers, which no property can stand for; the engine
already has `ChartSeries.Fill` for exactly that, and a mod's own panel reaches a chart the same way. The load
still checks every binding a file does write.

**To change it later:** `SeriesDef.Binding` would be required again and the plots would need a view model
property each; the faults a wrong binding reports are unchanged either way.

## A13 (T7, 2026-12-25): A system's middle tick is a tick it really took, not two of them averaged

**Question:** What does the systems answer report as a system's middle tick time, over the ticks the world holds?

**Options:** the middle reading of the ticks held, the upper of the two middles when the count is even, which
is always a time some tick really took; or the mean of the two middles when the count is even, which is the
textbook median but a number no tick of the run measured; or the mean of every tick held, which hides a
system whose ticks are mostly cheap and occasionally dear - the very thing a profiler is read for.

**Chosen:** the middle reading, upper of two. Every number the answer carries is then a measurement, so a
reader comparing the middle against the worst is comparing two ticks and not a tick against an arithmetic
result; a world holds few ticks (eight in the tools' own tests, one in a scenario run), where averaging two
middles changes a number by less than the noise between two ticks of the same system anyway.

**To change it later:** one line of the answer writer and the test that pins three differing ticks; no reader
of the JSON would have to change, since the field keeps its name and its meaning as "the middle tick".

## A14 (T7, 2026-12-25): Owner review: The profiler is refreshed by a click, not polled every frame

**Question:** Does the profiler's systems listing follow the run live, as the plots do, or refresh when asked?

**Options:** refresh on a click, as the inspector's listings do, which leaves the one state channel as busy as
it was and costs a frame nothing; or poll the run like a plot, one query every so many frames, which shows
times moving on their own but puts a third tool on a channel that answers one query at a time, so every
developer's click waits longer; or poll only while the run is held, which shows nothing moving anyway, since
a held run runs no tick to time.

**Chosen:** a click. The goal asks for plots that update live and says nothing of the kind about the profiler,
and the three numbers a system shows are of the ticks the world still holds - eight of them in the tools'
tests - so they move as a block rather than drifting; a developer reading them is comparing systems, not
watching one. It also keeps the 0-byte frame simple: nothing of the profiler runs on a frame but the frame's
own passes, which are read off the report the host already fills.

**To change it later:** the panel would gain the poll the plots have and take its turn on the channel beside
them; the answer, the listing and the pack would not change.

## A15 (T8, 2026-12-25): Owner review: A shipped game loses the fine-grained timing, not the system timing

**Question:** How are the profiler zones kept out of a shipped game, when the engine ships as one set of
assemblies that a development build and a shipped build both use?

**Options:** a switch read at run time, which leaves every zone name in the shipped assembly and costs a
check wherever a zone is opened; or a build switch that compiles the zones out, which takes the names with
them and leaves nothing to check at run time. The design doc already asks for the second ("zones are compiled
out of retail", section 9), and the first cannot meet "no zone name is in the build".

**Chosen:** a build setting, `EconomiconZones`, on by default in the shared settings and defining
`ECONOMICON_ZONES`. The host's frame zones and the names it opens them under live behind that symbol, so a
build with it off opens no zone and holds none of the names, which a test proves over a real build of the
host. A game uses the same symbol for its own zones. System timing stays always on, so a shipped build still
shows which module is slow.

**To change it later:** the symbol would be removed and the zones made run-time switched again; every caller
that wraps a zone in it would go back to plain code, and the test over the built assembly would go.

## A16 (T8, 2026-12-25): Owner review: The frame's zone names are no longer part of the engine's public API

**Question:** The three names the host opens its frame zones under were public constants. Compiling them out
leaves the declared public API naming symbols the shipped assembly no longer has, which fails the build.

**Options:** keep them public and leave the names in every build, which fails the goal's own item; or make
them internal to the host, so the public API is the same whether zones are compiled in or out. Nothing
outside the host used the constants in code - reports carry a zone's name as the text the record holds, never
as one of the constants.

**Chosen:** internal. The four lines came out of the host's unshipped public API file, and the host's own
tests see them through `InternalsVisibleTo`, as other assemblies' tests do.

**To change it later:** a game that wanted to name a frame stage would read the name off a hitch or a zone
record, which is where every reader already gets it; making the constants public again would put the names
back into a shipped build.

## A17 (T8, 2026-12-25): A hitch is judged on the frame's own work, not on what it waited for the GPU

**Question:** Is a frame that blocked waiting for the oldest frame in flight a hitch?

**Options:** judge the whole wall-clock frame, which is simple but makes a paced run read as one long hitch -
the sample's first 96 frames gave 93 of them over a 13.9 ms budget, nearly all of it the block at the start
of the frame; or take that block out, as the engine's own frame report says a run judging CPU work should
(`FrameReport.WaitedForAFrameInFlight`), which left 4 hitches in 143 frames, the cold start-up ones.

**Chosen:** take it out, and report it beside the hitch so a reader sees why the views zone is longer than
the frame's judged work: the picture is begun inside that zone, so the block is inside it.

**To change it later:** the capture would stop subtracting; the field stays in the answer either way, so no
reader would have to change.

## A18 (T9, 2026-12-25): A mod adds a panel to the tools in its own pack, through the registries it already has

**Question:** How does a mod's presentation side add a panel of its own to the engine's development tools?

**Options:** a call of the tools' own, where a mod hands in a panel and something to refresh it each frame,
which is a new extension point with one caller and a new per-frame seam to keep allocation-free; or the path
every other screen part already takes - the mod declares its panel's widgets in its own pack, on the tools'
own screen, under a widget kind and a def type it registers through the engine's public registries, and the
game's program hands those registries to the load as it does for any mod.

**Chosen:** the second. It needed one additive public member on the engine (`ScreenLibrary.Types`) and one
line in the tools (their widget tree is now built over the library's own widget kinds, not the engine's
alone), and it also fixes a real fault: a tree whose kinds were another registry's would read a mod's kind
as another kind or as none. Nothing in the engine names the mod, and the panel is restyled, patched and
removed by a data mod exactly as the engine's own tools are.

**To change it later:** a call of the tools' own could be added beside this without taking it away; a mod
written against this path would go on working.

## A19 (T9, 2026-12-25): Owner review: The frame is held at nothing; the answer it asks for is bounded

**Question:** The task asks for 0 bytes "on every thread of the frame" with every tool open. Which threads
are those, and is the thread that answers the tools' queries one of them?

**Options:** count the thread that draws alone, which is the one thread a frame of the tools runs on and the
one a dropped frame comes from; or count the simulation thread too, which writes the answers the tools ask
for and so does work a frame caused.

**Chosen:** the frame itself is held at exactly 0 bytes with the inspector on a page of a million-row store,
32 plots filling and the profiler listing 200 systems. The thread that writes the answers is not a thread of
the frame - the frame never waits for it - and that it allocates per answer was taken on when the state query
was built (T3 measured 451 bytes for a small query and left that cost under a kibibyte a query). Measured
here, a page of a metric series costs that thread 4,560 bytes, three runs
agreeing (1,073,744 bytes over 236 answers; 1,090,168 over 239; 1,062,784 over 233). The test now holds it
under 8,192 bytes an answer, so it cannot grow quietly.

**To change it later:** making an answer cost nothing means writing the state JSON without the per-answer
objects the writer takes; the test's ceiling would come down to 0 and nothing else would change.
