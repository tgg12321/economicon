# Progress: report a moment

## 2026-12-25 - Orchestrator: what has landed since this goal was written
The goal dates from 2026-12-21. Everything under *Dependencies* is on `main`, and so is much it did not expect; reuse it.
- **The note box:** `m5-widgets`, `m5-keyboard-focus` and `m5-layout-files` give a real text field with the system's text input,
  focus and composition, and screens written in layout files. Do not build a note entry of its own out of raw text drawing.
- **Recent logs and bundles:** `crash-reports` already keeps a bounded ring of recent lines (`RecentLines`), a crash guard and a
  report folder. Share its parts where they fit; a crash report and a player's report should read alike to an agent.
- **Saves during play:** `m7-idle-game` (in review, not on `main`) writes saves on a thread of its own from a tick boundary's copy.
- **The developer tools** (`m5-devtools-console`) are on `main`; `m5-mod-dev-mode` is in progress.
- **Questions:** the owner answers none before the work: use F12 and a plain box, and log each choice as "Owner review:".
- Heavy timing on the owner's PC waits for a quiet window the orchestrator arranges: put it in the last task, blocked with that reason.
- Keep scratch scripts in a folder named after this goal, never at a shared name directly under `/tmp`.

## 2026-12-25 - Planned 10 tasks

Ten rather than the usual six to eight, because the goal has seven *Done when* items and four of them each need a
slice of their own that leaves the repo green: the evidence collection (T2), the bounds and release paths (T3),
the offline CLI (T6) and the restore proof (T7) cannot be folded into one another without a task of eight or
nine criteria. The two recurring pieces are folded in as the skill asks: the 0-bytes-per-frame allocation test
sits in T4, where the idle path first exists, and the format doc sits in T1 with the bundle it describes. T10 is
only the heavy timing pass, which the orchestrator parks for a quiet window on the owner's PC.

What the plan starts from, read this session:
- `src/Economicon.Reports` (from `crash-reports`): the reports folder, the folder-name ids, the privacy filter,
  `RecentLogCopy`, `ReportOnDisk`, the manifest-written-last rule, and the twenty-report clean-up. A moment
  report reuses all of it, so an agent reads a crash and a moment the same way.
- `GameHost.TryCaptureFrame` / `TryCaptureView` (`src/Economicon.Host/GameHost.Pictures.cs`): the asynchronous
  capture, one in flight, told on the capture's own thread, naming the submitted frame and the shown tick.
- `WorldSnapshot.Of` / `WriteTo` and `SaveWriter.Write` with `SaveContents` (`src/Economicon.Persistence`): the
  tick-boundary copy and the save path, already public.
- `RecentLines` (`src/Economicon.Core`): the bounded ring the crash guard installs on `JsonLinesLog`, so
  retention needs no new logging path.
- `InputBindings.Action` / `ActionState.WasPressed` (`src/Economicon.Platform`): a press that does not repeat.
- `DevelopmentTools` and `ToolsScreen` (`src/Economicon.DevTools`, `packs/economicon.devtools`): the pattern for
  an engine pack of layout files opened over a game's own screen, taking the keyboard while it is open. The note
  box follows it instead of drawing text by hand.
- `econ report list|read` (`src/Economicon.Cli/ReportCommand*.cs`, `ReportListed`, `ReportOptions`): the command
  family to extend rather than add.

Routine choices, with the reason in one line each: the moment bundle goes in the same reports folder as a crash
report and through the same `econ report` verbs, because the goal's own requirement is that an agent finds and
reads them the same way and the folder, ids and clean-up already exist; the note box is a pack of layout files
rather than hand-drawn text, because `m5-widgets` and `m5-layout-files` landed after this goal was written and a
data mod can then restyle it.

## 2026-12-25 - T1: where a moment report lives, and its bundle and manifest

A moment report is now a folder beside the crash reports, written by `MomentReport` in `Economicon.Reports`:
`Begun` makes the folder and names `picture.png`, `save.esav` and `log.jsonl` inside it for the collectors to
write; `Finish` takes `MomentEvidence` and writes `moment.json` last and whole. The folder's first word is the
report's kind, so a moment's id is never a crash's and a listing tells them apart without opening either.
`docs/formats/moment-report-file.md` documents the layout and every field.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 171.2s (build 39.7s, fast tests 125.6s,
guard scan 5.8s). New tests: `MomentReportTests` (12), covering the folder's own name and id, the manifest
written after the evidence, a manifest that cannot be written leaving none behind, the kind and the run's
identity, every artifact named beside the manifest with the bytes a reader will find, the picture's frame and
shown tick apart from the save's own tick, the log range and the lines that fell off the front, evidence that
never came, the note kept exactly, a note over the limit refused by its number, no private text in the note,
and a bundle copied elsewhere reading byte for byte the same. `ReportOnDiskTests` gained two: a moment report
and a crash report told apart by their names alone, and a report renamed by hand read by the manifest inside
it.

**Looked at, not only tested.** Wrote a real bundle through the public surface in a scratch program and read
it back: the folder held `moment.json`, `picture.png`, `save.esav` and `log.jsonl`; the manifest named each by
its own name with the right byte counts, `frame` 91 and `shownTick` 7 beside `tick` 9, and the home folder the
note mentioned came out as `<home>`. `ReportOnDisk.In` answered `kind=Moment manifest=moment.json`.
`econ help --json` advertises `moment.json` format 1 at its document. `econ report list --json` already finds
a moment folder and shows its id and time, with the crash-shaped fields null - T6 adds the kind, the note and
the ticks to what it prints.

### Decision: where the moment report's coordination and bundle writer live, and how much of the crash report they reuse (T1, 2026-12-25)

**Surfaces opened this session:** `GameHost.TryCaptureFrame`/`TryCaptureView`
(src/Economicon.Host/GameHost.Pictures.cs:51, :83 - asynchronous, one capture in flight, `out long frame` and
`out long? shownTick`, told on the capture's own thread through `FrameCaptured`/`CapturedFrame`);
`WorldSnapshot.Of` (src/Economicon.Persistence/WorldSnapshot.cs:100, tick-boundary copy) and `WriteTo`
(WorldSnapshot.Write.cs:33), `SaveWriter.Write` with `SaveContents` (snapshot, modules, stores, session,
content fingerprint); `RecentLines.TryCopyTo` and `RecentLinesKept(FirstLine, LastLine, LinesNotKept)`
(src/Economicon.Core); `InputBindings.Action` (src/Economicon.Platform/InputBindings.cs:191) and
`ActionState.WasPressed` (ActionState.cs:33); `EditableText` (src/Economicon.UI/EditableText.cs:28) with
`MostCharactersAFieldHolds = 256`, and `WidgetTree` (WidgetTree.cs:13); and in `Economicon.Reports`:
`ReportsFolder.Default`, `ReportFolderName`, `ReportOnDisk`, `PrivateText`/`WithoutPrivateText`, `ReportJson`,
`EngineBuild`, `CrashReport`, `CrashManifest` and `ReportsInTheFolder` (twenty kept).

**Options:**
- *A moment writer beside the crash writer in `Economicon.Reports`, sharing the reports folder, the folder-name
  ids, the privacy filter and the clean-up; the kind in the folder's first word; its own `moment.json`.* The
  folder, the ids, the twenty-report clean-up and the filter all already exist there and are internal to that
  assembly, so nothing has to be opened up or written twice. Offline reading (T6) keeps depending on nothing
  but `Economicon.Reports`, which `econ` already references; the crash report's own code is untouched but for
  passing its kind to the folder name.
- *A writer in `Economicon.Host`, where the capture and the save already are.* Would have to reach the folder
  naming, the privacy filter and the clean-up from another assembly, making each of them public for one
  caller, and would put report reading behind the host - which `econ report` must not need (goal.md: listing
  and reading work after the game exits, without starting graphics).
- *One generalized report writer both kinds render through.* The two kinds share only the folder, the ids and
  the filter; their evidence has nothing in common (an error and a command log against a picture, a save and a
  note), so a shared writer would be an abstraction over one real difference with two callers - what the
  code-quality rule says not to build before a caller needs it.

**Chosen:** the first. The goal's own requirement is that an agent finds and reads a crash and a moment the
same way, and everything that makes that true is already in `Economicon.Reports`. What is reused, exactly: the
reports folder (`ReportsFolder.Default`, unchanged, still named `crash-reports` on disk - see A3), the
folder-name shape (stamp plus six random hex digits, with the kind as the first word), the privacy filter
(`PrivateText`, including on the note the player typed), the clean-up (`ReportsInTheFolder`, which keeps the
newest twenty of both kinds together because it goes by `ReportFolderName.IsOne`), and the JSON pieces that
say what a run had loaded and what machine it was on (`ReportJson`, `EngineBuild`). What is its own: the
manifest file name `moment.json` (`report.json` is already the run report's), the manifest's fields, and the
`moment-` word in the folder name, so that the two kinds' ids can never be confused.

**Routine choices, one line each.** `RunFacts` over `CrashFacts`: the same four facts describe the run behind
either kind of report, and the type is now named for what it holds rather than for one of its two readers (a
compiler-checked rename, no behaviour changed). `ReportOnDisk.FormatVersionOf(kind)` over the old
`FormatVersion` property: with two kinds of manifest there are two format versions, and the CLI has to ask for
one. `ReportOnDisk.Manifest` is now null for a folder renamed by hand that holds no manifest of either kind,
because nothing there says which manifest to look for; `ManifestFound` answers that as it answers a manifest
that is not there. The manifest writes a fixed set of keys per artifact (`file`, `bytes`, `notWritten`, then
the kind's own numbers) rather than leaving some out when a piece succeeded, so an agent reading it never has
to test whether a key exists.

**Notes for review.** `src/Economicon.Reports/PublicAPI.Unshipped.txt` changed: the declared public API, which
had to record `RunFacts`' new name and the moment report's surface (`MomentReport`, `MomentEvidence`,
`PictureOfTheMoment`, `SaveOfTheMoment`, `RecentLogCopy`, `ReportKind`, and `ReportOnDisk`'s `Kind` and
`FormatVersionOf`). `tests/Economicon.Cli.Tests/HelpCommandTests.cs` gained the `moment.json` row and its two
existing `ReportOnDisk.FormatVersion` references became `FormatVersionOf(ReportKind.Crash)`: the format list
`econ help` prints now has one more entry, which the repository's own
`Help_AdvertisesOneFormatForEveryWriterTheEngineHas` requires of any new writer that declares a format.

**Follow-ups noticed (not tasks).**
- `MomentReport.Begun` makes a directory and reads the machine's facts, so T2 must start a report off the
  frame thread or move those behind the capture it already runs there.
- `MomentReport.MostNoteCharacters` is 256 because that is all `EditableText` holds; T5 must build the note
  box at that same constant rather than its own number.
- `econ report list|read` shows a moment report's id and time but none of its own fields yet; T6 adds the
  kind, the note and the ticks, and must stop reading a moment manifest as if it were a crash's.

## 2026-12-25 - T2: collecting a moment's picture, state copy and recent log off the frame thread

A moment's evidence is now gathered across the four threads it comes from, by `MomentBeingCollected` in
`Economicon.Reports`. The frame selects the picture and starts the window's existing asynchronous capture
(`PictureSelected`); the capture tells what became of the file on its own thread (`PictureWritten`); the
simulation copies the world between two ticks and hands the copy over (`StateCopied`); and a thread the host
keeps for reports writes the save and the log (`CollectTheEvidence`) and then the manifest (`Published`).
Nothing here starts a thread and no telling waits for another.

The simulation's side of that is `GameHost.QueueStateCopy` / `TryReadStateCopy`, which mirror the state hash
the driver already answers between ticks (`SimulationDriver.AnswerStateCopy`, beside `AnswerStateHash`). The
game's own `CopyTheState` runs where a tick runs, so no frame reads a store a tick is changing, and it
answers a `StateOfTheMoment`: the tick, and a `WriteTheState` that writes the copy later. The report holds
that copy from the boundary until the save is written and drops it immediately after.
`MomentReport.TheSaveWritten` and `TheRecentLogWritten` write the two files the report owns; the log comes
straight off `RecentLines` with no flush of and no wait on `JsonLinesLog`'s writer thread. The manifest now
names every view the picture drew with the publication each showed, and says how far the save's own tick
stands past what was drawn (`ticksAfterThePicture`), so no reader can take the save for the state in the
picture.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 197.8s (build 77.1s, fast tests 111.5s,
guard scan 9.2s). New tests: `MomentEvidenceTests` (7) - the copy written beside the manifest with its own
tick, a copy the simulation refused, a save a full disk leaves none of, the ring's lines and range, the lines
that fell off its front, no private text in them, and a log a full disk leaves none of;
`MomentBeingCollectedTests` (8) - the whole of one request, a telling that does not wait on another stage,
the capture finishing before the frame said what it selected, evidence that never comes given up inside its
wait, a selection no capture was free for, publishing before the evidence is collected refused, the state
written as it was copied and not as the world went on, and two requests told out of order keeping their own
evidence; `GameHostTests.MomentEvidence` (3) - the copy taken on the simulation thread at a boundary and read
once, frames going on while the picture is held and the copy has not come back, and a whole bundle written on
its own thread while the frames go on, its PNG decoded and its save read. `MomentReportTests` gained two:
the views and the distance to the save, and a picture that drew no publication naming no distance.

**Looked at, not only tested.** Took the bundle the host end-to-end test writes and read it with the engine's
own tools: `econ report list --reports <folder> --json` finds it by id and time, and
`econ report read <id> --reports <folder> --json` gives the manifest word for word - `picture` with
`frame` 3, `views` and `shownTick`, `save` with its own `tick` and `ticksAfterThePicture`, and the picture
and save as paths with their byte counts rather than bytes. The PNG decoded to the red the view drew and the
save held exactly what the copy was taken of. The scratch folder was removed afterwards.

### Decision: how a moment report gets the world's state at a tick boundary (T2, 2026-12-25)

**Surfaces opened this session:** `SimulationDriver.QueueStateHash`/`AnswerStateHash`/`TryReadStateHash`
(src/Economicon.Host/SimulationDriver.Steps.cs:53, :81, :65) and the pass loop that runs them
(SimulationDriver.cs:318); `SessionPort` (src/Economicon.Host/SessionPort.cs:6 - four delegates and no world,
which is how the frame layer names no simulation type); `SnapshotWriter.TrySave`/`WriteTheSaveWaiting`
(src/Economicon.Persistence/SnapshotWriter.cs:118, :184 - the pooled copy taken on the world's thread and
compressed on the host's); `SaveWriter.Write` with `SaveContents` (src/Economicon.Persistence/SaveWriter.cs:39,
SaveContents.cs:12 - snapshot, modules, stores, session, fingerprint); `RunCommand.TheWorldSavedTo`
(src/Economicon.Cli/RunCommand.cs:219, where a game assembles those five today); and the project graph -
`Economicon.Host` references Render, Reports and Audio and not Persistence or Sim.

**Options:**
- *A `CopyTheState` the game hands in, answered between ticks, carrying a `WriteTheState` the report runs
  later.* The driver already answers a client's question between ticks for the state hash, so the copy is the
  same shape and the same handshake: ask on the frame thread, answer on the simulation's, read once. The
  game's delegate is where the world, the session and the fingerprint already are, so a copy is exactly the
  five things `SaveContents` holds, gathered where `RunCommand.TheWorldSavedTo` gathers them now. The host
  stays free of `World`, `WorldSnapshot` and `SaveContents`.
- *Give `Economicon.Host` a reference to `Economicon.Persistence` and let it build the save itself.* The host
  would then name `World`, `WorldSnapshot` and `SaveContents`, which is the one thing `SessionPort` was built
  as four delegates to avoid: the frame layer would gain the simulation's persistence for one caller, and
  every game would be bound to the engine's idea of what a save of its world holds.
- *Reuse `SnapshotWriter`'s pool as it stands.* It writes a snapshot's own bytes and not a save: no head, no
  modules, no stores, no session. A report's save has to be an ordinary save (T7 restores it and continues it
  against its source session, and `econ` reads it through the save path), so the pool would have to grow a
  second output shape for one caller.

**Chosen:** the first. It is the handshake the driver already has, it keeps the simulation's types out of the
frame layer, and the copy a game makes is the one it already knows how to make. What it costs: the copying
itself is a tick's own cost, so a game that copies more than it should slows a tick - the delegate's
documentation says to copy and nothing else, and `WriteTheState` is where the compressing and the file go. A
report asks for one copy at a time and `QueueStateCopy` refuses a second while one is being taken or waiting
to be read, as `QueueStep` refuses a second step.

**Routine choices, one line each.** `PictureOfTheMoment` gained `Views` as a third positional field over an
`init` property: a record struct cannot carry a field initializer without a parameterless constructor, and
the declared API records the change either way. The picture's stage waits for two tellings rather than one
because the frame must start the capture to learn which frame it got, so the capture may finish first - a
bug the first version had, now covered by
`PictureWritten_BeforeTheFrameToldWhatItSelected_StillKeepsTheFrameItWasTakenOf`. The save is the one file in
a bundle not passed through the private-text filter: it is the engine's binary save format, where a
replacement would find nothing to replace and leave a save no load could read. The note is taken at
`Published` and not at construction, so the save and the log are written while the player is still typing and
the typing is never counted as the report's own time (goal.md, *Performance*). The evidence stages share one
wait rather than each having it over again.

**Notes for review.** `src/Economicon.Reports/PublicAPI.Unshipped.txt` changed: the declared public API, which
had to record `ViewInThePicture`, `StateOfTheMoment`, `WriteTheState`, `MomentBeingCollected`,
`MomentReport.TheSaveWritten`/`TheRecentLogWritten` and `PictureOfTheMoment`'s new field.
`src/Economicon.Host/PublicAPI.Unshipped.txt` changed: the same, for `CopyTheState` and `GameHost`'s
`QueueStateCopy`/`TryReadStateCopy`.

**Why no test for "no blocking `ReadPixels` or `PictureWrites.Save` on the frame thread".** It holds by the
assembly graph rather than by a check: `Economicon.Reports` references `Economicon.Core` alone, so nothing in
the report path can name either, and the only picture a report gets is the one
`GameHost.TryCaptureFrame` begins asynchronously - which
`AMomentsBundleIsWrittenOnItsOwnThreadWhileTheFramesGoOn` drives end to end.

**Follow-ups noticed (not tasks).**
- `HostFrameReport.Shown` holds each view with the publication it drew but is internal, so a game cannot yet
  fill `PictureOfTheMoment.Views` from a real frame. T4's wiring needs a public reading of it, without
  allocating per frame.
- `MomentBeingCollected` bounds nothing: one request at a time, the wait, the retained copy and the log bytes
  are all T3's, which also owns cancelling and shutdown.
- `MomentReport.Begun` still makes a directory and reads the machine's facts on whatever thread calls it; T4
  must call it off the frame thread or move those behind the capture.

## 2026-12-25 - T3: bounding a run's reports and releasing what they hold

A run now owns its moment reports through `MomentRequests` (`Economicon.Reports`), with
`MomentReportLimits` as the host configuration it works within: `Outstanding` (1), `PicturesHeldAtOnce` (1),
`RecentLogBytes` (256 KiB) and `RecentLogLines` (2,048), and `EvidenceWait` (10 s). `NewRecentLog()` makes
the ring from the last two, so the bytes a report may hold of the log are set in one place and handed to
both `JsonLinesLog` and the reports. `Outstanding` and `EvidenceWait` are checked where they are set: a run
that collects none would refuse every press, and a wait of nothing would fail every request before a stage
could answer.

`TryBegin` either answers the request a frame tells its stages to or answers false with the reason there is
none - the bound, with the number in it, or the system's own words where the folder could not be made. A
refused press counts what is already collecting and does nothing else: no folder, no file, nothing another
request's evidence could land in. One thread takes the steps of every request in the order they were asked
for (`MomentRequests.Steps.cs`): it waits for a request's evidence, writes the save and the log, and writes
the manifest when `Submit` hands over the note. `TryTakeWhatEnded` is how the frame learns what became of
one (`MomentThatEnded`: the id, the folder, `HowAMomentEnded` and, for a failure, the stage and the reason),
without ever waiting on a report being written.

A request that reaches no manifest leaves nothing. `Cancel` lets go of every stage it is waiting at on the
spot - the report thread's wait ends on the telling, not on the step behind it - and the step that follows
drops the copy of the world, removes the folder and says it was cancelled. A failure does the same and names
the stage: `the evidence` where the picture and the copy did not both arrive inside the wait, `the manifest`
where the report itself could not be written. `Dispose` gives up every request still collecting the same
way and joins the thread. `MomentBeingCollected` gained `Cancel`, `Cancelled`, `Report`,
`HoldsTheCopyOfTheWorld` and a lock taken once a stage (never on a frame) that keeps a telling arriving
after the release from reaching a handle that has gone.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 140.9s (build 51.8s, fast tests 84.5s,
guard scan 4.6s). New tests, `MomentRequestsTests` (13): a press beyond the bound refused with the bound in
the reason, a refusal making no folder, a reports folder nothing can be made in, cancelling while the
evidence is still waited for, cancelling after it is collected, the copy of the world released on cancel,
evidence that never arrives, a disk with no room ending the request at the manifest, a failed capture still
publishing the rest and leaving no picture file, shutdown with a request in flight, a whole bundle after a
cancellation, a run that collects none refused where it is set, and the ring the limits describe.

**Looked at, not only tested.** Drove `MomentRequests` into a scratch reports folder - one request published,
one cancelled, one left collecting at shutdown - and read the folder with the engine's own tools:
`econ report list --reports <folder> --json` gives `"total":1`, the published one alone, and
`econ report read <id> --reports <folder> --json` gives its manifest word for word with the note, the
picture's frame and shown tick and the save's own tick and `ticksAfterThePicture`. A third press while two
were collecting was refused with the bound in the reason. The scratch folder was removed afterwards.

### Decision: how a run bounds its reports and who releases what they hold (T3, 2026-12-25)

**Surfaces opened this session:** `FrameCaptures` (src/Economicon.Render/FrameCaptures.cs:19 - "a fixed
number of capture slots, each owning the download buffer its captures read through, bounds both the captures
in flight and the memory they hold"), and `GameHost.TryCaptureFrame`/`TryCaptureView`
(src/Economicon.Host/GameHost.Pictures.cs:51, :83 - one slot today, `capacity: 1`, and a second capture
refused while one is in flight); `RecentLines` (src/Economicon.Core/RecentLines.cs:23 - both bounds taken
when the ring is made, a line costing nothing on the heap) and the one run that sizes one today
(src/Economicon.CrashSmoke/Program.cs:61 - 8 KiB over 64 lines); `ReportsInTheFolder.HowManyAreKept`
(src/Economicon.Reports/ReportsInTheFolder.cs:28 - twenty reports, sized at "up to a quarter of a megabyte
of the run's log" each); `MomentReport.Finish`/`WriteTheManifest`
(src/Economicon.Reports/MomentReport.cs:185, :238 - the manifest written last and whole, and removed where
half of one was written); and `ReportOnDisk.KindOf` (src/Economicon.Reports/ReportOnDisk.cs:109 - a folder
with no manifest is no report to a reader).

**Options:**
- *One coordinator owning the bound, the thread and the giving up.* A press counts against the bound and is
  answered or refused in what it takes to read a list's count; the thread that waits for evidence is the same
  one that writes the save and the manifest, so a request that stops answering holds nothing else; and the
  one thread that ends a request is the only one that reads the copy of the world, so the copy is dropped
  without a handover. Shutdown is then one thing: cancel everything, drain the steps, join.
- *The bound in the host, the thread in the host, and the release left to whoever cancels.* The host already
  owns the capture slots and the frame, so the knobs could be read there. But then every game that drives a
  report has to get cancellation, failure and shutdown right itself, and `Economicon.Host` would have to hold
  the list, the thread and the outcomes for one feature - the same tangle `SessionPort` was four delegates to
  avoid (src/Economicon.Host/SessionPort.cs:6).
- *A thread per request, so no request waits behind another.* `FrameCaptures` keeps one thread for every slot
  and a report is far rarer than a capture; a thread for a press the player makes once an hour is a thread
  started and joined for nothing, and shutdown would have to join as many as were in flight.

**Chosen:** the first. The bound a press is counted against (`Outstanding`) is also the bound on the copies
of the world a run holds, because a request holds exactly one, so there is one number to reason about rather
than two that can disagree. What it costs: the requests share one thread, so a second request's evidence is
collected after the first's wait ends - with the default of one outstanding that is unreachable, and with
more it is bounded by `EvidenceWait`, which is why the wait exists. The retained capture storage stays a
separate number (`PicturesHeldAtOnce`) because it is the host's capture slots and not a report's own memory;
T4 hands it to `FrameCaptures` in place of today's hard-coded `capacity: 1`.

**Routine choices, one line each.** `System.Threading.Lock` over `lock` on an object in both new files: the
analyzer requires it (MA0158) and neither lock is taken on a frame, which is the one reason `RecentLines`
avoids it. `MomentRequests` is two files (`MomentRequests.Steps.cs` holds the report thread) because one was
438 lines against the guard's 400. `MomentReport.Remove` is internal, not public: `MomentRequests` is the
public path to a report now and nothing outside the assembly needs it. The refusal names the bound by
putting the count in the sentence rather than a second number, because at a refusal they are the same.

**Why `HoldsTheCopyOfTheWorld` is public.** It is the only way a test can show that a request that ended let
go of the largest thing it held: `GC.Collect` is banned in this repo, so a weak reference proves nothing. It
is also the fact a diagnostic would want (goal.md, *Risks and unknowns*: "prove lifetime through cancellation
and shutdown").

**Notes for review.** `src/Economicon.Reports/PublicAPI.Unshipped.txt` changed: the declared public API, which
had to record `MomentRequests`, `MomentReportLimits`, `MomentThatEnded`, `HowAMomentEnded` and
`MomentBeingCollected`'s `Cancel`, `Cancelled`, `Report` and `HoldsTheCopyOfTheWorld`.

**Follow-ups noticed (not tasks).**
- Cancelling and submitting the same request in the same instant is first-come: a cancel that lands while the
  manifest is being written still publishes it. No interface reaches both at once, so nothing in the repo can
  do it.
- `MomentRequests.TryBegin` makes the report's folder on the thread that calls it, which is still one
  directory on the frame thread if T4 calls it from a press. T4 decides where that call goes.

## 2026-12-25 - T4: one rebindable key starts a report in a hosted game

The key is now an ordinary binding of an engine pack. `packs/economicon.moments` declares
`economicon.moments:report-a-moment` on F12 and nothing else, so a player's or a mod's pack moves the report
by patching that one def and no file the engine ships names a key. `MomentReporting` (new assembly
`Economicon.Moments`) is what a game's program hands its host as the interface step: it walks the frame's key
events, asks the host's own bindings what each key means, and on a press of that action selects the picture,
asks the simulation for a copy of its world and begins one request. A repeat is not a press, so a hand
resting on the key collects one moment rather than one a frame. The key is taken out of the frame whether or
not a report is begun, so the press that asked for a report never also acts on the game.

The surface knows no game: it is handed the run's facts, the machine's facts, the game's own
`CopyTheState` and the game's own logger, and it reaches the host through nothing but the public API. The
host does not reference it - the game's program is what puts the two together - which
`PresentationArchitectureTests` now holds, together with a rule that none of the three assemblies a moment
report is made by (`Economicon.Moments`, `Economicon.Reports`, `Economicon.Host`) names a game, sample or
stand-in mod of this repo.

A press while a report is already open is refused with its reason and queues nothing: no folder is made and
the request already collecting is untouched. A press after the game has been asked to close is refused the
same way, because a host that is closing has told its simulation to stop and asking a stopping simulation
for a copy of its world throws. **On focus loss** nothing is given up: the capture and the copy need no
focus, so a player who alt-tabs away while his report is gathered still gets it, and the keys the system
lets go of on focus loss are releases, which start nothing.

What the run reports of each request is `HowTheReportIsGoing` - the id, the folder, how it ended (null while
it is pending), the stage a failure was at, how long it took and what the system said - and one log line per
request beside it: begun, refused and ended, with the stage, the reason and the milliseconds. The note the
player typed is in none of them.

`GameHost` gained three small readings the surface needs: `AFrameHasBeenShown` (a key pressed in the very
first frame is read before anything has been drawn, and that is an answer about the moment rather than a
fault), `HostFrameReport.ViewsShown`/`ViewShownAt` (every view the frame drew with the publication each
showed, read without allocating, which fills the manifest's `views`), and `PicturesHeldAtOnce`, which
replaces the hard-coded `capacity: 1` so that `MomentReportLimits.PicturesHeldAtOnce` is the one place the
memory a run's captures hold is set (the decision in T3 said T4 would hand it over).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN (see the line below the run at the end of this
entry). New tests, `MomentReportingTests` (11): the key bound by the pack alone, one press one request, a
held key starting no more, the report's own key taken and the game's left alone, a second press refused and
queued nowhere, focus loss keeping the request, the frame the window last showed selected on the press, the
whole bundle published on submit, cancelling publishing nothing and letting a later press through, a press
after the close refused, a request whose evidence never came reported as failed with its stage, and the
pending-then-ended report carrying no note. `ReportFrameAllocationTests` (3): a frame with nothing pressed, a
frame with a key the game bound pressed in it, and the ring the report limits make costing a warmed log
nothing per line.

**Looked at, not only tested.** Drove a real 320x180 host in a scratch program through nothing but the public
surface: the pack loaded with no faults, `econ` said the report key is F12, one press began
`moment-20261225-153315-56e5c8`, a second press came back "a report of this moment is already being
collected; submit or cancel it first", and submitting a note published the bundle in 21 ms.
`econ report list --reports <folder> --json` found it (`"total":1`) and the folder held `moment.json`,
`picture.png` (a real 320x180 PNG), `save.esav` and `log.jsonl`. The manifest named `frame` 5 beside the
save's own `tick` 3, the note word for word, and the run's pack; the bundle's own log held both diagnostics
with the home folder replaced by `<home>`. The scratch folder was removed afterwards.

### Decision: where the surface a game collects a report through lives (T4, 2026-12-25)

**Surfaces opened this session:** `DevelopmentTools` (src/Economicon.DevTools/DevelopmentTools.cs:34, :79,
:85 - a game's program composes it, its action is a static id read once, and `WhatTheToolsTook` is the
`TakeInput` step), `DevelopmentToolsOverTheScene` (samples/SampleScene.Run, the whole of what a game writes
to have them) and `Economicon.DevTools.csproj` (references UI and Host, pack content travelling beside the
assembly); `PresentationArchitectureTests.TheDevelopmentTools_AreReachedByNoHeadlessOrSimulationProject_AndNotByTheGameHost`
(tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:165); the project graph -
`Economicon.Host` references Render, Reports and Audio, and `Economicon.UI` references Core, Content,
Platform and Render, so neither reaches the other.

**Options:**
- *A new assembly above both, as the tools are.* The press is read against the host's bindings and the note
  box (T5) is built out of the interface's widgets and layout files, so the surface needs Host and UI, which
  is exactly the pair the tools already sit above. A game that reports no moments then does not carry it, and
  the host stays what it is.
- *In `Economicon.Host`.* The host already references Reports, so the request and the capture would be in one
  place - but the note box would then need the interface, and giving the host a reference to
  `Economicon.UI` would put the whole widget system into every hosted game for one feature. It would also
  make the report the host's rather than the game's, so a game could not leave it out.
- *In `Economicon.DevTools`.* The reference set is already right, but a report is a thing a player presses
  in a shipped game and the tools are compiled only into a development build: a release build would have no
  report at all.

**Chosen:** the first. What it costs: a game's program composes one more thing, as it already composes the
tools, and the two interface steps have to be chained by the game, because a host takes one
(`GameHost.InputStep`). The sample does that in T9.

**Routine choices, one line each.** The assembly is `Economicon.Moments` and the pack `economicon.moments`,
not `.Reports`: `Economicon.Reports` is the bundle on disk and its reader, and this is the moment being
reported out of a running game, so a maintainer reading either name knows which side he is on. One report at
a time from the key, refused with its own reason rather than counted against
`MomentReportLimits.Outstanding`: there is one note being typed, so a second request from the key would be a
report of the same moment with nowhere to put its note, and the run's bound still bounds a run that drives
requests from more than one place. `HowTheReportIsGoing.Ended` is a nullable `HowAMomentEnded` rather than a
fourth case of its own, so "pending" is the absence of an ending and no second enum can disagree with the
first. `HostFrameReport.ViewShownAt` answers `Economicon.Reports.ViewInThePicture` rather than a tuple or a
near-duplicate record: the host already references that assembly and that type is exactly a view with the
publication it showed. The elapsed time is measured from the press and so includes the typing, which is why
the stages are measured separately (T10) and why the field is documented as the request's own time.

**Why a press while the game is closing is refused.** `GameHost.RequestStop` tells the simulation to stop,
and `QueueStateCopy` throws on a stopping simulation: without the refusal, a key pressed in the frame after a
window close would throw out of `NextFrame`. A window close is handled after the interface step in the same
frame (`GameHost.Frames.cs`), so the frame that throws is the next one - reachable by any player who presses
the key as he quits.

**A defect this task found and fixed.** Cancelling a request whose capture was still writing left a folder
behind: the report thread removed the folder, then the capture closed its PNG and made the folder again, so
the player was left with a stray `picture.png` in a folder no listing counts as a report.
`MomentBeingCollected.PictureWritten` now removes the folder when the request has been given up, which is the
only thread that knows the file is finished. `Cancel_TheRequestThePressBegan_PublishesNothingAndLetsAnotherPressThrough`
fails when that is reverted. The race was unreachable before this task, because no real capture wrote into a
report's folder.

**Notes for review.** `src/Economicon.Host/PublicAPI.Unshipped.txt` changed: the declared public API, which
had to record `AFrameHasBeenShown`, `PicturesHeldAtOnce` and `HostFrameReport`'s `ViewsShown` and
`ViewShownAt`. `src/Economicon.Moments/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` are new: a new
public assembly declares its API, and everything in them is this task's own surface.
`src/Economicon.Reports/PublicAPI.Unshipped.txt` is unchanged by this task (it carries T3's entries).
`.github/macos-gate.slnf`, `gate-cli.slnf`, `gate-values.slnf` and `gate-rest.slnf` changed: CI builds from
solution filters and two new projects had to be in them, with the test project in the one part that holds the
suites needing a GPU device, as the tools' own tests are.

**Follow-ups noticed (not tasks).**
- `Refused` stays set until the next press that gets a report, so whatever shows it decides how long the
  player sees it. T5 shows it with the box.
- A game with both the tools and the report has to chain two `TakeInput` steps and merge their `TakenInput`,
  because a host takes one. T9 writes that for the sample; if more than one game needs the same three lines,
  the engine should offer them.
- `MomentReporting` drains the run's whole ended queue, so a run that began a request somewhere other than
  the key would have that request's time measured from this surface's last press. Nothing in the repo does.

## 2026-12-25 - T5: the note is typed in a box the report key opens

**What changed.** A moment's note is now typed in a real box, built out of the report pack's own layout files
and drawn over whatever the game is drawing. `NoteBox` (src/Economicon.Moments) opens the
`economicon.moments:note` screen into a widget tree of its own, in the `economicon.moments:plain` theme;
`packs/economicon.moments/defs/note.json` is the layout (a panel holding the line it says, the field and the
submit and cancel controls) and `defs/theme.json` its look. `MomentReporting` drives it: a press that begins a
report selects the picture and then opens the box; what the system says was typed goes to the field, the
navigation and editing actions the `economicon.ui` pack binds move the caret and press a control, and the
pointer is reported against the box each frame. While a note is being typed the surface takes every key and
the pointer over the box, so neither the letters of a note nor a click on a control reaches an action the game
bound; the frame of the click that submits is still the box's and every frame after it is the game's again. On
submit the box says the report is being written, and when the request ends it says where the bundle went, or
why there is none, and stands for six seconds before closing itself. A press that gets no report at all opens
the box to say the refusal.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 116.4s (build, fast tests, guard scan). New
tests, `NoteBoxTests` (15): the pack's layout gives a field and two controls, the field holds the keyboard on
opening, typing and editing leave what was typed, a note with characters outside the basic plane survives to
the unit, each control asks once and only once, the focus moves to a control and activating it asks the same,
a word with something coming after it leaves the box standing, a last word stands its time and closes it, one
said with no box open opens one, and a box asked for a note again starts empty. `NoteOverTheGameTests` (16):
the press opens the box, typed text reaches the field through the platform's own text events, a bounded note
with astral characters is submitted exactly as typed, a note past the bound is kept to it and still submitted,
the game's own key is left alone while the note is typed and reaches the game again after submit and after
cancel, a click on submit publishes the bundle and shows its folder, cancel publishes nothing and says so, the
box closes once its last word has stood, a refused press says the refusal in the box, a second press leaves
what was typed standing, a press while the box still stands asks for a new note, a mouse click on submit
finishes the report and reaches no action the game bound, and the pointer away from the box still reaches one.
`NoteInThePictureTests` (1): two reports in one run, the first picture holding exactly one colour (the scene
before the box was drawn) and the second more than one (the box in it), both decoded out of the PNG the report
wrote.

**Looked at, not only tested.** Drew the box over a real 640x640 host and read the published PNG back as a
picture: the line saying where the report went, the field with the note standing in it, and the submit and
cancel controls, laid out in the middle of the window, with the frame underneath drawn as it was. The
bundle's own `moment.json` carried the note word for word, read back by the tests through the manifest.

### Decision: how the player is shown where his report went (T5, 2026-12-25)

**Question:** the box takes the note; what shows the folder the bundle went to, given that ordinary input
routing has to come back the moment the note is submitted?

**Options:**
- *The box stays up and stands down by itself.* The note is submitted, the box gives the keyboard and the
  pointer back at once and its field and controls go dead, and it goes on showing one line - first that the
  report is being written, then where it went - for six seconds before closing itself. Nothing to dismiss,
  nothing for the player to learn, and the one line is in the box he was just looking at.
- *The box closes on submit and the game shows the outcome.* `MomentReporting.TheReport` already carries the
  folder and the outcome, so a game could draw it. But then the engine's own feature is only half there: a
  game that draws nothing shows the player nothing, and goal.md asks this surface to "show completion or a
  clear failure with the report's location".
- *The box stays up until the player dismisses it.* A third control, or a key, for a line he has already
  read; and a box left standing over the game until he notices it.

**Chosen:** the first. What it costs: the box has two states rather than one (taking a note, and only
standing), which is why the frame step reads whether the note was being typed before it acts on the frame.
The six seconds are a named constant (`NoteBox.HowLongItsLastWordStands`) measured off a `TimeProvider` the
game hands in, so a test moves that clock by hand rather than waiting.

**Routine choices, one line each.** The box's two moments are two calls rather than one with a flag
(`Says` for a word with something coming after it, `ItsLastWord` for the last one), because only the last one
may close the box and a word said in between must not. The wordings the box says are constants in code, as
the development tools' are, rather than wordings in the pack: the two that matter carry a folder or a reason
and so cannot be written down in data anyway. `NoteBox`'s input is internal and the tests see it through
`InternalsVisibleTo`, because no game calls it - the report surface beside it does - and a public surface
nothing would use is one the engine then has to keep. The font and its size are the box's own, taken once at
construction rather than at every opening, so the frame step that opens it hands in nothing.

**A defect this task found in the repo's own tests.** `MomentReportingTests` opened a game host without
`[NonParallelizable]`, which worked only while it was the one fixture of its kind: a second host fixture made
the two share one process's SDL event queue and a press injected by one was pumped by the other. Both now
carry the attribute, as every host fixture in `Economicon.DevTools.Tests` does.

**Notes for review.** `src/Economicon.Moments/PublicAPI.Unshipped.txt`: the declared public API, which had to
record `NoteBox` and the one changed constructor of `MomentReporting` (it now takes the box). No other
declared API changed in this task.

**Follow-ups noticed (not tasks).**
- A column and a row draw nothing of their own (`WidgetTypes` registers no type for them), so the box's panel
  has no face behind it and its text stands directly over the game; the development tools' panel has the same
  gap and its theme file expects a background too. One widget kind that paints its rectangle would fix both,
  and that is an interface change this goal did not take.
- A game that reports moments must register the screen, widget, view, theme and style def types itself, as
  the sample already does for the tools. T9 does it for the sample; if a second game needs the same five
  lines, the engine should offer them.
- Glyphs converge over frames: a picture taken a frame or two after a long line changes can be missing the
  characters the atlas had not rasterized yet. Nothing a player sees for longer than a frame, and no test
  here depends on a glyph.

## 2026-12-25 — T6: list and read moment reports through econ as JSON

**What changed.** `econ report list` and `econ report read` now cover the reports a player asked for beside
the ones a crash left, in one folder and one shape. A listing gives each report its id, which kind it is in
the one word the engine calls it by, when it was written, the game and the content fingerprint of the run it
came from, and then what its own kind holds: for a crash how the run ended, the error in short and the mod it
was raised in; for a moment the first line of the note and the ticks the picture and the save stand at. The
note preview is cut to the same bound an error's is and never in the middle of a character, because a note
holds whatever the player could type. As text, the one line a listing gives a moment is the note itself. A
read needed no new field: the manifest is passed on word for word, so the whole note, both ticks, how far the
save stands past the picture and the log's own records all reach a reader already, with the picture and the
save named by their paths and never printed. The verb's help now names both kinds, the folder reports sit in
when nothing names one, how a listing pages, and the two format documents.

Two things that were not right were found on the way and fixed. A run's control token was kept out of its
crash reports and not out of its moment bundles: `MomentReport` made a privacy filter of its own for each
report, so a secret handed to the run after the guard was installed - a control server's token is made long
after the first press could happen - reached the copy of the run's log in a bundle. `MomentRequests` now
holds one filter for the run and `KeepOutOfReports` hands a secret to it, as `CrashGuard.KeepOutOfReports`
does for a crash. The format document already promised this; now the code does it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 187.3s (build, fast tests, guard scan).
`ReportCommandTests` (+5, 28 in all): a moment listed beside a crash says which kind each is with the note,
the ticks, the game and the fingerprint, and the crash's note is null; a note longer than a preview is cut
without splitting a character; one moment read whole gives the note as submitted, both ticks, the distance
between them, the log's records and the picture and save as paths; the text listing names the note, and a
moment submitted with nothing typed still reads as a moment and never as an error nobody named.
`HelpCommandTests` (+1): the verb's help names both format documents, the default reports folder and how a
listing pages. `ReportPrivacyTests` (+2): a complete bundle of a run holding a control token holds it in no
file - manifest, note, picture, save, log - and, with no handover, the same bundle does hold it, which is the
negative control. `EconMomentReportProcessTests` (new, 8, slow): the built `econ` as a process over an empty
folder, two bundles, one page of them, a bundle moved elsewhere and read by its folder, an id no report has,
a bundle whose manifest was overwritten and one the game never finished - each parsed from stdout as JSON,
with the exit codes and error shapes the other report tests already hold (0, 2, 4). `WithoutSdlTests` (+1):
the same listing and read of a real bundle on a process where SDL cannot be loaded at all.

**Looked at, not only tested.** Ran `econ report list` and `econ report read` by hand over a folder holding
one moment bundle and one crash bundle, as text and as JSON. The text listing gives one line each, the
moment's being the note the player typed and the crash's its error. The JSON listing carries both kinds in
one shape with each filling its own fields; the read carries the manifest word for word and names the
picture, the save and the log by their full paths with their sizes, and prints no bytes of any of them.

**Decisions and routine choices, one line each.** The listing keeps the crash fields where they were and
adds the moment's beside them rather than nesting each kind in an object of its own: the shape stays additive,
so nothing that already reads a crash listing has to change, and each field is one fact. `kind` is the
lowercase word the folder's name and the manifest both use, not the enum's own name, so a reader sees one
word for a kind wherever it meets it; `ReportFolderName` had that word twice and now has it once, answered
by `ReportOnDisk.WordFor`. The note preview shares the bound an error preview already had rather than taking
one of its own. A listing says nothing a read does not: everything new here is read off the manifest the read
passes on whole, so no field of the listing is a field only the listing knows.

**Notes for review.** `src/Economicon.Reports/PublicAPI.Unshipped.txt`: the declared public API, which had to
record `ReportOnDisk.WordFor` (the one word a kind is called by, so the CLI need not keep its own copy) and
`MomentRequests.KeepOutOfReports` (how a run hands over a secret its reports may not carry). No other
declared API changed in this task.

**A flake in this goal's own tests, fixed.** The gate came up red twice on a PC the owner was gaming on, from
`NoteInThePictureTests`: a fixture that draws the box was disposed while the glyph atlas still carried a
write no frame had submitted, which the renderer refuses, and that one failure then took every later host
fixture in the process with it ("SDL is already running in this process"). `GameThatReportsAMoment` now runs
its glyphs out to the GPU before it is taken down - frames until the carry between them asks for nothing more
- and does it without the assertion `Frame()` makes, so a fixture that already failed is not lost behind a
second failure from its own teardown. Beside it, the wait `FramesUntilTheReportEnds` gives a report before
calling it a hang went from 10 to 30 seconds: a report is collected on a thread below normal priority and off
the cores the owner's game is on, so how long it takes is the PC's to decide; the wait is how a hang is told
from a busy PC and is no budget anything is measured against.

**Follow-ups noticed (not tasks).**
- `TestMod.Presentation.Tests.WidgetSignTests` failed once under the same load, giving up after 200 frames
  waiting for a widget's pixels to reach the GPU. Nothing to do with this goal, and it passes on its own; the
  budget looks tight for a PC whose cores are mostly a game's.
- A game that serves a control connection and reports moments has to hand its token to both the crash guard
  and the moment requests. T9 wires the sample; if a second game needs the same two lines, the engine should
  offer one place to hand a secret over.
- `econ report read` prints the manifest of a bundle whose kind the folder's name does not say by reading
  whichever manifest file is in it. A folder renamed by hand that holds both a crash manifest and a moment
  manifest is read as a crash. Nothing writes such a folder, and a reader given the folder itself is told its
  id either way.

## 2026-12-25 - the gate came up red before T7: a race in the evidence test

**What changed.** `MomentReportingTests.TheReport_OfARequestWhoseEvidenceNeverCame_IsFailedNamingTheStage`
failed the fast check at its thirty-second hang wait, on a PC 65% of which was another program's. It made its
premise with a one-millisecond evidence wait, and such a wait fails a request only where the report's own
thread reaches it before the frame and the capture have handed their evidence over. Under load the report
thread is late, the evidence is already there, the request is collected and then waits for a note the test
never submits - and nothing ever ends it. The fixture can now hold the copy of the world back for good
(`GameThatReportsAMoment.HoldTheWorldCopyBack`), so the stage is one that never answers rather than one that
was merely slow, and the test pumps sixteen frames before the wait, which is longer than any evidence that
was coming takes.

**Evidence.** Proven both ways rather than argued: with the hold the test ends in under a second; with the
hold removed and the same wait it runs the full thirty seconds and fails at "the report ended", which is the
gate's own failure reproduced on purpose. `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 234.1s, with
84% of the PC another program's - the condition the red came from.

## 2026-12-25 - T7: restore a report's save and continue it against its source session

**What changed.** Nothing in the engine: the save a moment report carries was already an ordinary save
written through the persistence path, and this task is the proof of it, the refusals around it and the
document a reader follows. A world is copied at a tick boundary as `WorldSnapshot.Of`, and the delegate the
report runs on its own thread writes it with `SaveWriter.Write` - the same two halves `econ run --save` is
built of, which is what keeps the snapshot on the simulation's thread and the compressing off it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 624.1s (build, fast tests, guard scan),
with 77% of the PC another program's.
`RestoredMomentTests` (new, 3): a world of the till taken to tick 3, its state hash recorded, its save
written into a bundle and read back into a fresh world of the same modules - the restored world stands at the
save's tick with the source's hash, and the same three takings then take both worlds to one hash; a save of a
world built with a mod's own module, restored without that mod, is refused by the engine naming
`testthrows:jamming-till` with nothing of the save reaching the world; and the manifest of a moment of a
modded run names the game, the mod, the pack and the content fingerprint a reader brings, while the bundle
holds only the two files it names and no mod or pack of its own.
`EconMomentReportProcessTests.TheSaveInABundle_LoadedByARunAndInspected_AnswersOnTheWorldTheMomentWasTakenFrom`
(new, slow): the built `econ` over a bundle on disk, in three processes that never saw a game - a read gives
the save's path, `run --load --snapshot` restores it and keeps the world, and `inspect` answers on that
world. It stands at the moment's tick plus the run's own ticks, which is what says the save was restored and
not ignored.

**Looked at, not only tested.** Ran the documented chain by hand over the save bytes a bundle carries:
`econ run scenarios/diag-load.json --save ...`, then `run --load ... --snapshot`, which says "Save made with
0 packs" and "World kept as world.snapshot", then `econ inspect ... --json`, which gives
`{"tick":20,"uncompressedBytes":111,"stores":{"total":1,...,"listed":[{"store":"engine:entity-ids","bytes":16,"hash":"0x26F2A1148CF52011"}]},...}`.
That is the whole of what an agent sees of the state behind a reported moment, and it needed nothing of the
report but the path the read gave.

**The document.** `docs/formats/moment-report-file.md` gained "Restoring the state behind the picture": the
three commands in order, what a reader has to bring (the mods, packs and fingerprint the manifest names, and
that the bundle carries none of them) with the refusals that answer when he has not, and what a restore does
not bring back. The save holds the simulation and nothing else - stores, tick, random root, queued commands,
and a session's commands and sequence numbers where one was saved - and a restored world has no window, no
size, no views or screens open, no theme, no camera and nothing on the graphics card. What a report keeps of
the moment's presentation is the manifest's `picture`: the submitted frame, the publication tick it drew and
every view with the publication each one showed. The ring of per-system times is not restored either, which
`World.RestoreWhatWasChecked` says in its own words: a loaded world reports the ticks it runs from here on.

**Decisions and routine choices, one line each.** The restore tests live in `Economicon.Reports.Tests` over
`AWorldToRun` and the till, beside `RecordedRunTests` - the crash report's own replay test - because the two
ask the same question of the two kinds of report and the project already has the world, the module and the
persistence reference for it. The module a reader is missing is the mod assembly's
(`TestMod.Throws.TillThatJams`, loaded into a context of its own as a pack's code reaches a run) rather than
a second module written for the test: a module this build has only because the mod is there is what an
external module means, and its system throwing every tick costs the test nothing, because the save of that
world is taken at tick 0 and the refusal is what is being read. The end-to-end chain uses
`scenarios/diag-load.json`, as `EconCrashProcessTests` does, and the bundle helper there now takes the state
a test wants copied instead of always the placeholder string.

**Content that is gone is not tested again here.** Acceptance asks that restoring without the modules and
content a report names gives the existing persistence refusal. The module half is a report's own bundle and
is tested above. The content half - a save whose content a pack no longer loaded is gone with - is the same
code on the same save format and is already held by
`Economicon.Persistence.Tests.SampleDataModLoadMissingContentTests`, which checks both that the read lists
the pack and the name and that the restore after it leaves the world untouched. A copy of it in these tests
would be a near-duplicate of a test that is not about reports at all; what is a report's own is that the
manifest names the packs and the fingerprint, which the manifest test holds.

**Notes for review.** This task changed no setting, no golden file and no declared public API; the notes the
check lists are the earlier tasks' and have their reasons in the entries above.

**Follow-ups noticed (not tasks).**
- The world copy a game hands over should carry `Content = the run's fingerprint` in its `SaveContents`, as
  `econ run --save` does, so a reader's content is checked by the save's own head and not only by the
  manifest beside it. The worlds in these tests are built from modules with no packs at all, so they have no
  fingerprint to carry; T9 wires the sample, and that is where it belongs.
- `econ inspect` reads a snapshot and not a save, so a report's `save.esav` is read by a run that keeps its
  world rather than by `inspect` directly. The chain works and is documented, but it is two processes where
  an agent might expect one; `inspect` reading a save's own snapshot would be a small addition to the
  persistence surface.

**A second flake under the same load, in a test of the repo's own tooling.** The check came up red again, on
`ProgramsLeftRunningTests.Start_InATestHostThatIsThenKilled_EndsTheProgramAndWhatItStarted`: reading the file
a started program names itself in threw, because another process on the machine had it open. The test waited
for the file to exist and then read it at once; a file that has just appeared can be held for a moment by
something else on a PC (a scanner opening what was created), and on a busy one that moment is long enough to
meet. The wait is now for a name that can be read rather than for a file that is there, within the same
timeout, which is safe here because the program writes its number elsewhere and moves it in whole. Nothing of
this goal touches that test; it failed because the owner's PC was 71% somebody else's while it ran.

**And the third: the box's glyphs were never really waited for.** The check came up red a third time, on
`NoteInThePictureTests.Picture_OfAFrameWhoseBoxWasOpen_HoldsTheSceneAndNotTheBox` - "Pixels of this 1024 by
1024 texture are still being carried to the GPU" - and that one failure took every later host fixture in the
process with it, because one process holds one SDL app. The teardown added for this in T6 waited on the wrong
thing: it pumped frames until a carry rasterized no glyph, while what the drawer refuses to be given up over
is a page that has not landed, which the engine says in so many words
(`TextDrawer.Dispose`: run frames until `PagesWaitingForTheGpu` is zero). The two differ by exactly the case
that failed: the glyphs of a box are rasterized while the test runs, so the first frame of a teardown
rasterizes nothing and the old loop stopped there, with the page still on its way. It now waits on
`PagesWaitingForTheGpu`, which `TheBoxDrawn` passes on from the drawer's own frame report.

Proven rather than argued, by making the carry slow on purpose: with the fixture's upload budget cut from
2 MiB a frame to 64 KiB, the teardown needs 13 frames, and the new condition passes while the old one fails
with the gate's own message, word for word. The budget is back at the default; nothing in the fixture keeps
it low.

## 2026-12-25 - the gate came up red before T8: the log's own thread had not run

**What changed.** `ReportFrameAllocationTests.Log_ToALogKeepingTheRecentLinesAReportWouldCopy_AllocatesNothingPerLine`
failed the fast check on `Assert.That(output.Position, Is.GreaterThan(0))` with 83% of the PC another
program's. The line it asserted is not one the log promises: the stream is written by a thread of the log's
own, when a buffer fills and on `Flush`, which `JsonLinesLog` says in its own first line. The test now
flushes after the measurement and before the assertion, so what it reads is every line it wrote.

**Evidence.** The value the old assertion read is whatever the writing thread had managed by then: printed
from the same place on this PC it was 524,208 bytes, and on the gate it was 0. The flush is outside the
measured region, so the allocation half is untouched; the test ends in 39 ms.

## 2026-12-25 - T8: rebind, extend and reach the report from mods and a second game

**What changed.** Four things, one per acceptance item.

*The key moves with a pack.* `testmods/packs/testpack-moment-key-mod` patches the one binding def the
engine's report pack holds and changes nothing else. It depends on `economicon.moments`, so it loads after
it whatever order the sources arrive in, and the patch writes its own `input` over the pack's.

*A game's code and a mod's can ask for a report.* `MomentReporting.AskForAReport` is what the bound key
already did, made public: it selects the picture, asks the simulation for the copy and opens the box, and is
refused for the same reasons a press is. The key's own path now calls it. This is the whole of the engine
change in this task.

*The mod asks for one of its own.* `TestMod.Presentation.FloorMoment` watches the warmth its floor view
draws and, once a cell passes the mark the mod was built with, writes a line of its own under
`testmod.floor` saying why and asks the engine for a report, with a note in the mod's words. The line goes
first, so it stands in the recent log the report carries. `FloorView.Open` takes the watch where a game gives
the mod one; the mod now references `Economicon.Moments` and reaches nothing of it but that call,
`Submit` and `Collecting`.

*A second game, composed around the mod.* `GameOnTheModsFloor` (in the mod's own test project) shares
nothing with the engine's report fixture: its world is the mod's floor and stockroom modules, the only view
it opens is the mod's, its save is `WorldSnapshot.Of` plus `SaveWriter.Write` as a game's program writes one,
its note box is the engine's report pack loaded through `PackSet.Open`, and its report is asked for by the
mod rather than by a key. Its simulation is paused on a clock that never moves and stepped, so the warmth a
picture holds is exactly the mod's own arithmetic for the ticks that were asked for.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 250.1s (build, fast tests, guard scan),
with 89% of the PC another program's.

`ReportKeyAModMovedTests.WhatTheReportTook_WithAModsPackPatchingTheBinding_IsOnTheModsKeyAndNoLongerOnThePacksOwn`
(new): the key the engine's pack binds on its own is read through a load with no mod over it, and in a game
with the mod loaded that key starts nothing while the mod's own key starts one report in one folder.

`MomentReportingTests.AskForAReport_WithNoKeyPressed_BeginsOneRequestAndAsksForTheNote` (new): one request,
one folder, no refusal and the box up, with no key pressed at all.

`ModsMomentTests` (new, 5): the picture of the moment the mod reported holds the stove's own cell, the
floor's far corner and a cell two away, each in the red the mod's `WarmthAfter(3)` says that cell had
reached - three different reds, so a cleared window or a picture of the wrong frame cannot pass; the note in
the manifest is the mod's own words and the manifest names the mod a reader needs; the save restores into a
world of the mod's own modules with the stockroom holding exactly the crates the reporting world's held, at
the tick the copy was taken at; the log in the bundle holds the mod's own lines; and the bundle holds the
manifest, picture, save and log and nothing else, in one folder, with the run reporting it published.

**Looked at, not only tested.** Kept one of the mod's bundles and read it with the built `econ`:
`econ report list --reports <folder> --json` gives
`{"id":"moment-20261225-230026-27fc50","kind":"moment","game":"the mod's floor 1.0.0","note":"the floor
reached 39 warmth at the stove","pictureTick":2,"saveTick":3,...}`. That is the mod's own note and the mod's
own warmth coming back through the agents' path, and `pictureTick` 2 beside `saveTick` 3 is the engine
saying the picture shows the publication of the tick before the save's - which is also why the pixels are
read against three ticks of heating.

**Two acceptance halves were already held.** Restoring without the mod a report was made with is
`RestoredMomentTests.TheSave_RestoredWithoutTheModTheMomentWasMadeWith_IsRefusedNamingTheModuleItNeeds`
(T7), and that no engine assembly names either game is
`PresentationArchitectureTests`' own rule, added in T4. Neither is tested again here.

**Decisions and routine choices, one line each.** Chose a public `AskForAReport` over a mod-facing interface
or an event: the acceptance item needs one caller that is not the key, the surface already does the work,
and a method a game and a mod call the same way is what *Moddability* asks for. The second game lives in the
mod's own test project rather than beside the engine's, because that is the only project allowed to reach
the mod and it already has a GPU device and the pixel helpers. Its simulation is paused on a standing clock
rather than paced, because a picture read pixel by pixel needs the tick it was drawn at to be the fixture's
and not the PC's - the first attempt, which paused a paced simulation, came up red at the pause landing on
tick 3 under load. The mod's note and log line carry the warmth as a whole number, because that is what the
floor publishes and what a reader can compare with the mod's own arithmetic.

**Notes for review.** `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` changed because the mod gained
`FloorMoment` and `FloorView.Open` gained the watch a game may give it: a mod declares its public API as the
engine does. `tests/Economicon.Quality.Tests/CommittedPackTests.cs` and `TestPackNamesTests.cs` list the new
test pack, which both read off disk and hold against a committed list. `tests/Economicon.Cli.Rendering.Tests/ServedScreenshotTests.cs`
passes `floor.Open` as a lambda rather than as the method itself, because a method with an optional
parameter is no longer the two-argument delegate that call wants. No setting, analyzer, golden file or CI
step changed; the `.github/*.slnf` and other declared-API notes the check lists are earlier tasks'.

**The slow gate tests of the repo's own tooling were run too.** `PublicApiGateTests` runs the whole check
over a copy of the tree and `BaseBuildCacheTests` builds `econ` at two commits, so both are red while a
session is editing and building beside them: three of them failed in a sweep that overlapped this task's
work, and all twelve pass on the settled tree (6m 3s). Nothing of this task touches them; the declared API
files it changed are what `PublicApiGateTests` exercises, which is why they were run here rather than left
to CI.

**Follow-ups noticed (not tasks).**
- `FloorMoment` asks again on a later frame when a request is refused, and writes its line each time it
  tries. Nothing in this goal's use reaches a refusal there (the mod asks once, from a game that is not
  closing), so the branch is untested; a mod that meant to report under load would want the line written
  once.
- The copy of the world this game hands over carries no content fingerprint in the save's own head, as
  `econ run --save` does. Same follow-up T7 left: the worlds here are built from modules with no packs, and
  T9 is where the sample wires it.

## 2026-12-26 — T9: the whole flow in the visible sample and on all three systems

**What changed.** The sample the owner runs now carries the report surface itself, not as a development tool:
`TheMomentsOfTheSample` composes `MomentRequests`, `NoteBox` and `MomentReporting` over the host with its own
glyph supply and text drawer, and the engine's moments pack joins the sample's load order in every build. A
new line option, `--report-a-moment <note>`, drives the whole flow with no hand on the keyboard: the pack's
own key is pressed, the note typed, the submit control clicked, and the run waits for the bundle before it
writes its JSON, which now names the folder the report went to (`momentReport`). Both variants do it, base
and modded. `TheFactsOfThisRun` holds the facts a report wants about the run, moved out of the crash guard
so both surfaces read the same ones. The sample's screen defs moved out of the tools-only build
(`ToolsDefsModule` → `ScreenDefsModule`, pack id `sample.scene:tools` → `sample.scene:screens`), because a
release build without the tools still has to load the note box's screen.

The sample's copy of the world now carries the run's content fingerprint into the save's own head, which is
the follow-up T7 and T8 left for the sample. A reader who brings the wrong packs is refused by the save and
not only by the manifest beside it.

A starting-thread case joined `Economicon.Host.Tests`, the one entry point that runs a `GameHost` on the
process's own main thread on all three systems (`.github/ci-machines.ps1`, `ci.yml:104`):
`AMomentReported_ByAHostedGame_IsReadBackThroughEconWithTheCellsItDrewAndTheWorldItCopied` presses the pack's
key over a hosted world, submits a note, decodes the bundle's PNG and compares its first pixel with the
warmth the floor module published for the tick the manifest names, restores the save into a fresh world and
checks the tick it stands at, then reads the bundle back with `econ report list --json` and
`econ report read <id> --json` in process.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 358.2s (build 203.6s, fast tests 142.0s, guard 12.6s).
- `dotnet run --project tests/Economicon.Host.Tests -c Release`: exit 0. That is how CI runs these cases, so
  the new one is proved through the program and not only under the test runner.
- `dotnet test tests/SampleScene.Control.Tests --filter SampleSceneMomentTests`: 5 passed. They cover both
  variants' bundles, the picture decoding to 640x360 with more than one colour, the save restoring into the
  sample's own world at the tick the manifest names and holding its eight figures, the save's head naming the
  seven packs the manifest names in load order, and the recent log holding the line the run wrote when it
  opened its packs.
- `dotnet test tests/SampleScene.Run.Tests --filter SampleSceneArgumentsTests`: 50 passed (the new option and
  its two refusals: it needs `--reports`, and it is not taken with `--open-the-tools`).
- `dotnet test tests/SampleScene.Run.WithoutTheTools.Tests`: 3 passed, which is the release build of the
  sample, without the tools, loading the note box's screen.
- `../tradegame-game`, `$env:EngineRoot` pointed at this worktree, `pwsh -NoProfile -File scripts/check.ps1
  -Full`: GREEN in 61.0s (build 40.4s, tests 20.1s, guard 0.4s). `git status --porcelain` there was empty
  before and after, on `main`; no file in that repo was changed.

**Looked at, not only tested.** Ran the sample by hand, both variants, and read the bundle back with the
built `econ`. The commands, exactly as run from the repository root:

```
dotnet run --project samples/SampleScene.Run -c Release -- --capture tmp/t9/hand/base/scene.png \
  --seed 1 --tick 5 --size 640x360 --variant base --reports tmp/t9/hand/base/reports \
  --report-a-moment "the figures stood in a row and the ground went dark"
dotnet run --project samples/SampleScene.Run -c Release -- --capture tmp/t9/hand/modded/scene.png \
  --seed 1 --tick 5 --size 640x360 --variant modded --reports tmp/t9/hand/modded/reports \
  --report-a-moment "the modded figures stood in a row"
econ report list --reports tmp/t9/hand/base/reports --json
econ report read moment-20261226-005020-87b8dc --reports tmp/t9/hand/base/reports --json
econ run scenarios/diag-load.json --load <the save the read named> --runs tmp/t9/hand/runs --snapshot --json
```

The base run loaded seven packs and the modded one ten, `economicon.moments` among them in both, and each
left exactly one bundle. The list gave `"total":1` with the note, `pictureTick` 5 and `saveTick` 6; the read
gave the manifest whole - note word for word, `picture` 2363 bytes at frame 7 with view `sample:scene` at
shown tick 5, `save` 790 bytes at tick 6 with `ticksAfterThePicture` 1, the engine build, the fingerprint
`0x4228EE5C79A5AAFB` and the machine with its GPU - and `artifacts` naming all three files with their paths.

The last command is the restore, and it refuses, which is the right answer and is recorded here because the
summary has to carry it: `The save is not of this world's modules: 'sample:scene' 1.0.0 is in the save and
not in this world; 'diag:load' 1.0.0 is in this world and not in the save.` A game's own save names the
game's own modules, and the engine CLI builds only the engine's, so the state behind a game's moment is
restored by a program that carries that game's modules - which is what the control test does, and what the
format document describes for a reader who has not brought what the state was made of. The CLI chain in
`docs/formats/moment-report-file.md` is proved against an engine-module save in T7 and is unchanged.

The binding is ordinary data and is read as data: `packs/economicon.moments/defs/keys.json` binds
`economicon.moments:report-a-moment` to keyboard `F12`, and a mod moves it by patching that def, which is
T8's `testmods` proof.

**The artifact.** `work/report-hotkey/sample-report/` keeps the base run's whole bundle, the sample's own
capture of the same run beside it, and a README of what is in each. Looked at both pictures: the bundle's
picture is the window as it stood before the box - two columns of the scene's eight figures in the top left
of a dark 640 by 360 window with the tick `5` in the bottom left corner, and no box - and the run's own
capture is the same run a few frames later, the box over the scene with the note in its field, `SUBMIT` and
`CANCEL` under it and the line saying where the report went. That difference is the feature: the picture
kept is the moment, not the box that asked about it. The restored state stands at tick 6 with the scene's
eight figures in it. The log's thirteen lines carry the run's own, with the home folder written `<home>`.

**Notes for review this task added, each with its reason.**
- `samples/SampleScene.Run/SampleScene.Run.csproj:30-31`, the two `<Compile Remove>` lines for
  `ToolsDefs.cs` and `ToolsDefsModule.cs` dropped: those two files became `ScreenDefs.cs` and
  `ScreenDefsModule.cs` and are now compiled in every build, because the note box's screen defs are no longer
  the development tools' alone. The release build without the tools has its own test project, which passes.

**Decisions.**
- Chose `Economicon.Host.Tests` over `Economicon.Cli.Rendering.Tests` for the three-system case: its `Main`
  calls each case on the process's own main thread, while the other lends the main thread only to serves and
  runs its cases on a worker, and a `GameHost` on macOS must be made on the starting thread.
- The box and the development tools both want the host's one input step, so the sample sets an explicit
  policy in `TheInterfaceOverTheScene`: the report step always runs, an open box is the whole interface, and
  otherwise the tools win if they took anything. A comment there says so.
- The save's head cannot carry the manifest's fingerprint number. A fingerprint's number folds in the module
  list, and a save's head holds the world's saved modules rather than the content load's, so the two numbers
  differ by construction; the head carries the packs and the content hash, which is what a reader is refused
  by. The test asserts the pack list, not the number.

**Follow-ups noticed (not tasks).**
- A `--report-a-moment` run's own `--capture` picture shows the box still standing with its last word, because
  the run ends before the box's six seconds are up. Nothing is wrong with the bundle; a run that wanted a
  clean capture of the scene afterwards would have to wait the box out.
- `dotnet run --project src/Economicon.Cli -- report read ...` hung past five minutes once, straight after a
  Release build of the sample, while the same command against the built `econ.dll` answered at once. Looks
  like `dotnet run`'s build step waiting on the output it had just written, not the verb; worth a look if it
  happens again.

## 2026-12-25 - Orchestrator: review T1 to T9 now, the timing pass comes after

Run the final review now, with T10 open: every other goal of this stretch did the same (`m5-devtools-console`,
`m5-inspector-profiler`). The timing pass is measured with all the other waiting ones in one quiet window the
orchestrator arranges. The summary lists T10 as open, with its command and budget. Then open the pull request.

## 2026-12-26 - Adversary round 1 (ced03aec) and the full gate

**Adversary round 1: FIX FIRST.** Two blocking findings, both on the goal's own use; the rest are notes and
follow-ups. The review ran the fast check itself (GREEN in 736.8s in its own worktree) and read all ten
"Notes for review" lines: each has a reason here, and it found no weakened check, no loosened budget, no
re-recorded baseline and no process file touched. It confirmed T10 is open as briefed and that nothing in
the goal's files claims its numbers already exist.

- **F1, a bug (T11).** Report folders are still ordered by the folder name
  (`ReportsInTheFolder.cs:50`, `ReportOnDisk.cs:58`), and the moment work put the kind in front of that name,
  so every `moment-*` folder sorts after every `crash-*` folder whatever its stamp. Two consequences: the
  next start of the game deletes the newest crash reports once twenty moments exist (`TheMostRecentIn` keeps
  the tail of a name sort), and `econ report list` is no longer newest first, which its help, `ReportOnDisk.In`
  and `docs/formats/moment-report-file.md` all promise and `--limit`/`--skip` page by. A3 told the owner "the
  newest twenty of either kind are kept"; that is untrue as written. The existing cleanup tests only make
  `crash-` folders, so nothing covered a mixed one. Probes supplied.
- **F2, a bug (T12).** A world copy belonging to an already-ended request becomes the next report's save.
  `MomentReporting.Evidence.cs:69` tracks only a bare `_theWorldIsBeingCopied` flag and hands whatever comes
  back to whoever is collecting now, and `MomentBeingCollected.StateCopied` (`:158`) overwrites a state stage
  that was already answered. Cancel a report whose copy is in flight, press again, submit: the second bundle's
  manifest carries `save.esav` written from the first moment's copy with `notWritten: null` - it asserts an
  older state is the state behind this picture, where the format document promises the save is never older.
  Probes supplied at both the unit and the end-to-end level.

**The full gate is RED (T13).** `pwsh -NoProfile -File scripts/check.ps1 -Full` here: build ok 92.1s, tests
RED 969.2s, guard ok 10.6s. Two slow tests fail, both
`Economicon.Quality.Tests/SampleSceneContentTests.cs:110`,
`SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndCapturesThe{Base,Modded}Scene`: the sample
loads one pack more than the test is made of (7 against 6, and 10 against 9), which is `economicon.moments`.
The fast check does not run these, so T9 closed without seeing them; the full gate was run here because the
goal changed what the card draws. The counts and the "last packs are the tools'" assertion have to learn
about the moments pack.

**Findings recorded, not made tasks.** All from the review's own notes list; none is reached by the goal's
own use, and each is a follow-up for the summary:
- A note over 256 units submitted through the public `MomentReporting.Submit` ends the request at the
  manifest stage and removes the folder, so the picture, save and log go with it. The engine's own box cannot
  make one; a mod could. A refusal before the evidence is discarded, or a documented clip, would be kinder.
- The press frame does real file I/O (`Directory.CreateDirectory` in `MomentRequests.TryBegin`, under the
  gate) and builds the box's widget tree. The decision record argues for it and it is one frame per report;
  T10 measures it.
- `MomentReportLimits.RecentLogBytes` and `RecentLogLines` validate nothing, unlike `Outstanding` and
  `EvidenceWait`.
- Moment reports are cleaned up only at the next start of the game, so one long sitting grows the folder.
  The goal's bound list does not include it.
- A report taken while the previous report's box still stands its six seconds captures that box in the
  picture. `NoteInThePictureTests` asserts exactly this; correct by the letter, surprising to a player.
- A third report kind would need `ReportFolderName.Words`, `ReportOnDisk.FormatVersionOf`/`TheKindInside`,
  `ManifestFound`, `ReportListed` and `WhatTheManifestSays` edited together. The flat listing shape is A7's
  on purpose; the kind-in-the-name scheme is what F1 settles first.
- Once a copy is in flight and is never collected (the simulation stopped or faulted),
  `_theWorldIsBeingCopied` stays true for the rest of the run and every later report publishes with no save.
  Nothing in the repo stops or faults a simulation under a report; T12's fix should leave this no worse.
- `MomentRequests.KeepOutOfReports` has no caller outside the tests (already a follow-up here).

**Nothing disagreed with.** Both blocking findings reproduce.

## 2026-12-26 - T11: reports are ordered by when they were written

**What changed.** `ReportFolderName.OldestFirst` compares two report folder names by the stamp in them alone,
with the name itself - and so the word for the kind in front of that stamp - only as a tie-break between two
written in the same second. `ReportsInTheFolder.TheMostRecentIn` and `ReportOnDisk.In` sort with it instead of
with an ordinal compare of the whole name, which grouped the reports by kind: every `moment-` folder sorted
after every `crash-` folder whatever its stamp, so housekeeping removed the newest crash reports once twenty
moments existed and `econ report list` was no longer newest first (adversary round 1, F1). `TheMostRecentIn`
keeps folder names in its list and rebuilds the path when it removes one, so its sort is over names and not
over paths. `WhenItWasWritten` now reads the same private `StampIn` the comparison does, which removed the
duplicate offset arithmetic.

Chose comparing by the stamp over renaming report folders to put the stamp in front: the folder name is the id
every reader already holds and both format documents promise it, and the word in front is what tells a reader
the kind without opening the folder. No real trade-off beyond that, so no decision record.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN. New tests, each run red against the old sort
first and then green:
- `ReportsInTheFolderTests.Install_WithOldMomentReportsAndNewerCrashReports_KeepsTheCrashesAndRemovesTheOldestMoments`
  - twenty old moment reports and three newer crash reports. Red before the fix with the three crash reports
  removed and the oldest moments kept, which is F1 exactly.
- `ReportOnDiskTests.In_WithACrashNewerThanAMoment_AnswersTheCrashFirst`.
- `ReportCommandTests.ReportList_WithACrashNewerThanAMoment_PrintsTheCrashFirstAndPagesThatOrder` - the
  process test over `econ report list --json`, with `--limit 1 --skip 1` paging that order. Confirmed red
  against the old sort by reverting `ReportOnDisk.In`'s comparison and running it (it printed the crash on
  the second page), then restored from the commit.

The existing helper in `ReportsInTheFolderTests` now takes the kind and the day, so a test can leave reports
of either kind behind; its three existing callers are unchanged in behaviour.

**What I looked at.** Built `econ` and listed a folder holding two old moment reports, a newer crash report and
a newest moment report: `econ report list --reports tmp/order-look --json` printed them
2026-12-26 moment, 2026-12-25 crash, 2026-12-01 moment, 2026-12-01 moment - interleaved by time, not grouped
by kind. `econ help` shows the report verb reading "a listing, newest first whichever kind each is" and
`--limit` reading "the ones written most recently first whether a crash left them or a player asked for them".

**Wording that was wrong and is now right.** Both format documents said the names sort oldest first, which was
only true of a folder of one kind; they now say the stamp is the order and the word only breaks a tie.
`ReportOnDisk.In` and `TheMostRecentIn` say the same. A3 in questions.md told the owner "the newest twenty of
either kind are kept"; that is what housekeeping now does, so A3 needed no change. `ReportListing`'s summary
called the page "the crash reports a folder holds" and now names both kinds.

**Notes for review added by this change:** none - no setting, golden, public API or CI file was touched.

**Follow-ups noticed:** none new.

## 2026-12-26 - T12: a copy of the world belongs to the request it was asked for

**What changed.** Three fixes, all on the goal's own use (adversary round 1, F2).

- `MomentReporting` holds the request the one copy in flight was asked for (`_theCopyWasAskedForBy`) instead
  of a bare flag, and `TakeTheCopyOfTheWorldIfItCameBack` hands the copy to that request and to no other. It
  used to hand it to whoever was collecting on the frame it came back, so a copy taken for a request given up
  while it was still coming became the next report's save.
- `MomentBeingCollected.StateCopied` answers the state's stage once: a telling after the stage was answered is
  dropped where it arrives, retaining nothing of it. The second telling used to overwrite a stage already
  answered, which is how the stale copy reached the manifest with `notWritten: null`.
- `MomentBeingCollected.CollectTheEvidence` refuses a copy whose tick stands before the publication the
  picture drew: no save is written and the manifest says why. With it, no manifest can name a save older than
  its picture whatever a game's own copy callback hands over, and `ticksAfterThePicture` is written only
  where a save was written, so it can never run backwards.

Chose tracking the request over a generation number or a queue of outstanding copies: one copy is in flight at
a time by design (the host keeps one slot), the request is the identity already at hand, and it reads as what
the rule is. No trade-off beyond that, so no decision record.

**The run-long flag is no worse than before (acceptance 6).** A copy that never comes back still leaves
`_theCopyWasAskedForBy` set for the rest of the run, exactly as the flag was, and every later report publishes
without a save and with the reason - which is what the new end-to-end test holds. The reference is to a
request whose `Dispose` has already let go of its copy, so no world is retained by it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN twice, before and after the commit (the second: GREEN in 424.1s on a PC 60% busy).
Three tests, each run red first:
- `MomentReportingTests.Submit_AfterTheCopyOfAGivenUpRequestCameBack_PublishesWithNoSaveAndSaysWhy` - the
  end-to-end probe: hold the copy back, press, cancel, let the copy be taken, press again, submit. Red against
  the old code with `save.esav` in the second bundle and `notWritten: null`, which is F2 exactly; green three
  runs in a row after the fix. Either of the first two fixes closes this scenario on its own, because the
  second press is told no copy is coming exactly when one is in flight; the unit test below pins the second.
- `MomentBeingCollectedTests.StateCopied_AfterTheStageWasAnswered_WritesNoSaveAndKeepsTheReasonItWasAnsweredWith`.
- `MomentBeingCollectedTests.CollectTheEvidence_WithACopyTakenBeforeThePictureWasDrawn_WritesNoSaveAndNamesNoDistance`.

`GameThatReportsAMoment` gained `LetTheWorldBeCopied()` beside `HoldTheWorldCopyBack()`, which lets the held
copy through and answers once the simulation has taken it, so the test's next press is a statement and not a
race. `WorldsCopied` is now counted with `Interlocked` and read with `Volatile`, because that release waits on
it across the two threads.

**What I looked at.** Ran the sample and read the bundle back with the built `econ`:
`--variant base --seed 1 --tick 5 --report-a-moment "..."`, then `econ report list --json` (`"total":1`,
`pictureTick` 5, `saveTick` 6) and `econ report read ... --json`: `picture` at frame 7 with shown tick 5, and
`save` 790 bytes at tick 6 with `ticksAfterThePicture` 1 - the ordinary path names its save and measures one
tick ahead, as it did before the change.

**Wording that follows the fix.** `docs/formats/moment-report-file.md` now says `ticksAfterThePicture` is
never negative, that a copy taken before the picture's publication is refused with `notWritten`, and that the
field is null where there is nothing to measure - the picture drew no publication, or no save was written.

**Notes for review added by this change:** none. The ten lines the check still prints are earlier tasks' and
have their reasons above.

**Follow-ups noticed:** none new.

## 2026-12-26 - T13: the sample's content test knows the moments pack

**What changed.** `SampleSceneContentTests` named only the two packs the development tools add after the
scene's own, so both
`SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndCapturesThe{Base,Modded}Scene` counted one
pack short of what the sample now loads. `ThePacksTheToolsAdd` became `ThePacksTheEngineAddsLast`, which
names all three engine packs in load order - `economicon.moments`, `economicon.devtools`, `economicon.ui` -
so the count follows from the list and the tail assertion holds the order of the three rather than of two.

**One-line reason for the test change (acceptance 3):** the sample now loads `economicon.moments` in every
build (`SampleSceneRun.LoadOrderFor`), so the test that says which packs the sample is made of has to name it.

**The reason the tail assertion states.** The three come after the scene's own packs and after the data packs
a modded run puts over them, so each has the last word on its own screens and keys; the modded variant
loading three more packs and still ending in these three is what says so. The comment first claimed a mod's
pack could move the report's key by loading later - the run disproved it (the mod's packs load before
`economicon.moments`), so the comment now states only what the order shows.

**Evidence.**
- Red first: `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~SampleSceneProgram_StartedOutsideTheCheckout"`
  failed both cases on "this variant loaded a different number of packs than it is made of", expected 6 but
  was 7 and expected 9 but was 10 - the full gate's failure exactly. Green afterwards, 2 of 2.
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 195.8s.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 1,241.2s** (build 99.4s, tests (all) 1,121.7s,
  guard scan 20.0s) - acceptance 1. This was the gate T13 was raised for; it is the first green full gate on
  the branch.

**What I looked at.** Ran the built sample itself for both variants (`--capture ... --seed 3 --tick 2 --size
320x192 --variant {base,modded}`) and read the pack list out of the report it prints: base loads
`economicon.audio, sample.sound, sample, sample.scene, economicon.moments, economicon.devtools,
economicon.ui` (7), modded the same with `sample.mod, sample.scene.mod, sample.sound.mod` between the scene's
own and the engine's three (10). That is the list the test now names, and it is what sent me back to the
comment.

**Notes for review added by this change:** none. The ten lines the check prints are earlier tasks' and have
their reasons above; the full gate added nothing to them.

**Follow-ups noticed:** none new. T10 (the timing pass) stays open for the quiet window on the owner's PC.

## 2026-12-26 - Adversary round 2 (94074d1b) and the full gate again

**Adversary round 2: SHIP.** No findings. Round 2 only confirmed round 1's three items, as the skill asks;
it swept nothing new. For each it reverted the fix in its own worktree and ran the named test:

- **F1 (T11), the report order.** `ReportFolderName.OldestFirst` compares the stamp span ordinally and falls
  back to the whole name only on a tie; it is a total, culture-free order, so a sort cannot throw or vary by
  machine, and a folder this engine did not name (empty stamp) still orders deterministically. Reverting
  housekeeping's sort to `StringComparer.Ordinal` turned
  `ReportsInTheFolderTests.Install_WithOldMomentReportsAndNewerCrashReports_KeepsTheCrashesAndRemovesTheOldestMoments`
  red on three assertions (the newer crashes removed, the oldest moments kept); reverting the listing's sort
  turned `ReportOnDiskTests.In_WithACrashNewerThanAMoment...` and the CLI process test
  `ReportList_WithACrashNewerThanAMoment...` red, the latter printing the newest report on page two. Its own
  live probe over a four-folder mixed root listed the four interleaved by time and paged that order.
- **F2 (T12), a world copy belonging to an ended request.** All four pieces hold, and each has a test that
  fails on its own revert: `asked.StateCopied` (the end-to-end probe red with the stale `save.esav` back),
  the `_stateTold` guard (`StateCopied_AfterTheStageWasAnswered...` red), the older-copy refusal
  (`CollectTheEvidence_WithACopyTakenBeforeThePictureWasDrawn...` red) and the manifest rule (the same test
  red on a negative `ticksAfterThePicture`). The edge round 1 flagged is no worse: with the copy never
  released the second report publishes with no save and a reason, and `StateCopied` on a disposed request
  returns under `_handles` without throwing. Its own recovery probe showed the one-copy slot coming back - a
  third report after the orphan copy is dropped takes a copy of its own and names it.
- **T13, the sample's content test.** It now names the three engine packs in load order and derives the count
  from that list, which is stronger than the count it replaced, and the order it asserts is what
  `SampleSceneRun.LoadOrderFor` actually builds. `git checkout 27e1f89b -- tests/Economicon.Quality.Tests/SampleSceneContentTests.cs`
  turned both `SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndCapturesThe{Base,Modded}Scene`
  cases red on round 1's message exactly; restored, 2 of 2 green.

**The owner-facing text round 1 called untrue is now true.** A3 says "the newest twenty of either kind are
kept and the rest go", which is what the mixed-folder housekeeping test now demonstrates; `econ help report`,
`ReportOnDisk.In`, `ReportListing` and both format documents say the stamp is the order and the kind word
only breaks a tie.

**Its own check.** `scripts/check.ps1` in its worktree at 94074d1b: GREEN in 234.7s, plus
`SampleSceneProgram_StartedOutsideTheCheckout` 2 of 2.

**Round 2's three non-blocking notes, recorded as follow-ups.**
- The copy-ownership half of F2's fix is behaviour-neutral hardening: with `asked.StateCopied` reverted alone
  the whole `Economicon.Moments.Tests` suite stays green, because the `_stateTold` guard drops the stale copy
  anyway, and no input distinguishes them (a second press can only happen while a copy is in flight, so the
  later request is always already told). Worth knowing if either half is ever simplified away. Both are kept:
  the ownership rule is what the code should say, and the guard is the belt.
- `TheCopyThePictureCanBeReadWith` overwrites whatever `NotCopied` reason a refused copy already carried when
  the copy also looks older than the picture, so such a copy reports the age rather than its real reason. The
  save is absent and `notWritten` non-empty either way, so only the wording changes, and
  `_host.Tick >= PublicationTick` holds for the engine's own path, so nothing in the repo reaches it.
- The new older-copy refusal is a behaviour change for a third-party `CopyTheState` that legitimately hands
  over a snapshot behind the drawn publication: it now gets no save, with a reason. Nothing in the repo does
  this and the format document states the rule.

**Nothing disagreed with.**

**The full gate here came back red on contention, not on the work.**
`pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree: build ok 165.6s, tests RED 1,721.0s, guard
ok 20.4s. One failure,
`Economicon.Quality.Tests/PublicApiChangeTests.Check_AfterEveryPublicApiChangeIsReverted_IsGreen`: a
`TimeoutException` after its own nested `check.ps1` ran 15 minutes in a temp copy. That test runs a whole
check inside a check, and three checks were running on this PC at once - this full gate, the adversary's fast
check in its worktree, and the nested one. Re-run alone it is green:
`dotnet test tests/Economicon.Quality.Tests -c Release --filter "FullyQualifiedName~Check_AfterEveryPublicApiChangeIsReverted_IsGreen"`
came back Passed 1 of 1 in 5 m 1 s, a third of the bound it timed out against. T13 recorded the same gate GREEN
in 1,241.2s on a quieter machine. No budget was touched and no baseline re-recorded; the test is a timing
flake under a machine this busy, which the workflow doc's "never assume a quiet machine" line is about.
