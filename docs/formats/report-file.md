# The run report

Every run of `econ run` leaves a folder of its own, `runs/<id>/`, under the runs folder the verb was given
(`--runs <folder>`, `runs` by default). `--threads <count>` says how many threads its systems may split
their work across (the machine's logical processors less one by default), `--trace` asks for the trace and
`--snapshot` keeps the world the run ended with. `--watch <query>` logs every change a system makes to the
state a query answers for, once per query watched, and `--from <index>` says which of those changes the
printed page of them starts at.
`econ help --json` lists the verb's options and its exit codes; `econ help` prints the same for a person.
The folder holds:

| File | When | What it is |
|------|------|------------|
| `report.json` | always, once the run's world was built | What ran, whether it passed, where the ticks went, what the metrics came to, the hash of the state at each checkpoint, and any engine error. |
| `log.jsonl` | always | One JSON object per line, each carrying the `tick` and the `system` it was written in, and never a time. |
| `commands.ecmd` | always | Every command of every turn the run's session gathered, in the order the ticks applied them (the command log's format). A run nobody gave an order to leaves its header alone. |
| `replay.erpl` | always | What the run's world was built from, the commands its ticks applied and the hash of every checkpoint tick (the replay file's format). A run that failed leaves the replay of everything it played up to the failure. |
| `trace.json` | with `--trace` | The zones the ticks opened, in the Chrome trace event format Perfetto opens. |
| `world.snapshot` | with `--snapshot`, unless the run's world faulted | The world the run ended with, in the snapshot format: `econ inspect <this file> <query>` answers a query on it. A run whose tick did not finish leaves none, and the report's `snapshot` says why. |

Every world of a run is played inside a session, single-player included: a one-player session over a loopback
transport at a turn delay of one tick, so a tick runs only once its turn has been gathered and every run
takes the path peers take (principle 6, design section 8). A world played inside a session reaches exactly
the state the same world stepped directly reaches.

The run's ID is the second it started and six random hexadecimal digits, so folders sort by time and two runs
started in the same second - by this process or another - still get folders of their own. No ID is reused and
no file is ever written over.

A scenario whose modules cannot build a world (one of them depends on a module the scenario does not name),
or one claiming state the world does not have, is refused with exit code 2 before any tick runs. Its folder
holds `log.jsonl` and no `report.json`: a run folder without a report is a run that never started.

## An example

```json
{
  "formatVersion": 1,
  "engine": { "name": "Economicon", "contractVersion": 0 },
  "run": {
    "id": "20261210-180405-9a1c7f",
    "folder": "/tmp/runs/20261210-180405-9a1c7f",
    "log": "log.jsonl",
    "report": "report.json",
    "commands": "commands.ecmd",
    "replay": "replay.erpl",
    "trace": null,
    "snapshot": "world.snapshot",
    "codeLoadNanoseconds": 0,
    "code": []
  },
  "scenario": {
    "name": "engine:diag-load",
    "path": "scenarios/diag-load.json",
    "seed": 1,
    "ticks": 10,
    "modules": [{ "id": "diag:load", "version": "1.0.0" }],
    "settings": {
      "checkpointInterval": 100,
      "checkInterval": null,
      "bundleLogLines": 100,
      "hitchBudgetMicroseconds": 13900,
      "hitchLimit": 64,
      "pageSize": 20,
      "maximumEntities": 1,
      "workerThreads": 8
    }
  },
  "hashTrail": [
    { "tick": 0, "hash": "3a8c1f5e9b2d4071" },
    { "tick": 9, "hash": "c40b7e2a16f9d835" }
  ],
  "pass": true,
  "assertions": [
    { "select": "testmod:stock/1/0", "tick": 9, "expected": 4, "actual": 4, "pass": true },
    { "select": "testmod:order/0#1/0", "tick": 9, "expected": 1, "actual": 1, "pass": true },
    { "select": "hash", "tick": 9, "expected": "c40b7e2a16f9d835", "actual": "c40b7e2a16f9d835", "pass": true }
  ],
  "watches": {
    "set": ["testmod:stock/0/0"],
    "changes": 4,
    "logged": 4
  },
  "commands": {
    "submitted": 3,
    "applied": 2,
    "rejected": 1,
    "rejectedLimit": 64,
    "rejectedListed": 1,
    "slots": [
      { "slot": 0, "submitted": 2, "applied": 1, "rejected": 1 },
      { "slot": 1, "submitted": 1, "applied": 1, "rejected": 0 }
    ]
  },
  "rejectedCommands": [
    { "tick": 2, "slot": 0, "sequence": 1, "type": "testmod:dispatch", "reason": "testmod:lane-full" }
  ],
  "tickTimes": {
    "ticks": 10,
    "medianNanoseconds": 184319,
    "percentile99Nanoseconds": 212991,
    "maximumNanoseconds": 211700
  },
  "systems": [
    {
      "system": "diag:system0",
      "module": "diag:load",
      "phase": "Update",
      "medianNanoseconds": 18431,
      "percentile99Nanoseconds": 20479,
      "maximumNanoseconds": 20300
    }
  ],
  "metrics": [{ "name": "diag:series0", "last": 100, "least": 100, "greatest": 100 }],
  "invariants": {
    "interval": 1,
    "checks": 10,
    "total": 1,
    "registered": [{ "invariant": "testmod:within-capacity", "module": "testmod:mod" }]
  },
  "storesOfDecimalNumbers": [],
  "singleMachine": { "is": false, "why": null, "systems": [] },
  "reloads": { "applied": 0, "last": null },
  "brokenRules": [],
  "errors": [],
  "bundle": {
    "file": "failure.ebun",
    "milliseconds": 6,
    "reSimulations": 1,
    "checkpointsCompared": 3,
    "difference": null
  },
  "hitchCapture": { "budgetMicroseconds": 13900, "limit": 64, "captured": 1, "total": 1 },
  "hitches": [
    {
      "tick": 4,
      "durationNanoseconds": 21043200,
      "zonesLost": 0,
      "zones": [
        { "name": "diag:system0", "thread": 0, "startNanoseconds": 1200, "durationNanoseconds": 20980000 }
      ]
    }
  ],
  "snapshot": { "file": null, "why": null }
}
```

## The fields

| Field | What it is |
|-------|------------|
| `formatVersion` | The format the file is written in, read before anything else, as the scenario file's is. This engine writes `1`. |
| `engine` | The engine's name and the version of the data contract it exposes to games (bumped on breaking changes). |
| `run` | The run's ID, the folder it wrote into, and the files it holds. `commands` is the run's command log, always written. `trace` is `null` when the run was not asked for one, and `snapshot` is `null` unless the run was asked to keep the world it ended with - the `snapshot` at the end of the report says whether it really left one. `codeLoadNanoseconds` is what reading the code the run's packs carry cost, and 0 for a run whose scenario named no pack or whose packs carry no code; it is load time, once, before the first tick, and no budget stands over it. `code` is which build of which mod the run was made with: one entry per pack that brought code, by pack, each with the files of that pack whose bytes became an assembly, by path, and a hash over exactly those bytes. It holds a private library a pack's code turned out to need as well as the assemblies its manifest names, and it is the code part of the content fingerprint the run took, so two runs of one scenario over the same packs have the same list. `[]` for a run whose packs brought no code. |
| `scenario` | The scenario as the run read it: its `pack:name`, the file it came from, the seed, the tick count, its modules with the exact versions the run used, and the settings that were in force (the file's, or the engine's default where the file was silent). `settings.workerThreads` is the count the run really ran on, which is the verb's `--threads` where it was given, so the times beside it say which threads they were measured on. |
| `hashTrail` | The world's state as one number at every checkpoint tick and at the run's last tick, oldest first. A checkpoint tick is one whose number is a multiple of `checkpointInterval`, tick 0 first. `hash` is the sixteen lower-case hexadecimal digits of a 64-bit xxHash3 of every store's hash, which is what `econ hash-trail` writes too. |
| `pass` | Whether the run held: no engine error stopped it, no rule of the world was broken, and every assertion it made was true. |
| `assertions` | Every claim the scenario made, in the order it made them (the scenario file's format has the claims themselves). `select` is the claim's selector, or `hash` for a claim about the world hash; `tick` is the tick it was judged at; `expected` and `actual` are written as the field's own type - a whole number, a decimal to ten places, or a hash's sixteen digits. A claim about a tick the run never reached, and one about an entity that was not in the world at its tick, both have `actual` `null` and `pass` `false`. A run with any `pass` `false` here and no error exits 1. |
| `watches` | What the run's watches saw: `set` is every query watched, in the order the verb was given them; `changes` is how many changes they saw over the whole run and `logged` how many the log holds. `null` for a run that was asked to watch nothing. Each change is also a line in `log.jsonl`, in the category `watch`, carrying the tick it happened on and the system that made it. |
| `commands` | What the run's orders came to: `submitted` is how many the run gave its session, `applied` how many a tick applied and `rejected` how many a tick's own checks refused, over the whole run and then slot by slot in `slots`, one entry for each player slot the scenario has. `rejectedLimit` is how many refused orders the report holds in full and `rejectedListed` how many it holds. A run nobody gave an order to has zeros and an empty `slots` of one entry a slot. |
| `rejectedCommands` | The orders the run's world refused, in the order its ticks refused them, the `rejectedLimit` earliest of them: the tick that refused it, the player slot it came from, its sequence number among that slot's orders, its command type and the reason, both as `pack:name`. The reason is the refusing action's own, or one of the engine's (`engine:no-such-command-type`, `engine:unreadable-payload`, `engine:no-such-entity`, `engine:no-such-tunable`, `engine:tunable-wrong-type`, `engine:tunable-out-of-range`). A refused order does not fail a run: it is play, and the run's exit code is what its claims and its errors say. |
| `tickTimes` | How many ticks ran, and the median, 99th percentile and maximum of a whole tick in nanoseconds. |
| `systems` | Every system the world ran, in the order it ran them, each with the module that brought it, the phase it runs in, and its own three times. The module is what says which module - the engine's or a mod's - spent the tick. |
| `metrics` | Every metric series the run's modules registered, in ordinal order of their names: the value of its last sample, and the least and greatest value it was sampled at over the whole run. |
| `invariants` | The rules the world is held to: `interval` is how many ticks apart it checked them (0 for a world that never did), `checks` is how many checks ran, the one that found a broken rule included, `total` is how many rules it has, and `registered` lists every one with its ID and the module that registered it, in the world's check order. `settings.checkInterval` says what the scenario asked for, which may be nothing; `interval` is what the world really did. |
| `storesOfDecimalNumbers` | The stores of the world that hold decimal numbers, by `pack:name`, in the ordinal order of their names, and empty for a world whose state is whole numbers only. A world with one of them reaches the same state only on the machine and the build that ran it (design section 5), so two reports to be compared across machines are comparable only where this is empty. A table store of a `float` or `double` column and a component of such a field are both here; the entity IDs of a world never are. |
| `singleMachine` | Whether no two peers of a lockstep game could run this world, and why. `is` is true where the world runs a system built to the authority tier or holds decimal numbers: either way its state is the same only on the machine and build that ran it (design section 5), and a session start refuses it (`a system of the authority tier`, `a store of decimal numbers`). `systems` names every authority-tier system in the world's run order, by `pack:name`, whatever brought it - the engine's own code or a mod's, read off the assembly the loader opened - and `storesOfDecimalNumbers` above names the other cause. `why` is the first cause as a sentence, the tier before the store, as a start refuses it; `null` where `is` is false. Written for every run, so no reader has to tell a lockstep world from a report that predates the field. |
| `reloads` | The content reloads the run applied: `applied` is how many, and `last` is the last one with the `tick` it was applied at, the `number` of the staging the host named in it and the 16-digit `fingerprint` of the content in use from that tick on. `last` is `null` for a run whose content never changed, which is every run that was given no reload. A reload is applied as a command at the start of a tick and is in `commands.ecmd` and the replay with the rest of that tick's commands, so the report and the command log name the same reload. |
| `brokenRules` | The rules the world broke, in the check order of the check that found them: `invariant` is the rule's ID, `source` the part of the world it came out of, `module` that part's module, `tick` the tick, and `message` what was said. A number a tick could not hold is here as the engine's own rule `engine:overflow` broken, with the system it came out of as its `source` and the operation's own message (design section 5); the original exception is the inner one of the failure the world threw. A run with any of these and no error exits 1. |
| `errors` | The engine errors the run met, each with the tick, the system, that system's module and what the exception said. A bug inside an invariant is one of these, and then `system` is that invariant's ID. A run with any of these exits 3. |
| `bundle` | The failure bundle the run left (`failure-bundle-file.md`): `file` is its name in the run's folder, or `null` for a run every tick of which held. `milliseconds` is what writing it cost, `reSimulations` how many worlds the run played again to make it (none for a run that held, exactly one for a run that failed) and `checkpointsCompared` how many of the run's own checkpoints that world reached and matched on the way. `difference` is the first checkpoint it did not match, as the `tick` and the two hashes `recorded` (the run's) and `played` (the world played again), and `null` where it matched every one; a difference means the run's world is not a function of its inputs, and it does not change the run's exit code, which stays what the failure itself earned. |
| `hitchCapture` | The budget a tick had to pass to be a hitch, how many hitches the report holds in full, how many it holds and how many there were in all. `null` for a run that captured no hitches at all (`--no-hitches`), and then `hitches` is empty. |
| `hitches` | The ticks that went over the budget, in the order they came, the `limit` earliest of them. |
| `snapshot` | The world the run kept: `file` is its name in the run's folder and `why` is `null`. Both are `null` for a run that was asked to keep no world. A run whose tick did not finish faulted its world, and a faulted world cannot be read into a snapshot, so a run asked for one keeps none: `file` is `null` and `why` says which tick and which system or engine step it faulted in. The run still ends on the exit code the failure earned, and `errors` still names that tick, system and module. `run.snapshot` in the head says what the run was asked for, before any tick ran; this says what it left. |

### How the times are taken

The median and the 99th percentile are the **nearest rank** over the ticks that ran - the shortest time that
at least that share of them kept to - which is how `econ bench` takes its own percentiles, so a run's numbers
and a benchmark's mean the same thing. They are read off a fixed set of buckets rather than a list of every
tick, so a run of a million ticks costs the same memory as a run of ten: a bucket is never wider than one
part in 128 of the times in it, and the number reported is the longest time its bucket holds, so a reported
time is never under the real one and never more than that one part over it. The maximum is kept exactly as
it was measured.

### What a hitch holds

A hitch is a tick whose whole time passed `hitchBudgetMicroseconds`. It holds the tick, what it took in
nanoseconds, the zones of work that were open in it and how many zones it lost:

| Field | What it is |
|-------|------------|
| `tick` | The tick that went over the budget. |
| `durationNanoseconds` | What the whole tick took, the same number `tickTimes` is taken from. |
| `zonesLost` | Zones the tick closed that the profiler no longer held when the hitch was written. Each thread keeps its latest 2,048 zones in a ring of its own, so a tick of more zones than that loses the earliest of them; a captured tick never claims its zones are all of them. |
| `zones` | Each zone the tick closed and the profiler still held, oldest first, thread by thread: its `name` (the system's ID, or whatever the system named its own zone), the `thread` that closed it (0 for the thread that runs the systems, 1 and up for the workers its chunks ran on), `startNanoseconds` from the start of the tick and `durationNanoseconds`. |

Only the `limit` earliest hitches are held in full; past it a tick over the budget is counted in
`hitchCapture.total` and nothing more, so a run that hitches on every tick leaves a report of the same size
as one that hitches once. A hitch goes onto a file of its own as the tick closes and is spliced into the
report when the run ends, so neither the report nor the writer grows with how many hitches there were; a run
folder a reader sees never holds that file.

### What two runs of one scenario may differ in

Two runs of one scenario on one machine leave `log.jsonl` byte for byte the same, and `report.json` the same
but for:

- `run`: the run's ID, its folder, and so the paths it holds;
- `tickTimes` and each entry of `systems`, but for `tickTimes.ticks` and each system's `system`, `module` and
  `phase`: a time is what the machine did, not what the world computed;
- `hitchCapture` and `hitches`: which ticks went over the budget is what the machine did, not what the world
  computed.

Everything else - the format, the engine, the scenario, `pass`, `assertions`, `commands`,
`rejectedCommands`, `metrics`, `hashTrail`, `invariants`, `storesOfDecimalNumbers`, `singleMachine`,
`reloads`, `brokenRules` and `errors` - is the run's result and is the same on every run and every machine. `storesOfDecimalNumbers` is
the exception's own list: where it names a store, the run's state - and so `hashTrail`, and any claim about a
hash - is the same only on the machine and build that ran it.

## What the verb prints

Without `--json` the verb prints the same facts for a person: what ran and whether it passed, the run folder,
the claims that did not hold, the rules the world broke, and any engine error.

With `--json` it prints one object - a summary of the run, not the report. Its lists are bounded by the
scenario's `pageSize` setting, which each reports as its `limit`, with the total beside it, so a scenario of a
thousand claims or a world of a thousand rules cannot fill a shell; `report.json` in the folder it names holds
every claim, every rule and every error in full.

```json
{
  "scenario": "test:diag-load",
  "pass": false,
  "runId": "20261210-180405-9a1c7f",
  "folder": "/tmp/runs/20261210-180405-9a1c7f",
  "report": "report.json",
  "snapshot": null,
  "seed": 7,
  "ticksRun": 6,
  "ticks": 6,
  "systems": 10,
  "assertions": {
    "total": 5,
    "failed": 5,
    "listed": [{ "select": "hash", "tick": 0, "expected": "0000000000000000", "actual": "9f2c1b4e55a07d31" }]
  },
  "errors": { "total": 0, "listed": [] },
  "commands": { "submitted": 3, "applied": 2, "rejected": 1 },
  "watches": {
    "set": ["testmod:stock/0/0"],
    "changes": 4,
    "logged": {
      "total": 4,
      "skipped": 0,
      "limit": 20,
      "listed": [
        {
          "tick": 0,
          "system": "testmod:restock",
          "module": "testmod:stockroom",
          "watched": "testmod:stock/0/0",
          "changed": "testmod:stock/0/0",
          "was": "0",
          "now": "1"
        }
      ]
    }
  },
  "invariants": {
    "interval": 1,
    "checks": 4,
    "total": 1,
    "limit": 20,
    "listed": [{ "invariant": "testmod:within-capacity", "module": "testmod:mod" }]
  },
  "brokenRules": {
    "total": 1,
    "limit": 20,
    "listed": [
      {
        "invariant": "testmod:within-capacity",
        "source": "testmod:within-capacity",
        "module": "testmod:mod",
        "tick": 3,
        "message": "the workshop built 4 widgets on tick 3, more than the 3 it has room for"
      }
    ]
  }
}
```

`expected` and `actual` are text here, in the same digits `report.json` prints them in; the report carries
each in the field's own JSON type. `actual` is `null` for a claim about a tick the run never reached, and for one about an entity that was not
in the world at its tick.
`commands` is how many orders the run gave its session, how many a tick applied and how many a tick's own
checks refused; which slot each came from and which were refused are in the report's `commands` and
`rejectedCommands`.
`ticksRun` is how far the run got, which is below `ticks` only when an engine error stopped it or a rule of
the world broke. One `econ run` meets at most one engine error, because the tick a system threw on is the
run's last, and the rules it reports broken are the ones of one check, for the same reason.

`snapshot` names the world the run kept, and is `null` for a run that was not asked to keep one and for one
whose world faulted on a tick that did not finish.
`watches` is `null` unless the run was asked to watch something. Its `logged` is a page of the changes the
watches saw, the `--from` index onwards: `total` is how many the log holds, `skipped` how many the page starts
past, `limit` the scenario's `pageSize` and `listed` the changes themselves, each with the tick it happened
on, the system and module that made it, the query watched, the one state that moved and its text before and
after. A change that removed the watched entity has no `was` and no `now`: both are `null`.
