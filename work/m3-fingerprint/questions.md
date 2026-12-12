# Questions for the owner

Nothing is parked. Every choice this goal leaves open is the agents' under goal.md's *Agents decide*, so the
planning session logs them here as assumptions with what it would cost to change each one later; the owner
reads the list at the end and may reverse any of them. A task that finds a choice the planning session did not
foresee adds its own assumption here.

## A1 (planning, 2026-12-12): The canonical bytes are written in Content, the fingerprint value in Sim

**Question:** Where is the canonical form produced and where is the fingerprint computed, given that the
xxHash3 helper is in `Economicon.Sim` and not in Core as the epic says?

**Options:** The writer and the fingerprint both in `Economicon.Content`, which would need the hashing package
added there; both in `Economicon.Sim`, which would put a content format in the layer above it; the writer in
Content and the fingerprint in Sim, which is where the helper and the module list already are.

**Chosen:** The writer and the canonical bytes in `Economicon.Content`, the fingerprint value that combines
the pack list, the module list and the content hash in `Economicon.Sim`. `Economicon.Content` references only
`Economicon.Core`; `Economicon.Sim` already references both `Economicon.Content` and `System.IO.Hashing`, so
this needs no new package (goal.md, *Decisions already made*) and no new project reference. The module list
part is only knowable in Sim anyway, since modules are a Sim concept.

**To change it later:** Moving the fingerprint down into Content means a package reference there; moving the
writer up into Sim means every caller of the writer moves with it. Both are a file move and a public API
entry, not a format change, so the cost stays small while this goal's consumers
(`m3-schema-session-checks`, `m3-hot-reload`, `m3-save-pack-changes`) are still unwritten.

## A2 (planning, 2026-12-12): The written form is one folder per pack of the load

**Question:** Do the written def files form one flat pack holding the resolved content, or one folder per pack
of the load?

**Options:** One flat pack, which is the shortest thing to write and read back; one folder per pack of the
load, each with its own manifest, with a resolved def written under the pack its own ID names and a patched
value written into that pack's file.

**Chosen:** One folder per pack. The round-trip item asks that the written files load to a database with the
*same content fingerprint*, and the fingerprint's first part is the pack list with versions in load order, so
a flat pack could not round-trip by construction. Removed defs are simply absent, and a patched or inherited
def is written with the resolved value the database holds, so the reload needs no second patching pass.

**To change it later:** The layout is the doc (T1), the writer (T1, T2) and the goldens. Only this goal's own
tests and samples read it today.

## A3 (planning, 2026-12-12): The writer gets an `econ` verb

**Question:** Is the writer reachable from `econ`, or only through the public API and tests?

**Options:** The public API only, which is the smaller change; an `econ` content verb with `--json` and an
exit code, which costs a verb, its options and its tests.

**Chosen:** A verb. The visibility rule says new capability is reachable from the CLI or the control API with
`--json` output and a documented exit code, and an agent that has to debug a round-trip failure needs to look
at the written files without writing a harness first. Its name and JSON fields are recorded in progress.md at
T2.

**To change it later:** Removing a verb is a CLI surface change the owner would see in the help output; adding
one later costs the same work this task does.

## A4 (planning, 2026-12-12): A rule is written as its text, not as its columns

**Question:** What does the canonical form write for a rule, a modifier and an effect field, and what counts
as equal for them in the round trip?

**Options:** The rule's own source text, which is what the loaded value already holds; a re-printed form
normalised from the compiled columns, which would also normalise spacing and brackets.

**Chosen:** The text. `WrittenRule.Text` is the rule with its file's JSON escapes resolved - what the parser
reads - and `RuleColumns` is a file position, so the text is the value and the columns are not. The round trip
compares a rule field by its text and the content hash covers the text, so where a file happened to put a rule
changes neither.

**To change it later:** A normalised rule form would change the content hash of any pack carrying a rule, so
it is a fingerprint-breaking change once saves and sessions record fingerprints. Doing it in this goal is a
writer change and new goldens.

## A5 (planning, 2026-12-12): Everything a def type declares is in the hash

**Question:** What does "the resolved content that affects the sim" leave out?

**Options:** Leave out fields no system reads today (a label, a note), which would need a way for a def type to
mark them and would make the fingerprint depend on which systems exist; include every field of every def of
every registered def type.

**Chosen:** Include everything, which is goal.md's own default ("the default to include when unsure"). A
def type cannot know which systems read it, and a mod's new system may read a field the engine ignores, so
anything excluded would be a field a mod could change without changing the fingerprint - exactly the
divergence this goal exists to catch. Positions (pack, file, line) are not content and stay out, as do the
rule columns of A4.

**To change it later:** Any exclusion changes the content hash, so it is fingerprint-breaking once saves,
replays and sessions record the value. Until then it is the hash input and its tests.
