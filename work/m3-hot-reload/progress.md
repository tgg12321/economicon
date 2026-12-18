# Progress

## 2026-12-18 - Planned 7 tasks

Planned from `goal.md` (approved 2026-12-17). The eight *Done when* items are `plan.json`'s `outcomes`,
copied verbatim; item 8 (Gates) gets no task of its own because `finish-goal` runs the full check and
confirms CI once at the end.

**Coverage.** T1 and T2 cover outcome 1 (watch and prepare); T3 covers 2 and 7 (apply through a command, a
mod can use it); T2 covers the failure half of 3 and T5 the refusal half; T6 covers 4 (control API); T7
covers 5 (replay and save boundary); T4 covers 6 (reload under load).

**Nothing waits.** Every prerequisite goal.md names is on `main`. `m3-rules-world` is approved but unbuilt
and is not a prerequisite of this goal: nothing here adds a rule operator, and `ContentLoad.Of` already
produces the compiled rules a rebuilt database needs. So no task is marked **[waits]**.

**Order.** The epic asks for the speed scenario early, so T4 sits directly after T3, as soon as a reload can
actually be applied and there is something to measure. T5 (refusals), T6 (control API) and T7 (persistence)
all depend only on T3, so they can be taken in any order after it; they are listed in the order goal.md's
*Approach* lists them. T1 and T2 are adjacent and in the same area, so one session may take both if T1
comes in small.

**Risks and where they are proved.** Editor saves and overlapping edits - T1 and T2 decision records, with
tests driving events and time directly. Shared databases and command payload or candidate lifetime - T3's
decision record. Failed-attempt reports - T2's decision record, used again by T5 and T6. Post-reload saves -
T7's decision record, which also states the boundary with `m3-save-pack-changes`. Timing proof - T4's
decision record defines the three measurement points.

**Where the watcher lives is T1's decision, not the plan's.** It cannot be a tier L assembly: `FileSystemWatcher`
needs wall-clock time and a background thread, both banned by `quality/BannedSymbols.Sim.txt`. That leaves a
host-side home (an existing untiered project or a new one), which T1 decides with evidence and records.

**Owner files tasks will change** (each with a one-line reason here when it happens): `src/**/PublicAPI.Unshipped.txt`
in T1, T2, T3, T6 and T7; a run report golden in T3; a served-method golden in T6; the replay golden and, if its
head changes, its format version in T7; one new line in `benchmarks/baselines.jsonl` in T4. No task needs a
process file.

No questions are parked: every open item above is an implementation choice that belongs to the task that
makes it.

## 2026-12-18 - T1: a pack folder's saves become one edit each

**What changed.** A new untiered project `Economicon.HotReload` holds `PackWatch`, which watches one content
pack's folder with a `FileSystemWatcher` and reports a settled burst of events as one `PackEdit` (the pack's
name and the pack-relative paths of the files that changed, ordinal, `/` on every platform). A host polls
`TryTakeEdit`; nothing of the host's runs on the file system's thread, and the watcher never throws into a
callback. `Economicon.slnx` and `.github/macos-gate.slnf` gained both projects;
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` gained `Economicon.HotReload` in its two
lists, so the headless claim below is a test and not a comment.

**Evidence.** `GREEN in 30.8s` (`build 7.7s`, `tests (fast) 21.1s`, `guard scan 2.0s`); 16 tests in
`Economicon.HotReload.Tests`. The ones that carry the acceptance criteria:
`TryTakeEdit_ForEventsInsideTheQuietWindow_ReportsOneEditNamingEveryFile` and
`TryTakeEdit_ForBurstsFurtherApartThanTheQuietWindow_ReportsOneEditEach` (criterion 2, both driving events
and the clock with no wall-clock sleep), `TryTakeEdit_ForATemporaryFileRenamedOverTheOriginal_ReportsOneEditNamingTheFileSaved`
(criterion 3, replaying the six events the probe below measured, in the order the file system gave them),
`TryTakeEdit_ForADeletedFile_ReportsAnEditNamingIt` and
`TryTakeEdit_ForAFileNothingElseCanOpen_ReportsAnEditNamingIt` (criterion 4),
`TryTakeEdit_AfterTheWatcherLostTrack_ReportsAnEditNamingNoFile` and
`SawChange_AfterTheWatchWasDisposed_ThrowsNothing` (criterion 4, the watcher never throwing into the host),
and `TryTakeEdit_WithNoEditToTakeAfterWarmUp_AllocatesNothing` (0 bytes, so a host may ask once a tick).
`PackWatchOverARealFolderTests` (`[Category("Slow")]`, 1 s) runs a real `FileSystemWatcher` over a real folder
through a real atomic save, so the wiring the fast tests drive by hand is shown to be the wiring a save takes.

**What I looked at, not only the tests.** The watcher is not reachable from `econ` until T6, so I drove it
from a throwaway console program over a real temp pack folder and printed each edit as JSON (deleted
afterwards; `pwsh` here runs on .NET 9 and cannot load a net10.0 assembly, so a PowerShell script could not do
it):

```
{"did":"one editor-style save: temp file renamed over the original","reportedAfterMs":253,"pack":"base","files":["defs/goods.json"]}
{"did":"two files rewritten in place, one after the other","reportedAfterMs":250,"pack":"base","files":["defs/goods.json","defs/recipes.json"]}
{"did":"one file deleted","reportedAfterMs":250,"pack":"base","files":["defs/recipes.json"]}
{"did":"nothing at all","reported":"nothing"}
```

One save becomes one edit naming the file, 253 ms after the save: the 250 ms quiet window plus the few
milliseconds the file system took. That is an eighth of the two seconds goal.md allows between a save and the
new content being in use, which leaves T2 and T3 the rest.

### Decision: where the watcher lives, how long it waits, and how one save becomes one edit (T1, 2026-12-18)

**Options.**

*Where it lives.* (a) A tier L assembly (`Economicon.Content`, `.Sim`, `.Session`, `.Persistence`): out by
acceptance and by `quality/BannedSymbols.Sim.txt`, which bans wall-clock time and background threads, both of
which `FileSystemWatcher` is. (b) `Economicon.Platform`: it is the Presentation row of the design's dependency
table and references `ppy.SDL3-CS`, so a headless dedicated server watching its content would drag SDL in,
against design section 3 ("the headless stack builds and runs on a server with no graphics libraries
present"). (c) `Economicon.Cli`: an `Exe` with no `PublicAPI.*.txt`, which a game or a mod cannot reference, so
criterion 5 cannot be met there. (d) A new untiered project. `Economicon.Net` is the precedent in this repo
for an untiered I/O project that decides nothing ("It sets no tier: it carries bytes and decides nothing"),
and the design says "projects appear when needed".

*How long it waits, and how it is clocked.* (a) A `Timer` or a thread of our own that fires when a burst goes
quiet: needs a second thread, and delivers an edit at a moment the host did not ask for one. (b) A quiet
window held as a timestamp and settled when the host next asks: no thread, no timer, and a test can advance
the clock. Window length: published practice is 100-500 ms - a Rust file-watching write-up argues a
"300-500ms debounce window covers most editor save behaviors without feeling slow", `smartwatch` treats an
unlink and an add of the same path within ~100 ms as one change. Measured here, one save spreads over 1.5 ms.

*How one save's created/changed/renamed/deleted events are handled.* (a) Watch each loaded file: fsnotify's
README says an editor "will write to a temporary file which is then moved to a destination, overwriting the
original", so "the watcher on the original file is now lost, as that no longer exists"; its remedy is "watch
the parent directory". (b) Watch the pack root with `IncludeSubdirectories`, subscribe to all five events, set
no `NotifyFilter`, and do nothing in the handler but note the path and the time, as the documentation asks
("Keep your event handling code as short as possible"). dotnet-watch's own `EventBasedDirectoryWatcher` does
exactly this: all five events, no `NotifyFilter`, `IncludeSubdirectories`, no `InternalBufferSize`, directories
skipped with `Directory.Exists`, and on `Error` it recreates the watcher unless the exception is a
`Win32Exception`. It does no coalescing at all, which is why the window above is ours to add.

**Sources** (opened this session):
- https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemwatcher - "Common file system operations
  might raise more than one event"; "some applications (for example, antivirus software) might cause
  additional file system events"; "If there are many changes in a short time, the buffer can overflow", which
  "causes the component to lose track of changes in the directory, and it will only provide blanket
  notification"; `Error` fires on that; "Keep your event handling code as short as possible."
- https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemwatcher.internalbuffersize - default 8 KB,
  "Each event can use up to 16 bytes of memory, not including the file name", and raising it "is expensive,
  because it comes from non-paged memory".
- https://learn.microsoft.com/en-us/dotnet/api/system.io.notifyfilters - what a filter would exclude.
- https://raw.githubusercontent.com/fsnotify/fsnotify/main/README.md - the temp-file-and-rename save and the
  parent-directory remedy.
- dotnet-watch's watcher, read on source.dot.net: `Microsoft.DotNet.HotReload.Watch/FileWatcher/EventBasedDirectoryWatcher.cs`,
  `FileWatcher.cs`, `DirectoryWatcher.cs`.

**Measurement** (a raw `FileSystemWatcher` probe over a real folder on this machine, since deleted; times are
from the probe's start):

```
   316.04 ms  Changed  defs
   331.06 ms  Created  defs\goods.json.tmp
   331.12 ms  Changed  defs\goods.json.tmp
   332.28 ms  Changed  defs
   332.43 ms  Deleted  defs\goods.json
   332.51 ms  Renamed  defs\goods.json   (from defs\goods.json.tmp)
   332.51 ms  Changed  defs
 4,869.72 ms  Changed  defs\goods.json      (a plain in-place rewrite)
 4,869.76 ms  Changed  defs\goods.json
 6,385.75 ms  Deleted  defs\goods.json
```

One editor-style save: six events over 1.5 ms across three paths, half of them changes to the folder the file
sits in, and the target's `Deleted` arriving *before* its `Renamed`. A plain in-place rewrite: two `Changed`
events 0.04 ms apart. A delete: one event.

**Chosen.** A new untiered project `Economicon.HotReload`, watching the pack root with
`IncludeSubdirectories`, all five events, no `NotifyFilter`, directory paths skipped with `Directory.Exists`,
and a 250 ms quiet window held as a `TimeProvider` timestamp and settled when the host next asks for an edit.
250 ms is over a hundred times the 1.5 ms spread one save was measured at - room for a slower editor or a
virus scanner landing between a save's events - while spending an eighth of the goal's two-second budget, and
it sits inside the 100-500 ms band the published watchers use. Holding the window as a timestamp rather than a
timer keeps the watcher to no thread of its own, lets every coalescing test drive events and the clock
directly with no wall-clock sleep, and means the host is never called back on the file system's thread. On
`Error` the watcher records an edit naming no file (the whole pack has to be read again, which is what
"blanket notification" leaves us) and restarts itself inside `TryTakeEdit`, on the host's thread, so a folder
that cannot be watched again throws where someone is waiting instead of into a callback. The project will also
hold T2's background preparation and T3's candidate handoff, which is why it is a project and not a file in an
existing one.

**Routine choices** (one line each, no record of their own): `Lock` over `JsonLinesLog`'s explicit
`Monitor.Enter`/`Exit`, because MA0158 is a build error on `lock (object)` and the only allocation a `Lock`
makes is a thread's first *contended* wait - the allocation test proves the uncontended poll is 0 bytes.
`SpinWait.SpinUntil` over a wait loop in the slow tests, because `Thread.Sleep` is banned
(`quality/BannedSymbols.txt`) and `SpinUntil` spins, then yields, then waits, so it leaves the owner's cores
to his game. The quiet window is a fixed `internal static readonly`, not a constructor parameter, because no
caller needs a different one (code quality: no speculative parameters) and the tests read the constant rather
than a number of their own.

**A bug this session found and fixed.** Reading the diff, `SawRename` removed the old path unconditionally, to
drop the temporary file an editor renames away. That also dropped a *real* pack file renamed to another name:
the edit named only the new path, so the preparation step would never learn the old one is gone. The old path
is now removed only when this same burst had already seen it (which is exactly what makes it a temporary
file), and otherwise added. `TryTakeEdit_ForAPackFileRenamedToAnotherName_ReportsAnEditNamingBothPaths` fails
when the fix is reverted.

**Reasons for the "Notes for review" lines.** `.github/macos-gate.slnf`: the two new projects, which
`GateSolutionTests` requires the macOS filter to list. `src/Economicon.HotReload/PublicAPI.Shipped.txt`: a new
public assembly needs the file to exist (it holds only `#nullable enable`).
`src/Economicon.HotReload/PublicAPI.Unshipped.txt`: declares `PackWatch` and `PackEdit`, which is acceptance
criterion 5 - a game host reloads its own content, and T6 reaches the watcher from `econ serve`, so both must
be public rather than internal to the CLI.

**Follow-ups** (not tasks): the watcher holds a `SortedSet<string>` per open burst, so a burst of thousands of
distinct paths allocates on the file system's thread; nothing the goal reaches does that, and T4's measurement
will say whether it matters. `InternalBufferSize` is left at its 8 KB default, as dotnet-watch leaves it; the
lost-track path is what covers an overflow.
