# Questions for the owner

## A1 (T6, 2026-12-28): Owner review: the planet gets a second measured shape; the one you have is left alone
**Question:** Should the measured shape in which another thread prepares the records replace the planet
measurement this machine already has a stored baseline for, or stand beside it?
**Options:** Change the one scene so the records are prepared on another thread - its numbers then move, its
stored baseline no longer describes it, and recording it again is re-recording a baseline, which is the
owner's decision and never an agent's. Add the new shape beside it and leave the old one measured as it is -
the two rows read side by side are the evidence that moving the work helped, the old row keeps watching the
old path, which goal.md keeps working for existing callers, and the new row's first baseline is a new entry
rather than a changed one, as the planet's own row was when it was first recorded (work/lit-planets, T8).
**Chosen:** The new shape stands beside the old one, with a baseline of its own recorded from five runs. No
stored number is overwritten and no budget moves: the new shape is held to the same budget as the old.
**To change it later:** One scene and one baseline row to remove, and a line out of `benchmarks/speed-scenes.md`.
Nothing in the engine or its tests depends on which of the two shapes exists. If T6 finds that the new shape
cannot be measured without the old row's own numbers moving, that is a question parked for the owner instead.

## A2 (T2, 2026-12-29): A planet's records can be handed over without the frame waiting for them
**Question:** What is the hand-over called, and how does the caller learn when its own memory is free again
and when the replacement has arrived?
**Options:** One flag for both, as `Replace` has today - simplest, but the caller cannot refill its array
until the whole journey is over, which costs it four frames in five at the planet's measured pace. Two flags,
`IsPreparing` for the reading of the caller's memory and `IsReplacing` for the whole thing - the caller gets
its array back as soon as the engine has its own copy and can fill the next world while this one is carried;
one more member on the type. A task to await, as `Mesh.UpdateAsync` gives back - familiar, but a task a frame
allocates is the thing this goal exists to remove (measured: 442 bytes a replacement).
**Chosen:** `ReplaceOffTheFrame`, with `IsPreparing` and `IsReplacing` beside it and no task. The name says
the one thing that distinguishes it from `Replace`, and the two flags are what make the documented moment -
"your memory is yours again" - something the caller can act on rather than only read about.
**To change it later:** A rename reaches the declared public API file, the guide and whatever game code has
taken it up; the two flags could be collapsed into one without touching the mechanism, only the callers that
refill early.

## A3 (T2, 2026-12-29): A cell the planet cannot draw is reported back instead of stopping the game
**Question:** How does a bad record found off the frame's thread reach the caller, when there is no call left
to throw out of?
**Options:** Let the exception leave the pool thread - it would take the program down, which is never right.
Log it and carry on - an agent reading the log would see it, but the caller could not act on it and the set
would look as if nothing had happened. Hold the reason on the set as `Refusal`, cleared when the set next
takes a replacement - the caller reads it, the set goes on drawing what it holds, and the cell is named
exactly as `Replace` names it, because it is the same check that produces the message.
**Chosen:** `Refusal` on the set. The message comes from the same `CellRecord` check both paths use, so the
two ways of replacing refuse the same records with the same words.
**To change it later:** Were this to become a callback or an event instead, the property would stay as the
thing the callback carries; what would be redone is the waiting the tests do on it.
