# The scenario file

A scenario file describes one run of one world: which modules build it, what seed and how many ticks, the
numbers a game or a mod would tune, and what the run must end up having. `econ run <scenario>` runs one, and
`econ sweep` runs one per seed. The file is data: a mod ships its own scenarios beside the engine's, and
nothing in it names C# code.

The engine's own scenarios live in `scenarios/`, and are published beside the `econ` binary: `diag-load.json`
(the diagnostics load) and `core-load.json` (the whole-system world of 100,000 entities, which `econ bench`
measures and CI runs on both builds to compare their hash trails). A mod ships
its own in a folder of its own, published beside the binary under the mod's name, so two packs' files can
never collide: the stand-in mod's `testmods/TestMod/scenarios/stockroom.json` is published as
`testmod/scenarios/stockroom.json`. A scenario naming a mod's module runs only where that module is in the
catalog, which until the mod loader exists (M6) is a host that hands it in.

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
    "pageSize": 20,
    "bundleLogLines": 100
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
| `checkInterval` | the engine's | 0 | How many ticks apart the world checks the rules its modules registered: every tick at 1, every seventh at 7, and never at 0. Left out, the engine's own switch decides - every tick in a run that checks what its systems touch, and never in one that does not - so a scenario says so only to turn the checks on in a measured run or off in a run that otherwise would check. A broken rule makes the run exit 1. |
| `bundleLogLines` | 100 | 0 | How many of the run's last log lines a failure bundle keeps. |
| `hitchBudgetMicroseconds` | 13900 | 1 | A tick over this is a hitch, and is captured with the zones of work it ran (design section 9's hitch line, 13.9 ms). |
| `hitchLimit` | 64 | 0 | How many hitches the report holds in full. Past it, hitches are only counted. |
| `pageSize` | 20 | 1 | How many entries of a list a verb prints before it says how many there are in all. |
| `maximumEntities` | 1 | 1 | The most entities the world may hold at once. A scenario whose modules spawn entities says how many it needs; one whose modules spawn none pays for none. |
| `workerThreads` | the host's | 1 | How many threads the world's systems may split their work across, counting the thread that ticks. Left out, the host decides (one fewer than the machine's logical processors). `econ run --threads` and `econ sweep --threads` override it. A thread count never reaches a result: a run of one scenario reaches the same hash trail and the same claims on 1 thread and on 8. |

### `assertions`

Each entry is one claim, and names either a hash or a selector, never both:

| Field | What it is |
|-------|------------|
| `hash` | The world hash the run must have at `tick`, as the sixteen hexadecimal digits `report.json` writes it in - no `0x`, upper or lower case. A hash is its own expected value, so an entry with `hash` has no `expected`. |
| `select` | A selector naming one value of the world's state, `pack:name/row/field` for a table store or `pack:name/slot#reuse/field` for an entity's component (below). Needs `expected`. |
| `expected` | The value the selector must have, as a JSON number of the field's own type (below). Only with `select`. |
| `tick` | The tick the claim is about, from 0 to one less than `ticks`. The run's last tick when left out. |

```json
"assertions": [
  { "hash": "c40b7e2a16f9d835", "tick": 100 },
  { "select": "testmod:stock/1/0", "expected": 4 },
  { "select": "testmod:prices/0/2", "expected": 1.5, "tick": 20 },
  { "select": "testmod:order/0#1/1", "expected": 0, "tick": 0 }
]
```

#### The selector

A selector is one line of text in three parts, separated by `/`:

`pack:name` **/** the row or the entity **/** the field

- the store's own `pack:name` ID, as its module registered it;
- the row of a table store, a whole number from 0, under the store's row count; or, for an entity component,
  one entity written `slot#reuse`, the form an entity ID prints as (`3#1` is the first entity to be given
  slot 3). A whole number names a row, so the store it names must be a table store; text with a `#` names an
  entity, so the store it names must be a component;
- the field, a whole number from 0, under the store's field count. A table store's fields are numbered in
  the order its module registered its columns, which is the same numbering a field image uses. A component's
  fields are numbered in the order the type of its values declares them, so a component of one whole number
  has one field, `0`, and a component of a value of three numbers has fields `0`, `1` and `2`.

One selector names state for every verb that reads it, so the same text works wherever state is named, and
later verbs (queries and watches) grow the same form rather than adding another.

An entity component is reached with no registration beyond the component itself: a mod's entities are claimed
by the mod's own `pack:name` exactly as the engine's are.

```json
"assertions": [
  { "select": "testmod:order/0#1/0", "expected": 1, "tick": 0 },
  { "select": "testmod:order/2#1/0", "expected": 3, "tick": 0 }
]
```

Which entities a run has is what its ticks spawned, and a world has none before its first tick, so an entity
is not looked for when the file is read. A claim about an entity the run never spawned, or one that was
removed before the tick the claim names, is a claim with no value: it does not hold, and `report.json` carries
it with no `actual` value, as a claim about a tick an engine error never reached does.

#### How an expected value is written

The field's own type says how its value is written, since that is what it is compared against:

| The field holds | Written as | Example |
|-----------------|------------|---------|
| whole numbers (counts, quantities, money) | a JSON whole number, no decimal point | `4`, `-12` |
| exact fractions (prices, rates, ratios) | a JSON number, with a decimal point where it has one | `1.5`, `0.0001`, `3` |

Both are read digit by digit over whole numbers, so `0.1` is the same value on every machine, and a number
written as a power of ten (`1e3`) is refused: write it out in full. A fraction is held to ten decimal places,
exactly as the report prints it, so the text a report prints reads back as the value it printed.

#### What the claim is judged against

A claim is judged as the tick it names closes, against the world as that tick left it. A claim about the
world hash at a checkpoint tick is the hash the report's trail carries for that tick. Every claim is in
`report.json` with its selector, tick, expected value, the value that was there and whether it held. A run
whose claims all hold exits 0; one with a claim that did not hold exits 1. A run an engine error stopped
exits 3, and a claim about a tick it never reached is in the report with no value at all.

## What is refused

A file that is not a scenario is refused before any tick runs, with exit code 2 and a message naming the file
and the field or the position in it. The reasons, in the order they are found:

1. The file cannot be read.
2. It is not JSON, or its top level is not a JSON object.
3. Its `formatVersion` is missing, is not a whole number, or is not a format this engine reads.
4. It holds a field this format does not have (so a file written for a later format never runs as if it had
   asked for less).
5. A field holds a value of the wrong type, or one outside what the field holds.
6. A field this format requires is missing, or a value is outside the range the table above gives: an
   assertion that names neither a hash nor a selector or both of them, a hash that is not sixteen
   hexadecimal digits, a selector that is not `pack:name/row/field`, or a tick the run does not reach.
7. It names a module the program does not have, or names one at another version than the program's. Both
   versions are named: a scenario runs on the exact version it names.
8. A selector names a store the world has not; a row of a store that is not a table store, or an entity of
   one that is not an entity component; a row past the store's rows or a field past its fields; an entity no
   world can ever hold alive (a live entity's reuse counter is odd, so `0#0` and `1#2` name none); a field of
   a component that holds an entity ID, which a claim's expected value cannot be; or an expected value of
   another type than the field holds. These need the world, so they are found once it is built and before its
   first tick: the run folder it leaves holds its log and no report.

A byte order mark at the start of the file is allowed, since an editor on Windows writes one by default.
