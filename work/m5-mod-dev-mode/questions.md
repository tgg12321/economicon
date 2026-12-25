# Questions for the owner

## A1 (T1, 2026-12-25): Owner review: the settings switch takes effect at the next start of the game
**Question:** When a game's settings call turns mod-development mode on, must the tools appear in the run
that is already going, or at the next start?
**Options:**
- *At the next start.* The mode is read once, where the program composes its host: the launch option sets it,
  and a settings screen writes the value the next start reads. The tools' two packs
  (`packs/economicon.devtools`, `packs/economicon.ui`) join the load order there
  (`samples/SampleScene.Run/SampleSceneRun.cs:103`), so nothing has to change about a load that already ran.
- *In the run that is going.* Turning the mode on would have to add those two packs to a load that has
  already happened. Design section 7 puts the whole pack list in the content fingerprint, and M3 refuses a
  reload that changes it (`src/Economicon.HotReload/ReloadPreparation.cs`, `Economicon.Sim.ReloadLimits`), so
  this needs the presentation-only-packs departure the epic has parked as an owner question
  (`work/m5-game-ui-tools/goal.md`, *Owner decides*). It would also mean composing the tools, their glyph
  atlas and their view on a frame thread that is already drawing.
**Chosen:** the next start. It keeps the fingerprint rule the design states and does not pre-empt the parked
question, and a modder who switches the mode on is about to restart anyway. The launch option covers the
same-run case for whoever wants it now.
**To change it later:** the switch's public API would gain a second path that re-runs the presentation load
with the extra pack folders and composes the tools between frames; nothing written for the next-start path
would be thrown away, and the parked fingerprint question would have to be answered first.

## A2 (T2, 2026-12-25): Owner review: the game's own program watches the folders, the engine reads them again
**Question:** Should the engine itself watch a modder's pack folders, or should a game's own program do the
watching and tell the engine that something was saved?
**Options:**
- *The engine watches.* The file watcher the engine already ships sits in the part of the engine that reloads
  a world's numbers, which the parts that draw are not allowed to reach: a rule the engine holds itself to and
  checks with a test. Taking this would mean moving the watcher out of there first, which moves published
  engine interfaces between parts and rewrites the rule's own lists.
- *The game's program watches (chosen).* A game's program is allowed to reach both halves, and it is already
  the place where the development tools are put together, so the watching sits beside them. The engine offers
  one call that says "something was saved" and does everything after it. The next task that reloads game
  numbers needs the same arrangement for the same reason.
**Chosen:** the game's program watches. It keeps the engine's layering as the design states it and costs a
game one short loop in the program it already writes; the move is still open later, and nothing written for
this arrangement would have to be thrown away.
**To change it later:** the watcher and the edit it reports would move into a part of the engine that draws,
and the test that holds the layering would list that part differently. The engine's own reload call and
everything built on it stays as it is.

## A3 (T2, 2026-12-25): A reloaded wording arrives in the same frame as the look it was saved beside
**Question:** When a reload reads new wording, should it come into use where it was read, off the drawing
thread, or wait for the frame that brings the new look in?
**Options:**
- *Where it was read.* How the wording was put in use before this goal, which is fine at startup when nothing
  is on screen yet. During a reload it would land several frames before the look, so a frame could show new
  words in the old colours, and two words on one frame could even come from different saves.
- *With the frame that brings the look (chosen).* The reading and the checking still happen off the drawing
  thread; only the moment of putting it in use moves to the frame that swaps the look. A look and a wording
  saved together then arrive together, and no frame is ever half of each.
**Chosen:** with the frame that brings the look. It is what the goal asks for ("put in use by one swap") and
it costs one extra step in a path that already had one.
**To change it later:** the reading and the putting in use would be one call again; the content load's own
path is unchanged either way, so nothing else would move.

## A4 (T4, 2026-12-25): The tools keep showing a bad edit until a reload of that file succeeds
**Question:** How long does a mistake stay on show, given that the engine forgets what a read reported the
moment the next read starts?
**Options:**
- *Show whatever the last read reported.* The message blinks out for as long as the next read takes - roughly
  a tenth of a second - every time the modder saves again, even when that save is still wrong, so a file saved
  over and over flickers between a message and nothing.
- *Keep it until a read reaches the screen (chosen).* The message a modder is reading stays put while they
  edit and save again, and only a save that loaded cleanly clears it. A later save that is wrong in another
  way replaces it with its own place and reason.
**Chosen:** keep it. It is what the goal asks for ("fixing it clears the message"), it costs one small record
of the last fault beside the counts the reload already keeps, and it allocates nothing on the frames in
between: the tools are told the mistake only on the frame it changed.
**To change it later:** the record and the one call that takes it would go, and whoever shows the message
would read the switch's own faults instead; nothing else depends on it.

## A5 (T4, 2026-12-25): Owner review: the sample program reports its reloads once it drives one
**Question:** The goal asks that a run report its reloads as readable data. Where should that report be
written from, now that the engine can write it but no program the repo ships drives a reload yet?
**Options:**
- *Wait for the program.* Leave the report unwritten until the sample drives a reload, and write both at
  once. The engine's reload would then have no readable form at all until that work lands, and the tests of
  this task could only check numbers in memory.
- *Write it in the engine now (chosen).* Any game's program hands its reload to one call and gets the whole
  report: how many saves were seen, how many reads they came to, how many reached the screen, the last
  mistake with its pack, file and line, and the look and wording still in use. This task's own tests drive it
  over real saves in a real folder and read the report the way an agent would.
**Chosen:** write it in the engine now. The sample draws its scene with a look of its own rather than through
the engine's look-and-wording switch, so giving it a reload of the whole interface is the task that edits a
mod's layout while the sample runs, which also needs it; that task names the sample's own report.
**To change it later:** nothing: the report is one call over the public API, and the program that drives a
reload nests what it answers in its own report.

## A6 (T5, 2026-12-25): The sample's world now runs on the content its own packs were read into
**Question:** The sample read its packs for its look and its screens but built its world on an empty def
database. A reload swaps a world's content, so what should the world the mode is shown on be built on?
**Options:**
- *Leave the world empty.* Nothing to change in the sample, but a world with no defs has nothing a reload
  could swap: the mode could only have been shown working in a test harness of its own, never in the sample.
- *Build the world on the packs' content (chosen).* The sample hands its load's database and rules to its
  world builder, as a game does. Its own content then goes through the path a mod's does, which is what the
  moddability rule asks for, and a saved value reaches the running world.
**Chosen:** built on the packs' content. The world's chunk size comes from the packs' world settings def (64
rather than the 16 the program asked for), which is one chunk either way for eight figures; the sample's
tests and its goldens are unchanged.
**To change it later:** one line of the sample's world builder. Nothing in the engine depends on it.

## A7 (T5, 2026-12-25): A reload reads its candidate in the order its host read its packs
**Question:** A preparation read its candidate with no player order, so the packs came out in ID order. A
host that loads in its own order (the base game first, then what was added beside it) gets a candidate whose
defs are in different slots. What should a preparation be told?
**Options:**
- *Leave it as it was.* Every reload of such a host is refused for moving every def to another slot, which is
  exactly what the sample reported before this fix: `packReloads: 1` with the reason "A reload cannot move an
  existing def ID to another slot: ... and 71 more".
- *Take the load order as a parameter (chosen).* A preparation is told the order its host read its packs in
  and reads its candidate in that same order. `econ serve` loads with no player order and passes none, so
  nothing of its behavior changes; a game passes the order it loaded with, as the sample now does. This is
  also what `PresentationReload` already takes for the same reason.
**Chosen:** a parameter, defaulted to none on the driver so a caller that loads in ID order says nothing.
`Begin_WithAnEditOfPacksAHostReadInItsOwnOrder_PreparesTheCandidateRatherThanRefusingIt` fails without it.
**To change it later:** the parameter is positional on the preparation and optional on the driver; removing it
would mean every host loads in ID order.

## A8 (T6, 2026-12-25): On Windows a save waits two seconds for whoever still holds the file open
**Question:** A watch must never hand a reload a file that is still being written, but a writer that never
lets the file go must not leave the watch silent for the rest of the run. How long should one save wait?
**Options:**
- *Wait two seconds, then report it anyway (chosen).* Two seconds is chokidar's own default for how long it
  waits for a write to settle ("The right threshold depends on the OS and hardware: higher is safer and less
  responsive", chokidar's README). A save that slow has already missed the one second the goal allows it,
  whatever the watch does, and what the reload then reports is the file it could not read, with the content in
  use kept.
- *Wait for ever.* One editor that keeps a handle open - some do, for the whole time the file is on screen -
  would mean no reload ever again, with nothing said about why.
- *Do not wait at all.* The reload reads a half-written file every time an editor writes in pieces, which is
  the defect this task exists to close.
**Chosen:** two seconds, with the wait reset whenever the burst ends.
`TryTakeEdit_WhenAFileStaysOpenForWritingPastTheWait_ReportsTheEditAnyway` holds the file for longer and
proves the edit still goes out.
**On each system:** Windows waits. Linux and macOS cannot see that anybody still holds the file, so nothing
is ever waited for there and there is no wait to run out (A10).
**To change it later:** one constant in the watch, with two tests reading it.

## A9 (T6, 2026-12-25): A file nobody can open at all is reported rather than waited for
**Question:** The watch asks whether somebody is still writing a file by trying to open it. A holder that
denies every other reader looks the same to that question as one that is writing. Which is it treated as?
**Options:**
- *Two asks, so the two are told apart (chosen).* Opening while allowing a writer alongside says whether the
  holder lets readers in at all; opening while denying one says whether the holder has write access. A holder
  that lets a reader in and keeps write access is mid-save and is waited for. A holder that lets nobody in is
  not necessarily writing, so that file goes out in the edit and the read reports what it could not read -
  which is what the watch did before this task, and `TryTakeEdit_ForAFileNothingElseCanOpen_ReportsAnEditNamingIt`
  still holds.
- *One ask, so every locked file waits.* Simpler by four lines, but a file a virus scanner or another program
  holds open to read would hold a save for the whole wait, and that existing behavior would change for no gain.
**Chosen:** two asks. A writer using a handle that also denies readers (which some writers do) is reported
instead of waited for, and the content in use is kept either way, which is what the goal asks of a mistake.
**On each system:** Windows tells the two apart with the two asks. Linux and macOS answer both asks the same
way whoever holds the file, so there every file is reported rather than waited for, which is the same answer
this one gives for a file nobody can open (A10).
**To change it later:** one expression in the sweep.

## A10 (T10, 2026-12-25): Owner review: only Windows can tell a save that is still being written
**Decision:** On Linux and macOS, accept that a save caught mid-write is read and refused rather than waited
for?
**Why it matters:** On those two systems a modder who saves slowly can see one save refused before the next
moment brings it in whole. The game keeps what it had and says why; nothing is lost, it just takes one more
breath.
**Choices:**
- **Say so and leave it** (recommended): Windows waits for a slow save; the other two read what is there,
  refuse it with a message, and take the save in whole a moment later.
- **Make every system wait**: every save would wait about two seconds before it shows up, on every machine,
  to cover a case Windows already covers for free.
- **Watch for the file to stop growing**: a save would show up about two seconds after it stops changing,
  which misses the one second the goal gives a save to appear.
**Recommendation:** Only Windows can be asked who still holds a file. The others cannot be asked at all, and
the two ways to work around that cost every save, on every machine, far more than the case costs.
**Question:** The watch tells a save that is still being written from a finished one by opening the file for
reading while denying a writer alongside. On Linux and macOS that open answers the same whoever holds the
file. What should the watch do there?
**Context:** `src/Economicon.HotReload/PackSweep.cs:151` asks twice, and .NET on Unix turns every such open
into one advisory shared lock: "This is only advisory locking. FileShare.None implies an exclusive lock on the
file and all other modes use a shared lock. While this is not as granular as Windows, not mandatory, and not
atomic with file opening, it's better than nothing"
(dotnet/runtime, src/libraries/System.Private.CoreLib/src/Microsoft/Win32/SafeHandles/SafeFileHandle.Unix.cs,
read 2026-12-25). Both asks therefore take the same lock and the pair can only ever answer "nobody is
writing". No other ask does better: an editor takes no lock at all, so nothing in the file system says who has
the file open. `/proc` would say on Linux and nothing says on macOS.
**Options:**
- *Declare the boundary and lean on the quiet window (chosen).* The watch asks nothing where the answer means
  nothing (`PackSweep.TheShareModeTellsAWriterApart`), and two saved pieces 250 ms apart or less are already
  one edit because each write raises its own event. A piece that lands later is its own edit: the reload reads
  what is on disk, the validation refuses it, the content in use is kept and the message says pack, file and
  line (goal.md, *A mistake is safe*), and the next piece's edit brings the whole file in.
- *Wait a fixed time for every save.* Nothing says when a save has finished, so the only safe wait is the
  longest a save could take; chokidar's own default for that is two seconds, against the one second this goal
  gives a save to show up.
- *Wait until the file stops growing.* chokidar's `awaitWriteFinish` with its two-second stability threshold.
  It is the same two seconds against the same one-second budget, and it costs a sweep per poll while any save
  is in flight.
**Chosen:** declare the boundary. Windows keeps the wait it has; Linux and macOS lean on the quiet window and
on the reload refusing an incomplete file, which the goal already asks for and which no system does without.
**To change it later:** one property in the sweep and the per-system expectations of five tests; a different
answer means a waiting rule that costs every save on every machine, so it is a budget decision rather than a
code one.
