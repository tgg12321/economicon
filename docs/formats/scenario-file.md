# The scenario file

A scenario file describes one run of one world: which modules build it, what seed and how many ticks, the
numbers a game or a mod would tune, and what the run must end up having. `econ run <scenario>` runs one, and
`econ sweep` runs one per seed. The file is data: a mod ships its own scenarios beside the engine's, and
nothing in it names C# code.

The engine's own scenarios live in `scenarios/`, and are published beside the `econ` binary.

## An example

`scenarios/diag-load.json`, ten ticks of the engine's diagnostics load:

```json
{
  "formatVersion": 1,
  "name": "engine:diag-load",
  "modules": [{ "id": "diag:load", "version": "1.0.0" }],
  "seed": 1,
  "ticks": 10,
  "settings": {
    "checkpointInterval": 100,
    "hitchBudgetMicroseconds": 13900,
    "hitchLimit": 64,
    "pageSize": 20
  },
  "assertions": []
}
```

## The fields

| Field | Required | What it is |
|-------|----------|------------|
| `formatVersion` | yes | The format the file is written in. This engine reads `1`, and refuses any other number before it reads the rest of the file. |
| `name` | yes | The scenario's own `pack:name` ID, which the report carries. A mod names its scenarios in its own pack, so two packs' scenarios can never collide. |
| `modules` | yes, at least one | The modules that build the world, each `{ "id": "pack:name", "version": "1.2.3" }`. The version must match the module the program has exactly. A module may name others it depends on; the scenario has to name those too. |
| `seed` | yes | The world's seed, a whole number from 0 to 18446744073709551615. Every draw in the run is keyed by it. |
| `ticks` | yes | How many ticks the run advances, at least 1. |
| `settings` | no | The numbers below. Each may be left out on its own, and then the engine's default stands. |
| `assertions` | no | What the run must end up having, each entry as below. None means the run only has to finish. |

### `settings`

| Setting | Default | Least | What it is |
|---------|---------|-------|------------|
| `checkpointInterval` | 100 | 1 | How many ticks apart the world's hash goes into the report's hash trail. |
| `hitchBudgetMicroseconds` | 13900 | 1 | A tick over this is a hitch, and is captured with the zones of work it ran (design section 9's hitch line, 13.9 ms). |
| `hitchLimit` | 64 | 0 | How many hitches the report holds in full. Past it, hitches are only counted. |
| `pageSize` | 20 | 1 | How many entries of a list a verb prints before it says how many there are in all. |

### `assertions`

Each entry is one claim, and names either a hash or a selector, never both:

| Field | What it is |
|-------|------------|
| `hash` | The world hash the run must have at `tick`. |
| `select` | A selector naming state: the `pack:name` of a store, then a row, then a field. Needs `expected`. |
| `expected` | The value the selector must have, as JSON. Only with `select`. |
| `tick` | The tick the claim is about. The run's last tick when left out. |

```json
"assertions": [
  { "hash": "0x9f2c...", "tick": 100 },
  { "select": "testmod:widgets/0/built", "expected": 42 }
]
```

## What is refused

A file that is not a scenario is refused before any tick runs, with exit code 2 and a message naming the file
and the field or the position in it. The reasons, in the order they are found:

1. The file cannot be read.
2. It is not JSON, or its top level is not a JSON object.
3. Its `formatVersion` is missing, is not a whole number, or is not a format this engine reads.
4. It holds a field this format does not have (so a file written for a later format never runs as if it had
   asked for less).
5. A field holds a value of the wrong type, or one outside what the field holds.
6. A field this format requires is missing, or a value is outside the range the table above gives.
7. It names a module the program does not have, or names one at another version than the program's. Both
   versions are named: a scenario runs on the exact version it names.

A byte order mark at the start of the file is allowed, since an editor on Windows writes one by default.
