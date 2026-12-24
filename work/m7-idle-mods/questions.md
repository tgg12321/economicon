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

## A3 (T3, 2026-12-23): The mod's one rate is a constant in its code, not a number in its pack
**Question:** The mod's heap grows by a fixed amount each tick. Should that amount live in the mod's pack
data, so a player can change it without rebuilding the mod, or as a constant in the mod's code?
**Options:** (a) A def type of the mod's own, registered through `IModule.RegisterDefTypes`, with the rate in
`pack/defs/`. This is the moddable shape (.claude/rules/moddability.md), but `econ content validate` builds
its def types from the host's modules before a pack's code is read
(`src/Economicon.Cli/ContentCommand.cs:78`), so a def of a type only the mod brings is a fault: the mod's own
`ContentCheck_OfTheBuiltPackBesideTheGamesPack_AcceptsBoth` would fail, and the engine fix that is needed is
its own piece of work. (b) An engine tunable (`ModuleBuilder.AddTunable`), which lives in the world's tunables
store and is hashed and set by a command - but it needs the engine's tunables module named in every scenario
that loads the mod, which is a second thing to get right for a number nobody changes yet. (c) A named public
constant in the mod's code, with its unit and its bound in a comment.
**Chosen:** (c). The mod's *content* is already in data (the scrap good in `pack/defs/goods.json`); the rate
is the one number its own mechanism needs, no goal item asks for it to be data, and nothing in the repo reads
it from outside. The engine gap under (a) is written down as a follow-up in progress.md.
**To change it later:** Add the def type and move the rate into `pack/defs/`, once `econ content validate`
reads a pack's own def types; the mod's store and system do not change.

## A4 (T5, 2026-12-23): The thread sweep runs the scripted run of both mods, not the bots' long one
**Question:** Which run of both mods has to give the same hash at 1, 2, 8 and 32 worker threads: the
scripted scenario, or the hundred thousand ticks the bots play of that scenario's world?
**Options:** *The scenario (chosen).* It is the run with a hash to compare at all: `econ run` records a
checkpoint trail and a replay, so the four thread counts and the record-and-replay check are the same
comparison over the same file, and that comparison is what CI then repeats on three systems. Six runs of
2,000 ticks take 6 s on the owner's PC. *The bots' run.* A bot plays in-process, so a hash of it would have
to be taken by the test rather than by the engine's own trail, and four of them at a hundred thousand ticks
each would be the one slow case that costs minutes on a hosted runner, over the same systems and the same
stores the scenario already covers. The bots' run is what proves the world holds up for a run's length;
splitting its work over thread counts is what the scenario proves.
**Chosen:** the sweep is over the shipped scenario, at its own 2,000 ticks, in
`Run_OfTheScenarioTheModShips_EndsOnOneHash_AtOneTwoEightAndThirtyTwoThreads`; the bots' hundred thousand
ticks run with the rules checked every tick and are held to never going backwards.
**To change it later:** a test that plays the bots' run at each thread count would need a deterministic bot
schedule and a hash taken in-process; nothing of the mods or the scenario would change.
