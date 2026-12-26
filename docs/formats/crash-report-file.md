# The crash report file

A game built on this engine installs the crash guard as it starts. When an unhandled error reaches the top of
one of its threads, or when a later start finds that a run did not end properly at all, the guard writes a
folder under the game's reports folder:

```
crash-20261224-101530-a1b2c3/
  crash.json       the manifest: what happened, written last and whole
  log.jsonl        the end of the run's own log, in the run log's own JSON Lines
  commands.ecmd    the commands the run was recording, where it was (the command log's format)
```

The folder's name is the id a reader names the report by: `crash-`, the time it was written as
`yyyyMMdd-HHmmss` in UTC, and six random hexadecimal digits, so two crashes in one second never share a
folder. Reports are ordered by that stamp and not by the word in front of it, so a folder holding crash
reports and moment reports alike reads newest first whichever kind each is
(docs/formats/moment-report-file.md); the word only breaks a tie between two written in the same second.

`econ report list` and `econ report read` read these folders; nothing is ever sent anywhere by itself.

## What it means that `crash.json` is there

The manifest is written last, after every other piece of evidence, and in one write from a buffer the whole
of it was rendered into. So a folder holding a `crash.json` is a report that was finished, and a folder
without one belonged to a run that died before it could say what it had left. A reader that finds no
manifest still has whatever evidence reached the folder.

## The manifest

```json
{
  "formatVersion": 1,
  "uncleanExit": false,
  "engine": { "name": "Economicon", "build": "0.1.0+9f3ac1", "contractVersion": 1, "simulationVersion": 1 },
  "game": "the till 1.4.0",
  "mods": [ { "id": "testthrows", "version": "1.4.0" } ],
  "packs": [ { "id": "sample", "version": "1.0.0" } ],
  "contentFingerprint": "9f3ac1d2e4b60718",
  "machine": {
    "system": "Windows 11 (10.0.26300)",
    "processor": "AMD Ryzen 9 7950X, 32 logical processors",
    "memory": "65,274 MiB total",
    "graphicsDevice": "Radeon RX 7900 XTX",
    "graphicsDriver": "32.0.12033.1030"
  },
  "lastGoodSave": "<home>/saves/harvest.esav",
  "thread": "frame",
  "tick": 7,
  "recentLog": { "file": "log.jsonl", "firstLine": 912, "lastLine": 4096, "linesNotKept": 0 },
  "commandLog": { "file": "commands.ecmd", "bytes": 81920 },
  "error": {
    "type": "System.InvalidOperationException",
    "message": "The till would not open.",
    "stack": "   at Till.Open()",
    "inner": [ { "type": "System.IO.IOException", "message": "The drawer is stuck.", "stack": null } ]
  },
  "modThatRaisedIt": { "id": "testthrows", "version": "1.4.0", "module": "testthrows:jamming-till" },
  "modsInTheStack": [ { "id": "testthrows", "version": "1.4.0", "module": "testthrows:jamming-till" } ],
  "modLines": [ { "id": "testthrows", "version": "1.4.0", "module": "testthrows:jamming-till",
                  "lines": "till 3 was open", "cut": 0, "notWritten": null } ]
}
```

| Field | What it is |
|-------|------------|
| `formatVersion` | The version of this format. 1 today; raised when a field moves or goes. A reader checks it first and reads no report of another shape. |
| `uncleanExit` | `false` where the run itself caught the error and reported it; `true` where the run did not end properly at all - killed, cut off with the power, or faulted where no code could catch it - and a later start wrote this report from the marker that run left. |
| `engine` | Which engine was running: its name, the build it was made from, and the contract and simulation versions it speaks. |
| `game` | The running game's own name and version, as the game published it. |
| `mods`, `packs` | What the run had loaded, each as an id and a version, in load order. |
| `contentFingerprint` | The fingerprint of the content that was loaded, so a report can be matched against a save or a replay. |
| `machine` | The machine the run was on. A fact that could not be read is `null`; a run that never drew has no `graphicsDevice` or `graphicsDriver`. |
| `lastGoodSave` | The save the player can be sent back to: the last one written while the world was still well. Never a save of a faulted world. |
| `thread` | The kind of thread the error was raised on: `frame`, `simulation`, `job worker` or `background task`. `null` for a run that did not end. |
| `tick` | The tick the simulation had reached, or `null` where the dying run could no longer be asked. |
| `recentLog` | The log beside the manifest: `file` and the first and last line numbers kept, with `linesNotKept` for what the run's ring had dropped. For a run that did not end it is the end of that run's log file instead, with `bytes`. `file` is `null` and `notWritten` says why where no log reached the report. |
| `commandLog` | The commands the run was recording, copied so that a replay can reach the same error: `file` and `bytes`, or `file: null` with `notCopied`. `null` where the run was not recording. |
| `error` | The error, with `type`, `message`, `stack` and the errors inside it under `inner`, up to eight deep; past that `innerErrorsNotWritten` counts what was left out. `null` for a run that did not end. |
| `modThatRaisedIt` | The mod whose code the error was raised in - its pack id and version and the module - or `null` where no mod's code was in the stack. |
| `modsInTheStack` | Every mod the stack passed through, innermost first, once each. |
| `modLines` | What each mod wrote about itself when the report asked: `lines`, how many characters were `cut`, and `notWritten` where its lines never came. A mod that wrote nothing is not here. |

## What a report never holds

Nothing in a report names the player or the machine's user: the user name, the home folder, the machine name
and any token the run held are replaced before anything is written, in the manifest and in the copies of the
log and the command log alike. A path under the home folder reads as `<home>/...`. Old reports are removed
beyond the twenty most recent, by the next start of the game.

## Reading one

```
econ report list --reports <folder> --json
econ report read <id or folder> --reports <folder> --json --log-records 50
```

`list` gives each report its id, the time, how the run ended, the error in short and the mod blamed, newest
first, bounded with a total and paging. `read` gives the manifest word for word, the records of the log up to
the count asked for, and the paths of the other files rather than their bytes. A report whose manifest this
build cannot read is a usage error; an id no report has is nothing of that name (exit 4).
