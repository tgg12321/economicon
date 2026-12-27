# Questions for the owner

No question is parked: every task of the plan can be worked, and the held task waits on the owner's existing
2026-12-22 pause rather than on an answer.

## A1 (T4, 2026-12-26): The soak plays a million ticks for each of the sixteen seeds

**The question.** The epic and this goal say "1,000,000 ticks over 16 seeds", which reads either as a million
ticks for each seed or a million shared between them (62,500 each).

**The options.** A million each, which is sixteen million ticks a bot and a real step up from the 100,000 ticks
on four seeds the slow tests already play; or a million in total, which would be *less* per seed than today's
slow tests and would make the nightly run weaker than the gate.

**The choice.** A million for each seed. The weaker reading would make the new nightly job pointless beside a
test that already exists, and "bots play for 1,000,000 ticks" in the epic reads as the length of a run.

**What it would cost to change.** One number in the workflow and in the soak command's default; no code.

## A2 (T2, 2026-12-26): The sample's readme is the subsystem table, and the engine map keeps its own

**The question.** The goal wants the table in the sample's readme. `docs/guide/parts-of-the-engine.md` already
carries a per-assembly table with a "where the idle game uses it" column, held to the projects by
`EngineMapTests`.

**The options.** One table, in the readme, with the guide page pointing at it (the guide's reader loses the map
where he was told to look for it); two tables, one for each reader, with a test holding both to the projects
(the "where the game uses it" column is written twice); or the readme pointing at the guide page (the goal asks
for the table in the readme, so this does not meet the item).

**The choice.** Two tables, held by one test. The guide page is the reader's map of the engine and the readme is
the sample's own account of what it exercises; the test is what stops either going stale, and it is the test the
item actually asks for.

**What it would cost to change.** Folding the two later is a move of one table and a change to one test.

## A3 (T7, 2026-12-26): Owner review: eight hours away is caught up in under 17 seconds at the limit set

**The question.** The epic left the limit for catching up on time away to be set here from a measurement. What
should it be, and at what unit?

**The options.** Set the limit on one tick, which is what the engine already limits the large save at, but a
catch-up never runs loose ticks: the game runs a batch of 200 and the picture on screen picks it up a frame
later. Or set it on a batch, which is what the game really does and the only place "it never runs a tick more
than you were away" can be seen. A batch is also where a stop lands, so it is the number that decides how
quickly the stop button answers.

**The choice.** A batch, limited to 6 milliseconds in the middle, 30 at the slow end and a quarter of a second
at the worst. Eight hours away is 2,880 batches, so the limit holds the whole wait under 17 seconds; measured
on your PC it came in at 4 to 8 seconds, and the game only carries on an hour of absence unless it is told
otherwise, so an ordinary load waits about a second. Every pass ran all of the missed time, used no extra
memory and left the game in exactly the state it would have been in had it been played through, which is the
promise that matters here.

**What it would cost to change.** One line of three numbers. Nothing is recorded against them yet: the timing
on your quiet PC and the first record of it are in the task that waits for you, so a tighter limit costs
nothing but a re-run.

## A4 (T9, 2026-12-26): Owner review: the game measures its own picture, so one more step was added

**The question.** The million steps and both speed limits were measured on your PC today. The third limit -
that a normal game draws smoothly on a 1440p screen - could not be measured, because nothing in the engine
measures the sample game's picture. Build that, or report the limit as never measured?

**The options.** Report it as not measured and let you decide later: it costs nothing now, but the engine
would be called ready while the one promise a player actually sees had never been checked. Or build the
measuring step: the engine already measures its own test scene at that size against the same limit, so the
game needs the same kind of step pointed at its real screens over a normal town. It is a day's work, not an
afternoon, which is why it is a step of its own rather than part of today's.

**The choice.** Build it. One more step was added to this piece of work; today's three measurements are
recorded and this one waits for it. The step also leaves a game built in its own folder able to measure its
own picture the same way, which is how everything else here works.

**What it would cost to change.** Nothing already measured is affected. Dropping the step would leave the
smoothness limit unmeasured and that sentence in the readiness list.
