# Questions for the owner

Nothing is parked: no choice this plan had to make clears the bar in the workflow doc, *Stop for the owner*.
Everything under *Agents decide* is assigned to the task that needs it, as that task's first acceptance
criterion (a decision record in progress.md).

## A1 (planning, 2026-12-09): Three steps wait for other work to land, so they come last

**Question:** Should the steps that need work still being built elsewhere be planned now and left waiting, or
left out of the plan until that work lands?
**Options:** Plan them now and mark them waiting - the plan shows the whole goal, and a step unblocks the
moment its lane lands, with nothing to re-plan. Leave them out - a shorter plan, but the goal's own
*Done when* items would have no step behind them, and `plan.json` is a contract an implementing agent may only
append to, so they would come back as appended tasks with no planning behind them.
**Chosen:** Planned now. T8 (entity selectors), T9 (sweeps, the worker-thread setting and a zone's thread) and
T10 (the shipped scenario, the two bench scenarios and the NativeAOT check) carry `blocked_by` with the lane
they wait on, exactly as *Approach* step 0 words it. The seven other tasks run meanwhile.
**To change it later:** Clearing a `blocked_by` line is a one-line edit by the session that finds the lane
landed; dropping a task would need the owner, since its acceptance criteria trace to a *Done when* item.

## A2 (T1, 2026-12-09): A test world is described by a short text file you can read and edit

**Question:** In what form does a test world describe itself, and what happens to a file that is not one?
**Options:** A short text file in the common data format the engine already writes, read without any new
outside code and refused whole whenever anything in it is wrong. A friendlier format to type by hand, which
would need an outside package and so your decision. Reading each field by hand, which gives the clearest
refusals but means writing a reader per file kind, and later work adds four more kinds.
**Chosen:** the first. A file says which version of the format it is in before anything else is read, so a
file written for a later engine is refused for that and not for a field it added. Anything else wrong with it
- a missing part, a part spelled wrong, a number outside what it may be - stops the run before the world is
built, and the message names the file and the part.
**To change it later:** the format and the words in it are read in one place, and every test that refuses a
file names the words it expects, so another shape of file would be that one reader and those tests. The
shipped file and the mod's own file would be rewritten.

## A3 (T1, 2026-12-09): A test world runs only with the exact versions of the parts it names

**Question:** Should a file that names a part at another version than the program has run anyway?
**Options:** Refuse it, naming both versions. Run it as long as the newer version is not older than the one
named, as a package manager would.
**Chosen:** refuse it. The same rule covers recorded runs and games played together later, so a run named by
one file means the same thing on every machine and in every later session. Nothing guesses what a changed
part did to the result.
**To change it later:** one comparison in the catalog and the two tests that hold it, plus whatever rule
replaced it would have to hold for recorded runs and shared sessions too.

## A4 (T4, 2026-12-10): The list of commands is built from the program's own list, so the two cannot disagree

**Question:** Where does the list of commands the program can tell you about come from?
**Options:** Build it from the one list the program already uses to decide which command you typed, so a
command that runs is always in the list and a list entry always runs. Keep a second list written out by hand
beside it, which is what the program did before and what quietly went out of date. Add an outside library
that builds both from the commands you declare, which would be your decision and brings nothing else this
needs.
**Chosen:** the first. Every command now carries its own name, what it does, what you can pass it and what
each answer it gives back means, all in one place, and both the readable list and the machine-readable one
are printed from it. A word that is not a command tells you the commands there are. A test runs every entry
of the list to prove it is a command the program really has.
**To change it later:** one file holds the list and the tests that hold the two lists equal; the commands
themselves would not move.

## A5 (T4, 2026-12-10): The command for running many worlds at once joins the list when it is built

**Question:** Should the list name the many-worlds command before that command exists?
**Options:** Name it only once it is built, which is the later step that builds it. Name it now, which would
put an entry in the list that nothing can run - the one thing the list's own test refuses, because an entry
you can read but not run is worse than no entry.
**Chosen:** the first. The list holds the eight commands the program has today, including three the plan did
not name because they were built before this work started. The many-worlds command and its entry arrive
together.
**To change it later:** nothing: it is one more entry, added by the step that builds the command.

## A6 (T6, 2026-12-10): Slow moments are recorded on every run you start, and one word turns it off

**Question:** Which runs record their slow moments, given it is meant to be on while the engine is being
developed and off while its speed is being measured?
**Options:** Record them on every run of the run command, with one word on the command to turn it off, which
is how the engine already treats its own safety check on what a part of the world is allowed to touch.
Decide it from how the engine was built instead, which would mean the speed measurements and the development
runs of the same engine behave differently with nothing on the command to say so, and a speed measurement
could never ask for them even when that is the thing being measured.
**Chosen:** the first. Every run you start records its slow moments and says in its report what the limits
were; one word turns it off, and another asks for it where it would otherwise be off. It matches the one
other thing the engine turns on for development and off for measurement, so there is one rule to remember,
and the step that measures the speed of a run with recording on can ask for it by name.
**To change it later:** the word on the command stays whatever the answer is; only which way it points with
nothing typed would move, in the one place the command reads it.

## A7 (T6, 2026-12-10): A slow moment's parts are timed from the start of that moment

**Question:** Should each part of a recorded slow moment say when it started counting from the start of that
moment, or counting from the start of the run?
**Options:** From the start of the moment, so the numbers read as the shape of that moment and the first part
of it starts at about nothing. From the start of the run, which is what the engine holds internally and would
save turning the numbers, but makes the same moment read differently depending on how long the run had been
going, and gives numbers that grow without limit on a long run.
**Chosen:** the first. What you want from a slow moment is which part of it took the time, and the shape of
one moment should not depend on when in the run it happened. The whole moment's own length is beside them, so
a part's share of it is plain to see.
**To change it later:** the reports already written would read differently; it is one subtraction where each
part is written, and the file's description would change with it.

## A8 (T8, 2026-12-10): One thing in a test world is named one way, whether it is a row or a thing that comes and goes

**Question:** How does a test world's file name a value belonging to one thing that comes and goes, given
the same line already names a value in a fixed table of rows?

**Options:** Keep the one line and let its middle part be either a row number or the name of a thing, which
the program already prints for one wherever it mentions one, so the two can never be confused and nothing
new has to be learnt. Add a second kind of line of its own, which would be two shapes to learn, two readers
to keep and, later on, two ways to ask the same question. Name the thing by the order it was made in, which
reads like a row number and would quietly point at whatever thing came along later and took that place.

**Chosen:** the first. The middle part is a plain number for a row and the thing's own name for a thing - the
same text the program prints in a message or a report - so which one a line means is plain to read, and
naming a row where a thing belongs, or the other way round, is refused before the world runs, saying which
of the two that part of the world has. Later work that asks questions of a running world grows this one line
instead of a second.

**To change it later:** one reader and the messages that quote the shape back, plus the file description and
every file written in the meantime that names a thing.

## A9 (T8, 2026-12-10): A claim about a thing the run never made is a run that did not hold, not a bad file

**Question:** A test world has none of the things that come and go before its first step makes them, so when
is a claim about a thing that is not there refused as a bad file, and when does it simply not hold?

**Options:** Refuse before the run only what the file alone can be wrong about - a part of the world that is
not there, a value of it that is not there, or a name no world could ever hand out - and let a claim about a
thing the run never made be a claim that did not hold, reported with no value beside it, exactly as a claim
about a step the run never reached is. Refuse every claim about a thing that is not there, which cannot be
done before the run, since nothing exists then; or look for the things only once the run is over, which
would report the wrong thing for a claim about an earlier step.

**Chosen:** the first. A name no world can ever hand out is refused with the file and says why; a thing the
run could have made but did not leaves a claim with nothing beside it, and the run says it did not hold. So
a file that could never work is caught before anything runs, and a file that simply expected the wrong thing
is answered by the run itself.

**To change it later:** nothing already written changes: the claim is answered in one place, and the message
and the empty value beside it are what would move.

## A10 (T8, 2026-12-10): How many things a test world may hold at once is a number the file gives

**Question:** Where does the limit on how many things a world may hold at once come from, now that a test
world's own steps make them?

**Options:** A number in the file beside the other numbers a game or a mod would tune, left at the smallest
possible when the file is silent, so a world whose steps make nothing pays for none. One number fixed in the
program, which every world would pay for whether it makes things or not and no file could raise. Work it out
from the world as it runs, which the engine deliberately does not do: the room a world needs is set when it
is built, so no step of it ever waits for more.

**Chosen:** the first. It sits beside the other numbers of the file, the report says which number was in
force, and a file that asks for too few is refused before the run with the number it gave.

**To change it later:** one line of the file description, one number read from the file, and the files written
in the meantime that give it.

## A11 (T9, 2026-12-10): Running many worlds always asks you which numbers to start them from

**Question:** Should the command that runs many worlds at once require the list of starting numbers, or fall
back to the one the test world's own file names?
**Options:** Require it, so running many worlds always says out loud which ones it ran and a reader of the
report can start any one of them again by itself. Fall back to the file's own number, which would quietly
run the same world many times over and look like many worlds when it is one.
**Chosen:** Require it. Asked without them, the command says what to type and stops, and nothing is run or
written. An empty or backwards range is the same: it would run no world at all, so it is a mistake rather
than a sweep of nothing.
**To change it later:** a fallback would be a few lines, and nothing written today would have to change.

## A12 (T9, 2026-12-10): What you type beats what the test world's file says

**Question:** When both the test world's file and the command you type say how much of the machine to use,
which one wins?
**Options:** What you type, which is how every other setting of this kind already works and lets anyone
measure the same test world on a different machine without editing it. The file, which would mean editing a
shared file to try something on your own machine, and editing it back afterwards.
**Chosen:** What you type. The file's number is the starting point; the command overrides it; with neither,
the machine's own count stands, which is what these commands used before the file could say anything. The
report always records the number that was really used, so the times in it say what they were measured on.
**To change it later:** one line, and the reports already say which number was used either way.

## A13 (T10, 2026-12-10): The shipped test world runs long enough to reach its full size and then play

**Question:** How many turns should the test world the engine ships with run, and how often should it record
the one number that says what the world holds?

**Options:** As few turns as fill the world, which is the shortest run and never shows the world playing at
its full size. Twice that, so half the run is the world filling up and half is the world running at the size
it churns at, which is the shape the speed numbers are promised for. Many thousands, which would be the most
faithful and takes minutes on the build server, where the same run has to come out the same as here.

**Chosen:** twice the fill. It records what the world holds after every single turn rather than every
hundredth, so the record a run leaves is a line per turn: the build server compares two builds of the engine
turn by turn, and the first turn where they differ is the one it names. The run takes about a third of a
second here and seconds on the build server.

**To change it later:** two numbers in the shipped file. Every speed number measured against it would be
re-measured, and the build server's comparison would cover fewer turns.

## A14 (T10, 2026-12-10): The cost of recording a run is read against the same world with nothing recorded

**Question:** How is it decided that recording a run - the report, the written log and the slow-moment
capture - has not made the run itself slower?

**Options:** Measure the same world twice in the same measuring run, once with the recording and once
without, and allow the recorded one the same margin the engine already calls a slowdown worth your eye: a
tenth on the typical turn and a quarter on the slowest one in a hundred. Allow only the typical turn, which
is what the engine's other such pair does, and leave the slowest in a hundred reported and unchecked. Give
the recorded run a plain time budget of its own, which would say nothing about what the recording cost and
would move with the machine.

**Chosen:** the first. Both numbers come from one measuring run on one machine, so the comparison holds
whatever the machine's speed, and the pair is the same world over the same turns with one thing changed, so
the slowest turn in a hundred is as fair to check here as the typical one. Measured on this PC: recording
costs the typical turn 11 microseconds of 1.7 milliseconds, about a hundredth of what it is allowed.

**To change it later:** one line of the engine's own scenario list, and the margin it names.

## A15 (T10, 2026-12-10): A world that is still filling up does use memory; one at its size does not

**Question:** Many worlds run together is measured over worlds that spend their whole run filling up, and
filling a world does take memory. Should that count against the rule that a turn takes none?

**Options:** Report the number and check the rule where it belongs, on a world already at its size: the
engine deliberately lets a world's storage grow up to the size it says it may reach rather than taking it all
at the start, so a world that is still growing allocates, and that was decided when entities were built.
Hold the filling turns to the rule too, which no world can meet and which would make the measurement fail
every time for a reason that is not a fault.

**Chosen:** the first. The run of the same world with everything recorded takes exactly no memory per turn
over a thousand turns at its full size, and a swept world's turns are those same turns; both numbers are in
the measuring run's report, so what filling costs is visible rather than hidden. A test also proves a swept
small world's turns take exactly none.

**To change it later:** nothing of the report; if a world's storage were ever taken all at the start, the
filling turns would take none either and the check could cover them.
