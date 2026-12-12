# The state query

A state query is one line of text that names state of a world: a whole store, one row of it, one field of
one row, one entity in every component it is in, or one metric series. Every verb that reads state is given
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

Whether a store of that name exists, whether the row is in range and whether the entity was ever spawned
depend on the world, not on the text, and are refused by the verb that answers the query.

## Where it is used

- A scenario file's claims (`assertions[].select`) name one field, because a claim compares one value with
  one number: a query of a wider shape is refused when the file is read.
- The verbs that query and watch a world's state take any of the forms, and print what they name bounded,
  with a total and a way to page (`.claude/rules/visibility.md`).
