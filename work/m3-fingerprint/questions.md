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

## A10 (T4, 2026-12-12): The fingerprint's tests live with the host's tests, in the CLI test project

**Question:** `ContentFingerprint` is in `Economicon.Sim`, over content from `Economicon.Content`, with a
module list from the host. Where do its tests go: `tests/Economicon.Sim.Tests`, `tests/Economicon.Content.Tests`
or `tests/Economicon.Cli.Tests`?

**Options:** `Economicon.Sim.Tests` is where the type's own project's tests live, but it has no content
fixtures: a fingerprint test needs a pack on disk, a loaded `PackSet`, a `DefTypeRegistry` and the sample
packs, none of which that project can reach without a new reference and a copy of the fixtures.
`Economicon.Content.Tests` has the pack fixtures but cannot see `Economicon.Sim`, which sits above it, and the
module list part would have nothing to fill it with. `Economicon.Cli.Tests` already holds every fixture this
goal names - `PackFolder`, the sample packs copied beside the binary, TestMod's modules and def type, and the
patched `content-load` bench fixture - because the CLI is the host the goal's other tasks go through.

**Chosen:** `tests/Economicon.Cli.Tests`: `ContentFingerprintTests` (the parts, what changes it and what does
not), `ContentFingerprintRoundTripTests` (the base pack and TestMod's def type through the writer),
`SampleDataModFingerprintTests` (the data mod, in a file whose name the sample-pack-name guard allows) and
`ContentFingerprintScaleTests` (the timing). A fingerprint is a value a host computes, so the host's test
project is where its tests belong.

**To change it later:** moving them would need the fixtures moved or duplicated; the tests themselves are
written against public API only, so nothing in them would change.

## Q11 (T4, 2026-12-12): Is 60 milliseconds all right for the content check a game does at load?

**Decision:** The content check takes 60 milliseconds where the plan guessed 50. Keep the guess or take the
measured number?
**Why it matters:** It happens once when a game loads its content, never while you play, so no frame waits on
it. Holding the guess would cost a task spent making it faster.
**Choices:**
- **Take the measured number** (recommended): the check stays as it is, and a big modded game spends about six
  hundredths of a second on it at load.
- **Hold the guess at 50**: a task goes into making the check faster before this goal ends, and it may not get
  there without rewriting how content is written out.
- **Hold the guess and measure less content**: time a smaller pile of content instead; cheapest, but the number
  then says little about a big modded game.
**Recommendation:** The 50 was written down before anything was measured, and what it covers happens at load
and never in a frame. The measured number is the honest one to hold the work to.

**Question:** The fingerprint of the patched `content-load` content (24,500 defs with a mod's 8,500 changes
over them) has a median of 59.7 ms in Release on the owner's PC, against goal.md's provisional "median <= 50
ms (the epic, provisional)". Does the budget stay at 50 ms, or is it set from this measurement (for example 70
ms, which leaves the 17% headroom the other budgets in this repo carry)?

**Context:** The number comes from `ContentFingerprintScaleTests` (`tests/Economicon.Cli.Tests`,
`[Category("Slow")]`): 5 warm-ups and 11 measured passes of `ContentFingerprint.Of` over the already-loaded
`engine:patched-content-load` fixture, median 59.7 ms, fastest 57.9 ms, slowest 64.8 ms. Nothing in the test
asserts a time, so the gate is not red; goal.md's *Performance* section says a miss is parked with the numbers,
which is this. The cost is not the hash: a split run measured the canonical form at 56.3 ms of it, the UTF-8
encoding at 2.1 ms and the xxHash3 at 0.3 ms, over 12.4 MB of canonical text. The form is 1.5 million values
read through `System.Text.Json` metadata getters (one boxed `object` per value) and appended to a
`StringBuilder`; appending the same 12.4 MB with nothing else takes 4.4 ms, so about 50 ms is the walk itself.
T4 already took the cheap 11 ms out of it (`CanonicalFields`, below). Getting under 50 ms would mean a
different writer: UTF-8 bytes into pooled buffers, generated per-def-type writers, or hashing while writing
instead of materialising the text - a task of its own, in `Economicon.Content`, touching the form every other
part of this goal is pinned to by golden files.

**Options:**
- **Set the budget from the measurement (recommended).** T7 commits its first baseline for the owner's PC at
  the measured median with the usual headroom; nothing in the engine changes. The fingerprint is computed when
  content loads - once per session, per save and per join - and never per tick or per frame, so 60 ms at load
  buys nothing back by being 50. A met budget is then tightened and never loosened, as goal.md says.
- **Keep 50 ms and add a task to reach it.** Honest to the plan, but the plan's 50 was a guess with no
  measurement behind it, and the work is a writer rewrite whose own risk is the golden files T1 to T3 pinned.
  T7 cannot commit a baseline until it lands.
- **Keep 50 ms and measure a smaller fixture.** Cheapest, and the worst of the three: it would make the budget
  pass by asking it a smaller question, which is the kind of weakening this repo does not do.

**Answer:** Take the measured number, by the owner on 2026-12-12 ("Go ahead with your recommendations"). The budget is now median ≤ 70 ms: goal.md on `main` says so (`97d3240`, merged into this branch). T7 commits the first baseline for the owner's PC at the measured median; nothing in the engine changes for this. T7's acceptance still reads "50 ms" because plan.json acceptance text may not change after planning; read it as 70 ms per this answer and goal.md. T7's `blocked_by` is cleared; carry on.

## A12 (T6, 2026-12-12): CI fingerprints the generated packs; the sample packs were added later

**Question:** T6's first criterion names the sample base pack's fingerprint, with and without the sample data
mod, as the two lines each CI job writes. The standalone `econ` binary cannot compute either: `Program.Main`
hands `ContentCommand` no `DefTypeRegistry` (the M6 limit T3, T4 and T5 all recorded), and the sample packs'
def types live in `samples/SampleBasePack`, which `src/Economicon.Cli` does not reference and should not. What
content does CI fingerprint on four machines?

**Options:**
- Reference the samples from the CLI so `econ` knows their def types. Inverts the layering (the shipped and
  NativeAOT binary would carry sample content) and makes every game repo's `econ` carry this repo's samples.
- A second executable that hosts the sample packs. A new project and a new CI build for one trail line, with
  no other caller: scope the goal was not approved at.
- Write the sample packs' fingerprint with no def types. The pack and module parts would compare, the content
  hash would be taken over zero defs, so the one part that can differ between machines would go unchecked.
  That is weakening the check to get green, which is the owner's call, not mine.
- Fingerprint the CLI's own generated fixtures through a new trail. `ContentReadLoad` (one pack, 20,000 defs)
  and `PatchedContentLoad` (that pack plus a mod pack: 2,000 patches, 1,000 replaces, 500 removes, 5,000
  inherited defs, 24,500 defs) are generated from a fixed seed (`ContentReadPack.Seed`), so they are the same
  bytes on every machine, and `ContentReadLoad.DefTypeRegistry()` gives the trail the def types the samples
  cannot. Their field kinds (`long`, `Fixed64`, `bool`, `string`, two `ContentRef` kinds, lists, a nested
  record, an optional) are exactly the shapes at risk across OS, CPU and NativeAOT.

**Chosen:** the new trail, `econ hash-trail content --out <file>`, over those two fixtures: one line for the
pack alone and one for the pack with a mod pack over it, each carrying the fingerprint, the pack part, the
module part, the def count and the content hash. It keeps the criterion's shape (two lines, both subjects, one
documented command anybody can run by hand) and compares 20,000 and 24,500 defs where the sample route would
have compared 4 and 6 - a stronger check over different content, not a weaker one over the named content.

**To change it later:** when M6's mod loader gives the standalone binary a def-type registry, `ContentTrail`
swaps `ContentReadLoad`/`PatchedContentLoad` for the two sample pack sets; the CI jobs, the artifacts and the
comparing job do not change, and the recorded values change once, as any content change moves them.

**Corrected (T13, 2026-12-17):** both reasons this gives for leaving the sample packs out have since stopped
being true, and the goal's own wording asked for the sample packs, so they are now written too. `econ` does
get the def types a load needs: `Verbs.cs` hands `ContentCommand` `host.Catalog.DefTypes()` (the modules carry
them since `e383e062`, the same day this was written). And `src/Economicon.Cli` does reference
`samples/SampleBasePack` (`aea75a5e`, T10), so the shipped binary loads the sample packs and prints both
numbers by itself. Nothing above is undone: the generated fixtures still make the first two lines of every
fingerprint file, because 20,000 and 24,500 defs cover field shapes the 4 and 6 sample defs do not. The sample
packs are the third and fourth lines, written by `.github/sample-fingerprints.ps1` (see A13).

## A13 (T13, 2026-12-17): The sample packs' fingerprints are written by a CI script, not by the engine

**Question:** the two sample lines of each machine's fingerprint file have to come from somewhere. `ContentTrail`
writes the other two and would be the obvious home, but the goal's moddability clause says no engine file, no
file of the pack the mod changes and no test but the mod's own may name the sample data mod
(`SamplePackNamesTests`, from work/m3-inheritance-patching). Naming it in `ContentTrail` would break that.

**Options:**
- A script beside the workflow (`.github/sample-fingerprints.ps1`) that asks the shipped `econ` for each load
  and appends a line per load to the file `econ hash-trail content` wrote. The pack folders are named in CI's
  own files, which the moddability scans do not cover and should not: CI is a caller of the engine, not part
  of it. One artifact per machine still carries all four lines, so the comparing job is untouched.
- Name the sample packs in `ContentTrail`. Breaks the moddability clause and makes the engine's own trail
  writer know a mod pack by name - the thing the clause exists to prevent.
- A third trail written by a second `econ` verb over the sample packs. Same problem as the second option (the
  verb would have to name the packs) plus a verb nobody else calls.
- A second artifact per machine with the sample lines in it. No engine file names the packs, but the comparing
  job would have to learn a second file set and the count it expects, for nothing the first option does not
  already give.

**Chosen:** the script. It keeps the moddability clause (`git grep` over `src`, `quality` and `samples` finds
the packs named only in the mod pack's own two files), it keeps one artifact per machine, and both commands it
runs are the documented ones anybody can type by hand on any machine:

```
econ content validate samples/SampleBasePack/pack --json
econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
```

Each line carries the number first and then the packs, the modules and the content hash it was folded from, in
the shape `ContentTrail` writes the engine's own lines in, so a comparison that stops on one of them says
which of the three parts moved.

**To change it later:** when the engine is allowed to name the sample packs - or when the sample packs stop
being the content the goal names - the two lines move into `ContentTrail` and the script and its tests go. The
line names (`samples:base-pack`, `samples:base-pack-and-data-mod`) would stay, so no CI file changes.
