# The state query

A state query is one line of text that names state of a world: a whole store, one row of it, one field of
one row, one entity in every component it is in, one metric series or every one the world holds, one def of the
content the world was built from, the table of every dense ID the run gave out, the inspector views the
world's modules registered and the rows of one, or every system the world runs with what its ticks cost. Every verb that reads state is given
one of these, and a scenario file's claims are written in the same text (`docs/formats/scenario-file.md`), so
one text means the same state wherever it is written down.

A query is in parts separated by `/`, at most three of them. No part may be empty. A `pack:name` ID can
hold lowercase letters, digits, `_`, `-` and `.` on each side of its one colon, so neither `/` nor `#` can
appear in an ID: what a part is never depends on what a store is called.

## The forms

| Form | What it names |
|------|---------------|
| `pack:name` | Every row of one store, a page at a time. |
| `pack:name/row` | One row of a table store, every field of it. |
| `pack:name/row/field` | One field of one row of a table store. |
| `slot#reuse` | One entity, in every component it is in. |
| `pack:name/slot#reuse` | One entity's component, every field of it. |
| `pack:name/slot#reuse/field` | One field of one entity's component. |
| `metric/pack:name` | One metric series, over the ticks that were sampled. |
| `def/pack:name` | One def of the world's content, every field of it. |
| `ids` | The whole ID table: every dense ID the run gave, and the `pack:name` it stands for. |
| `metrics` | Every metric series the world holds, with how long a history each of them holds. |
| `views` | Every inspector view the world's modules registered, with the title of each. |
| `view/pack:name` | One inspector view's rows, as the module that registered it writes them. |
| `systems` | Every system the world runs, grouped by the module that brought it, with what its ticks cost. |

`econ help --json` lists these under `stateQuery`, with this file as where they are written down, so a tool
reads the forms off the binary it is about to run.

## The parts

- **The store**, `pack:name`, as the module that registered it named it. A mod's store is named by the mod's
  own `pack:name` exactly as the engine's are: a store is reachable with no registration beyond itself.
- **The row or the entity.** A whole number from 0 is a row, under the store's row count, so the store it
  names must be a table store. Text with a `#` is one entity, written `slot#reuse` - the form an entity ID
  prints as, where `3#1` is the first entity given slot 3 - so the store it names must be an entity
  component. A live entity's reuse counter is odd: a query whose entity has an even one (`0#0`) names state
  no world can ever hold, and is refused as soon as it is read.
- **The field**, a whole number from 0, under the store's field count. A table store's fields are numbered in
  the order its module registered its columns, the same numbering a field image uses. A component's fields
  are numbered in the order the type of its values declares them, so a component of one whole number has one
  field, `0`, and a component of a value of three numbers has fields `0`, `1` and `2`.
- **A metric series** is named after `metric/`, by the `pack:name` the sampler created the series under.
  `metric` is a word, not an ID: it has no colon, and no store can be called it.
- **A def** is named after `def/`, by the `pack:name` it was loaded under, the same ID a mod patches it by.
  `def` is a word, not an ID, as `metric` is, and nothing follows the def: its fields are named by the path
  they have in the def, not by a number, so they are in the answer rather than in the query.
- **Every metric series** is the word `metrics` on its own, the plural of the word one series is named
  after: a reader asks which series there are before it asks for the samples of one, as it does with the
  inspector views below.
- **The ID table** is the word `ids` on its own. It is of the whole run, not of one store or one pack, so it
  takes no second part.
- **The inspector views** are the word `views` on its own, as the ID table is: a reader asks which views the
  world has before it asks for the rows of one. **One view** is named after `view/`, by the `pack:name` the
  module registered it under. Nothing follows it: a view's rows are its module's own, named by their labels
  rather than by a number, so they are in the answer and not in the query.
- **The systems** are the word `systems` on its own. It is of the whole world, as `ids` is: the systems a
  tick runs are the world's own and belong to no store, so nothing follows the word.

## The answers

Every answer is one JSON object, bounded: it never holds a whole store, every component of an entity or a
whole series. It opens with `query`, the text that was asked, and `shape`, which of the thirteen forms it
was read as (`store`, `row`, `field`, `entity`, `series`, `metrics`, `def`, `ids`, `views`, `view`,
`systems`). A listing then carries `total`,
`from` where the page started, its rows under their own name, and `next`, where the next page starts, or
null when the page reached the end. What a page may hold comes from the host's limits, not from the query.

| Shape | What the answer holds |
|-------|-----------------------|
| `store` | `columns`, the type of each, then `rows`, a page of them in row order, each row a list of values. |
| `row` | `columns` and one `values` list, the whole row. |
| `field` | `field`, its `type` and its one `value`. |
| `entity` | `entity`, then `components`, a page of them, each with its `store`, its `columns` and its `values`. |
| `series` | `series`, then `samples`, a page of them: a sample of one tick carries that `tick` and its `value`, a merged one the `firstTick` and `lastTick` it spans with the `least`, `greatest` and `average` sampled over them. |
| `def` | `def`, its `slot`, then `fields`, a page of them, each a `path`, a `kind`, a `value` and the `pack` that value was written in. |
| `metrics` | `samples`, how long a history each series holds, then `metrics`, a page of them, each the `series` it is named by. |
| `ids` | `ids`, a page of entries, each a `section`, the `dense` number inside it and the `name` it stands for. |
| `views` | `views`, a page of them, each the `view` it is named by and its `title`. |
| `view` | `view`, its `title`, then `rows`, a page of them, each a `label` and a `value`. |
| `systems` | `ticksTimed`, how many ticks every system's times are of, then `modules`, each the `module` it is named by with its own `systems`: each of those a `system`, its `phase`, its `order` in the tick, and `latestNanoseconds`, `medianNanoseconds` and `worstNanoseconds`. |

A whole entity's answer is paged over the components the entity is in, in the order the world holds its
stores, which is the order the modules registered them: the same entity in the same run always answers in the
same order, and a component a mod registers takes its place among them with no change here. `total` is how
many of the world's components hold the entity, so a reader knows how far the pages go before it reads the
first one. A component of one entity answers in the `entity` shape of the row the entity has in it, not the
`row` shape: a component has no row numbers to name.

A def and the ID table are of the content the world was built from, not of one of its stores, and a world
built from no pack holds neither. A def's `slot` is the dense ID this run gave it, which is what a content
reference in a store's column holds, so a reader that found a `3` in a column finds the def it stands for by
that number. Its fields are every field the def type declares, in declaration order, each with the `path` it
has inside the def (`measure.weight` for a field of a field, `steps[0]` for an item of a list), a `kind`
saying what sort of value it is, the `value` as text, and the `pack` the value was written in. A reference
prints as the `pack:name` it points at, never as a number, so a def reads the same whatever order the packs
happened to load in. A query answers what the loaded def holds, which is what the world ran with after every
patch was applied, and each field's `pack` is the pack of the last write that set it: the def's own pack for a
value nothing patched, a mod's for a value that mod patched, and the def's own pack for a value it took from a
parent def rather than writing itself. Which file and line inside that pack a value was written at is what
`econ content def` says; a query of a running world answers the pack alone.

The systems answer is what a profiler screen shows: every system a tick runs under the module that brought
it, the modules in the order their first system runs and each module's systems in the order the tick runs
them, so a mod's systems sit together under the mod and the engine's under the engine. A world times every
system of every tick whatever is being profiled, keeping the latest ticks (the world's own
`TimedTickCapacity`), so the three times of each system are read off what is already there: `latest` is the
tick it ran most recently, `median` the middle of the ticks held - the upper of the two middles where the
count is even, so every number answered is a time some tick really took - and `worst` the longest of them.
`ticksTimed` is how many ticks they are over, said once because every system is timed over the same ticks,
and it is 0 on a world that has run none, where the three times are 0 too. The page is over the systems, not
the modules: a page that begins inside a module lists that module again with the systems the page holds.

An inspector view is a listing a module offers of its own state, under a stable `pack:name` and with a title
a reader sees: the engine's tunables view (`engine:tunables`, every tunable with what it is set to and the
range it was registered with) and a mod's view of its own stores arrive through the same registration and are
listed together, in ordinal ID order whatever order the modules registered in. Two modules registering one
view ID fail the world's load, naming both. A view's rows are written by that module when the query is
answered, between two ticks, where anything may read a store; it reads and never writes, and whatever it
throws is the answer's refusal, naming the view and its module, rather than the run's end. A view may write
at most 4096 rows, and a page of them is answered like any other listing: a view that writes past that bound
is refused naming it.

The ID table lists the stores first and then the defs, each numbered inside its own section
(`engine:stores`, `engine:content`), so one page walk reads the whole table and no number is given twice.

A query of a def or of the ID table is answered from a running world by the world's own content. A snapshot
holds state and the dense numbers it was written with, never the defs they stand for, so `econ inspect` is
told which packs the world was built from, with `--pack <folder>` once per pack, and answers from those.
Named none, it inspects a world with no content and says so; named a pack that does not load, it says what is
wrong with the pack, naming the pack and the file, and answers nothing.

A metric series is answered from the running world's sampler, which holds its last samples one a tick and
merges the ones before them into levels, each point of a level covering ten points of the level below. So a
series answer is of the moment it was asked, and it says which ticks it has: sample 0 is the oldest the answer
reaches back to, `total` is how many merged points and samples it holds in all, and every sample says which
ticks it is of. Two answers to the same series text, a hundred ticks apart, are about different ticks and
agree where they overlap. A tick the sampler never sampled was never held, and for the ticks of a run that
has ended, read its recorded metrics rather than a live query.

The answer runs from the oldest merged point to the latest sample. A sample of one tick carries that `tick`
and the `value` it was sampled at; a merged one has no one value of its own, so it carries the `firstTick`
and `lastTick` it spans and the `least`, `greatest` and `average` of the samples over them, the average being
their sum divided by how many there are. Which names the object holds is what tells a reader which it has.
A merged point is in the answer only where it is older than every sample the level below it still holds, so
one page after another reads each tick at most once. Where the oldest point a level gives begins later than
the sample before it in the answer ends, the ticks between the two are in no sample of it, which the two
spans say. How far back the answer reaches therefore grows with the run: a sampler of a thousand
samples reaches past a million ticks, and the span of its oldest point says which ticks that is.

A value is written by its type: a whole number as a JSON number, an exact fraction with all its decimal
places, a content reference as the dense number content has in this run (`-1` for no content, and the string
ID it stands for is in the run's content table), and an entity as the text an entity ID prints as, `slot#reuse`.
A column of narrower whole numbers (8, 16 or 32 bits, signed or not) reports its type as `long` and its values
as whole numbers, because that is what it is read as.

A decimal value - a column or field of the authority tier, whose type reads `double` or `float` - is written as
the shortest text that reads back to the same bits, so a reader that parses it gets the value the store holds
and nothing rounded on the way: `5E-324`, not `0.000...005`. Both zeros keep their sign, `-0` among them. JSON
has no number for the three values that are not numbers, so each is written as a string instead: `"Infinity"`,
`"-Infinity"` and `"NaN"`. A NaN prints as `"NaN"` whatever payload its bits carry; a reader that needs the
payload reads the bits, from a field image or a save, not from this answer.

Printing a decimal value is the reader's to do: the engine holds the bits and classifies them, and whoever
answers a query hands in the way one prints. `econ inspect` and the control API's query both do. A reader that
does not - a watch, which reports a change as a number alone - is refused at the store, naming it and the
field: `store 'a:drift' holds decimal numbers in field 0, which a watch cannot print`. A claim in a scenario
file is refused the same way, naming what the field holds, because a claim compares one whole number or one
exact fraction. A store of whole numbers beside decimal ones still answers for its whole numbers, whoever
reads it.

## Refusals

A query that cannot name state in any world is refused by the form itself, before anything is read: the
message names the part that is wrong and the form that was expected. Examples, as the text of the refusal:

- `stock` - `its store 'stock' must be a 'pack:name' ID: ...`
- `testmod:stock/one` - `its row or entity 'one' must be a whole number from 0, ...`
- `testmod:stock/0/0/0` - `it is in 4 parts and a query is in at most 3, 'pack:name/row/field'`
- `testmod:stock//0` - `its part 2 is empty, and every part of a query names something`
- `testmod:order/0#0/0` - `its entity '0#0' can never be alive in any world: ...`
- `7#1/0` - `its first part '7#1' is an entity, and an entity is named on its own, 'slot#reuse', or after
  the store of its component, 'pack:name/slot#reuse/field'`
- `metric` - `'metric' names a metric series, 'metric/pack:name', and nothing more`
- `def/iron` - `its def 'iron' must be a 'pack:name' ID: ...`
- `ids/engine:content` - `'ids' names the whole ID table, 'ids', and nothing more`
- `metrics/engine:ticks` - `'metrics' names every metric series, 'metrics', and nothing more`
- `views/engine:tunables` - `'views' names every inspector view, 'views', and nothing more`
- `view` - `'view' names one inspector view, 'view/pack:name', and nothing more`
- `systems/engine:tick` - `'systems' names every system of the world, 'systems', and nothing more`

Whether a store of that name exists, whether the row is in range and whether the entity was ever spawned
depend on the world, not on the text, and are refused by the verb that answers the query. Those refusals name
what the world does have, a page of it at a time: a query for a store no world of it holds lists the stores it
has, and one for a series it never sampled lists the series it sampled. A query whose shape the store cannot
answer says which kind of store it is - naming a row of an entity component, or an entity of a table store, is
refused and told the form to use instead.

## Where it is used

- A scenario file's claims (`assertions[].select`) name one field, because a claim compares one value with
  one number: a query of a wider shape is refused when the file is read.
- The verbs that query and watch a world's state take any of the forms, and print what they name bounded,
  with a total and a way to page (`.claude/rules/visibility.md`).
- A running game host answers one too, through `world:query` on a controlled run, with the same arguments and
  the same answer a served world gives. The host queues it for the simulation owner, which answers it between
  two ticks, so the answer is of the world at one boundary and the frames go on being drawn while it is
  waited for. One query is outstanding at a time: a second queued before the first is read is refused, as is
  an answer above the bytes the host holds at once, and both say so rather than being dropped. The tick the
  answer a tool is showing came from is in the host's frame report, as `stateAnswerTick`.
