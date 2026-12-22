# Data binding: generated view models, filled from publications, that widgets find by name

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; approved by the owner 2026-12-22 (approved the epic's children together, with Claude's recommendations; reviews decisions after the fact)
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Screens that show live game values
**Summary:** Widgets can point at a game value by name and stay up to date while the game runs, without slowing it down. Buttons can send orders to the game, and events in the game can reach the screen.
**You'll get:**
- Tables and labels that follow the running game by themselves
- Buttons that send real orders to the game
- A clear error when a screen asks for a value that doesn't exist
- Mods can show their own values in the same way

## Why
Screens need live values, and later screens defined in files need to find those values by name. Neither
exists: today a view reads a publication row by row in code. Reflection is ruled out (the build games ship
as forbids it), so a source generator writes the lookup. This is child 3 of the epic
(`work/m5-game-ui-tools/goal.md`, *Breakdown*); it implements the binding part of design section 10 and the
presentation end of commands and events in section 4.7.

## Dependencies
**The generator tasks start at once.** They need nothing that is not on `main`. Two parts wait:

- **List properties feeding a table** wait on `m5-table-spike` reaching `main` (`RowSource`, `ReportChanged`).
- **Binding widgets, and a button's command,** wait on `m5-widgets` reaching `main`.

`m5-widgets` waits only on `m5-layout-tree`, not on this goal, so there is no circle.

**On `main` and used here:**

| Child | Real types |
|-------|------------|
| `m1-determinism-analyzers` | `src/Economicon.Analyzers`, wired into every project by `quality/Economicon.props`; `PartialTypeSource`, and `ByteFormatGenerator` with `ByteFormatRefusal` as the pattern for diagnostics |
| `m4-publication` | `PublicationDeclaration`, `PublishedColumn`, `IPublicationWriter<T>`, `Publication<T>`, `PublicationHandover<T>` (`ReaderWaits`, `SimWaits`), `IViewBuffer<T>` |
| `m4-game-host` | `GameHost.OpenView<T>`, `ViewLease<T>` (`Tick`, `Rows`), `QueueOrder`, `SessionPort`, `HostFrameReport.RefusedOrders` |
| `m2-commands-events` | `ModuleBuilder.AddOutboundEventType<T>`, `WorldEvent<T>.OutboundLastTick`, `CommandRejected` |
| `m2-play-sessions` | the play session behind `SessionPort` |

**Shaped differently from what the epic assumed. This goal deals with each one:**

- **This is the third generator, not the second.** `ByteFormatGenerator` and `LogMessageGenerator` exist. The generator risk is lower than the epic says, so the spike is one short task.
- **Publications are whole copies, not lists of changed rows.** A frame may also skip ticks. The view model must find what changed by comparing the new copy with the one it holds.
- **Publication columns are whole numbers and `Fixed64` only.** There is no text column. Text in a view model comes from the presentation side: a lookup by ID, or a value set by presentation code.
- **One publication has one reader.** Two widgets over one publication share one view model.
- **Nothing carries outbound events to a frame.** `OutboundLastTick` is a span the simulation thread may read until the next advance, and `SessionPort` has no hook after a tick. This goal adds the hand-over.
- **`Economicon.Host` and `Economicon.UI` do not reference `Economicon.Sim`** or each other. `WorldEvent<T>` is therefore copied by a callback the game's composition code supplies, not by the host itself.

**Clearing a wait.** Merge `origin/main` into the goal branch first. If the dependency is still absent, mark
the task blocked with "waits on `<child>` reaching main" and go on. It is not an owner question. If only
waiting tasks remain, status.md says `slowed`.

## Done when
- [ ] **The generator writes the view model.** A partial type marked with one attribute gets properties found by name and by index with their kind (text, whole number, `Fixed64`, truth), a change version for each, commands by name, and list properties usable as a table's `RowSource`. Generator tests compare the generated source, and prove that an edit elsewhere does not regenerate it. No reflection; the build games ship as compiles without a trimming or AOT warning.
- [ ] **Misuse is a build error.** Each refusal (unsupported property type, two names alike, type not partial, and every other the generator makes) has a diagnostic ID in `AnalyzerReleases.Unshipped.md`, points at the offending line, and has a test.
- [ ] **View models follow publications without waiting.** With the simulation on its own thread, a test shows changed values on the first frame begun after the publication and reports only rows whose values changed, including when the frame skipped ticks and when rows are added or removed. `ReaderWaits` and `SimWaits` stay 0.
- [ ] **Widgets bind by name.** Text, checkbox, list and table bind to properties by name; an unchanged value causes no layout work, by count; an unknown name or a wrong kind is an error naming the view model, the name asked for and the names it has. File and line come with layout files.
- [ ] **A button's command arrives.** An injected click on a bound button queues its command through `GameHost.QueueOrder` in the first frame begun after the click, and a test reads the effect from a later publication. A full queue is reported in `HostFrameReport.RefusedOrders`, not thrown out of the click.
- [ ] **Outbound events reach the frame.** Events published in several ticks between two frames all arrive, in tick and publish order, exactly once, each with its tick. When the fixed buffer is full the simulation does not wait: the overflow is counted in the host's report and logged once per episode. A test covers `CommandRejected`.
- [ ] **A mod generates its own view model.** `TestMod.Presentation` marks a view model over `FloorModule.WarmthView`, binds a table to it, and a test reads the mod's values from the laid-out cells.
- [ ] **No allocation, and counts hold.** Allocation tests on a small `bind-load` prove 0 bytes per tick and per frame after warm-up; rows re-laid out equal the changed visible rows. The full gate is green in `economicon` and in `tradegame-game` unchanged; CI is green on all three systems. The summary states full-gate time before and after, and lists every held measurement as open.

## Scope
**In:** the view-model attribute and generator; change versions; list properties; filling from publications;
binding text, checkbox, list and table by name; a button's command; outbound event hand-over; `bind-load`.

**Out:** binding from layout files, with pack, file and line in errors (`m5-layout-files`); `{name}`
placeholders in text (`m5-themes-text`, which reads properties through this goal's lookup); chart series
(`m5-charts`, likewise); text fields writing back (`m5-keyboard-text-entry`). Also out: expressions or
converters in bindings, two-way binding to simulation state, view models nested in view models, binding by
reflection at runtime, live reload.

## Decisions already made
- **A source generator, no reflection.** The build games ship as forbids it, and names resolve once, to an index, when a widget binds. No string is looked up per frame.
- **Presentation never writes simulation state.** Values come from publications; the only way back is a command. A checkbox shows the published value, not the one the click hoped for.
- **Neither thread waits for the other.** Not for values, and not for events.
- **View models live on the frame thread** in assemblies with no simulation tier, and are never saved or hashed. The generator refuses a type in a tier L or A assembly.
- **The attribute lives in `Economicon.UI`.** Generated code uses only public API, so a mod's assembly generates the same way.
- **Names in code are the names in files.** The generator uses the property's name unless the attribute gives another. Names are compared by ordinal, never by culture.
- **Change detection matches the table's.** List properties report changed row ranges through `RowSource.ReportChanged`, whose per-row change counts the spike measured as the cheapest option.
- **No new package.**

## Approach
Six to eight tasks, in this order:

1. **Generator spike:** one hand-marked type, one property, one command, found by name. Prove incremental caching and an AOT compile before widening it.
2. **Generator in full:** kinds, versions, commands, refusals and their diagnostics.
3. **Outbound event hand-over** in `Economicon.Host`. It needs no widget, so it fills the wait.
4. **List properties and taking a publication:** compare new rows with the held copy, report changed ranges. Waits on `m5-table-spike`.
5. **Binding widgets by name.** Waits on `m5-widgets`.
6. **Button command end to end,** from injected click to published effect. Waits on `m5-widgets`.
7. **The mod's view model, a small `bind-load`, allocation tests** and the gates.
8. **Held:** timing, baselines and scene registration (see *Performance*).

**Finding changed rows.** 10,000 rows × 8 columns is about 640 KB per copy, so a compare of whole rows as
bytes fits in 0.5 ms on paper with little to spare. Compare at least: row bytes on the frame thread; and
marking rows in the `IPublicationWriter<T>`, which runs on the simulation thread and has its own 0.5 ms. A
mark made on the simulation side must survive a skipped tick. Rows are plain unmanaged structs; padding
bytes must not cause false changes.

**Rows that move.** When entities are added or removed, row positions shift. Show changes by position
first, which is always correct, and record how many extra rows that reports. Keep an ID column available so
`m5-widgets` can hold a selected row.

**Events.** Add an optional callback to `SessionPort`, run on the simulation thread after each completed
tick, and a fixed-capacity single-producer single-consumer buffer per event type that the frame drains.
Loss is only possible when frames stop for longer than the buffer lasts. The recommendation taken: keep the
oldest events, drop the newest, count the drops. Log it as an "Owner review:" assumption.

**Considered and not taken:** `INotifyPropertyChanged` with string names (allocates per change); a changed-row
list built by the simulation for every publication (`m4-publication` chose whole copies, and every reader
would pay).

## Performance
Scene `bind-load`: a view model of 10,000 rows × 8 columns published from 10,000 entities, 1,000 rows
changed per tick. Budgets from the epic, on the owner's PC in Release. None may be loosened.

| Side | Budget |
|------|--------|
| Simulation, added cost per tick | median ≤ 0.5 ms, 0 bytes |
| Frame that takes a publication | median ≤ 0.5 ms, 0 bytes |
| Waiting | the frame waits 0 times |
| Work | rows re-laid out = changed visible rows (count) |

**Measured now:** allocation tests, the wait and row counts, and a small-size functional run in the test
suite with the simulation on its own thread.

**Held until the owner lifts the pause on heavy performance work:** every timing on his PC, every baseline,
and adding `bind-load` to the `presentation` suite of `econ bench` (which also waits on `m4-frame-bench`,
held for the same reason). These are the last task or tasks and stay blocked with that reason. No agent runs
them early, and none is ever counted as passed. Comparing two implementations with a short local
microbenchmark is allowed; a full-size run is not.

**Merging without them.** When everything else is done this goal can finish and merge. The summary then
lists each held measurement as an open follow-up with its command and budget. That is a deferral, not a pass.

JSON output includes view-model changes applied per frame, rows compared, and rows re-laid out.

## Moddability
A mod's presentation assembly uses the same attribute, generator and binding calls as the engine, over its
own publications, commands (`NamespacedId`) and outbound events. The analyzer project must reach a mod's
build the way the byte-format generator already does. `TestMod.Presentation` proves it. View models are code,
so a data mod cannot add one; it can choose which values a screen shows once layout files exist.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** attribute names and arguments; shape of the generated
code; version scheme; how changed rows are found; event buffer capacity and its default; how a command's
payload is written (follow `ActionCommands.Add`); diagnostic IDs; where the by-name lookup type sits inside
`Economicon.UI`.

**Owner decides (park in questions.md):** loosening any budget; a new package; a departure from the design
document. For any other significant trade-off take the recommended choice, log it in questions.md as
`A<n> (<task>, <date>): Owner review: ...`, and carry on.

## Owner files this goal may change
None. Declared public API files, `AnalyzerReleases.Unshipped.md`, project wiring, tests and settings are
agent changes with a recorded reason.

**Areas this goal owns:** the view-model generator in `src/Economicon.Analyzers` and its tests; view models
and binding in `src/Economicon.UI` (new files); the event hand-over in `src/Economicon.Host`; `bind-load`.

**Shared at the same time:** `m5-layout-tree` also edits `src/Economicon.Host` (`ViewFrame`) and
`src/Economicon.UI`. `m5-widgets` owns the widget types: add binding beside them, and change a widget only
where it lacks a setter. Keep both sides of `PublicAPI.Unshipped.txt` conflicts. `testmods/TestMod.Presentation`
is touched by every child: put this goal's part in its own file.

## Risks and unknowns
- **Generator quirks.** A generator that is not incremental slows every build in the repo. The spike tests caching first, and the summary's gate time shows any cost.
- **Comparing 640 KB per tick** may use most of the 0.5 ms. Timing is held, so record bytes compared and the short microbenchmark, and state the margin in the summary.
- **Scattered changes.** 1,000 changed rows may be 1,000 ranges. The spike showed range lists are slow to search; report into change counts, never into a list.
- **Events outlive their data.** `OutboundLastTick` is replaced by the next tick. Copy inside the callback; never keep the span.
- **Waiting on `m5-widgets`.** Tasks 5 and 6 may sit blocked. Tasks 1 to 4 are useful on `main` by themselves.

## How the owner will check it
- `pwsh scripts/check.ps1 -Full` is green.
- The summary shows a test picture of a table following a running world, with generated values and neutral colours.
- After the pause is lifted: `econ bench` shows `bind-load` inside the budgets above.
