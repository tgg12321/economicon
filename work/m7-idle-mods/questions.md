# Questions for the owner

No question is parked: both tasks that could not start are waiting on other goals reaching `main`, not on an
answer. The assumptions below were taken at planning time and can be reversed.

## A1 (T1, 2026-12-23): The game's own test mod grows into the mod you can copy
**Question:** Does this goal's data mod grow out of the mod the game's rules already ship, or is a second
data mod folder added beside it?
**Options:** The mod the rules goal shipped already adds a good, a recipe, a workshop kind and an upgrade and
changes prices, is written the way a player's mod would be, and a committed scenario already proves its
changes in a run; everything still missing is the readme, the restyle and the language. A second folder would
duplicate all of that, and the pack test that walks the sample data mods assumes one dependency per mod.
**Chosen:** Grow the existing mod. T1 adds what is missing instead of writing a near-copy, so there is one
data mod to read and one to keep working.
**To change it later:** Copy the mod's folder, give it a new ID and point the scenario and the readme at it.

## A2 (T4, 2026-12-23): Owner review: a mod's command is answered from outside the running game
**Question:** The goal says the mod with code adds a console command, and there is no in-game console yet.
How does the mod's command become reachable?
**Options:** (a) Wait for the console goal: it is not planned, so this goal item would never be met.
(b) Let the mod's own game code answer it: nothing outside the game could call it, and the console would have
to be taught about it again later. (c) Let a module register a named command that the control API already
answers from outside the game, which is the one registry the console goal says it will run its console over.
**Chosen:** (c), as a small engine addition with its own test, which is what the goal's *Decisions already
made* ask for when a mod cannot reach something. It costs a declared public engine API.
**To change it later:** The console goal would absorb the registry; a different shape there means moving the
mod's one registration and the engine test that covers it.
