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
