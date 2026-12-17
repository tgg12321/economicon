# Questions for the owner

Q1 is waiting on the owner: it is about a process file and about a time limit, the two kinds the orchestrating
session may not answer for him (goal.md, *Agents decide / owner decides*). It blocks no task. Every choice this goal faces is his to review afterwards, not to answer now:
goal.md's *Agents decide* covers the command, the trail's form, the inputs, the section names and the
fingerprint, the workflow layout, the nightly job's runner, schedule and pre-merge trigger, and the deliberate
lines and slowdown on the throwaway branches.

The technical assumptions agents make and carry on with appear below as `A` entries as they are made. T1's
decision record settles the first of them; the rest arrive with T4 and T8.

## A1 (T1, 2026-12-09): The list of exact results is written by a new command of its own

**Question:** Should the trail be written by a new `econ` verb, or by a mode of `econ bench` that writes what
each benchmark scenario `Produced`?

**Options:**
- *A new verb.* One output, no measured time in it, its own options, and it costs only what the trail costs.
- *An `econ bench` mode.* `BenchReport` and `ScenarioMeasurement` are built of measured times (a median, a
  99th percentile, a maximum), so a trail taken out of a bench run could only be a filtered part of that
  output - and comparing less than every byte is the owner's decision. `BenchmarkScenario.Produced` is one
  `Func<string>?` per scenario with no sections, no lines and no outcome field, so pinpointing cannot be met
  through it without redefining what it means for the three scenarios already using it. A pass also costs its
  scenarios' whole tick counts (`diag-load` alone is 10,100) before producing anything.
  OpenTTD's desync dump is the outside evidence: it is a debug level of the normal game binary, and its own
  docs record that the two logs "will differ in stuff like dates" because the stream's main job is something
  else. TestFloat's dedicated generator is the design that compares cleanly.

**Chosen:** a new verb, `econ hash-trail <trail> --out <file> [--json]`. `--out` is required and the program
writes the bytes itself, never to standard output, because a shell redirect can change line endings and
encoding. Exit codes are `ExitCode`'s: 0 written, 2 a usage error, 3 an engine error such as an unwritable
path.

**To change it later:** the verb is one `case` in `Program.Run` and one command file. Moving the trail into
`econ bench` later would mean redefining `Produced` and stripping times from the report - the work this choice
avoids. Nothing outside `Economicon.Cli` depends on which verb it is; the workflow names it in one place.

## A2 (T1, 2026-12-09): The list is plain text: some exact results, plus one summary number per step

**Question:** Per-result text lines, a fold per operation, or a fold plus a bounded sample of raw results -
and text or binary?

**Options:** measured in `tmp/t1/Sizing/` over the real operations.
- *A line per result* is 71.31 bytes a line, so 1,000,000 inputs a row over 44 rows is 2,992 MB, 2,900 times
  the 1 MB bound; the most that fits 1 MB is 334 inputs a row, a worse input set than the repo already has.
- *A fold per operation* is 2,390 bytes and keeps the whole input set, but locates nothing. OpenTTD's docs:
  detection by checksum "does not give any indication on when the Desync happened".
- *A fold plus a bounded sample* is 411,930 bytes (0.393 MB) written in 2.35 s at 250,000 inputs and 128
  sample lines a row, and both properties hold at once.
- *Binary* was rejected on OpenTTD's evidence that binary forms "always differ" between machines and have to
  be exported to text before they can be compared at all.

**Chosen:** UTF-8 text, a fold line per operation plus the first 128 results of that operation's input set,
every line carrying its section and its operation so the first differing line reads on its own:
`<section> <operation> <arguments in hex> <outcome> <value>`, and `... fold <count> <fold>`. The outcome is a
word (`ok`, `overflow`, `divide-by-zero`, `refused`) in a field of its own, as TestFloat's flags are, and a
failed outcome writes `-` for its value so a result can never pass for a failure. 128 sample lines rather than
256 leaves about 0.6 MB of the bound for the section `m1-acceptance` adds.

**To change it later:** the line format is one writer method and the sample count one constant. Changing
either changes every byte of the trail, so the four CI artifacts must be regenerated together - which happens
anyway, since all four come from the same commit. No golden file records these bytes, so nothing outside the
trail has to be re-recorded.

## A3 (T1, 2026-12-09): The same inputs the existing checks use, a quarter as many, and fewer for the quick check

**Question:** How are the trail's inputs generated, how many per operation, and how is a fast-tier set reduced
from the full one?

**Options:** a recipe of its own, or `Fixed64FingerprintTests`' existing one (SplitMix64 over a counter, four
words an input, a 16-value edge table picked for one input in four). Reusing it means the trail and the
existing fingerprint rows are taken over the same spread, and that the recipe already has tests proving the
spread is real. 250,000 inputs a row against 1,000,000: measured folding time for all 44 rows is 1.02 s at
100,000, 2.32 s at 250,000 and 9.27 s at 1,000,000, against a 60 s budget on each CI runner.

**Chosen:** the existing recipe, at 250,000 inputs a row, and the reduced set is a **prefix** of it - valid
because every input is a pure function of its counter, so a prefix needs no replay. Measured: every outcome
kind the whole set reaches is already reached inside the first 64 inputs of every row (at 32 only `divide`'s
divide by zero is missing; at 16 also `pow`'s divide by zero and overflow), so a fast-tier set of 1,024 has 16
times the margin it needs. `Fixed64FingerprintTests` and `RandomFingerprintTests` are not touched and keep
folding a million.

**To change it later:** the count is one constant and changing it changes every fold line, so the four CI
artifacts regenerate together - no golden file holds them. Raising it costs writing time linearly (about
9.3 s a million rows on the owner's PC) and no bytes at all, since the sample count and not the input count
sets the file's size.

## A4 (T1, 2026-12-09): Each part of the list is named the way engine content is, with one number per part

**Question:** What are the sections called, and which 64-bit fingerprint does `--json` report per section?

**Options:** for the fingerprint, FNV-1a over 64-bit words (already in both fingerprint test files, same
offset basis and prime) against xxHash3 (faster, and arriving in `m1-table-stores-hashing`). Over the
section's results, or over its bytes as written.

**Chosen:** names of the form `pack:name`, validated by `NamespacedId.ReasonItIsNotAnId` as a
`BenchmarkScenario`'s name already is - `engine:fixed64`, `engine:dmath`, `engine:rng-draws`,
`engine:id-keys`, `engine:entity-ids`, with a mod's in its own pack. The fingerprint is FNV-1a 64 taken over
the section's UTF-8 bytes as written, because that is what the comparing job compares: a formatting change
moves it exactly as a changed result does, so the summary's number and CI's verdict can never disagree.
xxHash3 is not used: this goal may not wait on another lane, and a fold over at most 1 MB once a CI job costs
nothing. No new package.

**To change it later:** the fingerprint is one method and appears only in the `--json` summary, which no other
file records, so swapping it for xxHash3 once that lane is on `main` changes one number in one output and no
trail byte. A section rename changes every line of that section.

## A5 (T1, 2026-12-09): One word chooses what gets listed, so the next goal adds its part without more wiring

**Question:** What is the one input that chooses what the command produces, and what exactly does
`m1-acceptance` change to compare the `core-load` hash trail instead?

**Options:** a comma-separated list of section names on the command line (the workflow then names every
section, and `m1-acceptance` edits the workflow), or one trail name whose sections are declared in code (the
workflow names one word, and `m1-acceptance` edits only code).

**Chosen:** one trail name, positional and first, the shape `econ bench <suite>` already has:
`econ hash-trail engine --out <file> --json`. The engine's sections are declared in one array beside the verb,
as `EngineSuite.Scenarios()` declares the bench suite's. The comparing job holds no list of sections and no
list of files - it compares whatever the four producing jobs uploaded. So `m1-acceptance` adds **one section
declaration** named `engine:core-load` to that array and changes nothing else: not the workflow's command
line, since `engine` is already the trail it names, and not one line of the comparing job. No `--sections`
option is built, because the fast tests reach the reduced input set through the writer type directly and an
option with no caller is a feature this repo does not add.

**To change it later:** adding `--sections` is a line in the option loop and a line in the usage text. Nothing
would have to be undone.

## A6 (T2, 2026-12-09): The one summary number per step covers the text that was written, not the raw bits

**Question:** A row's fold line covers the inputs the trail does not write out. Is that fold taken over the
raw bits of each result, as `Fixed64FingerprintTests` folds, or over the text the row would have written?

**Options:**
- *Over the raw bits.* Folds nothing but the value, and skips rendering a result that is not sampled, so a row
  costs less. It can disagree with what is written: two results that render alike would fold apart, and a
  change to how a value is written would move no fold.
- *Over the written text.* The same property the section fingerprint has for the same reason (A4): the number
  covers exactly the bytes a machine would have written, so what the fold says and what the comparison sees
  can never disagree. It costs a rendered string per input, which is what the measured 0.65 s of the whole
  `Fixed64` section already includes - 90 times inside the 60 s budget.

**Chosen:** over the written text, outcome and value folded as two words so a result can never fold like a
failure. The whole trail is expected to cost about four times the measured 0.65 s once T3 and T5 add their
sections, which leaves the budget untouched.

**To change it later:** one method (`TrailRow.WriteTo`). Changing it moves every fold line, so the four CI
artifacts regenerate together - which happens anyway, since all four come from the same commit. No golden file
holds them.

## A7 (T2, 2026-12-09): The list's lines are written by part of the engine a mod can use, not by the tool

**Question:** Where does the writer live - inside `econ` (`Economicon.Cli`), where the verb and the rows are,
or in `Economicon.Core` as a public declaration?

**Options:**
- *In `Economicon.Cli`.* Smallest surface, nothing added to the engine's declared public API. But `TestMod`
  builds against `Economicon.Core`'s public API alone, so a mod could not declare a section at all, and
  goal.md's *Done when* ("A mod can use it") asks for the same declaration the engine's sections use.
- *In `Economicon.Core`.* Two public types, `HashTrailSection` (a name of the form `pack:name`) and
  `HashTrail` (the bytes), mirroring `BenchmarkScenario` and how `econ bench` takes a mod's scenario.

**Chosen:** `Economicon.Core`, declared in `PublicAPI.Unshipped.txt` now rather than in T7, so the public
contract a mod depends on does not change under it halfway through the goal. The rows, the input recipe and
the verb stay in `Economicon.Cli`: they are the engine's own content, not the mechanism. `HashTrail`'s
constructor is internal, so only the engine starts a trail; a section receives one and writes lines through
it, and the section name and the line feed are the trail's to write, never the section's.

**To change it later:** moving the types into `Economicon.Cli` would remove two declared public members - a
change only the owner makes once they are shipped - and would leave a mod unable to declare a section.

## A8 (T3, 2026-12-09): The culture check uses a made-up culture, because a named one proves nothing here

**Question:** goal.md asks for tests showing the trail is the same bytes under the invariant, `en-US`,
`de-DE` and `tr-TR` cultures. The engine builds with `InvariantGlobalization` on
(`quality/Economicon.props`), where every named culture formats exactly as the invariant one does
(`work/m1-rng-ids/questions.md`, A6). What can those three cases catch?

**Options:**
- *The three names alone.* Measured in this session: with the `text` row rewritten to format through
  `CultureInfo.CurrentCulture`, which is the bug these cases exist to catch, all three stayed green.
- *Switching `InvariantGlobalization` off for the test project.* It would make the test host behave unlike
  every shipping build and needs ICU data on three CI runners - rejected for `NamespacedId` in A6 for the same
  reasons.
- *The three names plus a culture whose numbers really differ.* A culture object made in the test with its
  decimal separator set to a comma and its signs to characters no formatter would otherwise write. It needs no
  ICU data, so it behaves the same on all three runners, and it fails the moment any value is formatted
  through the current culture: with the same `text` row rewrite, this case went red while the three named ones
  passed.

**Chosen:** the three named cultures goal.md asks for, as cases of their own, plus the made-up culture as the
case with teeth (`WhileTheCultureIs.WhereNumbersReadDifferently`). All four moved to the slow tier in T4,
where `check.ps1 -Full` and every CI job still run them on all three OSes: each folds the reduced input set
under its own culture, which is the fast tier's whole 1 s budget on a loaded runner.

**To change it later:** if the engine ever ships with globalization on, the three named cases become real on
their own and the made-up one can go. Nothing else depends on it.

## A9 (T4, 2026-12-09): Each system writes its list in the check it already runs, not in a job of its own

**Question:** Do the four producing steps sit in the existing `check` matrix and `native-aot` jobs, or in four
jobs of their own? And how do the bytes get from the producing job to the comparing job unchanged?

**Options:**
- *Jobs of their own.* Four more checkouts, four more SDK installs and four more Release builds, one of them
  on the macOS queue GitHub's own annotation calls out ("jobs targeting macOS arm64 runners may experience
  longer queue times"). It buys a trail even when the gate is red, which is a run that is red anyway.
- *In the existing jobs.* The checkout, the SDK and the Release build are already there; the trail is two
  steps after them. The gate judges the branch first, then the trail comes from the branch's own code, which
  is what goal.md's *Decisions already made* asks for. A red gate means no trail, and the comparing job then
  reports the file that never arrived rather than comparing three.
- *Carrying the bytes.* `actions/upload-artifact` zips what it uploads ("Whether to zip the artifact files
  before upload", default true) and `actions/download-artifact` extracts it again ("If true, the downloaded
  artifact will not be automatically extracted/decompressed", `skip-decompress`, default false). Neither
  README promises a byte-for-byte round trip in words, so the job prints the file's SHA-256 before the upload
  and the comparing job prints it again after the download: the log itself shows whether a byte moved.
  `download-artifact` v8 also fails the step on a hash mismatch by default (`digest-mismatch`, default
  `error`).

**Chosen:** the existing jobs, with `actions/upload-artifact@v7` and `actions/download-artifact@v8` - the
current major lines, confirmed to exist as tags in this session. v7 and v8 run on Node 24, so no new Node 20
action is added to the two the repo already carries (an M0 follow-up, out of this goal's scope). The upload
sets `if-no-files-found: error`, because the default only warns and a warning would let the comparing job see
three files and nobody ask why. Artifact and file names are `trail-windows-x64`, `trail-linux-x64`,
`trail-macos-arm64` and `trail-linux-x64-aot`, each the platform and the build it came from.

**To change it later:** the producing steps are three steps in one job and two in another; moving them into
jobs of their own would need a checkout, an SDK install and a build each, and nothing else would change -
the comparing job takes whatever arrived.

## A10 (T4, 2026-12-09): The comparison is a small program of its own, so its own failures can be tested

**Question:** Should the comparing job's verdict be written inline in the workflow, or in a file the repo's
tests can run?

**Options:**
- *Inline in the workflow.* Nothing new in the repo, but the only way to see it go red is to push a branch
  that makes it go red. goal.md asks for two checks showing it red when a file is missing and when a file is
  empty, and inline those could only ever be CI anecdotes.
- *A script under `.github/`, run by the job and by the test suite.* `.github/` is open to agents
  (`quality/protected-paths.txt`), `pwsh` is on all three runners and is the language the repo's own gate is
  written in, and `tests/Economicon.Quality.Tests` already runs programs as processes.

**Chosen:** `.github/compare-trails.ps1`, taking the download folder, how many files must arrive and the
reference file's name, and `CompareTrailsTests` runs it seven ways: four files agreeing, one that never
arrived, one that arrived empty, one whose result moved, one whose lines end with a carriage return, one that
stops early, and the reference missing. `CiWorkflowTests` fails the build if any workflow ever lets a step or
a job fail without failing the run. The job itself is `needs: [check, native-aot]` with `if: ${{ !cancelled() }}`,
so a producing job that failed leaves the comparison red naming the missing file instead of skipped.

**To change it later:** the script is 100 lines and the job calls it in one line. Folding it back into the
workflow would lose the seven tests and nothing else.

## Q1 (T4, 2026-12-09): Should the quick check's one-second rule apply while the whole check runs?

**Decision:** Should the quick check stop failing a test for taking too long when it runs inside the whole check?

**Why it matters:** The whole check runs the quick check inside itself three times over, on a machine already
running everything else. Any test can look slow there, so a push goes red for no fault of its own.

**Choices:**
- **Let the inner quick check skip the time rule** (recommended): one setting the whole check passes down.
  Timing is still judged where it is reliable, and a push stops going red at random.
- **Give the inner quick check a looser limit**: say five seconds instead of one. Still catches a test that is
  really slow, but hides a test that has quietly become four times slower.
- **Leave it as it is**: every red push has to be re-run by hand, and the next test that drifts near the limit
  makes it worse.

**Recommendation:** The rule exists to keep the quick check quick for the person running it, and that is not
what the inner run is. It is measuring itself under a load it created.

**Question:** `PublicApiGateTests` runs `scripts/check.ps1` (fast tier) six times inside the full gate, in a
copy of the repo. The inner run enforces `$FastTestLimitSeconds = 1.0` (`scripts/check.ps1`, line 23) while
the outer full suite saturates the runner, so an arbitrary fast test exceeds it. Should the inner run have the
time limit off?

**Context:** Three consecutive runs on this branch went red this way, each on a different test, and `main`
failed the same way at run 48250357654:
- Ubuntu, run 48261998616: `Trail_UnderACulture_IsTheSameBytesAsUnderTheInvariantOne("en-US")` at 1.1 s; it
  takes 48 ms on the owner's PC.
- Windows, the same run: `ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile` at 1.7 s - a test this goal never
  touched.
The failing test differs per platform and per run, which is the signature of contention and not of a slow
test. `scripts/` is the owner's, so neither the limit nor the way the gate is called can be changed here.

**Options:**
- *A switch on `check.ps1` that turns the fast-test limit off, which `RepoCopy.CheckAsync` passes.* The limit
  then applies where it means something - a developer or the Stop hook running the fast tier - and not to a
  gate measuring itself. Smallest change, and nothing else loses a check.
- *Raise `$FastTestLimitSeconds`.* It would hide a test that genuinely became several times slower, which is
  what the limit is for. Loosening a budget is the owner's in any case.
- *Leave it.* Every red push needs a re-run by hand, and each fast test added brings the next one closer.

**Answer:** Settled, recorded by the orchestrator with the owner's OK on 2026-12-14: the first option. A gate run inside the full gate no longer judges the fast-test time limit (b7c18ec), and CI child-process timeouts scale on CI runners (9254db7, merged in eeffc3a).

## A11 (T5, 2026-12-09): The span the random draws take is the pair itself, so both ends are on the line

**Question:** Where does the span the `NextLong` rows draw from come from - a shaped span of its own, as
`RandomFingerprintTests` builds one, or the pair the input already gives?

**Options:**
- *A shaped span, as `RandomFingerprintTests.ShapedSpan` builds one.* It reaches the cases Lemire's bounded
  draw treats differently on purpose (a span of one value, the whole span a long holds, a width whose refusal
  threshold sends the draw back for another word, a power of two), and it never refuses. Two costs: the span
  takes words of its own, which the line does not carry, so a reader of a differing line cannot reproduce it
  without running the generator; and the row then never reaches the one failure the draw's contract has, which
  goal.md asks the trail to write as an outcome.
- *The pair itself, read as a low and a high end.* Both ends are on the line, so the line is self-contained -
  the property T1's record chose the full line form for ("the inputs belong on the line"). About half the
  pairs name a span whose maximum is not above its minimum, which the row writes as `refused`. The widths the
  other half reach come from the same shape table, which spreads over every magnitude and includes both ends
  of a long, so the whole-range and near-2^63 widths are in the set.

**Chosen:** the pair itself. Measured over the written trail: 640 results and 128 refusals in the sample lines
of the six draw rows, so both outcomes are in every row's sample. `RandomFingerprintTests` keeps its shaped
span and its two coverage tests over a million keys unchanged, so nothing is lost: that test is what proves
the span space is covered, and this trail is what proves two machines agree.

**To change it later:** one method in `RandomRows`, plus a second word stream in `TrailInputs` if the span
should stop reusing the pair. Every fold line of the section moves, and so does the trail's bytes, which is a
new file for CI to compare and nothing else.

## A12 (T5, 2026-12-09): The allocator's two actions are folded apart, as the number rows are

**Question:** Does the allocator's section fold one word over the whole script, as `RandomFingerprintTests`
does, or one per action?

**Options:**
- *One fold over the whole script.* What the existing fingerprint test does, and one line.
- *One fold per action, with its own count.* Two lines. A step that changed from an allocation to a removal
  moves both counts, and an ID that moved moves one fold, so the first differing line says which of the two
  went wrong. It also keeps the row convention every other section follows: an operation's name, then its own
  fold line over its own results.

**Chosen:** one per action. The written trail has `allocate fold 125033` and `remove fold 124967`, which sum
to the script's 250,000 steps - so the counts are themselves evidence that two machines walked the same path,
before either fold is read.

**To change it later:** two lines in `AllocatorScript` become one. The section's bytes move.

## A13 (T5, 2026-12-09): The second way to ask for an entity's draws gets no row of its own

**Question:** T1 left a follow-up open: should the `EntityId` overload of `RandomSource.ForEntity` get three
rows beside the `long` one?

**Options:**
- *No rows.* goal.md's *Done when* names "every `RandomSource` draw kind from `ForEntity` and `ForChunk`
  streams", which the six rows cover. The overload is one line that hands its ID's bits to the `long` one, so
  its rows would be derivable from rows already in the trail.
- *Three more rows.* About 27 KB of the 1 MB bound, which is the bound `m1-acceptance` has to fit its own
  section inside: the trail is 0.392 MB now, and this would leave that lane 27 KB less.

**Chosen:** no rows. T1's follow-up said "worth doing in T5 if it is free", and it is not free: it spends a
bound another lane needs on results that are a cast away from results already written. The cast it would
cover is better held by a test in `Economicon.Core`, which stays a follow-up.

**To change it later:** three lines in `RandomRows`, and the trail's bytes move.

## A14 (T6, 2026-12-09): The deliberate difference rides on a branch taken from the main line, not from this one

**Question:** Where do the two deliberate lines live, and what does the throwaway branch they ride on branch
from, so that the gate every system runs stays green on it?

**Options:**
- *A branch taken from the goal branch, the lines declared beside the engine's own sections.* The smallest
  diff, and it fails twice over. The gate the three system jobs run is the main line's, and it reads any
  change to a goal's statement file on a branch not named for that goal as an owner's file changed: a branch
  taken from here carries this goal's own folder, so the gate is red before a single line of the trail is
  written. And a difference declared beside the engine's sections is a sixth section, which the test that
  pins the list of sections catches.
- *A branch taken from the main line carrying this goal's code, the lines declared where the tool writes the
  trail.* Two commits: the goal's code (the engine, the tool, the tests and the check wiring, without the
  goal's folder), then the difference itself, which is one new file and one changed line. The gate reads no
  owner's file as changed, and the engine's own list of parts is untouched, so every test that pins it,
  counts its lines or compares two runs' bytes stays green - which is what the goal asks the deliberate
  difference to leave alone.

**Chosen:** the branch taken from the main line. Measured: the gate was red on the first attempt for the
goal's statement file alone, with nothing of the difference in it; on the branch taken from the main line it
is green, and the trail it writes carries the two lines. Declaring the difference where the tool writes the
trail also says the true thing about it - it is not one of the engine's results.

**To change it later:** nothing in the engine. The branch is thrown away; a later goal wanting the same proof
repeats the two commits.

## A15 (T7, 2026-12-09): The summary's numbers are read back from the file, not kept while it is written

**Question:** Where do the per-section line count and fingerprint the `--json` summary prints come from - the
writer, as it puts the bytes on the stream, or the file once it has been written?

**Options:**
- *Kept while writing.* `HashTrail.Write` would hand back a count and a fold per section. No second pass, but
  it adds two declared public members to `Economicon.Core` that only the tool asks for, and the numbers would
  cover what the program meant to write rather than what reached the disk.
- *Read back from the file.* The trail's own format carries the section on every line (a line starts with
  `pack:name`), so the file alone says where each section starts and ends. Nothing is added to the engine's
  public API, and the numbers cover exactly the bytes CI compares - a file truncated on its way to disk
  cannot summarize as a whole one. It costs one pass over at most 1 MB: measured on the owner's PC, the whole
  verb took 2.96 s without `--json` and 3.10 s with it, both far inside the 60 s a CI job is given.

**Chosen:** read back from the file, folded by the same FNV-1a 64 as the trail's own fold lines (A4) and
printed as the same 16 hex digits, so a section's number in the summary can be read against the fold lines in
the file by eye. A line that names no section, or a file whose last line has no line feed, is refused with a
message naming it rather than summarized.

**To change it later:** one method (`TrailSummary.Of`) and no trail byte: the summary is printed and nothing
records it, so moving the count into the writer later changes one output and no comparison.

## A16 (T7, 2026-12-09): A mod's section is written after every engine section, and it writes rows of its own

**Question:** Where in the trail do the sections a mod hands in go, and what does the stand-in mod's section
write?

**Options:** interleaved by name (the trail would be sorted, and adding a mod's section could move an engine
line), or appended in the order they were handed in, after the engine's own.

**Chosen:** appended after the engine's sections, which is what makes "adding it leaves every engine section's
bytes unchanged" true by construction: the bytes before the mod's first line are the bytes of the trail
without it, and a test asserts exactly that. The mod's section writes two rows of its own - what one widget
costs in a batch, and what the batch earns - over a fixed list of eight batch sizes, so a rounding rule that
moved on one machine moves the money row and leaves the price row where it was.

**To change it later:** the order is one line of the verb (`[.. EngineTrail.Sections(), .. mods]`). Sorting
the sections instead would move no engine line today, but would let a mod's name decide where its section
lands, which is the property this avoids.

## A17 (T8, 2026-12-09): The commit the speed check compares against is found in the history, never in git's own log

**Question:** How does the nightly job find "the newest commit of the main line at least 24 hours old"?

**Options:**
- *Git's log of where a branch pointed* (`main@{24 hours ago}`). gitrevisions: "the ref must have an
  existing log (`$GIT_DIR/logs/<ref>`)" and it "looks up the state of your **local** ref at a given time". A
  CI checkout's log holds one entry, the checkout itself.
- *The history itself* (`git rev-list --max-count=1 --before=<cutoff> origin/main`). git-rev-list:
  `--before=<date>` is "Show commits older than <date>", and rev-list walks from the tip backwards, so the
  first one is the newest one old enough.

**Chosen:** the history. Measured in a fresh clone of this repository, the state a CI checkout is in:
`git rev-parse main@{24.hours.ago}` answered the clone's own head commit with a warning, and
`origin/main@{24.hours.ago}` was a fatal error, while `rev-list --before` answered a commit of the day
before. The first of those is the dangerous one: the job would judge the main line against itself, pass
every scenario by construction and never go red. A branch with no commit that old fails the job rather than
skipping it, because the likeliest cause is a checkout that fetched too little history.

**To change it later:** one command in `.github/comparison-commit.ps1`, and the test that holds both answers
at once (`ComparisonCommit_InACloneWhoseLogOnlyKnowsTheClone_AnswersFromHistoryAndNotFromTheLog`). Nothing
outside the nightly job depends on it.

## A18 (T8, 2026-12-09): The nightly check is tried before merge on branches named for it, and not on its own file

**Question:** goal.md's default for seeing the nightly job before it is on the default branch is "a push to
a branch matching `nightly-try/**`, and on a push that changes its own file". Can both be had?

**Options:**
- *Both, as the default says.* They are one `push` trigger with a `branches` filter and a `paths` filter,
  and GitHub's events page says: "If you use both the `branches` filter and the `paths` filter, the workflow
  will only run when both filters are satisfied". Anded, not ored - so a try branch whose change is to
  engine code, which is exactly what T9's deliberate slowdown is, would not run the job at all.
- *The branch pattern alone.* Every push of a branch named for trying this job runs it; no push of any other
  branch does, which is goal.md's rule that a benchmark must not run on every push of every branch.
- *The own-file filter alone.* The slowdown throwaway would never fire it, so T9 could not be proved.

**Chosen:** the branch pattern alone, `branches: ['nightly-try/**']`, beside `schedule` at 09:20 UTC
(03:20 the owner's time, deliberately not on the hour: GitHub's page warns the schedule event is delayed at
the start of every hour) and `workflow_dispatch`. The runner is `ubuntu-latest`, goal.md's default. The
complete run asked for before merge is therefore the goal branch's own head commit pushed a second time as
`nightly-try/m1-ci-hash-compare`; that branch is listed for the owner to delete.

**To change it later:** one line of the workflow. Once the file is on the default branch the schedule and
the button work there and the push trigger is only for trying changes to the job, so it could be dropped
entirely - at the cost of having no way to see a change to it before merge.

## A19 (T9, 2026-12-09): The deliberate slowdown slows the multiply, the one engine path a compared scenario is made of

**Question:** Which engine path should the throwaway branch slow down so the nightly job goes red on a
doubled median, and how?

**Options:**
- *A path only `engine:dmath`, `engine:entity-ids` or `engine:rng-draws` runs.* T8's own run is the evidence
  against it: against a commit of the main line a day old those three are `notCompared`, measured by the head
  alone, because they do not exist on that commit. A slowdown there moves no ratio.
- *`Profiler`, `MetricSampler` or `JsonLinesLog`, under `engine:diag-load`.* Compared, but its 77 us tick is
  three mechanisms at once, so a slowdown in one is a fraction of the tick.
- *`Fixed64`'s 128-bit product, under `engine:fixed-math`.* Compared, and the scenario is a million
  multiply-and-adds and nothing else, so the operation's factor is very nearly the median's factor.

**Chosen:** `Fixed64.WidenedProduct`, with the one widening multiply replaced by binary long multiplication
(64 shift-and-adds). The answer's every bit is unchanged - the scenario's produced sum, the hash trail's
goldens and 1,623 `Fixed64` tests say so - so the slowdown moves the clock and nothing else. The measured
ratio on the hosted runner was 83.7x, with `engine:diag-load` at 1.001x in the same run. A first attempt,
turning the multiply's `AggressiveInlining` into `NoInlining`, measured 2.85x on the owner's PC but only
1.357x on the runner: red, but short of the doubling the task asks for, which is why the work the answer
depends on was made slower instead of leaving the choice to the JIT.

**To change it later:** nothing on the goal branch depends on it - the change lives only on
`nightly-try/doubled-fixed-math`, which is listed for the owner to delete. A future proof of the same kind
needs a scenario the comparison actually compares, which is the part worth remembering.
