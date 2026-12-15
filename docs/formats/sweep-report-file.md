# The sweep report

`econ sweep <scenario> --seeds a..b` runs the same scenario once per seed of the range, every world in one
process on one worker pool, and leaves a folder of its own, `runs/<id>/`, under the runs folder the verb was
given (`--runs <folder>`, `runs` by default). `econ help --json` lists the verb's options and its exit codes.
The folder holds:

| Entry | What it is |
|-------|------------|
| `report.json` | This format: which scenario was swept over which seeds, a row per world, and the totals. |
| `seed-<n>/` | One folder per seed, each a run folder in its own right: the world's `report.json`, its `log.jsonl`, its `commands.ecmd` and, with `--trace`, its `trace.json` (the run report's format). |

The sweep's ID is made as a run's is, and no file is ever written over. The worlds run one after another on
the whole pool, not side by side on a thread each, so every world reaches exactly the state `econ run` gives
that seed alone: a world's hash trail is the same whether it was swept or run by itself, on 1 worker thread
and on 8.

**Every world runs, even when one fails.** A sweep is how a seed that breaks is found, so a failed claim or a
broken world never stops the seeds after it. The exit code is the worst of what happened: `3` if any world's
system threw, else `1` if any world's claim did not hold, else `0`. A malformed or empty seed range, a
scenario file that is not one, and a module the program does not have are all `2`, refused before any world
runs.

## An example

```json
{
  "formatVersion": 1,
  "engine": { "name": "Economicon", "contractVersion": 0 },
  "run": {
    "id": "20261210-220114-3f7b0e",
    "folder": "runs/20261210-220114-3f7b0e",
    "report": "report.json"
  },
  "scenario": {
    "name": "engine:core-load",
    "path": "scenarios/core-load.json",
    "ticks": 100,
    "modules": [{ "id": "diag:load", "version": "1.0.0" }],
    "settings": {
      "checkpointInterval": 100,
      "hitchBudgetMicroseconds": 13900,
      "hitchLimit": 64,
      "pageSize": 20,
      "maximumEntities": 1,
      "workerThreads": 8
    }
  },
  "seeds": { "from": 1, "to": 3 },
  "worlds": [
    {
      "seed": 1,
      "folder": "runs/20261210-220114-3f7b0e/seed-1",
      "report": "report.json",
      "pass": true,
      "finalHash": "c40b7e2a16f9d835",
      "failedAssertions": 0,
      "brokenRules": 0,
      "checks": 3,
      "errors": 0,
      "bundle": null,
      "tickTimes": {
        "ticks": 100,
        "medianNanoseconds": 41983,
        "percentile99Nanoseconds": 57343,
        "maximumNanoseconds": 61200
      }
    },
    {
      "seed": 2,
      "folder": "runs/20261210-220114-3f7b0e/seed-2",
      "report": "report.json",
      "pass": false,
      "finalHash": "9b1d4406a8e2f571",
      "failedAssertions": 1,
      "brokenRules": 0,
      "checks": 3,
      "errors": 0,
      "bundle": "failure.ebun",
      "tickTimes": {
        "ticks": 100,
        "medianNanoseconds": 42111,
        "percentile99Nanoseconds": 58111,
        "maximumNanoseconds": 63400
      }
    }
  ],
  "pass": false,
  "totals": { "worlds": 3, "passed": 2, "failed": 1, "errored": 0, "bundled": 1 },
  "tickTimes": {
    "ticks": 300,
    "medianNanoseconds": 42047,
    "percentile99Nanoseconds": 58111,
    "maximumNanoseconds": 63400
  }
}
```

## The fields

| Field | What it is |
|-------|------------|
| `formatVersion` | The format the file is written in, read before anything else. This engine writes `1`. A sweep's report is its own format and not a run's: it holds worlds where a run's holds ticks. |
| `engine` | The engine's name and the version of the data contract it exposes to games, as the run report carries it. |
| `run` | The sweep's own ID, the folder it wrote into, and the name of this file. |
| `scenario` | The scenario as the sweep read it, in the run report's own shape, except that it carries no `seed`: each world has a seed of its own and `seeds` below says which. `settings.workerThreads` is the count every world really ran on. |
| `seeds` | The range swept, `from` and `to`, both of them run. |
| `worlds` | One row per seed, in seed order: the seed, the world's folder and the name of its own report, whether it held, the hash its state ended on, how many of its claims did not hold, how many of its rules it broke, how many checks it ran, how many engine errors it met, and its own tick times. A world that broke a rule is counted among the sweep's failed worlds and not among its errored ones, so a sweep whose only failures are broken rules exits 1. `finalHash` is `null` for a world no tick of which closed, which has no state to hash; its own report says where it broke. `bundle` names the failure bundle that world's own folder holds (`failure-bundle-file.md`), or is `null` where every tick of it held: a sweep is read to find the seed that breaks, and the bundle is what is opened next. |
| `pass` | Whether every world held. |
| `totals` | How many worlds ran, how many held, how many did not, and how many met an engine error, and how many left a failure bundle. A broken world is counted in `failed` as well as in `errored`, because it did not hold either; the two counts are both here, so a reader knows a broken world from one whose claims merely did not hold. |
| `tickTimes` | Every tick of every world: how many there were and the median, 99th percentile and maximum of a whole tick in nanoseconds, taken the way the run report takes its own. |

Each world's own `report.json` holds that world in full - every claim with its expected and actual value,
every system's times, its metrics, its whole hash trail and its captured hitches. The rows here are the
summary a reader starts from; nothing in them replaces that file.

## How the report is written

A row goes onto the file as its world finishes, so a sweep of thirty-two worlds holds no more of the report
in memory than a sweep of one: the writer never holds more than the bytes a file stream writes in one go and
the one row that filled them. The totals come after the rows, because that is when they are known; a reader
reads a JSON object by name and not by order. A sweep that gave up partway still leaves a whole JSON
document: whatever was open is closed, so an agent can always read what the sweep got to.

## What `--json` prints

`econ sweep --json` prints a short summary and not this file: whether every world held, the sweep's folder
and report, the seeds, the totals, and a page of the worlds with the total beside it. A page holds the
scenario's `pageSize` worlds at most, and `--skip <n>` asks for the ones after the first `n`, so a sweep of a
thousand worlds cannot fill a shell. Without `--json` the same facts are printed for a person to read.
