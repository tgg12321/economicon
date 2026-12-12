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

## A6 (T1, 2026-12-12): A def is written under the pack whose file declared it

**Question:** When a mod replaces a def of the base game, which pack folder is the replacement written under -
the mod's, or the one the def's own ID names?

**Options:** Group by the def's own ID (`sample:thing-swap` goes under `sample/`), which reads as "the base
game's def, as it ended up"; or group by the pack of the file that declared it (`Where.Pack`, so the
replacement goes under `sample.mod/`), which reads as "what each pack contributed".

**Chosen:** the pack of the file that declared it. This is not a matter of taste: `DefSlots.Of` groups slots by
that same pack ("the pack a def belongs to is the pack of the file it was declared in"), so a written set of
folders only reloads to the dense IDs it came from if it is grouped the same way. Writing a replacement under
the pack its ID names would move it to an earlier pack, shifting every slot after it and changing the
fingerprint of content that had not changed. This refines A2, which said "one folder per pack of the load"
without saying which pack a replaced def counts as.

**To change it later:** the grouping is four lines of the writer, but any other grouping changes the slot order
a written pack reloads to, so it would have to come with a reason the round trip still holds.

## A7 (T1, 2026-12-12): A version range is written as the text the pack declared

**Question:** Should a pack's version ranges be normalised when written, or kept as the pack wrote them?

**Options:** Normalise to one spelling per range, which needs a canonical form for NuGet bracket notation that
`PackVersionRange` does not have today (`ToString()` returns the text it parsed); or keep the declared text.

**Chosen:** keep the declared text, and say so in the format doc. The writer's job is the form of the content,
and inventing a shortest spelling for a range is a second, separate decision with its own edge cases. The cost
is recorded as a follow-up: `[1.0.0]` and `[1.0.0,1.0.0]` mean one range and would get different fingerprints.
No pack in the repo writes either spelling, so nothing reaches it today.

**To change it later:** a normalising `ToString` on `PackVersionRange` plus new manifest goldens; it changes
the fingerprint of any pack that depends on a version range, so it is fingerprint-breaking once saves record
the value.

## A8 (T2, 2026-12-12): The writer is a verb of its own, `econ content write --out <folder>`

**Question:** A3 left the writer's `econ` verb to T2: what is it called, what does it report, and what are its
exit codes?

**Options:** A flag on `validate` (`econ content validate --write <folder>`), which makes writing a side
effect of a check and leaves the report's shape dependent on a flag; or a verb of its own beside `def`, `ids`
and `rules`, which costs one `ContentVerb` arm and an option the other verbs refuse. Every other thing the
command can do is a verb, and writing is a thing it does rather than a way of checking, so a verb it is.

**Chosen:** `econ content write --out <folder> <pack>...`, with the same `--game`, `--player-order`, `--limit`
and `--skip` options as the rest. It writes one folder per pack of the load and reports, under `written`:
`folder` (where it wrote) and `packs`, each `{ id, defs }` in load order, `defs` being how many defs that
pack's folder holds after every patch, replace and remove. The whole list is reported, not a page of it: a
write that said nothing about a pack it wrote would leave the caller unable to tell what is on disk. The text
form is `<n> packs written to <folder>` and one `  <id> <n> defs` line per pack. Exit codes are the ones the
command already documents: 0 wrote with no faults, 1 content faults and nothing written, 2 `--out` missing or
given to another verb, 3 the folder could not be written or no def types reached the run. `--out` on any other
verb is a usage error rather than an ignored option, because asking a check to write is a mistake in what was
asked for.

**To change it later:** the verb name and the `written` fields are public CLI surface once a script reads
them; changing either breaks callers, so it would want a deprecation rather than a rename.

## A9 (T3, 2026-12-12): What a round trip is judged by lives as a test helper, not as engine API

**Question:** The round trip needs one rule for whether two loads hold the same content, def by def and field
by field, with the first difference named. Does that rule belong in `Economicon.Content` as public API, in
`Economicon.Testing`, or in the test projects?

**Options:** Public API in `Economicon.Content` would make comparing two loads something a game or a tool
could do, but nothing in the repo asks for it and T4 adds the real comparison surface - the fingerprint, which
is compared part by part through the CLI - so a second comparison next to it would be the speculative one the
code-quality rule bans. `Economicon.Testing` would need a reference to `Economicon.Content`, which it does not
have and which every test project that uses the testing helpers would then carry. A test helper in
`tests/Economicon.Content.Tests/RoundTrip.cs`, linked into `tests/Economicon.Cli.Tests` with
`<Compile Include=... Link=...>` the way `WhileTheCultureIs.cs` already is, costs one file and keeps the rule
in one place.

**Chosen:** the test helper, `internal static class RoundTrip`, linked into the CLI tests. Linking rather than
referencing is what keeps it internal: the source is compiled into both test assemblies, so neither test
project has to see the other's internals. Criterion 4's "diagnosable from CI output alone" is met by the
message being the NUnit failure text, which is what CI prints.

**To change it later:** moving the rule into `Economicon.Content` would be an added public method plus its
`PublicAPI.Unshipped.txt` line; the comparison itself is written against public content API only, so nothing
in it would change.
