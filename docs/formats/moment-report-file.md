# The moment report file

A player who sees something worth showing presses the report key. The game collects the picture the window
was showing, the state behind it and the run's recent log, takes the note the player types, and writes a
folder under the same reports folder a crash report goes in:

```
moment-20261225-101530-a1b2c3/
  moment.json      the manifest: what the moment was, written last and whole
  picture.png      the frame the window was showing when the key was pressed
  save.esav        the state behind that frame (the save format)
  log.jsonl        the run's recent log lines, in the run log's own JSON Lines
```

The folder's name is the id a reader names the report by: `moment-`, the time it was written as
`yyyyMMdd-HHmmss` in UTC, and six random hexadecimal digits, so two reports in one second never share a
folder. The first word says which kind of report it is: a moment report's id is never one a crash report
could have (`crash-`, docs/formats/crash-report-file.md). Reports are ordered by the stamp and not by that
word, so a folder holding both kinds reads newest first whichever kind each is, and old ones go oldest
first the same way; the word only breaks a tie between two written in the same second.

`econ report list` and `econ report read` read these folders beside the crash reports; nothing is ever sent
anywhere by itself.

## What it means that `moment.json` is there

The manifest is written last, after the picture, the save and the log are closed, and in one write from a
buffer the whole of it was rendered into. So a folder holding a `moment.json` is a report that was finished,
and a folder without one belonged to a request that was cancelled or that failed before it had its evidence.
Such a folder is never listed as a completed report; the next start of the game removes it with the oldest
reports beyond the twenty that are kept.

## The manifest

```json
{
  "formatVersion": 1,
  "kind": "moment",
  "engine": { "name": "Economicon", "build": "0.1.0+9f3ac1", "contractVersion": 1, "simulationVersion": 1 },
  "game": "the till 1.4.0",
  "mods": [ { "id": "testmod", "version": "2.0.0" } ],
  "packs": [ { "id": "sample", "version": "1.0.0" } ],
  "contentFingerprint": "9f3ac1d2e4b60718",
  "machine": {
    "system": "Windows 11 (10.0.26300)",
    "processor": "AMD Ryzen 9 7950X, 32 logical processors",
    "memory": "65,274 MiB total",
    "graphicsDevice": "Radeon RX 7900 XTX",
    "graphicsDriver": "32.0.12033.1030"
  },
  "note": "the till jammed when I clicked twice and the price went to 0",
  "picture": { "file": "picture.png", "bytes": 2097152, "notWritten": null, "frame": 91, "shownTick": 7,
                "views": [ { "id": "sample:world", "shownTick": 7 }, { "id": "sample:tools", "shownTick": null } ] },
  "save": { "file": "save.esav", "bytes": 81920, "notWritten": null, "tick": 9, "ticksAfterThePicture": 2 },
  "recentLog": { "file": "log.jsonl", "bytes": 65536, "notWritten": null,
                 "firstLine": 912, "lastLine": 4096, "linesNotKept": 5 }
}
```

| Field | What it is |
|-------|------------|
| `formatVersion` | The version of this format. 1 today; raised when a field moves or goes. A reader checks it first and reads no report of another shape. |
| `kind` | `moment`: a report the player asked for. A crash report says nothing here, and its folder's name is what tells the two apart from the outside. |
| `engine` | Which engine was running: its name, the build it was made from, and the contract and simulation versions it speaks. |
| `game` | The running game's own name and version, as the game published it. |
| `mods`, `packs` | What the run had loaded, each as an id and a version, in load order. |
| `contentFingerprint` | The fingerprint of the content that was loaded, so a report can be matched against its own save or a replay. |
| `machine` | The machine the run was on. A fact that could not be read is `null`. |
| `note` | What the player typed, exactly as it was submitted: every line break and every character outside the basic plane, never trimmed. At most 256 UTF-16 units, which is what the note box holds; a longer note is refused and no report is written. |
| `picture` | The picture beside the manifest, with `bytes` as a reader will find it. `frame` is the submitted frame it is of and `shownTick` the publication tick that frame drew, or `null` where it drew none or its views drew different ones. `views` names every view that frame drew, in the order it drew them, each with the publication it showed: that is what explains a frame whose views do not agree, where `shownTick` can say nothing. `file` is `null` with `notWritten` saying why where the capture failed; `frame`, `shownTick` and `views` are still there, because a request that could not capture still selected a frame. The whole field is `null` where no picture was asked for. |
| `save` | The save beside the manifest, with its own `tick` - the tick the world had reached when its state was copied, at a boundary of the simulation's own **after** the picture was selected. It is a later state than the picture shows, and a reader must never read one as the other: `ticksAfterThePicture` says how far ahead it stands of the publication the picture drew, is never negative - a copy taken before that publication is refused and `notWritten` says so - and is `null` where there is nothing to measure: where the picture drew no publication, and where no save was written. `file` is `null` with `notWritten` where the save failed, and the whole field is `null` where none was asked for. |
| `recentLog` | The log beside the manifest: `firstLine` and `lastLine` are the line numbers of the run's own log that reached the report, counting from one, and `linesNotKept` is how many fell off the front of the run's ring to make room for them. `file` is `null` with `notWritten` where no log reached the report, and the whole field is `null` where the run kept no ring at all. |

Every file the manifest names is named by that name alone, beside the manifest and never by a path, which is
what lets the folder be copied anywhere and still read the same.

## What a report never holds

Nothing in a report names the player or the machine's user: the user name, the home folder, the machine name
and any token the run held are replaced before anything is written - in the manifest, in the note the player
typed, and in the copy of the log alike. A path under the home folder reads as `<home>/...`. Old reports are
removed beyond the twenty most recent, by the next start of the game, crash reports and moment reports
together: the twenty written most recently are kept whichever kind they are.

## Reading one

```
econ report list --reports <folder> --json
econ report read <id or folder> --reports <folder> --json --log-records 50
```

`list` gives each report its id, which kind of report it is, the time it was written, the game and the
content fingerprint of the run it came from, the first line of the note and the ticks the picture and the
save stand at - newest first, bounded with a total and paging, and a damaged or unfinished bundle listed with
the reason instead. `read` gives the manifest word for word, the records of the log up to the count asked
for, and the paths of the picture and the save rather than their bytes. The save in a report is an ordinary save
(docs/formats/save-file.md), so the state behind the picture is read through the same path as any other
save, with the content the manifest names loaded.

## Restoring the state behind the picture

The save is read by the commands any other save is read by: a run restores it into the world the same
content builds, is asked to keep that world, and `econ inspect` answers queries on what it kept.

```
econ report read <id> --reports <folder> --json
econ run <scenario> --load <the save the read named> --runs <folder> --snapshot
econ inspect <folder>/<run>/world.snapshot <query> --json
```

The read names the save under `artifacts`. The run plays its own ticks on from the tick the save stands at,
so the world it keeps stands at that tick plus those ticks; a run of no ticks keeps the moment's own state.

**What a reader has to bring.** A report names what the state was made of and carries none of it: `mods` and
`packs` name every pack in load order with its version, `contentFingerprint` is the fingerprint of the
content those came to, and `engine` says which build and which simulation version wrote it. A reader fetches
those packs and loads them - as the scenario's modules, or with `--packs` where a verb takes them - before
the save means anything. Without them the engine's own refusals answer, from the save's head and before a
tick of it runs: a module the save names and the world has not, or has at another version, is refused by
name, and content that a pack no longer loaded is gone with is listed, pack and name, as exactly what is
missing. Nothing of the save reaches the world when it is refused.

**What a restore does not bring back.** The save holds the simulation and nothing else: every world store,
the tick, the random root, the commands queued for ticks the world had not run, and the session's own
commands and sequence numbers where a session was saved. What a restored world knows of itself as a *run*
starts again from there - the ring of per-system times holds the ticks it runs from now on and none of the
saved run's.

Presentation is not state and is in no save. A restored world has no window, no size, no views or screens
open, no theme, no camera and nothing on the graphics card; the frame the picture was taken of is gone with
the run that drew it. What a report keeps of that is in the manifest and not in the save: `picture` names the
submitted frame, the publication tick it drew and every view it drew with the publication each one showed,
which is what explains the moment a restored world cannot show for itself. The note, the log and the picture
are files beside the manifest, and none of them is restored into anything.
