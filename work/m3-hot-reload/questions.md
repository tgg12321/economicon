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
