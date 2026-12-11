# Questions for the owner

## A1 (plan, 2026-12-10): Proof that needs your PC is recorded output, not a test
**Question:** Two *Done when* items cannot be proven by a test in the suite: the scenario's numbers and the
new form's cost on the owner's PC, and the gate in `../tradegame-game` with CI on the goal branch. What
counts as proof?
**Options:** (a) Run the command and record its output, the machine and what else was running in progress.md
(T6, T7), as `m3-content-packs` did (its A1) and every M0 and M1 goal before it. (b) Tests that reach into the
sibling repo, call GitHub or assert a real time: they fail on a CI runner and for anyone without that
checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (T1, 2026-12-11): A dependency with a version range is written as an object with an ID and a range
**Question:** What form does a dependency entry take when it carries a version range?
**Options:** (a) Either a pack-ID string, as today, or an object with the ID and the range,
`{"id": "testpack.base", "versions": "[1.2.0,)"}`, the range in A18's bracket notation read by the one range
reader. (b) Factorio's string form, `"? some-other-mod >= 4.2.0"` (read this session at
lua-api.factorio.com/latest/auxiliary/mod-structure.html): one prefix, one name, at most one of the operators
`<, <=, =, >=, >` and a version, with no two-sided form at all and the later declarations as prefix characters
in the same string. (c) npm's map from pack ID to range string (docs.npmjs.com/cli/v10/configuring-npm/package-json,
read this session), which would replace the dependency array every `pack.json` already writes, and whose own
per-dependency flag had to go in a second parallel object (`peerDependenciesMeta`) because a string value has
no room for a field.
**Chosen:** (a). It is the only form that carries A18's interval, so `gameVersions` and a dependency's range
are the same text through the same reader; a later optional, load-before or incompatible-with field is a new
named field on the object, which cannot change what an entry written now means, because an absent field means
the default and the default is today's meaning; and the range gets its own line and column, so a fault about
the range points at the range (design §7). The field is `versions`, camelCase per A15. The full record,
with the sources and the check against the later-field rule, is in progress.md.
**To change it later:** Every `pack.json` written with the object form would have to be rewritten, so it is
the costliest of this goal's choices to reverse once packs exist outside the repo. Nothing in the repo would
change beyond the reader and one field-name constant.

## A3 (T1, 2026-12-11): The range type is called PackVersionRange, because both fields write one
**Question:** Does the range type keep the name `GameVersionRange` now that a dependency writes one too?
**Options:** (a) Rename it `PackVersionRange`: it is a range of `PackVersion`, which is the type both a
pack's own version and a game version already use, and the name says what it ranges over rather than which
one field happens to write it. (b) Keep `GameVersionRange`: no rename, but a dependency's range would be
declared in a type named after the other field, which is exactly the "two names for one idea" the goal set out
to avoid, and the name would mislead every modder and agent reading the API.
**Chosen:** (a). Its declared API is unshipped, so the rename costs nothing now and would cost a shipped API
later. The old name is gone from `src/` and `tests/`; one test method name still says "GameVersionRange"
because it is about the `gameVersions` field, not the type.
**To change it later:** A rename again, plus the declared public API file.

## A4 (T1, 2026-12-11): A malformed dependency range gets a fault kind of its own
**Question:** Does a dependency range that is not a range report `MalformedGameVersions` or a new kind?
**Options:** (a) A kind of its own, appended to `ContentErrorKind` after the last value on `main`, which is
goal.md's default: a tool matching on the kind can tell a modder which field to fix, and the two faults carry
different IDs - a dependency-range fault names the pack and the dependency, a `gameVersions` fault only the
range text. (b) Share `MalformedGameVersions`: no new enum value, but one kind would cover two fields in two
different places in the manifest, and the only way to tell them apart would be reading the message, which is
the thing structured errors exist to avoid.
**Chosen:** (a). One enum value is the whole cost. The kind's name and value land in T2, which is where the
dependency range is read.
**To change it later:** Removing a kind from the declared public API, and any tool matching on it.

## A5 (T1, 2026-12-11): The version found and the range wanted are named in the fault's message
**Question:** Does the version fault carry the version found and the range wanted as fields of the content
error, or in its message?
**Options:** (a) In the message, as `GameVersionMismatch` does today, with the pack and the dependency in the
error's existing `Ids`. Nothing in the repo reads either value apart from the person reading the message, and
the code-quality rule is against a surface with no consumer. (b) Structured fields on `ContentError`. goal.md
requires that if they are added, `GameVersionMismatch` gains the same ones so the two faults read alike - so
the cost is two kinds' worth of public surface and two JSON shapes, for a value that would still have to
appear in the message anyway.
**Chosen:** (a). A tool already has the pack and the dependency as IDs, which is what it matches on; the
version and the range are what the modder reads.
**To change it later:** Adding the fields to `ContentError`, to `GameVersionMismatch` and to the CLI's JSON,
with no pack or manifest affected.

## A6 (T1, 2026-12-11): One pack named twice is two dependencies, each checked on its own
**Question:** What happens when one manifest names the same pack twice, with a range on each entry?
**Options:** (a) Each entry is checked on its own and each entry whose range the found version is outside is
its own fault at its own line, which is goal.md's default. It refuses nothing `main` accepts today (a pack ID
twice is accepted now), it is the only answer that points at every line a modder must fix, and together the
entries read as "all of these must hold", which is what two requirements on one pack mean. (b) Combine the
entries' ranges into one and report one fault. The combination of two intervals is not always an interval
(`[1.0.0,1.1.0]` and `[2.0.0,2.1.0]`), so there would be nothing to print as "the range wanted", and the
fault could only point at one of the two lines. (c) Refuse a repeated pack ID as a reading fault, which would
refuse a manifest form `main` accepts.
**Chosen:** (a).
**To change it later:** The check is per entry, so combining would be a new rule in the ordering step and a
new fault message; no manifest would change.

## A7 (T2, 2026-12-11): An entry that names a pack and no versions means any version of it
**Question:** What does an entry of the new object form mean when it names a pack but writes no `versions`?
**Options:** (a) The same as the pack ID in quotes: any version of that pack. It is what an absent field
means everywhere else in a manifest (A2's check against a later optional or incompatible-with field rests on
exactly that: absent means the default, and the default is today's meaning), and it is the only answer under
which the two forms of an entry cannot say different things. (b) Refuse it as a missing field, which would
make `versions` required on the object form and so make the two forms mean different things - and would
refuse an entry a modder writes while reaching for a later field, for no gain.
**Chosen:** (a), with a test (`Read_ADependencyEntryNamingOnlyItsId_CarriesNoRange`). The range is read as
absent rather than as a range that allows everything, so the ordering step in the next task can tell an entry
that asks for versions from one that does not and check only the former.
**To change it later:** One rule in the reader and one test; no pack in the repo writes the form.

## A8 (T2, 2026-12-11): A dependency keeps two places, one for the pack ID and one for the range
**Question:** Does a dependency keep one place in the manifest or one for each of its two parts?
**Options:** (a) Two: the pack ID's place (which is the entry itself in the ID-only form, so every fault
`main` reports is unchanged) and the range's. Design section 7 wants a fault at the line the modder edits,
and the two parts are two different things to fix: a dependency the set has not is the ID's problem, a
version outside its range is the range's. Both have a consumer - the first is `MissingDependency`'s place
today, the second is where the version fault of the next task points - and the fuzz target checks both name
a line. (b) One place for the whole entry: smaller, but a fault about the range would point at the entry's
opening brace when the entry is written over several lines, which is not the line that has to change.
**Chosen:** (a). The range's place names nothing when the entry carries no range, since there is then no
range in the file to point at.
**To change it later:** Dropping a field of `PackDependency` from the declared public API, and the faults
that point through it would have to pick another place.

## A9 (T5, 2026-12-11): A listed dependency is an ID and the versions asked for, named as the manifest names them
**Question:** What shape does a dependency take in `econ content validate` output, where it was a bare pack
ID string?
**Options:** (a) An object with `id` and `versions`, the manifest's own two field names (A2), `versions`
null for an entry that named a pack by ID alone; on the text line one word, `id@range`, with no `@` possible
inside a pack ID. (b) Keep the array of ID strings and put the ranges in a second, parallel list, which is
the workaround npm needed for a per-dependency flag (A2) and which makes a reader join two lists by index.
(c) Keep one string per entry and encode the range in it, which every reader would then have to parse.
**Chosen:** (a). The output then names a dependency's parts the way the file names them, so there is one
vocabulary for both, and a later field on an entry is a new field here too rather than a reshaping. The full
record, with the sources, is in progress.md.
**To change it later:** One internal record and the one test whose expected JSON reads it; anything outside
the repo already reading `dependencies` as strings would have to change, which is why the shape is recorded
for the owner now, before any game pack exists outside the repo.
