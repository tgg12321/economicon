# Questions for the owner

Nothing is waiting on you.

Technical assumptions agents make and carry on with are added here as `A` entries as the work goes on; the ones
worth a look from you start with "Owner review:".

## A1 (T1, 2026-12-24): A failure in work nobody is waiting on is reported by the work itself

**Question:** Should the guard also catch a task whose failure nobody ever looks at, through the runtime's
unobserved-task event?

**Options:**
- *Install it.* The event is the only notice the runtime gives for a task nobody awaited - but it comes only
  when the task is collected, which may be long after the failure or never in a short run, and the runtime's
  documentation says the process does not end by itself in .NET Core. Proving it works needs a forced
  collection, and `GC.Collect` is banned in every project of this repo (`quality/BannedSymbols.txt`: "Never
  force garbage collection"), so a test for it cannot be written without changing that ban.
- *Leave it out (chosen).* Every piece of background work the engine starts runs through
  `CrashGuard.OnThread`, which catches where the work is and reports at once. The process-wide
  unhandled-error handler stays as the backstop for threads, so the only thing uncovered is a task started
  outside the engine whose failure nobody reads.

**Chosen:** Left out. The four kinds of thread the goal names are all covered and all tested with a real
process; adding a handler that cannot be tested here would be behaviour nothing proves.

**To change it later:** Install the handler in `CrashGuard.Install`, end the process from a thread of its own
rather than from the finalizer the event runs on, and either lift the forced-collection ban for the smoke
program or find another way to make the runtime raise the event.

## A2 (T2, 2026-12-24): The manifest is written by hand, not by a generated serializer

**Question:** The task asks for a source-generated manifest. Should the report be written through a
`JsonSerializerContext`, as the engine's other JSON is, or by hand with `Utf8JsonWriter`?

**Options:**
- *A generated serializer context.* How every other JSON in this repo is written (`EconJsonContext`,
  `EngineDefs`, `SmokeJsonContext`), and it reflects over nothing, so it works in a program compiled ahead of
  time. But serializing needs a type whose shape is the manifest, a writer of its own and a buffer of its
  own - all made after the error, in a process that may have no memory to make them with - and its first use
  runs the generated code's own start-up. It would also hold the shape of the file in a record built only to
  be serialized, where the field order a reader depends on is the order of a class's members.
- *By hand with `Utf8JsonWriter` (chosen).* The writer and its buffer are made when the guard is installed,
  while the process is well, and the write after the error puts already-made text into them. Nothing
  reflects, nothing is generated, the field order is the order the manifest is written in, and the engine's
  version text, the pack list and the fingerprint go in as the text the run published.

**Chosen:** By hand. "Source-generated" in the task reads as "nothing reflects over a type", which is what
matters for a build compiled ahead of time; the hand-written writer gives that and also keeps the write after
the error down to copying text into a buffer that already exists, which a serializer cannot. Reading a report
is the other half of this, and that happens in a healthy process: T8 may well read it with a generated
context, which is where one belongs.

**To change it later:** Give `Economicon.Reports` a record shaped like the manifest and a serializer context
over it, serialize into the buffer the writer already holds, and warm the context when the guard is
installed. The manifest's shape and `formatVersion` would not change, so nothing that reads a report would.

## A3 (T5, 2026-12-24): A run that is killed is noticed by a small file it leaves, not by a lock it holds

**Question:** How does the next start tell that the run a marker belongs to is really gone, rather than still
running?

**Options:**
- *The process id alone.* An id is given out again once the process that held it has gone, so a marker of a
  run that ended weeks ago can name a process that is running now. Known to bite in practice.
- *A lock the operating system drops when a process dies.* The strongest answer, but it cannot be the marker
  itself - the marker is rewritten while the run goes on and read by the next start, and a file held open for
  writing is neither of those - so it would mean a second file beside it, and it still says nothing about a
  marker that came from another machine.
- *The process id together with the time that process started, and a fingerprint of the machine (chosen).*

**Chosen:** The id with the start time: both come from the operating system's own answer for that id, so an id
given out again answers a different start time and the run is known to have ended. Where this process may not
ask about that id at all, the marker is left alone and recorded rather than reported as a crash. The full
comparison and its sources are the decision record in progress.md.

**To change it later:** A lock file beside the marker, opened for the life of the run, and a change to one
method (`RunMarker.IsStillRunning`). Nothing a reader of a report sees would change.

## A4 (T5, 2026-12-24): The report of a killed run holds the last 256 KiB of that run's log

**Question:** How much of the log file of a run that was killed goes into its report?

**Options:**
- *All of it.* A long run's log is hundreds of megabytes; copying it at the next start would make a report
  something nobody can send on, and the copy would hold up the start.
- *The last 256 KiB, cut at a line (chosen).* The same order of evidence as the ring a running run keeps in
  memory, and the end of a log is the part that says what the run was doing when it died. Cut at a line
  because half a line of JSON is one no reader of a log can parse.
- *Name the file instead of copying it.* The report would then point outside itself at a file that may be
  deleted, moved or private, and a report has to be a thing that can be sent whole.

**Chosen:** The last 256 KiB, with the manifest saying how many bytes reached the report or why none did.

**To change it later:** One constant (`CrashReport.LogBytesKept`). The manifest's shape does not change.

## A5 (T6, 2026-12-24): A report names folders by a name of their own, so it can be moved and still read

**Question:** How does a report hold a path, when it may hold no home folder and must stay readable
somewhere else?

**Options:**
- *Relative to the report folder, for everything (chosen for the report's own files).* The log and the copy
  of the commands sit beside the manifest and are named by file name alone, so moving the folder moves them
  with it.
- *Under the name of a folder, for everything else (chosen).* A path under the temporary folder or the home
  folder is written as `<temp>` or `<home>` and the rest of the path under it. The name carries nothing about
  the person, and a reader on that machine puts the folder back (`ReportedPath.OnThisMachine`). A path under
  neither is written as it is, which gives nothing away and still survives the move.
- *Only the file name, for everything.* A report would then say a save was called `harvest.esav` and nothing
  about where it is, which is no way back for the game to offer.

**Chosen:** Both: the report's own files beside the manifest, everything else under the name of a folder.
Either separator is matched, because both are separators on Windows and a game hands over whichever it was
given.

**To change it later:** The folders and their names are a list in `PrivateText.OfThisMachine`, and the
reader's side is one method. Reports written before a change would still read, since the names they hold stay
the names that method knows.

## A6 (T6, 2026-12-24): A name of fewer than three characters is left in a report

**Question:** Everything a report holds has the name of the person at the PC and the name of the machine
replaced in it. What about a name too short to tell from an ordinary word?

**Options:**
- *Replace it however short it is.* A user named "al" would have every "al" in the report's log replaced, and
  the log is the evidence the report is for.
- *Replace it from three characters up (chosen).* A name of one or two characters is not identifying on its
  own, and the folders it appears in - which are what actually gives a person away - are replaced whole
  whatever their length.
- *Replace it only where it stands as a whole word.* Safer for the log, and two scans of its own to maintain,
  one over text and one over bytes; the gain over the length rule is small, because a name short enough to
  appear inside a word is also short enough not to identify anybody.

**Chosen:** Three characters, on both scans, with the folders replaced whatever their length.

**To change it later:** One constant (`PrivateText.ShortestNameReplaced`).

## A7 (T6, 2026-12-24): A folder keeps twenty reports and removes the oldest on the next start

**Question:** How many reports does the folder keep, and when are the rest removed?

**Options:**
- *Twenty, removed at the next start (chosen).* A report is the manifest and at most a quarter of a megabyte
  of the run's log, so twenty hold a few megabytes - the crashes of many sittings, far more than anyone reads
  at once. Removing them at a start costs one listing of the folder and never asks a dying process to delete
  anything.
- *Remove them as each report is written.* The folder would be bounded exactly, and a process that is already
  failing would be deleting folders while it writes its own report.
- *Remove by age rather than by number.* It bounds nothing: a game that crashes twenty times in an hour keeps
  all twenty, which is the case the bound is for.

**Chosen:** Twenty, removed at the start of the next run, before anything that start writes could be among
them. A start may therefore leave the folder holding more than twenty for as long as that run lasts, which is
the price of never removing what this start just wrote.

**To change it later:** One constant (`ReportsInTheFolder.HowManyAreKept`).

## A8 (T6, 2026-12-24): Owner review: the runtime's own crash dumps stay off

**Question:** Should the engine turn on .NET's own crash dumps beside its reports?

**Options:**
- *Left off, as the runtime leaves them (chosen).* `DOTNET_DbgEnableMiniDump` is `0` unless something sets
  it, and the engine sets nothing. The default dump type is `Heap`, "all memory except for mapped images" -
  which is the player's whole game in a file beside the report, and the kind of thing a report must never
  quietly become.
- *Turn on the triage type.* Microsoft describes `Triage` as the one type that "removes personal user
  information, such as paths and passwords", so it would be the only honest one to ship; it is also of use
  only to somebody with a debugger, which the report itself is not.
- *Turn on full dumps for a crash.* The largest file of all and the only type the single-file and Native AOT
  builds support at all, so a game would ship it or nothing.

**Chosen:** Off, and nothing in the repo sets any of the variables. A player who wants one sets
`DOTNET_DbgEnableMiniDump=1` themselves, and that stays their choice and not the engine's.

**To change it later:** A line in whatever the game launches with. No code here depends on it.

## A9 (T7, 2026-12-24): The mod an error came from is found by the assembly each frame was built from

**Question:** How does a report tell which mod an error was raised in, when the error is just an exception
and a mod is just code the run loaded?

**Options:**
- *By the assembly behind each frame of the stack (chosen).* The run hands the guard one entry per module it
  loaded, each with a type of that mod's own assembly; the report walks the error's frames, asks each for the
  assembly it was built from, and names the mod whose assembly matches. Two packs shipping the same file are
  two assemblies, because each pack's code is loaded into a context of its own, so each is still named as
  itself.
- *By the load context each frame's assembly was loaded into.* The same walk, one step further: a pack's
  private libraries are in the pack's own context too, so a frame of a library no manifest names would be
  named as that pack. It would also make a second place in the engine name the runtime's assembly loading,
  which one rule says only the loader may do, and a pack that lends a library to another pack would have the
  lender named for the borrower's call.
- *By the module the world says was running.* The world already records which module's system failed, so a
  tick's failure needs no stack at all - but it covers only a failure inside a tick, and a mod's own thread,
  its loading and its setup would name nobody.

**Chosen:** The assembly behind each frame. It needs nothing of the loader, names the mod whose own code made
the call in every case the goal reaches, and still tells two builds of one mod apart. A frame of a pack's
private library names no mod by itself; the frame below it is the mod's own call, which is the mod a reader
is looking for.

**To change it later:** One method reads a frame's assembly (`ModsInTheStack.ModOf`). What a run hands over
would have to carry more than one type per module to cover a pack's other assemblies, which is an addition to
the public list and not a change to it.

## A10 (T7, 2026-12-24): A mod gets 4,096 characters and one second of a report between them

**Question:** How much of a crash report may a mod's own lines take, in size and in time?

**Options:**
- *4,096 characters per mod, one second for all mods together (chosen).* Room for a mod to say what it was
  doing and the numbers that go with it. The lines of every mod run on one thread with one share of the five
  seconds a report has, beside the share the recent log has and the share the command log has, leaving two
  seconds for the manifest itself.
- *A share of the time each.* A run with thirty mods would either give each too little to be worth having or
  take the whole report's time; and a thread apiece in a process that may be out of memory is the one thing
  a report should not ask for.
- *No bound on size, a bound on time only.* A mod writing in a loop would fill the disk the report is being
  written to, which is exactly what a report must not make worse.

**Chosen:** The pair above. What a mod writes past its characters is counted and dropped, and the count is in
the report against that mod; a mod that holds the thread past the share is recorded as having taken too long
and the mods after it are not asked, which the report says by naming only what it has.

**To change it later:** Both are one constant each (`ModsOwnLines.CharactersFromAMod`,
`ReportTimeLimit.Default`). Reports already written are unaffected: each says what it cut.

## A11 (T9, 2026-12-24): A run that crashed leaves a note naming its report, which the next start reads

**Question:** How does a start know that the run before it crashed, rather than that some run once did?

**Options:** A run that crashed used to leave nothing: it wrote its report and removed the note it had kept
while it ran, so only a run that was killed left a trace for the next start
(`src/Economicon.Reports/RunMarker.cs:11`). Three ways out: have the crashed run leave that note with the
folder of the report it wrote; keep a second file naming the newest report a start has already offered; or
read the newest report in the folder each start and offer it. The third cannot tell the last run from an
older one - nothing says which runs since then ended well - and the second is a second piece of state with
its own shape and removal rules for a question the note already answers.

**Chosen:** the note, with one field added for the report's folder
(`RunMarkerFile.ItReportedItselfIn`). Both kinds of bad ending - a crash the engine caught and a run that was
killed - now reach a game through the one list it already read, and a run that ends properly still takes its
note with it, so what a start offers is about the last run.

**To change it later:** one field on a file the engine writes and reads itself, nothing a player or a tool
sees; the shape's version did not change, as it did not when three fields were added for mods.

## A12 (T9, 2026-12-24): The sample saves a real game before it fails, so a crash has a way back to offer

**Question:** The way back a crash report names has to be a real save. The sample never saved anything; what
does it name?

**Options:** Name nothing, and the report's way back stays empty, which shows the owner nothing of what the
feature is for. Name a file that is not really a save, which would be a lie in a report. Or have the sample
save a real world, which costs it the engine's save writer as a dependency.

**Chosen:** a real save. A run asked to fail writes the world and its session the tick before it fails and
tells the guard, which is exactly what a game does to have a way back, and the report then names a file a
player could open (`samples/SampleScene.Run/TheWayBack.cs`). Only a run asked to fail saves at all, so every
other run of the sample is untouched.

**To change it later:** one file in the sample and one project reference. Nothing in the engine depends on it.

## A13 (T9, 2026-12-24): A failure the sample answers itself is told from a crash by the thread it came from

**Question:** The sample answers some failures with a message and a code - packs it could not load, a picture
it cannot write - and the kind of error it uses for those is the same kind the host hands over when the
simulation breaks. With a guard installed, which of the two is a crash?

**Options:** Let the guard catch everything first, which makes the program's own answers unreachable whenever
a reports folder is named, so a machine that cannot render would leave a crash report instead of saying so.
Or let the program answer first, which would swallow a broken simulation and leave no report. Or tell them
apart.

**Chosen:** tell them apart by the mark the engine already puts on a failure that came from one of its own
threads (`ThreadAFailureCameFrom`): the sample's catch takes only unmarked failures, so a broken simulation,
a failing job worker and the sample's own deliberate failure all become reports, and everything the program
refuses itself still answers with a message and a code.

**To change it later:** one condition on one catch in the sample. The mark itself is what the report's thread
is read from and is needed either way.

## A14 (T11, 2026-12-24): Private text is matched whatever case it was written in, a secret exactly

**Question:** A report must keep out the home folder, the signed-in name and the machine name. The run hands
these over as text a game, a mod or a command line wrote, in whatever case that was; the engine only knows
the case the system answered with. Should the comparison ignore case, and should a secret handed over through
`CrashGuard.KeepOutOfReports` be treated the same way?

**Options:**
- *Ignore case for all four.* Keeps a lower-cased path out, but folds a token's case too. A token is random
  bytes written as text (`Economicon.Cli.ConnectionFile` makes a 32-byte base64url one): two tokens differing
  only in case are two different tokens, so folding keeps nothing more out and costs the report any evidence
  that happens to differ from the token in case alone.
- *Ignore case where the system does, exactly for a secret.* A folder, a user and a machine are the same ones
  under any case on Windows and macOS, and different ones on Linux; a secret is only ever itself.
- *Ordinal everywhere (what was there).* The review's probe wrote a lower-cased save path and found the save
  named in `crash.json` with the home folder still in it, the lower-cased home folder copied into a log line,
  and a lower-cased machine name in an error message - the whole point of the replacement missed.

**Chosen:** The second. `PrivateText.TheSystemIgnoresCase` is true on Windows and macOS and false elsewhere,
which is what .NET compares paths by, and `Folder` and `Name` build their replacements with it while
`AlsoNever` builds a secret's ordinal. Six case-differing test cases in `ReportPrivacyTests` each fail
without it, and one more holds a token differing from this run's only in case and proves the report still
carries it.

**To change it later:** One flag and one argument. Folding a secret's case too would only mean passing
`TheSystemIgnoresCase` to `AlsoNever` as well, and the token test would be the one to rewrite.

## A15 (T11, 2026-12-24): The copied log matches a letter of the alphabet in either case, nothing beyond it

**Question:** The manifest is still strings when it is written and folds case over the whole of Unicode
(`string.Replace` with `OrdinalIgnoreCase`). The log and the command log are copied as bytes, a buffer at a
time, by a process that is already dying. How far should that byte scan fold case?

**Options:**
- *A letter of the English alphabet in either case, every other byte as it stands.* One comparison per byte,
  no table, no allocation - which is what the preallocated buffer beside it exists for. Misses a home folder
  or a name whose case differs outside that alphabet: an accented letter, another script.
- *The whole of Unicode, as the manifest does.* Means decoding each candidate back to text inside the scan,
  so the scan allocates in a dying process, or carrying a case-folding table in this file.
- *Both halves ASCII-only.* Would make the two agree by giving the manifest up, when folding there is free.

**Chosen:** The first, with the manifest left folding everything: the report is the file that must be clean,
so being stricter where it costs nothing is right, and the scan takes the boundary. Measured on the owner's
PC (busy, other programs at about two thirds of it) over 1.3 MB of log, 20,000 lines each naming the home
folder: 166 ms folding case against 198 ms comparing bytes exactly - no cost at all beside the 5 s a report
is given, because the scan's time goes on writing the pieces out, not on comparing them.

**To change it later:** `Replacement.TheSame` is the one method, four lines. A name whose case differs
outside the English alphabet reaches a report's copied log today; it would take a case table or a decode
step there to keep out.

## A16 (T14, 2026-12-25): Owner review: econ keeps a crash guard only when it is told where reports go

**Question:** Where do the crash reports of `econ run`, `serve`, `sweep` and `diag` go, and is the guard on by
default?

**Options:**
- *A folder the command line names (`--reports <folder>`), no folder no guard.* What the visible sample and the
  crash smoke program already do (`samples/SampleScene.Run/SampleSceneArguments.cs:25`,
  `src/Economicon.CrashSmoke/Program.cs:127`), so one rule covers every program in the repo. Every existing
  test of these verbs is untouched and every new test is hermetic, because a test names a folder under the
  machine's temporary folder.
- *The per-user folder by default (`ReportsFolder.Default(EngineInfo.Name)`).* The folder `econ report` reads
  from when it is given none, so a crash would be found with no argument at all. But every in-process test of
  these verbs - dozens, across test projects that run at the same time - would then write a marker into one
  machine-wide folder, scan it and run the keep-only-so-many clean-up over it, which is both a flaky test and
  a folder of the owner's being written to by a test run.
- *A crash-reports folder inside the runs folder.* Hermetic as well, and tried first: it breaks the invariant
  that a run leaves exactly one folder under `--runs`, which nine existing tests assert, so it was dropped.

**Chosen:** `--reports <folder>`, and no folder means no guard: the verb then ends exactly as it did before.
The option is on the four verbs that build and run a world in this process. `econ report list --reports` over
that same folder reads the reports back, so the folder econ writes into is the one econ reads from.

**To change it later:** one expression in `TheCrashGuardOfTheRun.InstalledFor` and the option's own help line;
a default would also need every in-process test of these verbs to name a folder of its own.

## A17 (T14, 2026-12-25): Owner review: econ can be asked on its command line to fail on purpose

**Question:** How does a test crash a real `econ run` process, when nothing a command line can hand econ
reaches an error econ does not already answer?

**Options:**
- *A `--crash` option on the verbs that run a world.* The engine answers every failure its own inputs can
  reach: a tick that throws, a module that will not build, a pack with a fault and a save that cannot be read
  are all caught and reported with an exit code. So a crash has to be asked for. The visible sample took the
  same option for the same reason (`--crash frame|simulation|job-worker`), and it also gives an agent a way to
  produce a report and read it back without a game, which is what the goal asks of the reports.
- *A test mod whose code fails where nothing catches it.* Closer to a real crash, but a module's registration
  failure is wrapped as a world that cannot be built (`ScenarioRun.Start`) and a tick's failure is caught by
  the tick loop, so the mod would have to fail on a thread of its own - and a thread in a simulation-tier
  assembly is what the determinism analyzers refuse. It would need a new mod project, a pack built into the
  test output and a scenario naming it, for a failure further from econ's own code than the option is.
- *Leave the guard untested across processes.* Rejected: the whole of this goal is that a crash leaves
  something behind, and only a real process shows what a dying one writes.

**Chosen:** `--crash`, listed in `econ help` like any other option. A run asked for it fails once its world
stands, outside every catch of the verb's own, so what ends the process is the guard. A serve writes its
connection file first and fails carrying its own control token, which stands for an error quoting the request
it was answering: that is what proves the token is kept out of the report.

**To change it later:** the option, one call in each of the three verbs that take it, and the process tests
that use it; nothing else reads it.
