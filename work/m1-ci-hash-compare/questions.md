# Questions for the owner

Nothing is waiting on the owner. Every choice this goal faces is his to review afterwards, not to answer now:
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
case with teeth (`WhileTheCultureIs.WhereNumbersReadDifferently`). Both are fast-tier and run on all three
OSes.

**To change it later:** if the engine ever ships with globalization on, the three named cases become real on
their own and the made-up one can go. Nothing else depends on it.
