# Modifiers: when they apply and the order they are taken in

A modifier is written in a def file against a registered value and changes that value for every row the
value holds, without touching the formula that produced it. A pack writes one like this:

```json
"modifiers": [
  { "target": "sample.output_rate", "kind": "multiply", "value": "sample.efficiency" },
  { "target": "sample.output_rate", "kind": "add", "value": "0.25" }
]
```

`target` is a value some module registered, `kind` is `add` or `multiply`, and `value` is a rule giving the
amount, evaluated against the same row as the value it changes. A value's registration says which kinds it
accepts: a modifier of a kind the registration does not permit, or one against a bool, is refused at load
naming the pack, the file and the line.

## When a modifier applies

A modifier with no `when` applies to every row. `when` is a rule that must give a bool, and it gates the
modifier row by row:

```json
"modifiers": [
  { "target": "sample.output_rate", "kind": "multiply", "value": "0.5", "when": "sample.closed" }
]
```

The condition is read **before** the amount, and a row it rejects contributes nothing at all: the amount is
not evaluated there, so an amount that could not be worked out on that row (a division by the row's zero, a
sum past the type's range) costs the row nothing. Where no row of a batch passes, the amount is not evaluated
at all.

A condition that cannot be worked out on a row is not a rejection: it abandons that row the way a failing
amount does. The row keeps the value it had when the modifier was reached, every modifier after it leaves that
row alone, and the failure is reported against the condition's own line rather than the amount's.

## What the order is

Every modifier of one value, from every pack of the load, is taken together:

```
(base + every add) × every multiply
```

**Every add first, then every multiply**, whatever order the files wrote them in. A multiply written above an
add still multiplies the added total: write `multiply 2` and `add 1` against a base of 10 and the value is 22,
never 21.

**Within each kind, the order the modifiers were loaded in**: by pack, in the load order the manifests give,
then by file, then by the line in that file. A modifier a mod adds therefore comes after the ones the base
pack wrote, and two mods apply in the order their packs load in. The order never depends on the def or field
a modifier was written on, on a value's magnitude, or on how many threads the game runs the tick with.

## Why the order within a kind matters

Rates, prices and ratios are fixed-point numbers with about nine decimal digits, and multiplying two of them
rounds the result to the nearest representable step. Rounding twice is not the same as rounding once in the
other order: three halves of one step rounds to two steps, but half of one step rounds to none, so
`× 3 then × 0.5` and `× 0.5 then × 3` can differ by the smallest step a value can hold.

A fixed order means every machine in a multiplayer session, and every replay of a saved game, combines the
same modifiers into exactly the same number. Load order is the one order a pack writer can see and control:
reorder your packs and you decide the result; nothing else about a modifier moves it.

## What a modifier cannot do

- **It cannot leave the value's range.** If adding or multiplying would take the value past what the type
  holds, that one row keeps the value it had when the modifier was reached, every modifier after it leaves
  that row alone, and the failure is reported naming the kind and the line the modifier was written on. Other
  rows are unaffected.
- **It cannot change a bool.** A modifier changes numbers; use a condition for a flag.
- **It cannot read a value its own amount rule may not read.** The amount is an ordinary rule and is type
  checked at load like any other.
