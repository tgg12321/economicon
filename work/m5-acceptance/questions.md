# Questions for the owner

## A1 (T3, 2026-12-26): Owner review: The nightly checks stay red until you run the record-taking job once

**Question:** The nightly job judges every drawn scene against a record taken on the hosted machines
themselves. Adding the eight interface scenes to that inventory adds eight rows with no record yet, and a row
with no record counts as one failure. How should this goal land them?

**Options:**

- Add the scenes and leave their records to the owner's one dispatch of the nightly workflow's
  `record-presentation-baselines` input, which measures the whole inventory as many times as a record takes and
  hands back `benchmarks/runner-baselines.jsonl` as an artifact to commit. This is exactly what
  `work/m4-frame-bench/summary.md` did for the eight rows already there ("The nightly checks stay red until you
  run the record-taking job once and keep its file"). An agent cannot run it: a workflow dispatch is outside the
  `gh` set agents may use.
- Hold the interface scenes out of the nightly inventory until the records exist. That leaves this goal's
  *Done when* item on nightly rows unmet and nothing to record against, since the records are taken by the very
  job the rows would be in.
- Let a row with no record pass. That would mean loosening the nightly judgement, which is the owner's to
  decide and which this goal's *Scope* rules out.

**Chosen:** The first. The scenes go into the inventory with the nightly policy on them, the scheduled nightly
stays red on the missing records until the owner runs the recording dispatch once and commits the file it hands
back, and summary.md says so under *Before you merge* with the command. The check workflow, the full gate and
the goal's own CI are unaffected: the nightly is a scheduled workflow of its own.

**To change it later:** Removing a scene name from the inventory and its committed record lines; the records
themselves are history and are never written over.

## A2 (T2, 2026-12-26): The scene scrolls and sorts the table by asking the table, not by a pointer

**Question:** The `ui-frame-load` shape asks for one frame that holds a continuously scrolling table, a
re-sort once a second *and* an open tooltip. `WidgetTree.ScrollBy` and `WidgetTree.SortBy` each report a
pointer frame over the widget they act on (`src/Economicon.UI/WidgetTree.Driving.cs:136` and `:167`), so a scene that drove
the table that way moved the only pointer off the chart on every frame and the chart's note never opened
(observed: `noteOpen: false`, `millisecondsHovered: 0`, `under: "samplescreen:spread"`). How should the scene
drive the scroll and the sort?

**Options:**

- Drive them through the table widget's own surface: `TableWidget.ScrollOffset` and `TableWidget.SortBy`.
  That is what `DrawnTableLoad` and `TableLoad` already do, it runs the same layout, rebuild and sort work a
  wheel turn would, and it leaves the pointer resting on the chart, so the note is open in the measured
  frames as the shape asks.
- Keep the wheel and the header press and give up the open tooltip. The shape names the tooltip, so the scene
  would not be the shape the epic gives.
- Alternate: rest the pointer on the chart for some frames and scroll on others. The measured frames then
  differ from each other, and no frame carries the whole shape; the counts and the zero-byte claim would each
  cover only part of the window.

**Chosen:** The first. The scene is a load, not an input test: what it has to exercise per frame is the
table's scroll and re-sort work and the note's own drawing in the same frame, and both widget calls do exactly
the work the pointer path would reach. Pointer input over the table is covered by the widget and control tests
of `m5-widgets` and `m5-ui-control`, which this goal does not touch.

**To change it later:** The scene would need two pointers, or the tree would need a scroll and a sort that
report no pointer frame; nothing else in the scene or its tests depends on the choice.

## A3 (T2, 2026-12-26): The scene's rows all change each tick, above the shape's thousand

**Question:** The shape asks for a 10,000-row table with 1,000 rows changing per tick. The scene composes the
sample screen's own simulation (`SampleEntries.Move`), which moves all 10,000 rows every tick. Should the
scene publish the sample's world as it is, or hold a tenth of it back?

**Options:**

- Compose the sample's world unchanged. Every frame that takes a publication then applies 10,000 changes
  rather than 1,000, which is ten times the binding and row-rebuild work the shape names, so the zero-byte
  and count claims hold over a strictly harder frame than asked.
- Add a thousand-row variant of the sample's movement for the scene alone. That is sample content written for
  a load scene, which no game or mod reaches, and it makes the scene's table a different table from the one
  the sample ships.

**Chosen:** The first, and the report says what it did: `viewModelChangesApplied: 10000` on a publication
frame is in the scene's one JSON object, so the harder load is visible rather than implied. The timing budgets
of T3 are measured against this same scene, so they are measured against the harder load too.

**To change it later:** A tick count or a row count on the sample's own movement system, and new numbers for
whatever the nightly recorded against the scene by then.

## A4 (T4, 2026-12-26): Owner review: The in-game console runs only what a frame can answer on its own

**Question:** The milestone asks that the console run a command a module registered and a method of the
control API in the one driven run. The engine already runs both through one registry
(`Economicon.Session/ConsoleRegistry.cs:33`), and a world under `econ serve` does exactly that
(`src/Economicon.Cli/ServedWorld.cs:47`). The one program that composes the tools over a *running* screen is
the sample scene, where the console is a game-written `ConsoleRun` that until now took one line and refused
every other, saying why: "A run's world is advanced on a thread of its own, so nothing here reads it"
(`samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs`). What should the console of a driven host run?

**Options:**

- **Only what a frame can answer on its own.** The console's lines run on the thread that draws, inside the
  frame the tools are drawn in: `ScreenReads.Drive` lodges a click and the frame thread serves it inside
  `GameHost.NextFrame`. Every method that reads the world waits on the simulation owner through
  `DrivenTicks.PumpUntil`, which **draws frames while it waits** (`src/DrivenHost/DrivenTicks.cs:273`), so
  calling one from inside a frame re-enters the draw; and a module's console command "runs on the host's own
  thread between ticks, so it may read the world's stores" (`ModuleBuilder.Console.cs:19`), which on the frame
  thread is a race with the tick. So the console is given the methods whose whole answer is the host's own
  counters - `world:tick` and `host:frame` - plus the command the sample's module registered, which is
  submitted and not read, and refuses every other line by name.
- Run the whole registry from the frame thread anyway. Smaller to write and silently wrong: a line reading a
  store races the tick, and a line waiting for a frame stalls the run for the five seconds of
  `ScreenControl.PatienceSeconds` and then throws.
- Make the console asynchronous, the way the inspector already is: a line is queued for the simulation owner
  and its answer reaches the transcript a frame or two later (`StateQueries.Ask`/`Answer` is the pattern, and
  `GameHost.QueueStateCopy` the nearest existing seam). That is the design that lets a driven host run the
  whole registry, and it is a feature of its own: a new queue-and-read pair on `GameHost` and
  `SimulationDriver`, a change to what `ToolsScreen`'s `ConsoleRun` contract promises, and every composition
  of the tools rewritten against it.

**Chosen:** the first. The goal's own *Done when* item asks that each developer tool be "driven through the
control API in one CI test", and the console now is: `.github/ui-acceptance.ps1` types a line into
`economicon.devtools:console-entry`, clicks `economicon.devtools:console-run` and reads both answers out of
`economicon.devtools:console-transcript` - the module's command and the JSON `world:tick` answers a client.
What the registry can run end to end is already proved by
`RunConsoleEntriesTests.RunningAnEntryFromTheConsoleAndFromTheControlApi_AnswersTheSameForAMethodAndForAModsCommand`
and `ServedConsoleTests`, so nothing of the epic is unproved; what is left open is only that a *windowed* run's
console reaches the same breadth. `HostControl.TheMethodsAFrameAnswers` holds the list, and
`ConsoleOverTheSampleTests.TheConsole_GivenALineNoFrameCanAnswer_RefusesItRatherThanReadingTheWorldOrDrawing`
pins the refusal so nobody widens it by accident.

**To change it later:** the asynchronous console above. Nothing written here blocks it: the console keeps its
own small list, and a queue-and-read seam would replace that list rather than work around it. Listed in the
summary as a follow-up.

## A5 (T5, 2026-12-26): A jump reads as landed on the recording's own state from the playback's own stop line

**Question:** How does one driven run show that the tick the replay scrubber jumped to holds the state the
recording recorded there, when the client driving it is a shell script and the recording is a binary file?

**Options:**

- *Read the playback's own stop line.* The engine's playback compares every checkpoint it plays against the
  hash the recording holds for that tick and stops with a sentence naming the tick and both hashes where one
  differs (`src/Economicon.Persistence/ReplayScrubStop.Of(ReplayDifference)`); the panel shows that sentence
  on `economicon.devtools:scrub-stop` and the run reports it as `scrubbing.stopped`. A jump that landed at
  the tick asked for with both of those empty is the world standing at the recorded state of every tick the
  playback walked through to get there. The recording of a scrubbing run of the sample checkpoints every one
  of its 32 ticks, which is what `ScrubbedRecordingOfTheSampleTests` reads a single tick's hash out of.
- *Read the recording file from the script.* `replay.erpl` is a binary format (`docs/formats/replay-file.md`),
  so a shell script would have to decode it, and no shipped verb prints a recording's hash at a tick:
  `econ replay --json` gives the final hash only, and it cannot play this recording at all - it knows the
  engine's modules (`ModuleCatalog.OfTheEngine`) and the recording names the sample's own.
- *Add a hash to the scrubber panel or the run's report.* Rejected: new interface for one check, which this
  goal's scope puts out, and the stop line already carries the comparison.

**Chosen:** the stop line, with two jumps whose hashes must differ (the recorded recolour at tick 16 lies
between them, so a jump that went nowhere cannot read as one that landed) and a tick past the end refused by
the panel's own sentence, which is a panel that is reading the recording it opened. The typed assertion
against a single tick's recorded hash stays where it already is,
`ScrubbedRecordingOfTheSampleTests.TheScrubber_TakenForwardAndBackByWidgetId_LeavesTheHostHoldingTheRecordingsOwnStateThere`.

**To change it later:** a hash per tick in the run's JSON report, and one more comparison in the script.

## A6 (T5, 2026-12-26): The driven run shows the tunable landing at a tick; the command log stays its own test

**Question:** The task asks the driven run to show a tunable set from the panel arriving as a command at the
next tick *and standing in the command log*. A run of the sample writes no command log - its session is built
with none (`samples/SampleScene.Run/SampleSceneRun.TheSessionOver`), and only the recording a scrubbing run
makes of itself writes one. Where is the command-log half shown?

**Options:**

- *Leave it where the engine already proves it.* `TunablesFromTheToolsTests.SetTunable_TypedIntoTheConsole_IsInTheRunsCommandLogWithTheValueThatWasSet`
  reads the run's own `commands.ecmd` back and finds the engine's set-tunable command carrying the value the
  tools set, and `TheSetTheConsoleMade_PlaysBackToTheSameHashAtTheSameTick` replays it. Both are the same
  path the panel submits through (`SampleTunables.Submitting`, the host's `ActionCommands` onto
  `Tunables.CommandType`). The driven run then shows the half no per-tool test can: the panel itself, by
  widget ID, setting a tunable whose value the world takes at the tick after the set and not while it is held.
- *Give the sample's controlled run a command log* and read it in the script. Against it: a binary log a shell
  script cannot read, a new option on a sample program for one check, and a clash with the file a scrubbing
  run's recording already writes into its run folder.

**Chosen:** the first. The world's own value is read through the engine's `engine:tunables` store over
`world:query`, not off the panel's listing, which says what the run was last told to set; held at a tick the
world still reads 8, and the one tick the panel's own Step button runs leaves it at 1. A set that reached the
world beside the command path would show the new value with no tick run at all.

**To change it later:** a command log on the sample's controlled run and a reader for it.

## A7 (T7, 2026-12-26): econ info says which files declare an assembly's public API, not where they are

**Question:** The epic's Visibility item asks `econ info --json` to list `Economicon.UI` and
`Economicon.DevTools` with "their declared public API files". A shipped binary has no repository beside it and
no copy of those files, so what can the JSON hold?

**Options:**

- *The file names each library declares its API in*, written as a list on the assembly's own line
  (`"publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]`). Design section 12 gives every public
  engine assembly the same two files, beside its project, so the names together with the assembly name are
  enough to find them in a checkout; `DeclaredApiFilesEconNamesTests` holds the names to the files that really
  sit beside each project, and the program's own line carries no such field because nothing compiles against
  econ.
- *Embed each file in its assembly* and list the resources. It would make the surface readable from a shipped
  build, and it costs ship size: `Economicon.UI`'s own declaration is 139 KB beside a 477 KB assembly, 29 %
  more for a file a player never reads.
- *Stamp the names in as assembly metadata at build time* and read them back by reflection. It cannot go stale
  at all, and it puts the one output two builds are compared byte for byte on (`InfoCommandTests`, the
  `native-aot` job's `cmp`) behind attribute trimming in the NativeAOT publish, where a stripped attribute
  would read as a missing field on one build and not the other.

**Chosen:** the first. It is the only one of the three that costs a shipped game nothing and keeps the JIT and
NativeAOT outputs identical by construction, and the test above is what keeps the names true: a renamed or
removed declaration file fails it.

**To change it later:** the embedded-resource option is a one-line item per project plus the listing; nothing
written now stands in its way, because a reader takes the field as a list of names either way.

## A8 (T7, 2026-12-26): Owner review: The game's gate is read from its own daily run, four hours short of the last child

**Question:** The epic's last item is that `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` built
against engine `main`. Nothing in this repository can run that gate, and `gh workflow run` is outside what an
agent may do, so the row rests on a run that already exists. The newest one checked out engine `main` at
2026-12-26 13:00 UTC, which was `ce2d5504` - about four hours before `m5-replay-scrubber` reached `main` at
`eb705202`. Is that run the row's evidence, or does the row stay open?

**Options:**

- *Answer the row on that run* (`tgg12321/tradegame-game#51951166843`, GREEN in 39.8s, engine `ce2d5504`,
  game `ea0ed964` unchanged), and say in the record exactly which engine commit it tested and what came after.
  The game's gate runs against engine `main` every day at 13:00 UTC, so the run that covers the whole
  milestone arrives the night after this goal merges, before anything is built on top of it.
- *Leave the row open* and name it in the summary as a follow-up. Against it: the row is an item of the epic,
  so a follow-up would say the milestone is accepted with one requirement unproven, and no work of this goal
  could close it - the run it needs cannot exist until after the merge.
- *Ask the owner to dispatch the game's workflow* against engine `main` now. It would answer the row fully
  today, and it is a question that parks a task for a run that the schedule performs by itself.

**Chosen:** the first, with the gap stated in the record's result and in this summary rather than hidden in a
verdict. What the engine changed in those four hours is one milestone child: the declared public API gained 88
lines and replaced two (`ConsoleEntry`'s constructor and deconstructor and `DeveloperConsole`'s constructor,
each with one optional member added), so a game compiles against it unless it deconstructs that record
positionally.

**To change it later:** read the next scheduled run of the game's gate and write its id into row 11; nothing
else moves.
