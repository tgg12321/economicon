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

## A2 (T1, 2026-12-09): Numbers in content files are written plainly, with no shorthand
**Question:** What number text does a content file accept, and what is refused as malformed?
**Options:** The JSON standard's own number rule, which allows a shorthand for very large and very small
numbers (`1.5e9` for 1,500,000,000): familiar to anyone who has seen JSON, but to keep the same answer on
every machine the shorthand has to be worked out digit by digit, which means a number can ask the reader to
work through hundreds of places for a form no hand-written file needs. The same rule without the shorthand:
one message tells a modder who writes it to write the digits instead. A looser rule that also accepts a
leading plus, leading zeros and a trailing point: fewer refusals, but two ways to write the same number and a
mistake (a stray point) read as a value.
**Chosen:** the JSON rule without the shorthand. A number is an optional minus sign, then digits that do not
start with a spare zero, then at most one point with at least one digit after it. A field that holds a whole
count takes no point at all, so a count written `5.0` is refused rather than quietly accepted - one rule, "a
count is digits", instead of two. A number may hold up to 256 digits; more is refused, which is far past
anything a real file holds and keeps a deliberately huge number from making the reader work without end.
**To change it later:** accepting more is cheap at any time - old files stay valid, and it is a few lines in
the reader with a test each. Refusing something that is accepted today would break files already written, so
the refusals are the half that is costly to change once packs exist, which is why they are listed here now
while no content exists.
