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
