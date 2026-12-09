# Questions for the owner

Nothing is waiting on the owner. `Q` entries are decisions only he can make; `A` entries are technical
assumptions agents made and carried on with, for him to review at the end.

## A1 (T1, 2026-12-09): The number reader sits beside the engine's own number type
**Question:** Where does the exact decimal parser live, and is it public?
**Options:** `Economicon.Core`, beside `Fixed64` and its `ToString()`, which the parser is the inverse of:
available now, because `Economicon.Content` is an empty project and `m3-content-packs` has not merged, and it
keeps the two halves of one round trip in one place. `Economicon.Content`, with the rest of the loading code:
would hold the parser closer to its one caller, but cannot be started until the content work lands, and would
split the round trip across two assemblies. goal.md *Agents decide* names the first as its default.
**Chosen:** `Economicon.Core`. It is the only option that lets T1 and T2 run before anything else reaches
`main`, which is what makes this goal's first two tasks unblocked at all, and `Fixed64.ToString()` (the text
the parser must read back) is already there. Whether it is public is T1's decision record: the round-trip
tests need it, and `Fixed64` parsing is something a game and a mod would both want.
**To change it later:** moving the files and the declared public API entry, with no behaviour change; the
round-trip tests move with them. Cheap while nothing outside the engine has compiled against it.
