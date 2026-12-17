# The scenario file

A scenario file describes one run of one world: which modules build it, what seed and how many ticks, how
many players give it orders, the orders they give, the numbers a game or a mod would tune, and what the run
must end up having. `econ run <scenario>` runs one, and
`econ sweep` runs one per seed. The file is data: a mod ships its own scenarios beside the engine's, and
nothing in it names C# code.

The engine's own scenarios live in `scenarios/`, and are published beside the `econ` binary: `diag-load.json`
(the diagnostics load), `core-load.json` (the whole-system world of 100,000 entities, which `econ bench`
measures and CI runs on both builds to compare their hash trails), `autosave-load.json` (that same world
with the large slow-changing grid a snapshot copies beside it, claiming the grid's own cells) and
`turn-order.json` (four player slots giving the synthetic `engine:turn-order` world marks, whose commands do
not commute, so its claims hold only where a tick applied its turn in (player slot, sequence) order). A mod ships
its own in a folder of its own, published beside the binary under the mod's name, so two packs' files can
never collide: the stand-in mod's `testmods/TestMod/scenarios/stockroom.json` is published as
`testmod/scenarios/stockroom.json`. A scenario naming a mod's module runs only where that module is in the
catalog, which until the mod loader exists (M6) is a host that hands it in.

## An example

`scenarios/diag-load.json`, ten ticks of the engine's diagnostics load:

```json
{
  "formatVersion": 2,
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
| `formatVersion` | yes | The format the file is written in. This engine reads `2` and `3`, and refuses any other number before it reads the rest of the file. Format `2` added `slots` and `commands`; format `3` added `packs`. |
| `name` | yes | The scenario's own `pack:name` ID, which the report carries. A mod names its scenarios in its own pack, so two packs' scenarios can never collide. |
| `modules` | yes, at least one | The modules that build the world, each `{ "id": "pack:name", "version": "1.2.3" }`. The version must match the module the program has exactly. A module may name others it depends on; the scenario has to name those too. |
| `packs` | no | The content packs the world reads its defs from, each a path to a pack folder or archive, resolved against the folder the scenario file is in (below). None means the world holds no defs, which is every scenario written before format `3`. Format `3` and later. |
| `seed` | yes | The world's seed, a whole number from 0 to 18446744073709551615. Every draw in the run is keyed by it. |
| `ticks` | yes | How many ticks the run advances, at least 1. |
| `slots` | no | How many players give the world orders, at least 1. One when left out, which is what single-player is. The slots are numbered 0 up. |
| `commands` | no | The orders the run gives the world, each entry as below. None means nobody gives it an order. |
| `settings` | no | The numbers below. Each may be left out on its own, and then the engine's default stands. |
| `assertions` | no | What the run must end up having, each entry as below. None means the run only has to finish. |

### `packs`

A scenario names the content its world reads, as paths to pack folders or pack archives:

```json
"packs": ["content/base", "../testmod"]
```

Each path is resolved against the folder the scenario file itself is in, the way a mod's own files are named
relative to the mod, so a scenario and the packs beside it move together and a scenario reaches the same
packs from any working directory.

The defs of those packs are what the world is built over: every module of the scenario is handed the same
content database, and every system of the run reads its defs from it. The order the scenario lists the packs
in is not a load order - packs load after the packs they depend on, and packs with no dependency between them
load in the order of their IDs - so moving a line in the list never silently changes which pack's content
wins. A pack that means to change another's content says so with its own dependency.

The packs are loaded before anything of the run is written, so a scenario naming a pack that is not there, or
one whose files hold a fault, is refused with the faults themselves - naming the pack, the file inside it and
the line - and the exit code `econ content validate` gives the same faults (1). The run folder it leaves is
empty: no log, no report and no replay. With `--json` the refusal carries the same bounded fault listing
that verb prints, under `pass` and `what`.

Every def type a pack's defs name has to be registered by a module of the scenario. A pack whose defs name a
def type no module registers is a fault like any other, not content the run passes over: a run is refused
loudly rather than ticking a world that silently holds none of the pack's content.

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

### `commands`

Every world of a run is played the way a multiplayer game plays it - inside a session, over the same command
path players use - so a scenario gives its world orders the way a player does: one command at a time, from a
player slot, submitted after a tick. The session gives each the slot's next sequence number and the tick its
turn delay points at, which for a run is the next tick, and the world applies a tick's orders in (player
slot, sequence) order whatever order the file listed them in.

| Field | What it is |
|-------|------------|
| `slot` | The player slot the order comes from, from 0 and under `slots`. |
| `afterTick` | The tick the order is submitted after, from 0. It is applied in the next tick, so an order with `afterTick` 3 is applied in tick 4, and no order can be applied in tick 0. |
| `type` | The command type, as the `pack:name` a module of this scenario registered it under. |
| `payload` | What the order tells its action, as the payload's bytes in hexadecimal, two digits a byte (`""` for a type whose input is no bytes at all). |

```json
"slots": 2,
"commands": [
  { "slot": 0, "afterTick": 0, "type": "testmod:dispatch", "payload": "010000000300000000000000" },
  { "slot": 1, "afterTick": 0, "type": "engine:set-tunable", "payload": "9b2d4071c40b7e2a000300000000000000" }
]
```

Two orders of one slot submitted after the same tick are given their sequence numbers in the order the file
lists them, so a file that lists them one way and a file that lists them the other reach different states
where the two orders do not commute.

**One tick carries 4,096 orders and 65,536 payload bytes.** That is what the session's ordering peer holds
for ticks to come and what the world's command queue holds at once, and a turn delay of one tick puts every
order of a tick in both. A file that lists more than either after one `afterTick` is refused when it is read,
naming the order that goes over and the limit: the session takes an order as a tick closes, so there is no
answering a refusal once the tick is under way.

**The payload is bytes, which is a stopgap.** A command type's payload has no text form yet: what a module
registers is a reader over the bytes, so a scenario writes the bytes themselves. A later format will let an
order write its payload as the values it stands for, and will carry that change in `formatVersion`.

**An order the world refuses does not fail the run.** Whether an order is allowed is the game's own
question, answered in the tick that applies it (design section 4.7): a refused order changes nothing, leaves
a line in the run's log and an entry in `report.json`'s `rejectedCommands` with its reason, and the run goes
on and exits on its claims as any run does. A scenario can therefore script an order it means to be refused.

### `assertions`

Each entry is one claim, and names either a hash or a state query, never both:

| Field | What it is |
|-------|------------|
| `hash` | The world hash the run must have at `tick`, as the sixteen hexadecimal digits `report.json` writes it in - no `0x`, upper or lower case. A hash is its own expected value, so an entry with `hash` has no `expected`. |
| `select` | A state query naming one value of the world's state, `pack:name/row/field` for a table store or `pack:name/slot#reuse/field` for an entity's component (below, and `docs/formats/state-query.md`). Needs `expected`. |
| `expected` | The value the query names must have, as a JSON number of the field's own type (below). Only with `select`. |
| `tick` | The tick the claim is about, from 0 to one less than `ticks`. The run's last tick when left out. |

```json
"assertions": [
  { "hash": "c40b7e2a16f9d835", "tick": 100 },
  { "select": "testmod:stock/1/0", "expected": 4 },
  { "select": "testmod:prices/0/2", "expected": 1.5, "tick": 20 },
  { "select": "testmod:order/0#1/1", "expected": 0, "tick": 0 }
]
```

#### What `select` names

`select` is a state query, the one text every verb that reads state is given, written in full in
`docs/formats/state-query.md` and listed by `econ help --json`. A claim compares one value with one number,
so it names one field of one row of a table store, `pack:name/row/field`, or one field of one entity's
component, `pack:name/slot#reuse/field`. The query form also names wider state - a whole store, a row, an
entity, a metric series - and a claim written in one of those shapes is refused when the file is read,
naming the two forms a claim takes.

In the three parts of a claim's query:

- the store's own `pack:name` ID, as its module registered it;
- the row of a table store, a whole number from 0, under the store's row count; or, for an entity component,
  one entity written `slot#reuse`, the form an entity ID prints as (`3#1` is the first entity to be given
  slot 3). A whole number names a row, so the store it names must be a table store; text with a `#` names an
  entity, so the store it names must be a component;
- the field, a whole number from 0, under the store's field count. A table store's fields are numbered in
  the order its module registered its columns, which is the same numbering a field image uses. A component's
  fields are numbered in the order the type of its values declares them, so a component of one whole number
  has one field, `0`, and a component of a value of three numbers has fields `0`, `1` and `2`.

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
`report.json` with its query, tick, expected value, the value that was there and whether it held. A run
whose claims all hold exits 0; one with a claim that did not hold exits 1. A run an engine error stopped
exits 3, and a claim about a tick it never reached is in the report with no value at all.

## What is refused

A file that is not a scenario is refused before any tick runs, with exit code 2 and a message naming the file
and the field or the position in it. The reasons, in the order they are found:

1. The file cannot be read.
2. It is not JSON, or its top level is not a JSON object.
3. Its `formatVersion` is missing, is not a whole number, or is not a format this engine reads. Every such
   refusal names the formats this engine does read, so a file written for another version of the engine says
   by itself what it would take to read it.
4. It holds a field this format does not have (so a file written for a later format never runs as if it had
   asked for less).
5. A field holds a value of the wrong type, or one outside what the field holds.
6. A field this format requires is missing, or a value is outside the range the table above gives: an
   assertion that names neither a hash nor a state query or both of them, a hash that is not sixteen
   hexadecimal digits, a query that is not one field of one row or of one entity's component, a tick the run
   does not reach, a
   `slots` under 1, an order of a slot the scenario has not, an order whose `afterTick` is negative or
   whose tick plus the turn delay is past the run's last tick, a payload that is not an even number of
   hexadecimal digits, or more orders or payload bytes after one tick than a tick carries (above).
7. It names `packs` in a format before `packs` existed, or a `packs` entry that names no pack.
8. It names a module the program does not have, or names one at another version than the program's. Both
   versions are named: a scenario runs on the exact version it names.
9. A query names a store the world has not; a row of a store that is not a table store, or an entity of
   one that is not an entity component; a row past the store's rows or a field past its fields; an entity no
   world can ever hold alive (a live entity's reuse counter is odd, so `0#0` and `1#2` name none); a field of
   a component that holds an entity ID, which a claim's expected value cannot be; or an expected value of
   another type than the field holds.
10. An order names a command type no module of the scenario registers, or carries payload bytes that are
    not that type's input.

The last two need the world, so they are found once it is built and before its first tick: the run folder
such a file leaves holds its log and no report.

A pack the file names that is missing or holds a fault is not a mistake in the scenario: it is content
faults, refused with exit code 1 and the faults themselves (above), before anything of the run is written.

A byte order mark at the start of the file is allowed, since an editor on Windows writes one by default.
