# Progress

## 2026-12-09 - Planned 9 tasks

`plan.json` holds the goal's nine *Done when* items verbatim as `outcomes`, and nine tasks whose acceptance
criteria together cover all of them.

**Why nine tasks and not six to eight** (`plan-goal`, step 3). The goal has nine *Done when* items, four of
them whole mechanisms of their own: the trail command, the comparing job in CI, a mod's section with the
`--json` summary, and the nightly benchmark workflow. Two more items are proofs that only a pushed throwaway
branch and a real CI run can give (the red hash comparison, the red nightly run), and each costs a session of
its own because it is a separate branch, a separate push and a separate run to read. goal.md's *Risks and
unknowns* also asks outright for "the decision spike, the command, the CI wiring and the nightly job as
separate tasks", for context size. Folding any pair of these would make a task no session finishes.

**Where the research sits.** goal.md's *Approach* step 1 asks for the decision record before any code, so T1
is a spike of its own: it settles the command's form, the trail's form, the inputs and the one input
`m1-acceptance` later changes - the choices that decide the shape of T2, T4, T5 and T7, and the ones that
would be expensive to reverse once CI is wired. The two other research questions that step names are not in
T1: how GitHub artifacts carry bytes between jobs and how a `push` trigger's filters behave on a new branch
are the first acceptance criterion of T4, which uses them, and the nightly job's comparison commit, runner and
trigger are the first criterion of T8 (`plan-goal`, step 6: a task that chooses a mechanism starts with the
research).

**Order.** T1 decides, T2 and T3 build the command and the number sections with the line-ending, culture and
coverage proofs, T4 wires CI and the comparing job, T5 adds the random and ID sections as the one-input proof,
T6 proves the comparison goes red, T7 adds the mod's section and the `--json` summary, T8 builds the nightly
workflow and T9 proves it goes red. T8 depends on nothing (it needs only `econ bench engine --against`, which
is on `main`), so it can move earlier if a CI queue blocks the trail lane.

**Files open to agents that tasks will change**, each with a one-line reason here when it happens:
`.github/workflows/*.yml` (T4, T8) and `src/Economicon.Core/PublicAPI.Unshipped.txt` (T7, only if the section
declaration is a new public type). No process file is needed by any task.

**Gates.** No task only re-runs a gate: `finish-goal` runs the full check, the adversary and CI once at the
end. The two measurements outcome 9 asks for are placed in the tasks that can take them - the full gate's time
before the goal's code in T2 and after it in T9, and the game repo's gate in T7, the task that changes the
engine's declared public surface.

**No question is parked.** Every choice this goal faces at planning time is named under goal.md's *Agents
decide* (the command, the trail's form, the inputs, section names and the fingerprint, the workflow layout, the
nightly job's runner and schedule, the deliberate lines and the deliberate slowdown, internal naming). The
three kinds that would be the owner's - loosening a budget or `--against`'s tolerance, recording a baseline, a
new package or a process file - are not reached by any task as planned; T8 and T9 say what to do if a run
forces one.

## 2026-12-09 - T1: the command, the trail's form and the inputs are decided

The spike that goal.md's *Approach* step 1 asks for, before any code. No file in `src/` or `tests/` changed;
the measuring program lives in git-ignored `tmp/t1/Sizing/` and stays there. The fast check was green before
and after (`GREEN in 6.2s`: build 1.9s, fast tests 3.9s, guard scan 0.4s). The branch's last completed CI run
was green.

Four decision records follow, then what they settle for the later tasks. The five assumptions they carry are
in questions.md as A1 to A5.

### Decision: a new `econ` verb, or an `econ bench` mode that writes what each scenario `Produced`? (T1, 2026-12-09)

**Options:**

*An `econ bench` mode.* Read in this session: `src/Economicon.Cli/BenchCommand.cs`,
`src/Economicon.Cli/EngineSuite.cs` and `src/Economicon.Core/BenchmarkScenario.cs`. Three things rule it out.
(a) The report a bench pass writes is built of measured times - `BenchReport`, and per scenario a median, a
99th percentile and a maximum (`ScenarioMeasurement`) - and a file compared byte for byte between machines may
carry no measured time at all. Taking a trail out of a bench run would mean comparing a *filtered* part of its
output, and "a comparison of less than every byte" is the owner's decision (goal.md, *Owner decides*) and is
already rejected in goal.md's *Approach*. (b) `BenchmarkScenario.Produced` is a `Func<string>?` read once
after a pass (`BenchmarkScenario.cs`, and `EngineSuite.Scenarios()` where `fixed-math` and `rng-draws` set
it). It is one string per scenario with no section, no line structure, no outcome field and no per-result
lines, so the pinpointing rule cannot be met through it without redefining what `Produced` means for the three
scenarios already using it. (c) A pass costs its scenarios' whole tick counts before producing anything -
`diag-load` alone is 100 warm-up plus 10,000 measured ticks (`EngineSuite.cs`) - which puts a trail minutes
away from its 60 s budget for nothing.

*A new verb.* One output, no measured time anywhere in it, its own options, and it costs only what the trail
costs.

**Sources:**
- This repo, read in this session: `src/Economicon.Cli/BenchCommand.cs`, `src/Economicon.Cli/EngineSuite.cs`,
  `src/Economicon.Cli/FixedMathLoad.cs`, `src/Economicon.Core/BenchmarkScenario.cs`,
  `src/Economicon.Cli/Program.cs`, `src/Economicon.Cli/ExitCode.cs`, `src/Economicon.Cli/EconJsonContext.cs`,
  `src/Economicon.Core/LineBuffer.cs`, `src/Economicon.Core/JsonLinesLog.cs`,
  `tests/Economicon.Core.Tests/Fixed64FingerprintTests.cs`,
  `tests/Economicon.Core.Tests/RandomFingerprintTests.cs`, `.github/workflows/ci.yml`.
- OpenTTD's desync documentation, the outside project whose cross-machine dump is closest to this one:
  https://github.com/OpenTTD/OpenTTD/blob/master/docs/debugging_desyncs.md and
  https://github.com/OpenTTD/OpenTTD/blob/master/docs/desync.md. Its dump is a debug *level* of the normal
  game binary (`-d desync=<level>`), and its docs record exactly the failure that choice causes: the original
  server's and the replay's `commands-out.log` "will differ in stuff like dates, and the original log will
  contain the chat, but otherwise they should match" (desync.md section 3.2). A stream whose main job is
  something else carries fields that defeat a byte comparison. Its savegames are worse: "The binary form of
  the savegames from the original server and from your replay will always differ" (section 3.3), which is why
  the docs tell you to export each to JSON with a third-party tool and diff that instead.
- Berkeley TestFloat Release 3e, John R. Hauser, 2018-01-20:
  https://jhauser.us/arithmetic/TestFloat-3/doc/testfloat_gen.html and
  https://jhauser.us/arithmetic/TestFloat-3/doc/TestFloat-general.html. The opposite design, and it works:
  `testfloat_gen` is a dedicated program whose only output is the comparable stream, piped to a verifier. Its
  reproducibility claim is scoped to exactly that - "Executing the same testfloat_gen program with the same
  arguments (including the same pseudo-random number seed) should always generate the same sequence of test
  cases."

**Chosen:** a new verb, goal.md's own default.

```
econ hash-trail <trail> --out <file> [--json]
```

- `<trail>` is the trail's name and the pack its sections are in: `engine`. It is positional and first, the
  shape `econ bench <suite>` already has (`BenchCommand.Run`), so a reader of the workflow sees one word
  choosing what is produced.
- `--out <file>` is required. The bytes are written to the file by the program itself and never to standard
  output: `Console.Out` ends a line with `\r\n` on Windows, and a shell redirect can re-encode the stream
  (goal.md, *Risks and unknowns*, "A shell can change the bytes").
- `--json` prints the summary object on standard output, ending with `\n` alone.
- Exit codes are `ExitCode`'s, stated in the usage text: `0` written, `2` a usage error (a missing or unknown
  argument, a missing `--out`), `3` an engine error (a path that cannot be written).

### Decision: what form does the trail take? (T1, 2026-12-09)

Measured by `tmp/t1/Sizing/`, which renders the real lines over the real operations through
`Economicon.Core`'s Release build. 44 rows today: 16 `Fixed64` operations (every one
`Fixed64FingerprintTests.Operations()` folds except "to double"), 22 `DMath` functions (every one its
`Functions()` folds), and 6 random-draw rows (`NextBits`, `NextLong`, `NextFraction` on an entity stream and a
chunk stream), plus the ID-key and allocator sections.

**Options:**

*A line per result (form A).* Measured at **71.31 bytes a line** over 100,000 inputs a row. At the 1,000,000
inputs a row the existing fingerprint tests use: **2,992 MB**, 2,900 times over the 1 MB bound. The most that
fits 1 MB is **334 inputs a row** - a worse input set than the tests already have, for a file that would be
all of the bound.

*A fold per operation (form B).* Measured at **2,390 bytes, 44 lines**. It fits trivially and it keeps the
full input set. What it cannot do is locate anything, and OpenTTD's docs are the evidence: detection by
checksum "does not give any indication on when the Desync happened" (desync.md section 1.2), and finding one
needs replay from successively later savegames and bisection. Form B would satisfy the letter of the
pinpointing rule - a changed result moves the fold line, and that line names its operation - and none of its
use: the log would say "multiply moved" and nothing about which input moved it.

*A fold per operation plus a bounded sample of raw results (form C).* Both, in one text file. Measured over
the whole trail (all five sections), on the owner's PC with other agents running:

| inputs a row | sample lines a row | bytes | MB | writing time |
|---|---|---|---|---|
| 250,000 | 128 | 411,930 | 0.393 | 2.35 s |
| 250,000 | 256 | 820,156 | 0.782 | 2.32 s |
| 1,000,000 | 256 | 820,201 | 0.782 | 9.35 s |

**Sources:** the two outside projects above, and the experiment `tmp/t1/Sizing/` with the numbers in it.
TestFloat's line is the same shape this one takes - the operands, then the result, then a *separate* field for
the exceptional outcome (its flag field: bit 0 inexact, bit 1 underflow, bit 2 overflow, bit 3 divide by zero,
bit 4 invalid), raw hex, space separated, one case a line. Its error report locates a mismatch by the inputs
on the line and not by a line number, which is why the inputs belong on the line.

**Chosen:** form C, UTF-8 text, at **250,000 inputs a row and 128 sample lines a row**: 411,930 bytes
(0.393 MB) in 2.35 s.

- 2.5 times under the 1 MB bound, which leaves about 0.6 MB for the `core-load` section `m1-acceptance` adds.
  Had the sample been 256 the trail would already be 0.78 MB and that lane would have no room.
- 25 times under the 60 s budget on this machine, and the measuring program is deliberately slow - a delegate
  call and a `try`/`catch` per input and a string allocated per value - so the real writer, rendering into a
  byte buffer the way `LineBuffer` does, has more margin still. A CI runner ten times slower than this one
  stays inside the budget.
- 128 is twice the prefix the outcome measurement below needs, so every sample already shows every outcome
  kind its operation reaches.

Every line names its section and its operation, so the first differing line reads on its own in a CI log:

```
engine:fixed64 add 8000000000000000 7fffffffffffffff ok ffffffffffffffff
engine:fixed64 multiply 00000000000000a5 ffffffff0000779c ok ffffffffffffff5b
engine:fixed64 add fold 250000 9ee4173926cd28d0
engine:id-keys key engine:rng-draws ok df3a01558352338f
engine:entity-ids allocate 000000ff ok 000000170000000c
```

`<section> <operation> <arguments in hex> <outcome> <value>`, and `<section> <operation> fold <count> <fold>`
for the fold line. The arguments are the ones the operation takes, so a one-argument row writes one. A
`Fixed64` goes in as its raw bits in 16 hex digits, a `long` the same, a `bool` as `0` or `1`, a comparison as
`-1`, `0` or `1`, and `Fixed64.ToString()`'s decimal text as itself. No `float` or `double` value is written;
"to double" is the one row `Fixed64FingerprintTests` folds that this trail leaves out, as goal.md says.

The outcome field is a word - `ok`, `overflow`, `divide-by-zero`, `refused` - and a failed outcome writes `-`
for its value, so a result can never pass for a failure. The full form (71.31 bytes a line) was chosen over an
index-only form (42.74 bytes a line, the arguments derivable from the counter): 1.67 times the bytes buys a
line a reader understands without running the generator, and at 0.393 MB the bytes are there to spend.

Text, not binary, for the reason OpenTTD's docs give: binary forms "always differ" and have to be exported to
text to be compared at all.

### Decision: which inputs, how many, and how is the fast tier's set reduced? (T1, 2026-12-09)

**Options:** a new recipe, or the one `Fixed64FingerprintTests` already generates its million inputs from.

**Chosen:** the same recipe, at 250,000 inputs a row instead of 1,000,000.

- **How they are generated.** SplitMix64's mixing rounds over the golden-ratio stride times a counter
  (Vigna's reference `splitmix64.c`, cited in `Fixed64FingerprintTests`), four words an input: a shape and a
  payload for each side of a pair, and two more for the third argument from a stream that starts past the
  pairs'. Integer multiply, xor and shift only, so the word is the same on every machine, and a pure function
  of the counter, so any one input is reproducible without replaying the ones before it. That last property is
  what makes a *prefix* a valid reduced set.
- **The edges.** The same 16-value table: both ends of the range and a step inside each, zero and a step
  either side, a half in both signs, one and a step either side in both signs, 2^30 and 2^62. The shape word
  picks an edge for one input in four, so edges are in the set by construction rather than by chance.
- **How many.** 250,000 a row, from the two budgets above: the 1 MB bound is settled by the sample count
  rather than by this number, so this number is settled by the 60 s budget. Measured folding time for all 44
  rows: 1.02 s at 100,000, 2.32 s at 250,000, 9.27 s at 1,000,000. 250,000 keeps a 25x margin; it is also
  one quarter of what `Fixed64FingerprintTests` folds, and that test stays exactly as it is and keeps folding
  a million (goal.md, *Scope*, Out), so nothing is lost by this trail folding fewer.
- **The reduced fast-tier set is a prefix.** Measured: every outcome kind the whole 250,000-input set reaches
  is already reached within the **first 64 inputs** of every row. At a prefix of 32 only `divide`'s
  divide-by-zero is missing; at 16, also `pow`'s divide-by-zero and its overflow. So a fast-tier set of 1,024
  has 16 times the margin it needs, and the 128-line sample of the full trail already shows every outcome.
- **What the whole set reaches**, as measured, which is the same spread `Fixed64FingerprintTests` asserts of
  its own: a result on every row; an overflow on `add`, `subtract`, `negate`, `multiply`, `divide`,
  `from-long`, `abs-long`, `abs-fixed64`, `add-long`, `subtract-long`, `multiply-long`, `scale`, `exp` and
  `pow`; a divide by zero on `divide` and `pow`; a refusal on `clamp-long`, `clamp-fixed64`, `sqrt`, `log` and
  `pow`. `pow` is the one row that reaches all four. In the written trail the 128-line samples hold 10,436
  results, 441 overflows, 644 refusals and 12 divide-by-zeros.

**Sources:** `tests/Economicon.Core.Tests/Fixed64FingerprintTests.cs` and `RandomFingerprintTests.cs` for the
recipe and the edge tables; `tmp/t1/Sizing/` for every number above. TestFloat is the prior art for the shape
of the choice: "simple pattern tests intermixed with weighted random inputs", "all boundary cases of the
arithmetic", and two sizes of the same set (`-level 1` and `-level 2`, where level 2 gives "many more test
cases ... with better coverage") - a reduced set and a full set of one recipe, which is what a prefix is here.

### Decision: the section names, the `--json` fingerprint, and the one input `m1-acceptance` changes (T1, 2026-12-09)

**Section names.** `pack:name`, validated by `NamespacedId.ReasonItIsNotAnId` the way a
`BenchmarkScenario`'s name already is, so a section name is an ID like any other and a mod reads the same
reason the engine would. The engine declares five: `engine:fixed64`, `engine:dmath`, `engine:rng-draws`,
`engine:id-keys`, `engine:entity-ids`. T2 brings the first, T3 the second, T5 the last three. TestMod's is in
its own pack (`testmod:...`, T7). `m1-acceptance` adds `engine:core-load`.

**The `--json` fingerprint.** FNV-1a over 64-bit words, the fold both fingerprint test files already use
(offset basis 14695981039346656037, prime 1099511628211), taken **over the section's UTF-8 bytes as written**
and not over its results. Over the bytes because that is what the comparing job compares: a change to a line's
formatting moves the fingerprint exactly as a changed result does, so the number in the summary and the
verdict in CI can never disagree. An xor and a multiply by an odd number are both reversible, so two sections
differing in one word can never fold alike. xxHash3 is not used here: it arrives in
`m1-table-stores-hashing`, this goal may not wait on another lane, and a fold over at most 1 MB once a CI job
costs nothing. No new package.

**The one input.** It is `<trail>`, the one positional word the workflow hands the command
(`econ hash-trail engine --out <file> --json`), and the engine's sections are declared in one array beside the
verb, the way `EngineSuite.Scenarios()` declares the bench suite's. The comparing job holds no list of
sections and no list of files: it compares whatever the four producing jobs uploaded. So `m1-acceptance`
compares the `core-load` hash trail by adding **one section declaration** to that array, named
`engine:core-load`, and **changing nothing else** - not the workflow's command line, since `engine` is already
the trail it names, and not one line of the comparing job. T5 is the proof of the same property one lane
earlier: adding the random-draw, ID-key and allocator sections must leave the comparing job's diff empty.

No `--sections` option is built. The fast-tier tests reach the reduced input set through the writer type
directly, not through the verb, so an option for them would be a feature with no caller (code-quality rule).
If a later task needs one it is a line to add.

### Follow-ups noticed

- `RandomSource.ForEntity` has an `EntityId` overload beside the `long` one
  (`PublicAPI.Unshipped.txt`). T5's rows cover the `long` entity stream and the chunk stream, which is what
  goal.md's *Done when* names ("every `RandomSource` draw kind from `ForEntity` and `ForChunk` streams"). A row
  per draw kind on the `EntityId` overload as well would be three more rows and about 27 KB; worth doing in T5
  if it is free, a follow-up if it is not.

## 2026-12-09 - T2: `econ hash-trail` writes the trail, with the `Fixed64` section

The verb T1 chose, built test-first, and the first of the trail's sections. The fast check is green
(`GREEN in 11.7s`: build 6.8s, fast tests 4.2s, guard scan 0.6s). The full check is green here too
(`GREEN in 78.3s`), which also runs this task's three slow tests.

**What it writes.** `econ hash-trail engine --out <file>` writes 2,064 lines and 134,114 bytes (0.128 MB) in
**0.65 s** on the owner's PC from the Release build, against the 1 MB bound and the 60 s budget. The sections
are declared in `EngineTrail.Sections()`, the one array beside the verb; `engine:fixed64` is the only one so
far, with the other four arriving in T3 and T5. Looked at through the CLI, not only through the tests:

```
engine:fixed64 add 8000000000000000 7fffffffffffffff ok ffffffffffffffff
engine:fixed64 add 8000000000000001 fffffffe591f450e overflow -
engine:fixed64 text 0000000000000001 ok 0.0000000002
engine:fixed64 add fold 250000 ecb6333a521100d3
```

All 16 rows are there (`add`, `subtract`, `negate`, `multiply`, `divide`, `from-long`, `from-int`, `compare`,
`equals`, `equal`, `not-equal`, `less`, `less-or-equal`, `greater`, `greater-or-equal`, `text`) with a fold
line each over 250,000 inputs. `grep -c $'\r'` on the file: 0. Two `econ` processes writing to two paths and
compared with `cmp`: identical bytes (T3 makes that a test).

**Where the code is.** `Economicon.Core` gets the two public types the trail is written through -
`HashTrail` (the bytes, the section prefix and the line feed) and `HashTrailSection` (a name of the form
`pack:name`, validated by `NamespacedId.ReasonItIsNotAnId` as a `BenchmarkScenario`'s name is) - and
`LineBuffer` grows `WritePlain`, its old private `WriteClean` made public under a name that says it escapes
nothing. `Economicon.Cli` holds the verb (`HashTrailCommand`), the trail (`EngineTrail`), the rows
(`NumberRows`, `TrailRow`), the input recipe (`TrailInputs`) and the fold (`TrailFingerprint`).

**Evidence per acceptance criterion.**

| Criterion | Test |
|---|---|
| The verb writes a trail to the path and exits 0 | `HashTrail_WithAnOutPath_ExitsZero_AndWritesTheTrailThere` |
| Every `Fixed64` operation but "to double", in named sections | `Fixed64Section_HoldsEveryOperationTheFingerprintTestsFoldExceptTheOneGivingADouble`, `Fixed64Section_GivesEachOperationItsSampleLinesAndOneFoldLineNamingTheInputCount` |
| Failures written as outcomes, no `float` or `double` value | `Fixed64Section_WritesAFailureAsItsOutcomeWordAndNoValue`, `Fixed64Section_WritesNoValueAFloatOrADoubleCouldHaveWritten` |
| Every line ends with `\n` alone, written by the program | `Fixed64Section_HoldsNoCarriageReturn`, `HashTrail_OverTheWholeInputSet_WritesNoCarriageReturnAndStaysInsideTheBound`, `HashTrailTests.Write_OfASectionsLines_NamesTheSectionOnEachAndEndsEachWithALineFeedAlone` |
| At most 1 MB, same bytes twice in one process | `HashTrail_OverTheWholeInputSet_...`, `HashTrail_RunTwiceInOneProcess_WritesTheSameBytes`, `Fixed64Section_WrittenTwiceInOneProcess_IsTheSameBytes` |
| Exit codes 0, 2 and 3, stated in the usage text | `HashTrail_WithArgumentsItDoesNotKnow_ExitsTwo_AndSaysWhatItTakes` (7 cases), `HashTrail_UsageText_StatesEveryExitCodeItLeaves`, `HashTrail_WithAPathItCannotWrite_ExitsThree_AndNamesThePath` |

The content tests were seen failing for the right reason: with the `text` row dropped from `NumberRows`, the
coverage test and the per-row line-count test both fail (2 of 6). The verb's twelve tests were all red before
`HashTrailCommand` existed.

**The full gate's time, before this goal's code** (outcome 9, for the summary): measured in this worktree at
`f098850`, the last commit before any of the goal's code: `GREEN in 80.5s` (build 10.6s, all tests 69.3s).
At this commit, with the trail in: `GREEN in 78.3s` (build 10.3s, all tests 67.3s) - the difference is this
machine's noise, not the three slow tests, which the parallel fixtures absorb. T9 records the final number.

**Notes for review, with their reasons.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: six lines added, declaring `HashTrail` and
  `HashTrailSection`. The trail is written through a public declaration because a mod has to reach the same
  one (goal.md, *Done when*, "A mod can use it"), and `TestMod` builds against `Economicon.Core`'s public API
  alone, so the type cannot be internal. goal.md's *Owner files this goal may change* grants this file.
- `tests/Economicon.Cli.Tests/DiagCommandTests.cs` and `tests/Economicon.Quality.Tests/EconProcessTests.cs`:
  one expectation each, `Commands: bench, diag, info` to `Commands: bench, diag, hash-trail, info`. The new
  verb changes what `econ` answers an unknown command with, which is the behaviour those two assert.

**Follow-ups noticed** (not tasks: nothing in goal.md's *Done when* needs them).
- `HashTrail.Write` does not refuse two sections of the same name. Nothing can reach that yet - the engine's
  names are fixed in source and no mod is loaded before M6 - but once T7 hands a mod's section in, a mod that
  named its section `engine:fixed64` would write lines indistinguishable from the engine's. One check in
  `HashTrail.Write` would close it; T7 is where it would belong.
- `--out` given twice takes the last path without complaint, as `econ diag --runs` already does. Consistent
  with the existing verbs, so left alone.

## 2026-12-09 - T3: the `DMath` section, and the proofs of coverage, pinpointing, culture and `\n`

The second half of the trail's number content, with the four properties the comparison in CI rests on, and
the M0 line-ending gap closed for `econ info --json`. The fast check is green (`GREEN in 15.2s`: build 10.2s,
fast tests 4.1s, guard scan 0.8s). The task's slow tests were run on their own in Release and are green
(`HashTrailCommandTests` 12 of 12, `EconProcessTests` 5 of 5).

**What it writes now.** `econ hash-trail engine --out <file>` from the Release build: **4,902 lines,
322,195 bytes (0.307 MB) in 2.4 s** on the owner's PC, against the 1 MB bound and the 60 s budget. 2,064
lines are `engine:fixed64` and 2,838 are `engine:dmath` - 22 rows of 128 sample lines and one fold line each.
Looked at through the CLI, not only through the tests:

```
engine:dmath pow 8000000000000000 7fffffffffffffff refused -
engine:dmath pow 0000000000000001 00000000ffffbd09 ok 0000000000000001
engine:dmath sqrt 8000000000000000 refused -
engine:dmath pow fold 250000 f90d7406ac54030e
```

`grep -c $'\r'` on the file: 0. Two `econ` processes writing two paths, compared with `cmp`: identical.
`econ info --json` piped through `od -c` from the real process: the line ends `} \n`, one byte, no `\r`.

**Evidence per acceptance criterion.**

| Criterion | Test |
|---|---|
| Every `DMath` function the fingerprint tests fold, with refusals and overflows as outcomes | `Section_HoldsEveryOperationTheFingerprintTestsFoldExceptTheOneGivingADouble(engine:dmath)`, `Section_WritesAFailureAsItsOutcomeWordAndNoValue(engine:dmath)` (its failures are `overflow`, `divide-by-zero` and `refused`), `Section_WritesNoValueAFloatOrADoubleCouldHaveWritten(engine:dmath)` |
| A coverage test that fails when a row is left out | the coverage test above, run per section; seen red with the `scale` row dropped from `NumberRows.DMathFunctions()` - `Missing (1): < "scale" >`, and the per-row line-count test red beside it (2 of 10) |
| Pinpointing | `Section_WithOneOperationsResultsMoved_DiffersOnlyInLinesNamingThatOperation`: `multiply`'s results taken one step off, and every differing line - samples and the fold line - names `multiply`. Seen red when a second row (`add`) was moved as well: `But was: < "add", "multiply" >` |
| Two processes, and the four cultures | `EconProcessTests.HashTrail_WrittenByTwoProcesses_IsTheSameBytes`, `Trail_UnderACulture_IsTheSameBytesAsUnderTheInvariantOne` (`en-US`, `de-DE`, `tr-TR`) and `Trail_UnderACultureWhoseNumbersReadDifferently_IsTheSameBytesAsUnderTheInvariantOne` |
| `econ info --json` ends with `\n` alone | `InfoCommandTests.InfoJson_ThroughAWriterWhoseNewLineIsTheWindowsOne_EndsWithALineFeedAlone` (the writer's `NewLine` is `\r\n`), `EconProcessTests.InfoJson_...` over the real process |
| The Windows no-`\r` test | **fast tier, over the reduced input set**: `EngineTrailTests.Trail_HoldsNoCarriageReturn` and `InfoJson_ThroughAWriterWhoseNewLineIsTheWindowsOne_...`, so every push's Windows `check` job carries both. The slow-tier `HashTrail_OverTheWholeInputSet_WritesNoCarriageReturnAndStaysInsideTheBound` covers the whole trail in `check.ps1 -Full` |

**The culture tests needed a culture that is really different** (A8). With `InvariantGlobalization` on, a
culture named `de-DE` formats exactly as the invariant one does, so the three named cases goal.md asks for
cannot fail: measured in this session by rewriting the `text` row to format through
`CultureInfo.CurrentCulture` - all three stayed green. A fourth case uses a culture object whose decimal
separator and signs are set in the test, and that one went red on the same rewrite. Both kinds are kept: the
named ones because goal.md asks for them, the made-up one because it has teeth.

**Notes for review, with their reasons.**
- `tests/Economicon.Cli.Tests/InfoCommandTests.cs` and `tests/Economicon.Quality.Tests/EconProcessTests.cs`:
  the expectation for `econ info --json` changed from the platform's newline to `\n`. That is the behaviour
  this task changes (goal.md, *Done when*, **Line endings**, the M0 follow-up), not a test loosened to pass.
- `tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj`: `PredefinedCulturesOnly=false`, so a named
  culture object can be made at all under invariant globalization (as `Economicon.Core.Tests` already sets),
  and `WhileTheCultureIs.cs` linked from `Economicon.Core.Tests` rather than copied, so there is one
  definition of what setting a culture costs here.
- `NumberRows`, `TrailRow` and the new `EngineTrail.SectionOf` are public in `Economicon.Cli`, which declares
  no public API file: the pinpointing test has to write a section whose one row is moved, and `DMathLoad` is
  public in the same assembly for the same reason.

**Follow-ups noticed** (not tasks).
- `Program.Run`'s other `--json` outputs (`diag --json`, and `bench --json` through `BenchCommand`) still end
  with the writer's newline. Nothing compares them between machines, and goal.md's *Scope* names only the
  trail, its summary and `info --json`; the trail's own `--json` summary is T7's.
- `WhileTheCultureIs.WhereNumbersReadDifferently` would give the `NamespacedId` and `Fixed64` display tests
  the same teeth the trail's culture test now has (A6 settled for a source scan instead). Worth a look in a
  later goal; nothing here needs it.

## 2026-12-09 - T4: the trail is produced in all four CI jobs and the four files are compared byte for byte

Design section 12's cross-platform hash comparison, the first job in this repo that puts two machines' bytes
side by side. The fast check is green (`GREEN in 10.8s`: build 5.8s, fast tests 4.1s, guard scan 0.9s). The
task's slow tests are green (`CompareTrailsTests` 7 of 7).

### Decision: where the producing steps sit, how the bytes travel, and how a mismatch is reported (T4, 2026-12-09)

**Options and what the documentation says**, all of it opened in this session.

*How `upload-artifact` and `download-artifact` carry one file's bytes, and what the zipping does.*
`actions/upload-artifact`'s README (https://github.com/actions/upload-artifact, main) describes the `archive`
input as "Whether to zip the artifact files before upload", default `true`, with `compression-level` "The
level of compression for Zlib to be applied to the artifact archive" at `6`, "the same as GNU Gzip".
`actions/download-artifact`'s README (https://github.com/actions/download-artifact, main) has the counterpart
`skip-decompress`: "If true, the downloaded artifact will not be automatically extracted/decompressed",
default `false`. So the default round trip is zip then unzip. Neither README states in words that a single
file comes back byte for byte: what they do document is that **permissions** are lost ("File permissions are
not maintained during zipped artifact upload. All directories will have `755` and all files will have `644`"),
and neither mentions line endings at all. Because the promise is not written down, the trail does not rest on
it: each producing step prints the file's SHA-256 before the upload, and the comparing job prints every
downloaded file's SHA-256 again, so the log shows whether a byte moved in transit. `download-artifact` v8 adds
a second guard by default - `digest-mismatch`, default `error`, "What to do if the action detects a mismatch
between the downloaded hash and the expected hash from the server" - which fails the step rather than warning.

Also read, and used: v4 and later are immutable and uniquely named ("uploading to the same artifact via
multiple jobs is _not_ supported with `v4`", "Artifact names must be unique"), so one artifact per producing
job is the only shape available; `if-no-files-found` defaults to `warn` ("Output a warning but do not fail the
action"), which this goal cannot afford, so every upload sets `error`; and with `pattern` plus
`merge-multiple: true` the downloads land flat in one folder ("the downloaded artifacts will be in the same
directory specified by path"), which is what lets the comparing job glob instead of naming four files.

*How a `push` trigger's `branches` and `paths` filters behave on a branch's first push.* From GitHub's
workflow-syntax reference
(https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax): with neither filter set,
"the workflow will run for events affecting either branches or tags", which is what `on: push` with no
filters already does here - so the comparing job inherits the `check` job's trigger by sitting in the same
workflow, and no filter was added. The `paths` behaviour was read for T8's sake and matters there, not here:
"**Pushes to new branches:** A two-dot diff against the parent of the ancestor of the deepest commit pushed",
and "If a push contains more than 1,000 commits, the workflow will **always** run". The same page is the
source for the comparing job's condition: "If a job fails or is skipped, all jobs that need it are skipped
unless the jobs use a conditional expression", and "If you would like a job to run even if a job it is
dependent on did not succeed, use the `always()` conditional expression". A plain `needs` would therefore make
a producing job's failure *skip* the comparison, and a skipped comparison is exactly the vacuous green
goal.md's *Risks and unknowns* warns about.

*Whether the producing steps sit in the existing jobs or in jobs of their own.* Four new jobs would each need
their own checkout, SDK install and Release build, one of them behind the macOS queue GitHub annotates on
every run of this repo ("Due to capacity constraints, jobs targeting macOS arm64 runners may experience longer
queue times"). The existing `check` matrix and `native-aot` job already have all three, and goal.md's
*Decisions already made* requires the producing step to run from the branch's own checkout **after** main's
gate has judged it.

**Chosen.**
- The producing steps go in the existing jobs: two steps after the gate in each `check` leg (a Release build
  of `src/Economicon.Cli`, then the verb), and two after the NativeAOT checks in `native-aot` (the published
  native `econ`, then the upload). The build is a step of its own so the job log times the writing against
  the 60 s budget without an incremental build inside the number.
- `actions/upload-artifact@v7` and `actions/download-artifact@v8`, the current major lines - both confirmed to
  exist as tags in this session (`git ls-remote --tags`: upload v1 to v7, download v1 to v8). They run on Node
  24, so this goal adds no further Node 20 action to the two the repo already carries; moving those off Node
  20 is an M0 follow-up and out of scope.
- Four artifacts named for the platform and the build: `trail-windows-x64`, `trail-linux-x64`,
  `trail-macos-arm64`, `trail-linux-x64-aot`, each holding one file of the same name. Distinct file names are
  what make `merge-multiple: true` safe and the comparing job's glob possible.
- The comparing job is `needs: [check, native-aot]` with `if: ${{ !cancelled() }}`, downloads
  `pattern: trail-*` into one folder, and runs `.github/compare-trails.ps1`. No step of it is allowed to fail,
  and `CiWorkflowTests` fails the build if any workflow file ever says otherwise.
- A mismatch is reported as the file's name, the line number, the byte offset, and both lines in full:

  ```
  The hash trails do not agree:
    trail-windows-x64.txt differs from trail-linux-x64.txt at line 2, byte 108.
      trail-linux-x64.txt has : engine:dmath sqrt 8000000000000000 refused -
      trail-windows-x64.txt has : engine:dmath sqrt 8000000000000000 ok 0000000000000000
  ```

  Run in this session against four hand-written trails with one value moved; it exited 1 and named the file,
  the line and the operation, which is the pinpointing rule read out of a CI log with nothing else opened.

### Where the comparison lives, and why it is a script and not inline YAML

`.github/compare-trails.ps1` (`.github/` is open to agents). Inline YAML could only be seen going red by
pushing a branch that makes it go red; a script is run by the job in one line **and** by the test suite seven
ways. It takes the download folder, how many files must arrive and the reference file's name; it holds no list
of sections and no list of files, which is outcome 5's property one lane early.

### Evidence per acceptance criterion

| Criterion | Evidence |
|---|---|
| The CI-layout decision record, with the documentation opened this session | the record above |
| The four producing steps and their uploads | `.github/workflows/ci.yml`: the `check` matrix gained a `trail` label per leg and two steps plus an upload; `native-aot` gained two steps |
| Needs all four, red unless exactly four non-empty files arrive, red unless byte-identical, Linux x64 the reference, the mismatch named | `CompareTrailsTests` (7 tests, all green) and the run above |
| Red when a file is missing, red when a file is empty | `CompareTrails_WhenOneFileNeverArrived_ExitsRed_AndSaysHowManyArrivedAndWhichTheyWere` and `CompareTrails_WhenAFileArrivedEmpty_ExitsRed_AndNamesThatFile`, both as tests rather than one CI anecdote |
| No `continue-on-error` | `CiWorkflowTests.Workflows_LetNoStepOrJobFailWithoutFailingTheRun`, seen red with one such line added to `ci.yml` and green with it removed |
| Runs on every push and pull request as `check` does | the same workflow, whose trigger is `on: push` / `pull_request` with no filters |

### What CI showed

**Every platform and both build models wrote the same bytes.** Across runs 48263987835 and 48264608513 all
four producing steps ran, and each wrote **322,195 bytes with SHA-256
`CCE136DF082AAC4D0C9BE2C55F7A4D60A65773D415DF09C0D5044D94A227C1CD`** - the same file the Release build in this
worktree writes on the owner's PC:

| Trail | Produced by | Step's own time | Run |
|---|---|---|---|
| `trail-linux-x64` | the `check` leg on `ubuntu-latest`, Release | **3.8 s** | 48264608513 |
| `trail-windows-x64` | the `check` leg on `windows-latest`, Release | **4.2 s** | 48263987835 |
| `trail-macos-arm64` | the `check` leg on `macos-latest` (ARM64), Release | **6.9 s** | 48263987835 |
| `trail-linux-x64-aot` | the published native `econ` in `native-aot` | **4.2 s** | 48263987835 |

That is x64 against ARM64, Windows against Linux against macOS, and the regular runtime against NativeAOT, all
to the byte - the evidence design section 13 asks for and that nothing in this repo had before. Against the
60 s budget the slowest platform used 11.5%. The comparing job itself took **10 s** and **8 s**.

**The zip round trip changed nothing**, which is what the SHA-256 on both sides was added to show: the hash
each producing step printed before its upload is the hash the comparing job printed after downloading and
extracting it. The documented behaviour (zip on upload, extract on download) is lossless for this file in
practice, not only in principle.

**The byte comparison itself ran and passed** in run 48264608513, with the Linux x64 file as the reference:

```
Comparing every other trail against trail-linux-x64.txt (sha256 CCE136DF...).
  trail-linux-x64-aot.txt is the same bytes.
  trail-macos-arm64.txt is the same bytes.
```

**And the missing-file guard fired in both runs**, not only in its test - each run lost one producing leg to
Q1 below, and each time the comparing job ran anyway (`if: ${{ !cancelled() }}`) and went red rather than
calling three agreeing files a pass:

```
The hash trails do not agree:
  Expected 4 trail files, 3 arrived: trail-linux-x64-aot.txt, trail-linux-x64.txt, trail-macos-arm64.txt
```

In run 48263987835, where the absent file was the reference itself, it added "The reference trail
trail-linux-x64.txt did not arrive, so there is nothing to compare against." Three files agreeing is exactly
the vacuous green goal.md's *Risks and unknowns* warns about, and the job refused it twice.

### The branch's CI was red before this task, and not from the trail

Three runs went red while T3 was being recorded, each inside
`PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
which runs `scripts/check.ps1` (fast tier) six times in a copy of the repo while the outer full suite
saturates the runner. The inner fast gate then fails a test for exceeding `$FastTestLimitSeconds = 1.0`:

- Ubuntu, run 48261998616: `Trail_UnderACulture_IsTheSameBytesAsUnderTheInvariantOne("en-US")` at 1.1 s,
  against 48 ms measured on the owner's PC.
- Windows, the same run: `ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile` at 1.7 s - a test this goal has
  never touched.
- Windows, run 48264608513, after this task's fix: the same `ReadFrom_ALineThatIsNotJson...` at 2.0 s, while
  Ubuntu passed that run. It is `BaselineFileTests`' first `[TestCase]`, so it pays that assembly's one-time
  warm-up; nothing about it is this goal's, and `tests/Economicon.Cli.Tests/BaselineFileTests.cs` belongs to
  another lane.
- `main` failed the same way at run 48250357654.

The flake moves between platforms run to run - Ubuntu red and Windows green in one, the reverse in the next -
so a run with all four legs green is a matter of how many pushes it takes, not of anything left to fix here.

A different test each time is contention, not a slow test, and the cause sits in `scripts/check.ps1`, which is
the owner's. It is parked as **Q1** and blocks no task. What this goal could do about its own share, it did:
`EngineTrailTests` now writes the reduced trail **once** for the whole fixture instead of once per test, so
the fast tier's trail tests went from 17-63 ms to 0-26 ms, and the four tests that must fold the set a second
time (the three named cultures, the culture whose numbers read differently, and two runs in one process)
moved to the slow tier, where `check.ps1 -Full` and every CI job still run them on all three OSes. A8 is
amended to say so.

### Notes for review, with their reasons

- `.github/workflows/ci.yml`: the `check` matrix gained a `trail` label per leg (the platform and build each
  file is named for), two steps and an upload per leg; `native-aot` gained two steps and an upload; and the
  `compare-trails` job was added. This is the task (goal.md, *Scope*, In), and `.github/` is open to agents.
- `.github/compare-trails.ps1`: new - the comparing job's verdict, in a file so its own failures can be
  tested (A10).
- `tests/Economicon.Cli.Tests/EngineTrailTests.cs`: four tests moved to the slow tier and the trail cached,
  for the contention above. Nothing was deleted, skipped or loosened; every one still runs in
  `check.ps1 -Full` and in every CI job.

### Follow-ups noticed (not tasks)

- `compare-trails.ps1` reports the first differing line of each file against the reference, which is what
  goal.md asks for. It does not say whether two non-reference files differ from each other in the same place,
  which would tell a reader "all three OSes agree and only the native build moved" at a glance. One extra line
  of output; worth it only if a real mismatch ever makes it tedious.
- The comparing job names the expected count (4) and the reference file. Both are goal.md's own rules, so they
  are policy in the workflow rather than knowledge in the script; a fifth platform would be one number and one
  matrix leg.

### The green run that closes T4

Run **48267060901** on `goal/m1-ci-hash-compare` at commit `26e9f75`:
https://github.com/tgg12321/economicon/actions/runs/48267060901 - **all five jobs green**, which is the last
criterion T4 was waiting on:

| Job | Result | Producing step's own time | Budget |
|---|---|---|---|
| `check (windows-latest)` | success | **3.2 s** | 60 s |
| `check (ubuntu-latest)` | success | **4.9 s** | 60 s |
| `check (macos-latest)` (ARM64) | success | **7.9 s** | 60 s |
| `native-aot` (published native `econ`) | success | **4.2 s** | 60 s |
| `compare-trails` | success | - (job duration **10 s**) | none |

The slowest platform used 13.2% of the 60 s budget. The comparing job downloaded four artifacts and compared
them with the Linux x64 file as the reference:

```
Trails in /home/runner/work/_temp/trails :
  trail-linux-x64-aot.txt  322195 bytes  sha256 CCE136DF082AAC4D0C9BE2C55F7A4D60A65773D415DF09C0D5044D94A227C1CD
  trail-linux-x64.txt      322195 bytes  sha256 CCE136DF082AAC4D0C9BE2C55F7A4D60A65773D415DF09C0D5044D94A227C1CD
  trail-macos-arm64.txt    322195 bytes  sha256 CCE136DF082AAC4D0C9BE2C55F7A4D60A65773D415DF09C0D5044D94A227C1CD
  trail-windows-x64.txt    322195 bytes  sha256 CCE136DF082AAC4D0C9BE2C55F7A4D60A65773D415DF09C0D5044D94A227C1CD
Comparing every other trail against trail-linux-x64.txt (sha256 CCE136DF...).
  trail-linux-x64-aot.txt is the same bytes.
  trail-macos-arm64.txt is the same bytes.
  trail-windows-x64.txt is the same bytes.
All 4 trails are the same bytes.
```

That is the same 322,195 bytes and the same SHA-256 the Release build writes in this worktree, so Windows
against Linux against macOS ARM64 against NativeAOT all agree to the byte, and the file survived the zip round
trip unchanged (`download-artifact@v8` also verified each artifact's digest against the server's:
`digest-mismatch: error`).

The three red runs before it were the `PublicApiGateTests` contention parked as **Q1**, on a different test each
time and never on this goal's code; this run shows the flake is intermittent, not a thing left to fix here. The
fast check in this worktree at the same commit: `GREEN in 7.9s` (build 2.0s, fast tests 5.0s, guard scan 0.9s).

I read the whole of T4's diff against `main` in this session (`.github/workflows/ci.yml` and
`.github/compare-trails.ps1`) rather than trusting the earlier entry: the `include` legs name each trail, the
producing step runs the branch's own Release build after main's gate, every upload sets `if-no-files-found:
error`, the comparing job is `needs: [check, native-aot]` with `if: ${{ !cancelled() }}` so a failed producer
cannot skip it into a vacuous green, and no step of it may fail. `compare-trails.ps1` holds no list of sections
and no list of files; it was re-read for out-of-range and empty-reference behaviour (an empty or prefix file
reports at the byte the shorter one ran out at, and does not throw).

T4 passes.

## 2026-12-09 - T5: the random-draw, ID-key and allocator sections, added through the one input

The proof of outcome 5, one lane before `m1-acceptance` needs it: three sections were added to the trail and
**no line of the comparing job changed**. The fast check is green (`GREEN in 11.8s`: build 7.0s, fast tests
3.9s, guard scan 0.8s). The task's slow tests are green in Release (`HashTrailCommandTests` and
`EngineTrailTests` 37 of 37, `EconProcessTests` 5 of 5).

### The one-input proof

The commit that adds the three sections, `8ab497e`:

```
 src/Economicon.Cli/AllocatorScript.cs          |  87 +++++++++++++++
 src/Economicon.Cli/EngineTrail.cs              |   6 +
 src/Economicon.Cli/IdKeys.cs                   |  54 +++++++++
 src/Economicon.Cli/RandomRows.cs               |  65 +++++++++++
 src/Economicon.Cli/TrailInputs.cs              |  17 +++
 tests/Economicon.Cli.Tests/EngineTrailTests.cs | 148 +++++++++++++++++++++++++
 6 files changed, 377 insertions(+)
```

`git diff -- .github/` over the whole task: empty. The workflow still hands the verb one word (`engine`), the
four producing steps are the steps T4 wrote, and `compare-trails.ps1` compares whatever arrived. The six lines
of `EngineTrail.cs` are the whole wiring: three entries in `Sections()`, the array T1 chose as the one place a
section is declared. That is exactly the change `m1-acceptance` makes for `engine:core-load`.

### What the trail writes now

`econ hash-trail engine --out <file>` from the Release build: **5,820 lines, 410,715 bytes (0.392 MB) in
4.7 s** on the owner's PC (the owner's PC with other agents running), against the 1 MB bound and the 60 s
budget - T1's sizing program predicted 411,930 bytes, so the real writer came in 1,215 bytes under its
estimate. Per section: 2,064 `engine:fixed64`, 2,838 `engine:dmath`, 774 `engine:rng-draws`, 14
`engine:id-keys`, 130 `engine:entity-ids`. Looked at through the CLI, not only through the tests:

```
engine:rng-draws entity-next-bits 8000000000000000 7fffffffffffffff 0000000000000072 ok 1e4313b4ee2002a6
engine:rng-draws entity-next-long 00000000ffffd670 ffffffffffffffff 0000000100000001 refused -
engine:rng-draws entity-next-fraction 8000000000000000 7fffffffffffffff 0000000000000072 ok 000000001e4313b4
engine:rng-draws chunk-next-fraction fold 250000 bdbb26ddaf39c059
engine:id-keys key my_pack-2.0:some.name_1-x ok 5a44065b6bf19152
engine:id-keys key fold 13 d16cad33c3103829
engine:entity-ids allocate 00000000 ok 0000000100000000
engine:entity-ids remove 00000002 ok 0000000100000000
engine:entity-ids allocate 00000003 ok 0000000300000000
engine:entity-ids allocate fold 125033 3519092c351e3dde
engine:entity-ids remove fold 124967 fc51cc36b217281b
```

Three things worth reading off those lines. The fraction's value is the top half of the bits value on the line
above it, which is what `NextFraction` is. The allocator hands slot 0 back with its reuse counter at 3 after
its first ID was removed at 2, which is the reuse rule `m1-rng-ids` recorded. And the two fold counts sum to
250,000, the script's steps.

**The ID-key fold is the constant `RandomFingerprintTests` already pins.** The section folds to
`d16cad33c3103829`, and that test asserts `0xD16C_AD33_C310_3829` for the same list. That constant was
computed by a second implementation in another language (`tmp/t8/reference.py`,
`work/m1-rng-ids/progress.md`), so this section agreeing with it is three things agreeing - this code, the
engine's own fingerprint test, and a reference implementation - rather than this code repeating itself. The
other sections' folds have no such twin: their input counts differ from the million the fingerprint tests
fold, by T1's decision.

`grep -c $'\r'`: 0. Two `econ` processes writing two paths: the same SHA-256
(`6210FEB7EC8C6C582024D113BC4824D4B1CBFE15E8D866C09B918535AD582FC6`), and the same hash again after the
refactor that tidied `TrailInputs`, which is how I checked the tidy moved no byte.

### Evidence per acceptance criterion

| Criterion | Test |
|---|---|
| Every draw kind from `ForEntity` and `ForChunk`, refusals as outcomes | `Section_HoldsEveryOperationTheFingerprintTestsFoldExceptTheOneGivingADouble(engine:rng-draws)`, `Section_WritesAFailureAsItsOutcomeWordAndNoValue(engine:rng-draws)` (its one failure is `refused`), `Section_GivesEachOperationItsSampleLinesAndOneFoldLineNamingTheInputCount(engine:rng-draws)` |
| `NamespacedId.Key` for the fixed list, as its own section | `IdKeys_HoldsALineForEveryIdOfTheFixedList_CarryingTheKeyNamespacedIdGives` (every ID, in order, with the key `NamespacedId` gives it, and the fold line naming the count) |
| The allocator's IDs over a fixed script, as another | `EntityIds_HoldsTheIdsAFreshAllocatorHandsOutAndTakesBack_InScriptOrder` (the section's lines replayed against a real `EntityIdAllocator`: every allocation is the ID it hands out at that step, every removal is one it will take back), `EntityIds_FoldsAllocationsAndRemovalsApart_OverEveryStepOfTheScript` |
| The coverage test extended, and red when one is left out | the coverage test above, run per section, and `Trail_HoldsEverySectionTheEngineDeclares_InTheOrderTheyAreDeclaredIn`. Seen red: with the fraction row dropped from both streams, `Missing (2): < "entity-next-fraction", "chunk-next-fraction" >`; with `engine:id-keys` dropped from `Sections()`, `Expected: "engine:id-keys" But was: "engine:entity-ids"` (4 of 25 red) |
| One input, no line of the comparing job | the diff above, and `git diff -- .github/` empty |
| Still at most 1 MB, no `\r`, the same bytes twice | `HashTrail_OverTheWholeInputSet_WritesNoCarriageReturnAndStaysInsideTheBound`, `HashTrail_RunTwiceInOneProcess_WritesTheSameBytes`, `Trail_HoldsNoCarriageReturn` |
| Two processes, under every tested culture | `EconProcessTests.HashTrail_WrittenByTwoProcesses_IsTheSameBytes`, `Trail_UnderACulture_IsTheSameBytesAsUnderTheInvariantOne` (`en-US`, `de-DE`, `tr-TR`) and `Trail_UnderACultureWhoseNumbersReadDifferently_...` |
| CI green with the four files byte-identical | below |

### Decisions and assumptions

Three choices this task settled, each in questions.md in full: the span the draw rows take is the pair itself,
so both ends are on the line and the draw's one refusal is in the trail (**A11**); the allocator's two actions
are folded apart with their own counts (**A12**); and the `EntityId` overload of `ForEntity` gets no rows,
closing T1's follow-up as a no (**A13**).

Nothing here needed a decision record of the *Decide with evidence* kind: T1 settled the command, the trail's
form, the input recipe and the section names with its sources, and this task only declared three more sections
through them. The three assumptions above are the choices T1 left to the section that needed them.

### Notes for review

None added. This task changed no settings file, no workflow, no golden file and no declared public API: the
three new types are in `Economicon.Cli`, which declares no public API file. The notes the gate still lists
(`.github/compare-trails.ps1`, `.github/workflows/ci.yml`, `src/Economicon.Core/PublicAPI.Unshipped.txt`) are
T2's and T4's, with their reasons in those entries.

### Follow-ups noticed (not tasks)

- `RandomSource.ForEntity`'s `EntityId` overload hands its ID's bits to the `long` one in a single cast. A13
  keeps it out of the trail; a test in `Economicon.Core` asserting the two overloads agree would cover that
  cast for nothing, and belongs in a later goal.
- `AllocatorScript`'s script never reaches the allocator's two refusals (a full world, a spent slot) on
  purpose, as `RandomFingerprintTests`' script does not: `EntityIdAllocatorLimitTests` covers them. If a later
  trail wanted them as outcomes, the script would need a step kind that asks for what the allocator refuses.

### The green run that closes T5

Run **48279993394** on `goal/m1-ci-hash-compare` at commit `892a453`:
https://github.com/tgg12321/economicon/actions/runs/48279993394 - **all five jobs green**, with the trail now
carrying the random and ID sections:

| Job | Result | Producing step's own time | Budget |
|---|---|---|---|
| `check (ubuntu-latest)` | success | **6 s** | 60 s |
| `check (windows-latest)` | success | **6 s** | 60 s |
| `check (macos-latest)` (ARM64) | success | **12 s** | 60 s |
| `native-aot` (published native `econ`) | success | **5 s** | 60 s |
| `compare-trails` | success | - (job duration **9 s**) | none |

The slowest platform used 20% of the 60 s budget, up from 13.2% at T4 - the three new sections cost macOS
about 4 s. The comparison:

```
Trails in /home/runner/work/_temp/trails :
  trail-linux-x64-aot.txt  410715 bytes  sha256 6210FEB7EC8C6C582024D113BC4824D4B1CBFE15E8D866C09B918535AD582FC6
  trail-linux-x64.txt      410715 bytes  sha256 6210FEB7EC8C6C582024D113BC4824D4B1CBFE15E8D866C09B918535AD582FC6
  trail-macos-arm64.txt    410715 bytes  sha256 6210FEB7EC8C6C582024D113BC4824D4B1CBFE15E8D866C09B918535AD582FC6
  trail-windows-x64.txt    410715 bytes  sha256 6210FEB7EC8C6C582024D113BC4824D4B1CBFE15E8D866C09B918535AD582FC6
All 4 trails are the same bytes.
```

The same 410,715 bytes and the same SHA-256 the Release build writes in this worktree. So the random draws,
the ID keys and the allocator's IDs come out the same on Windows x64, Linux x64, macOS ARM64 and the
NativeAOT publish - the two things `m1-rng-ids` built, now compared across machines rather than each machine
against a constant.

**The run before it was red on Q1, and the comparison refused the vacuous green again.** Run 48278145710 (the
code commit) lost the macOS leg to
`PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
whose nested fast gate measured `ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile` at 1.3 s against the 1 s
limit - another lane's test, the fourth platform this flake has appeared on, and the same cause parked as
**Q1**. Its three arrived trails were all 410,715 bytes with SHA-256 `6210FEB7...`, and the comparing job
still went red:

```
Expected 4 trail files, 3 arrived: trail-linux-x64-aot.txt, trail-linux-x64.txt, trail-windows-x64.txt
```

**The new sections cost the fast tier nothing.** The fixture writes the reduced trail once (T4's change), and
the slowest fast test of `EngineTrailTests` in Release is 22 ms (`Trail_HoldsNoCarriageReturn`); the three new
fast tests are 21, 9 and 6 ms. So nothing here adds to Q1's contention.

I read the whole of T5's diff in this session. The three new files write their lines through the `HashTrail`
they are handed, so no `TextWriter` and no platform newline reaches them; every number goes out as hex or an
invariant decimal count; the allocator's section allocates one `EntityId[256]` and one allocator per run and
nothing per step, which is not a tick path but costs nothing either way; and `TrailInputs.StepAt` starts past
the bound stream's words, so no word of the input set serves two purposes. The one thing I changed after
first green was where two constants and `StepAt` sit in `TrailInputs` (they had orphaned the edge table's
comment); the trail's SHA-256 was the same before and after, which is how I know the tidy moved no byte.

T5 passes.

## 2026-12-09 - T6: the comparison proved red, on a throwaway branch with two deliberate lines

The comparing job has now been seen going red on a real difference, with every producing step green. The
throwaway branch is **`throwaway/m1-trail-drift`** (for the owner to delete; never merged), and its run
**48288804655** is the proof: the three OS jobs and the NativeAOT job green, `compare-trails` red, naming all
three files that differ from the reference and the line each differs at.

No line of the goal branch's own code changed in this task: the drift lives on the throwaway branch only.

### The throwaway branch

Two commits, taken from `main` (why: **A14** in questions.md - main's gate reads any change to a goal's
statement file on a branch not named for that goal as an owner's file changed, so a branch taken from
`goal/m1-ci-hash-compare` is red before a line of the trail is written):

| Commit | What |
|---|---|
| `24fcd7a` | `chore: carry the goal's trail code onto a throwaway branch` - this goal's `src/`, `tests/` and `.github/` exactly as the goal branch has them, without `work/` |
| `4f30047` (was `d6f8a7d`, then two empty re-run commits) | `chore: make the trail differ per OS and per build on purpose` - the deliberate difference below |

The deliberate commit's whole diff:

```diff
diff --git a/src/Economicon.Cli/BuildStamp.cs b/src/Economicon.Cli/BuildStamp.cs
new file mode 100644
--- /dev/null
+++ b/src/Economicon.Cli/BuildStamp.cs
@@ -0,0 +1,42 @@
+// SPDX-License-Identifier: AGPL-3.0-only
+
+using System.Runtime.CompilerServices;
+using Economicon.Core;
+
+namespace Economicon.Cli;
+
+/// <summary>
+/// A deliberate drift, on the throwaway branch <c>throwaway/m1-trail-drift</c> only
+/// (work/m1-ci-hash-compare, T6): a section of two lines whose bytes are not the same everywhere - the OS the
+/// trail was written on, and whether the code was compiled ahead of time - so the comparing job in CI has a
+/// real difference to find and name. It is declared where the verb writes the trail and not in
+/// <see cref="EngineTrail"/>, because the engine's sections are the engine's results and these two are not.
+/// Never merged.
+/// </summary>
+internal static class BuildStamp
+{
+    internal static HashTrailSection Section { get; } =
+        new($"{EngineTrail.Name}:build-stamp", WriteTo);
+
+    private static void WriteTo(HashTrail trail)
+    {
+        // The OS line first, so a trail written on another OS differs at it and the native build's trail -
+        // Linux, like the reference - differs first at the line below.
+        trail.Line("os", OsName(), "ok", "-");
+        trail.Line("build", IsCompiledAheadOfTime ? "aot" : "jit", "ok", "-");
+    }
+
+    // False in the NativeAOT publish and true on the regular runtime: the one difference between the two
+    // builds of the same code on the same machine.
+    private static bool IsCompiledAheadOfTime => !RuntimeFeature.IsDynamicCodeCompiled;
+
+    private static string OsName()
+    {
+        if (OperatingSystem.IsWindows())
+        {
+            return "windows";
+        }
+
+        return OperatingSystem.IsMacOS() ? "macos" : "linux";
+    }
+}
diff --git a/src/Economicon.Cli/HashTrailCommand.cs b/src/Economicon.Cli/HashTrailCommand.cs
@@ -63,7 +63,10 @@ private static int Write(string trail, string path, TextWriter output, TextWrite
         try
         {
             using var file = File.Create(path);
-            HashTrail.Write(file, EngineTrail.Sections());
+
+            // The throwaway branch's deliberate drift, last so the engine's own sections keep their bytes
+            // (work/m1-ci-hash-compare, T6). Never merged.
+            HashTrail.Write(file, [.. EngineTrail.Sections(), BuildStamp.Section]);
             bytes = file.Length;
         }
         catch (IOException failure)
```

Both lines come from `Economicon.Cli`, which sets no `EconomiconSimTier`, so no banned-API rule applies to
either the OS query or the ahead-of-time query. The OS line is first on purpose: a trail written on another
OS then differs at it, and the native build's trail - written on Linux, like the reference - matches it and
differs first at the build line, so each file's first differing line names the thing that actually moved.

### The run that closes T6

Run **48288804655** on `throwaway/m1-trail-drift` at `4f30047`:
https://github.com/tgg12321/economicon/actions/runs/48288804655

| Job | Result | `check.ps1 -Full` | Producing step |
|---|---|---|---|
| `check (windows-latest)` | success | success | `Write the hash trail` success |
| `check (ubuntu-latest)` | success | success | `Write the hash trail` success |
| `check (macos-latest)` (ARM64) | success | success | `Write the hash trail` success |
| `native-aot` | success | - | `Write the hash trail from the native binary` success |
| `compare-trails` | **failure** | - | - |

So all four producing steps are green and main's full gate is green on all three OS jobs: the deliberate
lines break no coverage, golden, line-ending or same-bytes test. What the comparing job's log named:

```
Trails in /home/runner/work/_temp/trails :
  trail-linux-x64-aot.txt  410782 bytes  sha256 9BCC4FBA3617D319081C218379971B5BBC87988A76AA8E76E336C2FE7BB7C19C
  trail-linux-x64.txt      410782 bytes  sha256 8F3C188EE9565E5C76CCCD0281D1BCD8FEA22E6DDCF0DC37F51E4EBFAC6D68A2
  trail-macos-arm64.txt    410782 bytes  sha256 450AC7B4ABD4F8886217CDAB2E69D61AA653139E7CC0BFE77A3D5E5B9D644FF5
  trail-windows-x64.txt    410784 bytes  sha256 CE260AFED8C7CB29ACE8213C16B9D3D3EEC380837FCCB52EBAB530562BB20989
Comparing every other trail against trail-linux-x64.txt (sha256 8F3C188EE...).

The hash trails do not agree:
  trail-linux-x64-aot.txt differs from trail-linux-x64.txt at line 5822, byte 410773.
    trail-linux-x64.txt has : engine:build-stamp build jit ok -
    trail-linux-x64-aot.txt has : engine:build-stamp build aot ok -
  trail-macos-arm64.txt differs from trail-linux-x64.txt at line 5821, byte 410737.
    trail-linux-x64.txt has : engine:build-stamp os linux ok -
    trail-macos-arm64.txt has : engine:build-stamp os macos ok -
  trail-windows-x64.txt differs from trail-linux-x64.txt at line 5821, byte 410737.
    trail-linux-x64.txt has : engine:build-stamp os linux ok -
    trail-windows-x64.txt has : engine:build-stamp os windows ok -
```

Four files arrived, so the count check passed and the job went red on the bytes alone. Three things read off
that log. The per-OS line is caught twice over, once against Windows and once against macOS ARM64, and the
Windows file is two bytes longer because "windows" is two characters longer than "linux" - a length
difference the comparison does not care about, because it reports the first differing byte and not a size.
The native build's file is the same length as the reference and still red, which is the case a size check
would have missed. And every line the log quotes names `build-stamp`: the first differing line points at
what moved without anyone opening the file.

### The two runs before it, and what they showed anyway

Both lost the Windows leg to **Q1** (the parked contention: the nested fast gate inside `PublicApiGateTests`
measured another lane's `ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile` at 2.1 s and 1.6 s against the 1 s
limit), so Windows never reached its producing step and three trails arrived instead of four:

- run 48285426637 (`d6f8a7d`): https://github.com/tgg12321/economicon/actions/runs/48285426637
- run 48286457573 (`08c2dcc`, an empty re-run commit): https://github.com/tgg12321/economicon/actions/runs/48286457573

Both were red on the comparison, and both named the aot and macOS differences exactly as above **plus**
`Expected 4 trail files, 3 arrived: ...`. That is T4's missing-file rule firing on a real missing file rather
than in a test, on the way to the run that closes this task.

### Evidence per acceptance criterion

| Criterion | Evidence |
|---|---|
| A throwaway branch, its own name, never merged, adding one line that differs per OS and one that differs between the regular and the NativeAOT build, from outside the tier L assemblies | `throwaway/m1-trail-drift`, the diff above, `src/Economicon.Cli` (no `EconomiconSimTier`) |
| Four producing steps green, comparing job red, its log naming each differing file and its first differing line | run 48288804655, the step table and the log above |
| Main's `check.ps1 -Full` green on all three OS jobs: coverage, golden, line-ending and same-bytes tests all pass | the `Check (full), with main's gate` step is success in all three jobs of run 48288804655 |
| The throwaway commit's diff and the branch's name in progress.md, for the owner to delete | above, and the summary's *Before you merge* at finish |

Local evidence before the branch was pushed: the fast gate on the throwaway branch `GREEN in 66.8s`; the
trail's slow tests in Release green (`HashTrailCommandTests` and `EngineTrailTests` 37 of 37,
`EconProcessTests`, `CompareTrailsTests` and `CiWorkflowTests` 13 of 13); and the Release `econ` wrote
410,784 bytes with no `\r`, ending

```
engine:entity-ids remove fold 124967 fc51cc36b217281b
engine:build-stamp os windows ok -
engine:build-stamp build jit ok -
```

which is the Windows value of the per-OS line, seen locally before CI ever ran it.

### Why the drift is declared where the verb writes the trail

Not in `EngineTrail.Sections()`, for two reasons. It is not one of the engine's results, and the test that
pins the engine's list of sections (`Trail_HoldsEverySectionTheEngineDeclares_InTheOrderTheyAreDeclaredIn`)
would have gone red on a sixth section - which is the test goal.md asks the deliberate lines to leave alone.
Declaring it at the one call site that writes the file keeps every test that reads `EngineTrail.Sections()`
looking at the engine's five sections, exactly as on the goal branch, and still puts the two lines in the
file CI compares. Recorded as **A14**.

### A stray empty commit on this branch

`d9c00fd` ("chore: run CI again for the deliberate difference") is an empty commit that landed here by
mistake: the branch switch it was meant to follow had been refused for an uncommitted file, and the commit
went to the goal branch instead. It is already pushed, and removing it would need a force push, which is not
allowed, so it stays: it changes no file, and its CI run (48286403078) is green. The two matching empty
commits on the throwaway branch were deliberate - they are how a run is started again without `gh run rerun`,
which is outside the allowed `gh` set.

### Notes for review

None added. This task changed no settings file, no workflow, no golden file and no declared public API on the
goal branch; the throwaway branch's two commits are never merged. The notes the gate still lists
(`.github/compare-trails.ps1`, `.github/workflows/ci.yml`, `src/Economicon.Core/PublicAPI.Unshipped.txt`) are
T2's and T4's, with their reasons in those entries.

### Follow-ups noticed (not tasks)

- Q1's contention cost this task two full CI runs (about 20 minutes of runner time) on Windows alone, and it
  has now appeared on all four legs. Whatever the owner answers, it is the one thing making a goal branch's
  runs unreliable.
- The comparing job reports each file against the reference, so the per-OS difference is listed twice (once
  for Windows, once for macOS) while its cause is one line. T4's follow-up about saying "these two agree with
  each other" would have turned those two entries into one; this run is the first real evidence that it would
  read better, and it is still one extra line of output.

T6 passes.

## 2026-12-09 - T7: the mod's own section, the `--json` summary, and the gate in the game repo

The verb takes `--json` and prints one object - the trail, the file it wrote and, per section, its name, its
line count and the fold of its own bytes - and `Program.Run` takes the sections a mod declared, as it already
takes a mod's benchmark scenarios. `testmods/TestMod` declares `testmod:widgets` through
`HashTrailSection`, the same declaration `EngineTrail` uses, and nothing in the engine knows it exists.

### What was built

- `TrailSummary` (`src/Economicon.Cli/TrailSummary.cs`) reads the written file back and gives one
  `TrailSectionSummary` per section: its name, its lines and FNV-1a 64 over its own bytes, as the 16 hex
  digits the trail's fold lines use. Every line of a trail names its section first, so the file alone says
  where a section starts and ends (A15).
- `HashTrailCommand` takes `--json` and the sections handed in, writes them after `EngineTrail.Sections()`,
  and ends the summary's line with the one byte the program writes - as `econ info --json` does - instead of
  the writer's newline. Its plain line now ends the same way.
- `TrailSummary` is in `EconJsonContext`, so the published native `econ` serializes it without reflection.
- `Program.Run(args, output, error, params ReadOnlySpan<HashTrailSection> sections)`: the overload a mod's
  section comes in through until the mod loader exists (M6), beside the one `bench` has for scenarios.
- `testmods/TestMod/WidgetTrail.cs` writes two rows over eight fixed batch sizes: what one widget costs in
  the batch (`Fixed64` raw bits) and what the batch earns (money in minor units), both through
  `WidgetPricing`, the mod's own code over `Economicon.Core`'s public API.

### No new public engine type, and no engine file that names the mod

`HashTrail` and `HashTrailSection` were declared public in `src/Economicon.Core/PublicAPI.Unshipped.txt` in
T2, exactly so the contract a mod depends on would not change under it halfway through the goal (A7), so T7
adds no line to that file. `TrailSummary` and `TrailSectionSummary` are `Economicon.Cli` types, which has no
declared API surface; they are public for the same reason `TrailRow` and `EngineTrail` are, so the tests can
reach them.

No engine project references `TestMod` (`grep -rn TestMod src/*/*.csproj` prints nothing), and no engine file
names the mod's section. Two engine files do carry the string `testmod:pricing`
(`src/Economicon.Cli/IdKeys.cs:33`, `src/Economicon.Cli/RandomRows.cs:21`): those are the fixed ID list and
the system names `RandomFingerprintTests` on `main` already folds, copied in T5 as input data for the ID-key
and draw sections. They are names of the shape a pack brings, not a reference to the mod - the engine's trail
is the same with the mod's project deleted.

### Evidence per acceptance criterion

1. *The mod's section, through the same declaration, handed in in-process.* `WidgetTrail.Section()` returns a
   `HashTrailSection`; `TestModTrailTests.Section_TheModsOwn_IsNamedInTheModsOwnPack` and
   `HashTrail_HandedTheModsSection_WritesItAfterTheEnginesAndSummarizesItWithThem` (slow: it runs the verb
   over the whole input set through `Program.Run`).
2. *Its section is in the trail, its lines end with `\n` alone, and the engine's bytes do not move.*
   `Section_TheModsOwn_WritesEveryLineUnderItsOwnNameAndEndsItWithALineFeedAlone` and
   `Trail_WithTheModsSectionAdded_LeavesEveryEngineSectionsBytesUnchanged` (fast, over the reduced input set:
   the bytes before the mod's first line are byte for byte the trail without it).
3. *`--json`.* `HashTrailJsonTests` runs the verb once for the whole fixture, through a writer whose
   `NewLine` is `\r\n`, and reads that one run five ways: the object names the trail and the file
   (`..._NamesTheTrailAndTheFileItWrote`), the five sections come in writing order
   (`..._AreTheEnginesInTheOrderTheyWereWritten`), their line counts add up to every line feed in the file
   (`..._AddUpToEveryLineOfTheFile`), each fingerprint is 16 hex digits and no two are alike
   (`..._IsSixteenHexDigitsOfItsOwn`), and the line ends `}\n` with no `\r` anywhere
   (`..._EndsWithALineFeedAloneThroughAWriterThatWouldEndItWithTwo`). `TrailSummaryTests` fold two handcrafted
   sections against numbers computed by a reference of its own (`tmp/t7/fold.py`: FNV-1a 64 over the bytes),
   and cover the two refusals - a last line with no line feed, and a line that names no section. The usage
   case `hash-trail engine --json` with no `--out` is still exit 2.
4. *Source-generated JSON, native build green.* `[JsonSerializable(typeof(TrailSummary))]` in
   `EconJsonContext`; the `native-aot` job's run is below.
5. *The game repo's gate.* Below.

### What I looked at, not only the tests

A Release build of `econ`, run from this worktree:

```
dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll hash-trail engine --out "$env:TEMP/trail-look.txt" --json
{"trail":"engine","path":"C:\\Users\\Trenton\\AppData\\Local\\Temp/trail-look.txt","sections":[
 {"section":"engine:fixed64","lines":2064,"fingerprint":"0d6aebfa1d729f4d"},
 {"section":"engine:dmath","lines":2838,"fingerprint":"bca262d9c4ae1328"},
 {"section":"engine:rng-draws","lines":774,"fingerprint":"955831eb73fd9857"},
 {"section":"engine:id-keys","lines":14,"fingerprint":"3fa3a675626202b4"},
 {"section":"engine:entity-ids","lines":130,"fingerprint":"95f267c839fbac71"}]}
```

(printed as one line; wrapped here). Redirected to a file by the shell on Windows
(`econ ... --json > summary.txt`), the summary is 471 bytes with no carriage return and byte 10 last, so the
line ending survives a real redirect and not only the test's writer. The file: 410,715 bytes of the 1 MB bound, 0 carriage returns, 5,820
lines. The verb took 2.96 s plain and 3.10 s with `--json` on the owner's PC, so reading the file back and
folding it costs about 0.14 s - 19 times inside the 60 s a CI job is given.

### Gates

- `pwsh -NoProfile -File scripts/check.ps1`: `build 5.5s`, `tests (fast) 4.3s`, `guard scan 1.0s`,
  `GREEN in 10.8s`.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree, on this task's code:
  `build 7.1s`, `tests (all) 81.7s`, `guard scan 1.0s`, `GREEN in 89.9s` (the owner's game was not running;
  T9 records the figure the summary compares against T2's "before").
- The new and changed tests in Release, slow tier included:
  `dotnet test tests/Economicon.Cli.Tests -c Release --filter
  "FullyQualifiedName~HashTrailCommandTests|FullyQualifiedName~TestModTrailTests|FullyQualifiedName~TrailSummaryTests"`
  gave `Failed: 0, Passed: 27, Skipped: 0, Total: 27, Duration: 22 s`.
- **tradegame-game against this worktree.** Environment variable `EngineRoot` =
  `C:/Users/Trenton/source/repos/economicon--m1-ci-hash-compare/`, working directory `../tradegame-game`
  (`main`, `89dfc51`): `pwsh -NoProfile -File scripts/check.ps1 -Full` gave `build 5.2s`, `tests (all) 2.1s`,
  `guard scan 0.1s`, `GREEN in 7.4s`, exit 0. `git -C ../tradegame-game status --porcelain` printed nothing
  before and after. Its `src/Game/bin/Release/net10.0/Economicon.Core.dll` contains `HashTrailSection`, so it
  is this worktree's engine.

### Notes for review

None added by this task: no settings file, no workflow, no golden file and no declared public API file
changed. The three notes the gate still lists are T2's and T4's, with their reasons in those entries.

### Follow-ups noticed (not tasks)

- A mod's section can only be handed in in-process, so the trail the CI jobs compare holds the engine's
  sections alone. That is what M6's mod loader changes; nothing in this goal needs it.
- `TrailSummary.Of` folds a byte at a time. At 410 KB that is 0.14 s and invisible; if a trail ever grew to
  the full 1 MB on a slower runner it would still be a fraction of a second, so no measurement asks for more.

### The first run was red, and what it cost the slow tier

Run **48292184918** on `94265d9` (https://github.com/tgg12321/economicon/actions/runs/48292184918):
`native-aot` and `check (ubuntu-latest)` green, `check (windows-latest)` and `check (macos-latest)` red, and
`compare-trails` red behind them because a job that never reached its producing step uploads no file.

- Windows is **Q1** to the letter: the inner fast run inside `PublicApiGateTests` failed with
  `ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile: took 1.5s; fast tests must take <= 1s` - a baseline-file
  test this goal never touched, and the same test Q1's context already records for Windows.
- macOS was mine to answer for. `HashTrail_WrittenByTwoProcesses_IsTheSameBytes` (a quality test that runs
  `econ hash-trail` as a child process with a 30 s timeout) timed out, on a runner whose slow tier took
  352.7 s. The producing step on macOS takes 7.9 s in a green run (T4's table), so the 30 s was not close
  until something crowded it: this task's first commit added **four** full-trail writes to the slow tier (one
  per `--json` test, plus the mod's), nearly doubling the five that were there.

So the `--json` tests now share one run per fixture (`HashTrailJsonTests`, `[OneTimeSetUp]`), which puts the
task's added cost at **two** trail writes - the fixture's and the mod's - and keeps every assertion. Nothing
was loosened: the quality test's 30 s timeout, the fast tier's 1 s rule and every assertion are as they were.
The second run is below.

### The run after it

Run **48294199059** on `a5b580e` (https://github.com/tgg12321/economicon/actions/runs/48294199059).
`native-aot` is **green**, which is this task's own CI criterion: the published native `econ` serializes the
`--json` summary through the source-generated context and the job that publishes and runs it passes.

### The fast test that was too slow for the fast tier

Run **48294707111** on `d3bcbd4` (the same code, this entry added):
https://github.com/tgg12321/economicon/actions/runs/48294707111 - `native-aot` and `check (macos-latest)`
green, `check (windows-latest)` red on Q1's `ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile: took 1.5s`
again, and `check (ubuntu-latest)` red on a test of mine:

```
Trail_WithTheModsSectionAdded_LeavesEveryEngineSectionsBytesUnchanged: took 1.1s / 1.6s;
fast tests must take <= 1s.
```

It wrote the reduced input set (1,024 inputs a row) twice - once without the mod's section and once with it -
which is fine on the owner's PC and over the rule inside the inner fast runs `PublicApiGateTests` makes. What
the test asks of the trail (that a section added after the engine's moves none of their bytes) holds whatever
each row folds over, so it now writes **16 inputs a row with 4 sample lines**: 5 ms locally, down from about
190 ms, with the same two assertions. Nothing was marked slow to get green and no assertion was dropped.

### The green runs

- Run **48294199059** on `a5b580e` - this task's code, before the entry above was written:
  https://github.com/tgg12321/economicon/actions/runs/48294199059 - **all five jobs green**
  (`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `compare-trails`).
  So the four trails are byte-identical with the mod's code in the tree: a section handed in in-process
  changes nothing CI compares, which is the other half of outcome 7.
- Run **48295997567** on `1c16cf0`, the branch's head with the fast test folding 16 inputs a row:
  https://github.com/tgg12321/economicon/actions/runs/48295997567 - **all five jobs green** again.

Two green runs in a row on the branch, so the only reds this task saw were Q1's contention (twice, on a test
this goal never touched) and the one fast test of mine that cost too much, now 5 ms.

T7 passes.

## 2026-12-09 - T8: the nightly benchmark workflow, and a complete run before it is on `main`

What it does: `.github/workflows/nightly.yml` runs once a night (09:20 UTC), can be started by hand, and
runs on a push to `nightly-try/**`. It checks out with `fetch-depth: 0`, resolves the commit to judge
against, builds the head commit in Release and runs `econ bench engine --against <commit> --json` on one
Ubuntu runner, printing the report in the log and uploading it with the commit beside it.

`.github/comparison-commit.ps1` is the part with a decision in it, and it is a file of its own for the reason
A10 gives for `compare-trails.ps1`: the job's own logic is then run by the test suite, not only by a push.
`ComparisonCommitTests` drives it five ways over a history whose dates the test chose (`GitHistory`).

### Decision: how the commit to judge against is found (T8, 2026-12-09)

**Options:**
- *From git's log of where a branch pointed* (`main@{24 hours ago}`). gitrevisions, read in this session, on
  `[<refname>]@{<date>}`: it "specifies the value of the ref at a prior point in time", "This suffix may only
  be used immediately following a ref name and the ref must have an existing log (*$GIT_DIR/logs/ref*)", and
  "Note that this looks up the state of your **local** ref at a given time". A CI checkout's local log holds
  one entry - the checkout itself.
- *From history* (`git rev-list --max-count=1 --before=<cutoff> origin/main`). git-rev-list, read in this
  session, on `--until=<date>` / `--before=<date>`: "Show commits older than *<date>*", and on
  `-n <number>` / `--max-count=<number>`: "Limit the output to the first *<number>* commits that would be
  shown". rev-list walks from the branch's tip backwards, so the first commit older than the cutoff is the
  newest one old enough.

**Sources:** https://git-scm.com/docs/gitrevisions and https://git-scm.com/docs/git-rev-list, both opened in
this session. Measured here as well, in a fresh clone of this repository (`git clone --branch main` into a
throwaway folder, the state a CI checkout is in):

```
$ git rev-parse main@{24.hours.ago}
warning: log for 'main' only goes back to Wed, 9 Dec 2026 06:06:47 -0600
376945356d9aa3252013d793086b42050c9b354e      <- the clone's own head: main as it is now
$ git rev-parse origin/main@{24.hours.ago}
fatal: ambiguous argument 'origin/main@{24.hours.ago}': unknown revision or path not in the working tree.
$ git rev-list -1 --before=2026-12-08T12:06:40Z main
840363ba07fb9fbc94390a908062cbed34b90ab9      <- a commit of 2026-12-08T05:56 -0600
```

So the log form fails two ways on a fresh clone: on the local branch it answers the head commit with a
warning, and on the remote-tracking ref it is a fatal error. The first is the dangerous one - the job would
judge the main line against itself, pass every scenario by construction and never go red.

**Chosen:** from history. The script computes the cutoff as now minus `-HoursOld` hours (24 in the workflow)
and takes `rev-list --max-count=1 --before=<cutoff> <branch>`, validates what git answered against
`^[0-9a-f]{40}$` before it becomes a command line, resolves `-Head` to a sha the same way, and prints both
with their dates and subjects. A branch with no commit that old is **exit 1 and not a skip**: nothing was
measured and nobody asked for that, and the likeliest cause is a checkout that fetched too little history.
`ComparisonCommit_InACloneWhoseLogOnlyKnowsTheClone_AnswersFromHistoryAndNotFromTheLog` is the test that
holds this: it asserts both answers at once, the script's and the log's, so the two can never be confused
again.

### Decision: when and where the nightly job runs, and how it is seen before merge (T8, 2026-12-09)

**Options**, against GitHub's events-that-trigger-workflows page, opened in this session:
- *Schedule and the button alone.* "Scheduled workflows will only run on the default branch", "Scheduled
  workflows run on the latest commit on the default branch" and, for both `schedule` and
  `workflow_dispatch`, "This event will only trigger a workflow run if the workflow file exists on the
  default branch". So neither fires before the owner merges, and goal.md asks for a complete run before
  then.
- *goal.md's default: a push to `nightly-try/**` **and** a push that changes the workflow's own file.* The
  same page, under the `push` event: "If you use both the `branches` filter and the `paths` filter, the
  workflow will only run when both filters are satisfied". The two halves of that default are one `push`
  trigger with both filters, and GitHub ands them: a try branch whose change is to engine code - which is
  exactly what T9's deliberate slowdown is - would then not run the job at all. The two halves cannot be
  ored in one workflow.
- *A branch pattern alone.* `branches: ['nightly-try/**']` with no paths filter. Every push of a branch
  named for trying this job runs it, and no push of any other branch does. goal.md's own rule: "A benchmark
  must not run on every push of every branch."

**Chosen:** `schedule` at `20 9 * * *`, `workflow_dispatch`, and `push` on `branches: ['nightly-try/**']`
alone - a departure from the second half of goal.md's default, on the evidence above that keeping it would
cost T9 its proof. 09:20 UTC is 03:20 the owner's time and deliberately not on the hour: "The `schedule`
event can be delayed during periods of high loads of GitHub Actions workflow runs. High load times include
the start of every hour. ... To decrease the chance of delay, schedule your workflow to run at a different
time of the hour." The runner is `ubuntu-latest`, goal.md's default: the comparison needs one runner, and
Ubuntu is the cheapest and the shortest queue of the three.

**What this costs:** the complete run asked for before merge is a run of the goal branch's own head commit,
pushed a second time under `nightly-try/m1-ci-hash-compare` so the trigger reaches it. The run's head commit
is the goal branch's tip; the branch it is reported under is the try branch. That branch joins the list for
the owner to delete. The `check` workflow also fires on it and goes red there for the reason A14 records (a
branch not named for this goal carrying this goal's folder is an owner's file changed, to main's gate) -
which says nothing about the nightly job and is why the two are separate workflows.

**Sources:** https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows,
opened in this session.

### What the job does about the three things that would make it say nothing

- **A run with nothing new.** On a `schedule` run the script is given `-SkipWhenItIsTheHead`, so when the
  newest commit of `origin/main` at least 24 hours old *is* the run's own head commit it prints "Nothing
  new: ... Skipping the benchmark - measuring one commit twice says nothing about a slowdown", writes
  `skip=true`, and the build and the benchmark steps do not run. A run started by hand or on a try branch
  gets no switch and measures one commit twice on purpose: the pairs' own ratio is then what the runner's
  noise looks like, which is the number a reader of a false alarm needs.
- **A failure that looks like a pass.** No pipe after `econ`, so the step fails on the verb's own exit code:
  a slowdown past `--against`'s tolerance, a byte allocated on the tick's thread, or a crash. The report is
  printed and uploaded under `if: ${{ !cancelled() && ... }}`, so a red run still carries its numbers, and
  no step uses `continue-on-error` (`CiWorkflowTests`).
- **A baseline quietly recorded.** The command line carries no `--record` and no `--baselines`, and
  `CiWorkflowTests.Workflows_RecordNoBaseline` now fails the build if any workflow line outside a comment
  ever does. Shown to catch it: with `--record` added to the nightly command line the test failed naming
  `nightly.yml:58`; the flag was removed and it passes.

### Notes for review added by this task

- `.github/workflows/nightly.yml` (new): the nightly benchmark job itself, which is this task.
- `.github/comparison-commit.ps1` (new): the commit it judges against, in a file the test suite can run.

### Evidence

Fast gate in this worktree: `GREEN in 9.2s` (build 4.1s, tests (fast) 4.1s, guard scan 1.0s).

New tests, all green (`dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~ComparisonCommitTests"`:
`Passed! - Failed: 0, Passed: 5`):

- `ComparisonCommit_OfABranchWhoseNewestCommitIsTooYoung_AnswersTheNewestOneOldEnough` - over a history of
  three commits (72 h, 36 h and 1 h old) the answer is the 36 h one: not the oldest, not the head.
- `ComparisonCommit_InACloneWhoseLogOnlyKnowsTheClone_AnswersFromHistoryAndNotFromTheLog` - the one above.
- `ComparisonCommit_WhenTheCommitItAnswersIsTheRunsOwnHead_OnAScheduledRun_SkipsAndSaysSo`
- `ComparisonCommit_WhenTheCommitItAnswersIsTheRunsOwnHead_AndNothingAsksToSkip_DoesNot`
- `ComparisonCommit_WhenNoCommitOfTheBranchIsOldEnough_ExitsRed_NamingTheBranchAndTheAge` - exit 1 naming
  the branch and "8760 hours".
- `CiWorkflowTests.Workflows_RecordNoBaseline` - shown red on a planted `--record`, above.

Looked at, not only tested: the script run by hand in this worktree against this repository's real history,
with `-Repository . -Branch origin/main -HoursOld 24 -Head <the branch's head>`:

```
The newest commit of 'origin/main' dated before 2026-12-08T12:13:48Z (24 hours before now):
  against : 840363ba07fb9fbc94390a908062cbed34b90ab9  2026-12-08T05:56:53-06:00  test: reach the reference power ...
  head    : 4fff27cabe6faf93096b46403333fbbda4583e55  2026-12-09T06:01:58-06:00  docs: record the two green runs ...
exit=0
against=840363ba07fb9fbc94390a908062cbed34b90ab9
skip=false
```

the same commit the hand-run `git rev-list -1 --before=<cutoff> origin/main` answered above.

### The complete run

Run **48299847715**: https://github.com/tgg12321/economicon/actions/runs/48299847715 - the `bench` job
**green in 1m22s**, on head commit `5df342e` (the goal branch's tip, pushed as
`nightly-try/m1-ci-hash-compare` so the trigger reaches it).

- **The commit it resolved**, printed by the job: `840363ba07fb9fbc94390a908062cbed34b90ab9`
  (`2026-12-08T05:56:53-06:00`), against a cutoff of `2026-12-08T12:17:18Z` - the same commit the hand run
  in this worktree resolved four minutes earlier, which is what a day-old commit of the main line was at
  that hour.
- **The report names it too**: `"baseCommit":"840363ba07fb9fbc94390a908062cbed34b90ab9"`,
  `"baseBuiltNow":true` - the runner had to build it, which is most of the job's time. `against.txt` sits
  beside the report in the `nightly-bench` artifact with the same sha.
- **The verdict**: `"passed":5,"failed":0`, 12 pairs a scenario, tolerance 5 %.
  `engine:diag-load` median ratio 0.996 (interval 0.982 to 1.004) and `engine:fixed-math` 1.019 (1.014 to
  1.028), both inside the tolerance. `engine:dmath`, `engine:entity-ids` and `engine:rng-draws` are
  `notCompared`, measured by the head alone: they do not exist on a commit of 2026-12-08, which is exactly
  what a comparison against an older commit should say about a scenario added since.
- **No baseline was read or written**, and the zero-byte rule held on every head run
  (`"worstAllocatedBytes":0`). `engine:rng-draws` reported two broken absolute budgets on head run 9 of 12
  (a 99th percentile of 7.98 ms against 6.3 ms) and still passed, which is `--against` mode as goal.md
  decided it: on a shared runner the absolute times are reported and the ratio is what judges.
- **Timing**: the whole job 1m22s - checkout 5 s, SDK 7 s, resolving the commit 4 s, the head build 8 s, and
  the benchmark itself 46 s (both builds and 24 passes). No budget covers this job; goal.md asks only that
  it be reported.

The Node 20 deprecation annotation on `actions/checkout@v4` and `actions/setup-dotnet@v4` is the M0
follow-up goal.md's *Scope* puts out of this goal: this workflow uses the same two actions the `check`
workflow already does.

T8 passes. Follow-up noticed, for the owner's list and not a task: once this file is on the default branch,
the first scheduled run is the one that proves `schedule` itself fires - nothing before merge can.

## 2026-12-09 - T9: the nightly job proved red, on a throwaway branch whose multiply crawls

The branch is **`nightly-try/doubled-fixed-math`** (two commits, `85a3661` and `9aa3d5d`), pushed and never
merged. It changes one engine file, `src/Economicon.Core/Fixed64.Multiply.cs`, and nothing else; it is listed
for the owner to delete beside T6's `throwaway/m1-trail-drift`.

### Decision: which engine path carries the deliberate slowdown (T9, 2026-12-09)

**Options:**
- *A path only the newer scenarios run* (`DMath` for `engine:dmath`, `EntityIdAllocator` for
  `engine:entity-ids`, `RandomSource` for `engine:rng-draws`). Ruled out by the run T8 already has: against a
  commit of the main line a day old those three scenarios are `notCompared`, measured by the head alone,
  because they do not exist on that commit - a slowdown there moves no ratio and the job stays green on the
  comparison. Only `engine:diag-load` and `engine:fixed-math` are compared today.
- *`Profiler`, `MetricSampler` or `JsonLinesLog`, which `engine:diag-load` runs.* Compared, but its tick is
  77 us of three different mechanisms, so a slowdown in one of them is a fraction of the tick and the size of
  the move is hard to predict.
- *`Fixed64`'s multiply, which `engine:fixed-math` runs.* Compared, and the scenario is a million
  multiply-and-adds and nothing else, so the tick is the multiply: a slowdown there moves the median by
  nearly the whole factor it costs the operation.

**Chosen:** `Fixed64`'s multiply, and inside it `WidenedProduct`, the 128-bit product. The one widening
multiply is replaced by binary long multiplication - 64 shift-and-adds, skipping the zero bits of the right
operand. Every bit of the answer is the same bit, which is what keeps the rest of the goal's proofs standing:
`engine:fixed-math`'s `produced` sum is `192056.1716371523` before and after, the hash trail's goldens, the
coverage test and the `Fixed64` suite are all untouched by it (1,623 `Fixed64` tests and the trail's 19 green
on the branch, below). The work the answer depends on cannot be folded away by the JIT, which is why it was
preferred to the first attempt:

**The first attempt, and why it was not enough.** `85a3661` turned the multiply's
`[MethodImpl(AggressiveInlining)]` into `NoInlining` - one word, undoing the inlining
`work/m1-fixed-math/progress.md` T3 measured as 4.998 ms to 1.419 ms a tick. On this PC that was a median of
2.144 ms to 6.120 ms, 2.85x, so it looked like enough. On the runner it was not: run
[48303317010](https://github.com/tgg12321/economicon/actions/runs/48303317010) measured a median ratio of
**1.357** (interval 1.356 to 1.365), red against the 5 % tolerance but not the doubling this task asks for -
a slower CPU pays relatively less for a call it mispredicts nothing about. The lesson for anyone reading a
ratio: a factor measured on the owner's PC is not the factor the runner measures, and the proof has to be read
on the runner. `9aa3d5d` replaced it with the shift-and-add product, which is slower by construction rather
than by the JIT's choice.

### The red run

Run **48304544019**: https://github.com/tgg12321/economicon/actions/runs/48304544019 - the `bench` job
**red in 4m27s** (12:43:28Z to 12:47:55Z), on head commit `9aa3d5d`.

- **The commit it resolved**, printed by the job: `07d796141553b44b7fa5d3f19fb1bd7b06ad8a56`
  (`2026-12-08T06:36:30-06:00`, "docs: mark T10 done with the reference's final case count"), against a
  cutoff of `2026-12-08T12:43:45Z`. `"baseCommit":"07d7961..."` in the report and `against.txt` beside it in
  the `nightly-bench` artifact name the same sha; `"baseBuiltNow":true`, so the runner built that commit
  itself.
- **The report names the scenario**: `"passed":4,"failed":1`, and the only failing entry is
  `engine:fixed-math` - `"withinTheTolerance":false`, base median 1,820,172 ns, head median 152,298,381 ns,
  **median ratio 83.673** (interval 83.608 to 83.865) over 12 pairs against the 5 % tolerance. Its own
  budgets break 36 ways beside it ("head run 1 of 12: the median of 152466850 ns is over its budget of
  2500000 ns"), which the plan expected: a doubled median breaks the budget too, and the outcome asks only
  that the job go red and name the scenario.
- **Nothing else moved**: `engine:diag-load` is `"passes":true` at a median ratio of **1.001** (0.997 to
  1.007), 87,737 ns against 87,859 ns - the slowdown is confined to the one scenario, measured in the same
  run. `engine:dmath`, `engine:entity-ids` and `engine:rng-draws` are `notCompared` (they do not exist on a
  commit of 2026-12-08) and pass their own budgets; `DMath` does not go through the `Fixed64` multiply
  operator, which this PC's measurement shows too (5.907 ms to 5.456 ms a tick, unchanged).
- **The job failed on the verb's own exit code** (`Process completed with exit code 1`) and still printed and
  uploaded its report, as T8 built it to: the `nightly-bench` artifact is on the red run.
- **No baseline was read or written** (`"worstAllocatedBytes":0`, no `recorded` field in a comparison, no
  `--record` on the command line), and the tolerance was not touched.

### The throwaway commit's diff

The branch's whole change against the goal branch:

```diff
--- a/src/Economicon.Core/Fixed64.Multiply.cs
+++ b/src/Economicon.Core/Fixed64.Multiply.cs
@@ -56,14 +56,36 @@
     private static (long High, ulong Low) WidenedProduct(long left, long right)
     {
-        // The unsigned 64x64 product of the two bit patterns, then the two corrections that make it signed:
-        // subtract the other operand from the high half once for each negative operand. That is what
-        // Math.BigMul(long, long, out long) does, written out because System.Math is banned in tier L, and
-        // UInt128's own multiply reaches the same single widening instruction on x64 and ARM64
-        // (work/m1-fixed-math/progress.md, T1).
-        var product = (UInt128)(ulong)left * (ulong)right;
-        var high = unchecked((long)(ulong)(product >> 64) - ((left >> 63) & right) - ((right >> 63) & left));
+        // DELIBERATE SLOWDOWN, throwaway branch nightly-try/doubled-fixed-math, never to be merged
+        // (work/m1-ci-hash-compare, T9). The one widening multiply this took - UInt128's own, which is a
+        // single instruction on x64 and ARM64 (work/m1-fixed-math/progress.md, T1) - is replaced by binary
+        // long multiplication: 64 shift-and-adds of the same product. Every bit of the answer is the same
+        // bit, so nothing a Fixed64 computes changes and the hash trail, the goldens and the determinism
+        // tests are untouched; only the clock moves, and it moves by several times over, because the work
+        // the answer depends on cannot be folded away.
+        ulong carried = 0;
+        ulong low = 0;
+        for (var bit = 0; bit < 64; bit++)
+        {
+            if ((((ulong)right >> bit) & 1) == 0)
+            {
+                continue;
+            }
+
+            // The left operand shifted up to this bit, as its own two halves. Shifting a 64-bit value by 64
+            // is not a shift of 64 in C#, so the untouched case is its own.
+            var addedLow = bit == 0 ? (ulong)left : (ulong)left << bit;
+            var addedHigh = bit == 0 ? 0 : (ulong)left >> (64 - bit);
+
+            var summed = unchecked(low + addedLow);
+            carried = unchecked(carried + addedHigh + (summed < low ? 1UL : 0UL));
+            low = summed;
+        }
+
+        // The two corrections that make the unsigned product signed: subtract the other operand from the
+        // high half once for each negative operand, as Math.BigMul(long, long, out long) does.
+        var high = unchecked((long)carried - ((left >> 63) & right) - ((right >> 63) & left));
 
-        return (high, (ulong)product);
+        return (high, low);
     }
 }
```

`85a3661`, the first attempt, is the same file's `AggressiveInlining` turned into `NoInlining`; the second
commit restored that attribute, so the diff above is the branch's net change.

**Branches for the owner to delete** (the summary lists all three): `throwaway/m1-trail-drift` (T6),
`nightly-try/doubled-fixed-math` (T9) and `nightly-try/m1-ci-hash-compare` (T8, the goal branch pushed a
second time so the nightly trigger reached it).

### Looked at, not only tested

The scenario measured on this PC in Release before and after the change, by hand, through the same verb the
job runs (`econ bench engine --json`, written to git-ignored `tmp/t9/`): `engine:fixed-math` median
**2.144 ms to 149.683 ms**, and the sum the scenario produces identical at `192056.1716371523` both times -
the same sum the goldens hold, which is what says the products are unchanged. Every other scenario's median
is within this machine's noise (`diag-load` 0.077 to 0.076 ms, `dmath` 5.907 to 5.456, `rng-draws` 3.880 to
3.037, `entity-ids` 0.011 to 0.011). On the branch, `Fixed64`'s own suite and the trail's tests are green:
`dotnet test tests/Economicon.Core.Tests --filter "FullyQualifiedName~Fixed64"` → `Passed! - Failed: 0,
Passed: 1623`, and `tests/Economicon.Cli.Tests --filter "FullyQualifiedName~HashTrail"` → `Passed! - Failed:
0, Passed: 19`. The branch's own `check` run is red for the reason A14 records and nothing else: a branch not
named for this goal carries this goal's folder, which main's guard reads as an owner's file changed.

### The full gate's time, after all of the goal's code

Measured in this worktree on the goal branch at `55fbf0e`, with nothing else running:
**`GREEN in 184.9s`** (build 10.5s, all tests 172.0s). The *before* number T2 recorded, at `f098850`, the
last commit before any of the goal's code: `GREEN in 80.5s` (build 10.6s, all tests 69.3s). So the goal adds
**about 1 minute 45 seconds** to the full gate, all of it in the slow tier: seven new test files carry
`[Category("Slow")]` - the trail's cross-process and culture runs (`EngineTrailTests`,
`HashTrailCommandTests`, `HashTrailJsonTests`, `TestModTrailTests`) and the three that drive real git
repositories and a published `econ` (`CompareTrailsTests`, `ComparisonCommitTests`, `EconProcessTests`). The
fast gate, which is what a session runs between steps, is unchanged at about 7 seconds. Minutes are worth
saying out loud (workflow doc, *Keep the goal the size it was approved at*), so this goes in the summary for
the owner; no budget covers the gate's own time.

A first attempt at this measurement was spoiled and is not the number above: the full gate was started in the
background while this session was still switching branches and building on the throwaway branch in the same
worktree, and three of its tests (the two that drive git and `HEAD`, and one fast-tier timing test) failed on
that interference. The gate was re-run alone on the goal branch for the number above. The lesson, for any
session that does this: the full gate owns the worktree while it runs.

### Follow-ups noticed, for the owner's list and not tasks

- The `engine:dmath`, `engine:entity-ids` and `engine:rng-draws` scenarios will stay `notCompared` by the
  nightly job until this goal's branch has been on `main` for a day. Nothing to do; it is what a comparison
  against an older commit should say, and the first scheduled run after the merge-day will compare all five.
- `engine:fixed-math`'s absolute budgets break on the hosted runner even without a deliberate slowdown when
  the machine is noisy (T8's run saw `engine:rng-draws` do the same). The comparison's ratio is what judges,
  by design, but a reader of a red run sees both lists; worth knowing before reading the first scheduled run.

T9 passes.

## 2026-12-09 - Adversary round 1

**Verdict: FIX FIRST.** One finding blocks; everything else the adversary raised is a note or a follow-up.

The review ran the full gate itself in a throwaway worktree (`GREEN in 98.0s`), and ran it again executing
main's own `scripts/check.ps1` against this branch's tree (`GREEN in 109.7s`), so the branch is not judged by
a gate it changed. The full gate in this worktree at `c45de29` is `GREEN in 88.2s` (build 10.5s, all tests
76.4s, guard scan 1.3s; the five notes for review all have reasons above).

### Finding 1 (blocks): the branch has not merged `origin/main`, and does not build clean under the
### determinism analyzers that landed there

`m1-determinism-analyzers` reached `main` at `b75be0f`, bringing `ECON0102`
(`src/Economicon.Analyzers/MutableStaticStateAnalyzer.cs`). goal.md, *Waiting on other lanes*, names this
case: "When it lands, merge `origin/main` and make this goal's code build clean under them." It has not been
merged here. The adversary merged it in a throwaway worktree (one conflict,
`src/Economicon.Core/PublicAPI.Unshipped.txt`, both sides appending; resolved by keeping both) and the build
went red:

```
testmods\TestMod\WidgetTrail.cs(22,36): error ECON0102: 'Batches' is a static field of long[], whose
elements can be changed through it, which a tier L simulation assembly must not have
```

`TestMod` builds with `EconomiconSimTier=L`, so the rule fires on it. The goal's other fixed tables
(`TrailInputs.Edges`, `IdKeys.Ids`, `RandomRows.Systems`) live in `Economicon.Cli`, which sets no sim tier, and
are clean. Merging this goal as it stands would turn `main`'s build red, so the *Gates* item ("CI on the goal
branch is green") would not survive the merge. This is a goal item not met: **T10**.

The adversary verified post-merge that `private static ReadOnlySpan<long> Batches => [...]` builds and passes
the fast tier, while `ImmutableArray<long>` does not (it adds a `System.Collections.Immutable` reference,
which `TestModTests.TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` forbids). T10 takes that as its
starting point, not as a settled answer, and re-runs the full gate and CI on the merged branch.

### Fixed in this session (notes, no second review)

- T9 and T6's records called the trail-drift throwaway branch `trail-differs/per-os-and-aot`; the branch that
  exists is `throwaway/m1-trail-drift`. Corrected, and the list for the owner now names all three live
  throwaway branches, including `nightly-try/m1-ci-hash-compare`.
- status.md was `on-track` with Q1 parked for the owner. The workflow doc calls a parked question `slowed`;
  status.md now says so.

### Notes recorded as follow-ups, not tasks (the goal's own use does not reach them)

- `econ hash-trail engine --out ""` dies with an unhandled `ArgumentException` (exit 127) instead of an
  `ExitCode`. One `catch (ArgumentException)` beside the `IOException` catch in
  `src/Economicon.Cli/HashTrailCommand.cs:88` closes it. `econ diag --runs <existing file>` has the same
  pre-existing hole, which goal.md scopes out; nothing in the goal's own use (the workflows) passes an empty
  path, and every exit code the *Visibility* item names has its test.
- Engine source carries the literal `testmod:pricing` as a fixed hash input (`src/Economicon.Cli/IdKeys.cs:33`,
  `src/Economicon.Cli/RandomRows.cs:21`). It creates no dependency on the mod - it is a string whose hash is
  being recorded - but it reads against *Done when*'s "No engine file names the mod" and would be better as a
  name that belongs to no real pack.
- `HashTrailCommand.Run` accepts exactly one trail name (`HashTrailCommand.cs:33`), so a *second* trail would
  mean editing the verb and its usage text. `m1-acceptance`'s recorded path - one more section in
  `EngineTrail.Sections()`, `TRAIL: engine` unchanged, no comparing-job change - works as recorded; the
  adversary confirmed it.
- A declared section that writes no lines disappears from `--json` (the summary groups by the first field of
  written lines), so a modder whose section wrote nothing sees neither an entry nor an error.
- `HashTrail` hands a section a writer whose section label it mutates; a section that stashes the writer and
  writes after `Write` returns would mislabel or lose its lines. Mod misuse only; no engine path reaches it.
- The NativeAOT job runs `hash-trail` but never `hash-trail --json`, so the source-generated summary path is
  proven only on the JIT build. The `--json` AOT-safety requirement is met by construction (the
  source-generated context) and by the NativeAOT publish succeeding; an AOT run of `--json` would prove it
  directly.

### Risks the adversary leaves standing

- The merged tree is proven green only with the fast gate plus the one-line `WidgetTrail` fix. T10 owns
  `check.ps1 -Full` and CI on the merged branch, and the merge also pulls in other lanes' workflow and quality
  changes.
- `schedule` and the run-by-hand button can only be seen working after the owner merges. goal.md accepts this.
- Several CI runs on this branch lost the Windows or macOS leg to Q1's fast-tier contention. A green
  `compare-trails` needs all four legs to reach their producing step, so expect re-runs until Q1 is answered.

### Probes that held

Cross-machine determinism (this PC's Release trail, 410,715 bytes, sha256 `6210feb7...ad582fc6`, byte-for-byte
the four CI trails of run 48279993394); two `econ` processes identical; 5,820 lines with zero `\r`, no `NaN`,
`Infinity` or exponent, every value hex-16, invariant decimal, a flag or `-`; `--json` through a shell redirect
ending `]}\n` with every section's fingerprint distinct and its line counts summing to the file's; vacuity
(`compare-trails.ps1` exits 1 on a missing folder, an empty folder, and on four 1.6 MB files differing on one
line, naming the file, line 23280 and byte 1642858); six mutations all killed (the empty-file check, the count
check's operator, the nightly skip flag, a dropped `divide` row, `CurrentCulture` formatting, `WriteLine` in
place of the explicit `\n` in both the summary and `info --json`); coverage asserted as set equality over all
16 operations minus "to double", 22 functions, 3 draw kinds x 2 streams and the exact 13-ID list; exit codes 2
and 3 on every shape tested; the trail 40% of the 1 MB bound and 3.5 s to write (CI legs 5-12 s against 60 s).

## 2026-12-09 - T10: merge `origin/main` and build clean under the determinism analyzers

`origin/main` at `dbd9eae` is merged into the branch at `f710bde`. The merge brings
`m1-determinism-analyzers` (the lane goal.md's *Waiting on other lanes* names), `Economicon.Content`, typed log
messages and another lane's CI timeout change.

**One conflict, as the adversary found it:** `src/Economicon.Core/PublicAPI.Unshipped.txt`, both sides
appending. Resolved by keeping both sides; checked three ways with `comm` that the result is the exact union of
the two versions - no line of ours dropped, no line of main's dropped, no line from neither.
`.github/workflows/ci.yml` auto-merged and holds both sides: main's `VSTEST_CONNECTION_TIMEOUT: 300` and this
goal's trail-producing steps and `compare-trails` job.

**The red probe, then the fix.** On the merged tree the build was red on exactly one line, and only that line:

```
testmods\TestMod\WidgetTrail.cs(22,36): error ECON0102: 'Batches' is a static field of long[], whose
elements can be changed through it, which a tier L simulation assembly must not have
```

The reason for the fix, in one line: `TestMod` builds at tier L, so the mod section's fixed batch table is now
a `ReadOnlySpan<long>` property over the same eight sizes instead of a `static readonly long[]`.

Why a span and not what the engine did for the same rule: `main` answered `ECON0102` in `DMath.Exp.cs` and
`DMath.Log.cs` by wrapping its constant tables in `ImmutableArray<T>`, but that adds a
`System.Collections.Immutable` assembly reference, and
`TestModTests.TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` forbids a mod any engine-side
reference but `Economicon.Core` - the adversary measured both, and only the span passes. The span property
hands out a fresh 64-byte array on each read (main's own `DMath.Exp.cs` remark records this for 8-byte
element types, which is why the engine's hot tables stay fields); it costs nothing here, because `Batches` is
read when the trail is written and never in a tick, and no allocation test covers `WriteTo` - the mod's
per-tick path is `WidgetPricing.Sell`, which does not read it. **The eight sizes themselves are unchanged**,
which is what keeps the mod's section writing the same bytes.

The merge commit carries the fix, so no commit on this branch is red: a merge commit that does not build is
red history, and the conflict cannot be resolved without committing.

**The merge changed no trail byte.** The `engine` trail from a Release build before the merge and after it:
410,715 bytes both times, sha256 `6210feb7ec8c6c582024d113bc4824d4b1cbfe15e8d866c09b918535ad582fc6` both
times, `cmp` byte-identical - and the same hash the adversary recorded for this PC and for the four CI trails
of run 48279993394. That is the answer to the acceptance item: not one byte moved. It is the expected answer
and worth stating, because main did touch `DMath.Exp.cs` and `DMath.Log.cs`: those edits only swapped the
container of the constant tables (`ulong[]` to `ImmutableArray<ulong>`, `long[]` to `ImmutableArray<long>`)
and changed no constant, so `Exp`, `Log` and `Pow` return what they returned.

**Evidence.**
- The fast gate: `GREEN in 28.3s` (build 18.7s, fast tests 8.3s, guard scan 1.3s).
- The full gate on the merged branch: **`GREEN in 148.8s`** (build 10.9s, all tests 136.7s, guard scan 1.3s).
  Beside the numbers the goal already recorded: `GREEN in 80.5s` at `f098850`, the last commit before any of
  this goal's code (T2), and `GREEN in 184.9s` at `55fbf0e`, after all of it (T9). The merged tree comes in
  under the `55fbf0e` number despite main's new analyzer and quality tests; the goal's own slow tier is what
  dominates it, and the spread between runs on this machine (the owner games on it) is wider than the
  difference. The figure to carry to the owner is still T9's: the goal adds roughly a minute and three
  quarters to the full gate, all of it slow tier.
- `dotnet test tests/Economicon.Cli.Tests -c Release --filter "FullyQualifiedName~TestMod"`:
  `Failed: 0, Passed: 24`. That is `TestModTrailTests` (the mod's section bytes) and `TestModTests`
  (including `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly`, so the fix added no reference).
- The trail's own tests - coverage, pinpointing, the `\n` runs, same bytes in and across processes, the four
  cultures, the 1 MB bound - are in the full gate's slow tier and green in the run above.

**Looked at, not only tested.** `econ hash-trail engine --out` run from the Release build of the merged tree,
and its bytes diffed against the pre-merge file: the command still writes the trail the goal describes, with
the same fingerprint.

**A note on the guard scan during a merge, for the next session that does one.** With the merge resolved but
not yet committed the guard scan is red, naming fifteen `work/*/goal.md` files as "owner-controlled file
changed". Nothing was wrong: the guard's base is `merge-base HEAD origin/main` (`scripts/check.ps1:170`), so
until the merge is committed HEAD is still the pre-merge commit and every file main added looks like one this
branch changed. Committing the merge moves the base to `origin/main` and the scan goes green with this goal's
own five notes and nothing else - which is the case the guard already anticipates ("merging main is fine",
`scripts/check.ps1:225`). The merge added no "Notes for review" line of its own.

**Follow-up noticed, not a task.** The engine now answers `ECON0102` two ways - `ImmutableArray<T>` for its
own tables, a `ReadOnlySpan<T>` property for a mod that may not take the reference. A mod author hitting this
rule has no written guidance on which to use; a line in the moddability docs would save them the search. No
*Done when* item needs it.

### T10's CI runs

Run **48310323771**, on the merge commit `f710bde`: `native-aot`, `check (ubuntu-latest)` and
`check (macos-latest)` green, `check (windows-latest)` red, and `compare-trails` red because a producer
never ran. The Windows leg is Q1's contention and not a failure of this work, which is the case T10's
acceptance says to re-run rather than count: the leg that went red is `PublicApiGateTests`, a test that runs
`check.ps1` *inside* the gate, and the inner fast gate failed on a timing rule, not on the public API -
`ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile: took 1.7s; fast tests must take <= 1s` - while its own
public-API assertion was the consequence (`Expected: 0 But was: 1`). That is exactly Q1, "Should the quick
check's one-second rule apply while the whole check runs?", on a hosted runner under load. Nothing of the
merge or the tier L fix is in it: the three other legs, which build and test the same tree and produce three
of the four trails, are green.

Re-running the failed jobs of a run is the owner's (the agent's `gh` set covers reading runs and creating a
pull request, nothing else), so the re-run is a new push. Run **48311458638**, on the docs commit `f2aad26`,
went red the same way (the Windows leg on the inner fast tier's one-second rule, `compare-trails` on the
Windows trail that never arrived); the push of this commit is the next re-run, and the head's run is the one
the summary links.

## 2026-12-09 - Adversary round 2

**Verdict: SHIP.** No finding blocks. Round 2 re-checked round 1's findings only, as the finish-goal skill
asks, and could not break the fix T10 made.

The review ran the full gate itself at `37d5e33` in a throwaway worktree: `GREEN in 145.0s` (build 15.5s, all
tests 126.4s, guard scan 3.0s), with this goal's five "Notes for review" and nothing else. The gate in this
worktree at the same commit: `GREEN in 153.0s` (build 37.8s, all tests 113.3s, guard scan 1.9s).

### Round 1's blocking finding is closed

Each part was probed, not read:

- `origin/main` is fully merged: `merge-base HEAD origin/main` equals `origin/main` (`dbd9eae`) and
  `git log HEAD..origin/main` is empty. Only `.github/workflows/ci.yml` and
  `src/Economicon.Core/PublicAPI.Unshipped.txt` were touched by both sides, and the PublicAPI resolution is the
  exact union of the two (202 + 200 lines in, 206 out, no line of either side dropped, no line from neither).
  main's `VSTEST_CONNECTION_TIMEOUT: 300` and all of this goal's workflow additions are both present.
- The tier L fix is held by the analyzer, not by a suppression: restoring
  `private static readonly long[] Batches` in `testmods/TestMod/WidgetTrail.cs` turns the build red on
  `ECON0102` again. The whole goal diff (`dbd9eae..HEAD`) adds no `#pragma warning`, no `SuppressMessage`, no
  `NoWarn`, and changes nothing under `quality/`, no `.editorconfig`, no `Directory.Build.*` and no
  `global.json`.
- The recorded reason for choosing a span over `ImmutableArray<long>` is true: swapping it back makes
  `TestModTests.TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` fail with
  `Extra (1): < "System.Collections.Immutable" >`. The allowed-reference list is untouched by this goal.
- No trail byte moved: a Release build at head on this PC writes 410,715 bytes, sha256
  `6210feb7ec8c6c582024d113bc4824d4b1cbfe15e8d866c09b918535ad582fc6` - the value recorded pre-merge, and the
  value the Linux, macOS and NativeAOT legs logged post-merge in runs 48310323771 and 48311458638. All four
  platforms agree on the merged tree even before one run gathers four files.
- The merge commit itself builds (`f710bde:testmods/TestMod/WidgetTrail.cs` already carries the span), so no
  commit on the branch is red history.
- No test of this goal was lost or weakened by the merge; the CI-side suites run 14/14 green and the goal's
  slow tier is in the green full gate.
- Q1's reading is honest. The adversary read run 48311458638's failed log itself: the inner `check.ps1` fast
  tier inside `PublicApiGateTests` blew the one-second rule on three tests that belong to other goals
  (`ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile` at 3.5s then 1.5s, `DiagJson_ExitsZero_...` at 2.4s,
  `Of_AMachineOrScenarioWithNoEntry_IsNone` at 5.6s), and the public-API assertion was the consequence.
  `compare-trails` was red only because the Windows producer never ran ("Expected 4 trail files, 3 arrived"),
  which is the job doing its job. The same Windows leg is green on the next commit's run. No real failure is
  written off as Q1.
- Post-merge behaviour was looked at by hand as well: `econ info --json` 125 bytes with no `\r`,
  `hash-trail --json` with five sections whose line counts sum to the trail's 5,820, and exit codes 2 and 3 on
  a bad trail name, a directory, a missing directory and an illegal path character.

### Round 1's other items, re-judged

Both items round 1 fixed in session are fixed: progress.md names the three throwaway branches that actually
exist (`git ls-remote` shows exactly `throwaway/m1-trail-drift`, `nightly-try/doubled-fixed-math`,
`nightly-try/m1-ci-hash-compare`), and status.md is `slowed` with Q1 parked.

All five of round 1's follow-up classifications hold; none is reached by a *Done when* item. The adversary
reproduced each: `--out ""` exits 127 on an unhandled `ArgumentException` (no path the goal reaches passes an
empty string, and every exit code *Visibility* names has its test); the single trail name is enough for
`m1-acceptance`'s recorded path; a declared section that writes no lines leaves `--json` silent (probe:
`Program.Run` with an empty section exits 0 and lists the five engine sections); a section that keeps the
writer past `Write` mislabels its lines. On `testmod:pricing` as a fixed hash input in
`src/Economicon.Cli/IdKeys.cs:33` and `RandomRows.cs:21`, the adversary agrees it is a follow-up - no engine
file references, registers against or compiles against the mod, and the mod's section reaches the verb only
through the public overload - and adds that it is cheapest to change now, since changing it moves the trail's
bytes and the recorded hash, which `m1-acceptance` will build on.

### Fixed in this session (a note, no third review)

T10's record said GitHub created no run for the docs commit `f2aad26`. It did: run 48311458638, red the same
way as the merge commit's. The record now says so; the conclusion it supported (the re-run is a new push, and
the head's run is the one the summary links) is unchanged.

### New follow-ups from round 2

- Give a mod an error, or a `lines: 0` entry, when a declared section writes nothing. Reachable only once the
  mod loader lands (M6).
- `econ bench engine` plain, on this PC with the owner gaming, exits 1 on 99th-percentile and maximum budgets
  (medians fine, zero bytes allocated). `--against` mode is built not to fail on those, so the first scheduled
  nightly run on a noisy runner is the thing to watch - not the merge. Any false alarm is parked with its
  numbers, never tuned away (goal.md, *Owner decides*).

### The head's CI runs at finish, and the macOS queue

The run this goal's *Gates* item rests on is **48312887069** on `6780e30`:
https://github.com/tgg12321/economicon/actions/runs/48312887069 - `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails` all green on the merged
tree, with four byte-identical trail files. That is the last commit on the branch that changes anything CI
builds; every commit after it is markdown under `work/` plus one empty re-run commit.

The three runs after it tell one story, and it is not this work:

| Run | Head | Windows | Linux | macOS | native | compare |
|---|---|---|---|---|---|---|
| 48316264518 | `37d5e33` | **failure** (Q1) | success | success | success | failure (3 of 4) |
| 48319406033 | `b6a119a` | success | success | **cancelled** | success | failure (3 of 4) |
| 48328159062 | `c6c485b` | success | success | **cancelled** | success | failure (3 of 4) |

- `37d5e33`'s Windows leg is Q1 to the letter again:
  `ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile: took 1.9s; fast tests must take <= 1s` inside
  `PublicApiGateTests`' inner fast run, a baseline-file test this goal never touched, with
  `Assert.That(reverted.ExitCode, Is.Zero)` as the consequence.
- Both later runs' macOS legs were **cancelled by the hosted queue without ever starting**: queued at
  14:04:11Z, cancelled at 14:46:33Z, 42 minutes without a runner. At that moment twelve runs were queued
  across `m2-binary-format`, `m3-content-packs`, `m3-defs-binding` and `m4-gpu-spike`; five lanes pushing at
  once is what goal.md's *Performance* says about the macOS queue, and the epic sets no limit on a push's
  overall CI time.
- `compare-trails` was red in all three only because a leg that never produced uploaded nothing: "Expected 4
  trail files, 3 arrived: trail-linux-x64-aot.txt, trail-linux-x64.txt, trail-windows-x64.txt". That is the
  job doing exactly what the goal asks of it - it never calls three files a match.

Re-running a cancelled job needs `gh run rerun`, which is outside the agent's `gh` set, so the re-run was a
push (`c6c485b`, an empty commit, as `08c2dcc` was for T7). The queue cancelled the second macOS leg too, so a
third push would only join the same backlog. The goal is handed over on the green run above; the owner can
re-run the head's macOS leg from the Actions page if he wants the head's own four files.

## 2026-12-09 - The Windows gate and the timer that fired late

**The change, in one line:** `ScratchFolderTests` is now `[NonParallelizable]`, because its hold is released
by a thread-pool timer and the fixtures running beside it can keep that timer from firing inside the one
second `Dispose` waits; nothing the test asserts, and no time in it, is changed.

Runs 48342145848 and 48342161508 on `7f2e96c` both failed `check (windows-latest)` on
`Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` with `IOException: The process cannot access
the file 'held.txt'` - the file the test itself holds open, still open after the whole window. It failed
inside *Check (full)*, before any trail step ran, so the trail steps this goal added to `ci.yml` are not in it.

- **Cause.** The test releases its hold from a `System.Threading.Timer` due at 200 ms; the callback needs a
  thread-pool thread. On Windows a redirected `Process` stream is a synchronous pipe (`new FileStream(
  parentOutputPipeHandle, FileAccess.Read, 4096, false)`), so each `ReadToEndAsync` in `Command.RunAsync`
  sits on a pool thread for the program's whole life: two per program, and the three fixtures that ran beside
  this one in three local runs (`BaseBuildCacheTests`, `PublicApiGateTests`, `RepoCopyTests`) all run
  programs. On Unix the stream is an `AnonymousPipeClientStream`, the likely reason Linux and macOS stay green
  (read in the source, not measured here). The pool starts with one thread per processor and adds one only
  after 500 ms without a dequeue - or, at 80 % CPU and over, after `NumThreadsGoal` x 1000 ms
  (`SufficientDelaySinceLastDequeue`), which is a hosted runner in the middle of four builds.
- **Sources (opened this session):** `dotnet/runtime` `release/10.0`:
  `src/libraries/System.Diagnostics.Process/src/System/Diagnostics/Process.Windows.cs` (line 641),
  `.../Process.Unix.cs` (`OpenStream`),
  `src/libraries/System.Private.CoreLib/src/System/Threading/PortableThreadPool.GateThread.cs` (lines 15-16,
  209-223) and `PortableThreadPool.cs` (`CpuUtilizationLow = 80`).
- **Measured, owner's PC, .NET 10.0.404, `DOTNET_PROCESSOR_COUNT=4`.** A scratch program: a 200 ms timer fired
  at 211 ms with no program being read and at 1005 to 1532 ms with two or three; with the same reads on
  threads of their own, 204-218 ms. In the real `Economicon.Quality.Tests` host (Release, a probe making 200 ms
  timers all through the run, not committed): 14 of 1337 timers fired at 856 ms or later and 9 after 1000 ms
  (worst 1213 ms), spread from 2 s to 212 s into the run. Set apart, the fixture ran alone in the run's first
  1.3 s, where the probe's timers fired at 203-214 ms, and the test took 235 ms.
- **Why not main.** Main runs the same test beside fewer fixtures (this goal adds three that run programs) and
  a smaller build, so it is the same race with other odds, not a different behaviour; it is not ruled out there.
- **Options weighed.** Reading each stream on a thread of its own in `Command.RunAsync` removes the Windows
  half, but async test bodies still run on the pool: with it, timers were still up to 933 ms late. Releasing
  the hold from a thread of its own needs a timed wait, which is `Thread.Sleep` (banned) or a wait made to
  look like something else. Setting the fixture apart is one attribute, already this repo's way for a fixture
  that cannot share the host, and leaves the test's two assertions and its 200 ms as they were.
- **Follow-up, not done:** `Command.RunAsync` holds two pool threads per running program on Windows, which
  slows every await in the test host. Worth a task if Windows test time becomes a problem.
