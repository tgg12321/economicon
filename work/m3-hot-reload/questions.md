# Questions for the owner

No questions. The open technical items are decided inside the tasks that make them (plan.json, T1 to T4 and
T7 each open with a decision record) and are listed below as assumptions as they are decided.

## A1 (T3, 2026-12-18): A changed file takes effect in the one game world you point it at

**Question:** When several running worlds were built from the same content, which of them does one reload
change?
**Options:** Change every world that shares the content, from outside their turn loops, which would have two
worlds reading different content halfway through the same turn and give different results on different
machines; or change only the world the reload was sent to.
**Chosen:** Only the world it was sent to. The old content is never altered, so every other world keeps
reading exactly what it loaded, and anything running several worlds reloads them one at a time.
**To change it later:** Nothing in the saved format would change; a caller that wants all of them sends one
reload per world, which is what the game's own tools will do.

## A2 (T3, 2026-12-18): The game remembers a content change as an instruction, not as a copy of the content

**Question:** How does the recorded instruction that changes content name the content it is going to put in
use?
**Options:** Put the whole of the new content into the recording, which would need a second file beside it, a
new format for it, and content loading in the middle of a replay, none of which this goal covers; or hold the
prepared content in the running world and have the instruction name it by a number and a short signature.
**Chosen:** The instruction names it. Each line of the recording stays tiny, the change itself costs a single
assignment, and a replay, which has the instruction but no prepared content, refuses it instead of guessing,
which is the behaviour the last task of this goal needs.
**To change it later:** The shape of that line would change, so a replay or a save made before the change
would need converting; while the goal is open it costs nothing.

## A3 (T4, 2026-12-18): Owner review: the engine's own program gives the collector half the computer's cores

**Question:** A reload's background loading makes the garbage collector work, and with the collector set up
the way .NET sets it up by default, one of its collections stopped the simulation for 20 ms - above the limit
of 13.9 ms the goal sets for the longest step. How should the engine's program be set up so that loading
content in the background never stops the game for that long?
**Options:** Ask you to raise the limit, which the rules do not allow and the measurements say is not needed;
make the loader do less work, which is a goal of its own and would help at any setting; switch the collector to
a lower-latency mode, which was measured and did not help; or give the collector half as many working threads
as the computer has cores, so it stops competing with the eight threads the simulation is using.
**Chosen:** Half the cores. Over eight measured runs no step passed 3.4 ms, against the limit of 13.9 ms, and
a reload still puts the new content in use under a second after the file is saved. Every other speed
measurement in the engine stayed inside its budget. The full reasoning, the measurements at seven settings and
why this is marked for your review are in progress.md under "how many heaps the collector gets in the engine
host".
**To change it later:** one number in two files and one speed measurement re-recorded. A game built on the
engine chooses its own setting; nothing in the engine itself depends on this one.

## A4 (T4, 2026-12-18): The measured save happens on a thread of its own, never on the one running the game

**Question:** The scenario has to save a file, wait for the watcher to notice it and load the new content in
the background, all while a world of 100,000 entities keeps ticking. Which thread does each of those on?
**Options:** Do the save and the watcher's polling inside the tick loop, between ticks, which is simple but
makes the tick wait for the file system and so measures the file system in the tick times the goal budgets;
or give the scenario its own thread for the save, the watcher and the background load, and let the tick loop
only raise a flag telling it when to start.
**Chosen:** Its own thread. The tick loop sets one flag and never blocks, which is exactly how a game runs a
reload, and the tick times then measure the simulation under a background load rather than the disk. The
waiting thread uses a spin-wait with a one-minute cut-off, the repo's substitute for a banned sleep, so a
scenario that never sees its save fails instead of hanging the suite.
**To change it later:** the scenario's own code; nothing outside it would change.
