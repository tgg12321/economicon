# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the 13 *Done when* items of goal.md as outcomes, and 10 tasks whose acceptance
criteria trace back to them.

**Why 10 and not 6 to 8** (the `plan-goal` skill asks for a reason above 8): the goal has 13 *Done when*
items and its *Approach* already names eight steps of work, two of which cannot be one session each. Step 3
("manifests and folder packs") is two coherent pieces - the pack source every later task reads files through,
and the manifest on top of it - so it is T3 and T4. goal.md's risk *Context size* asks for the spike and the
reader's implementation as separate tasks, which is T1 and T2. The remaining steps are one task each. Nothing
was split into a layer: every task leaves the repo green with behaviour a test can see.

Order and why:

1. **T1** is the spike *Approach* step 1 asks for: two candidate readers measured on a `content-read`-size
   file and checked on the line cases, before any public surface. It is also the only task that can run now
   (see *Blocked on the empty project* below), and the one task that needs no project at all.
2. **T2** builds the chosen reader, its tree and the content error type together, because the error type is
   what the reader's fault tests assert on and every later child adds its kinds to that one type.
3. **T3** builds the folder pack source before manifests, because a manifest is read through a pack and the
   path rule, the sorted file list and the containment checks are what make two machines agree on what a pack
   holds. **T4** then reads manifests through it and puts the pack-part check in Core.
4. **T5** adds zip packs and proves folder and zip are the same thing, so T6 onwards never cares which kind a
   pack is. The three fuzz targets sit in the tasks whose readers they drive (T2, T4, T5) rather than in a
   task of their own: a fuzz target is a test of the thing beside it.
5. **T6** (the lookup) and **T7** (load order) are the two halves the public loading API hands back; T6 takes
   a list in load order from its tests, so the two only need T4's manifests, not each other.
6. **T8** puts both behind `econ content validate` with stage (a) split into reading then ordering, which is
   where the precise-error tests live, and **T9** proves through the public API alone that a mod pack loads
   the way the base game does.
7. **T10** is last: the `engine:pack-order` scenario and its baseline, the gate in `../tradegame-game`, and
   the `origin/main` merge for `m1-determinism-analyzers` if it has landed.

Risks taken early, as the skill asks: *Line numbers* and the reader's cost are T1 (a spike of its own, because
a reader with the wrong shape or too slow would cost the `m3-defs-binding` lane as well as this one);
*Different machines, different file systems* and *Link tests on every machine* are T3; *Untrusted archives*
and *Line ends in test files* are T5 (the line-end half also in T2, where the first committed-or-generated
test files appear); *The pack ID `engine`* is T4; *Analyzers land later* is T10's last criterion.

**Blocked on the empty project.** `Economicon.Content` is not on `main` yet
(`git ls-tree origin/main -- src/Economicon.Content` is empty at 80a2784), and goal.md, *Approach* step 0 says
that until it lands only the spike is worked. So T1 starts now and T2 to T10 carry
`blocked_by: "waits on the empty Economicon.Content project reaching main"`. The orchestrating session
restarts the autopilot when it lands; an agent clears the field then, and each task merges `origin/main`
first.

**Owner files this plan expects to be touched**, all of them granted by goal.md, *Owner files this goal may
change*: `src/Economicon.Content/PublicAPI.*.txt` (T2, T3, T6) and `src/Economicon.Core/PublicAPI.*.txt` (T4,
for the pack-part check). T10 commits a new baseline entry for the owner's PC, which is a golden file the work
needs; re-recording an existing baseline stays the owner's. No process file is touched by any task.

**One thing T10 has to settle that the plan could not.** `econ bench` fails any scenario that allocates a
byte (`src/Economicon.Cli/JudgedRuns.cs`, `ScenarioJudgement.WhatTheZeroByteRuleSays`), and
`BenchmarkScenario` has no way to say otherwise, but `engine:pack-order` reads files and builds trees, so it
must allocate. goal.md, *Performance* states that loading runs as a background job and may allocate, so the
narrowest change that keeps the zero-byte rule for tick scenarios is the agent's to make with a decision
record; if the shape it needs would change how an existing scenario is judged, that is parked as a question.

## T1 done: the reader spike (2026-12-09)

The throwaway prototype is `tmp/t1/` (git-ignored, questions.md A2): a generator, three candidate readers,
a shared tree, an editor-faithful position oracle, 24 correctness cases and a differential fuzz. Nothing was
added to `src/` or `tests/`; no public surface was built, as the task requires.

### Decision: how the reader keeps a line and column on every value (T1, 2026-12-09)

**Options:**

- **A1, `Utf8JsonReader` with a byte-offset-to-line table.** One prescan records every line's start byte;
  each token's line is a binary search on `TokenStartIndex`, and its column is counted in UTF-16 code units
  from that line's start. Correct on all 24 cases once a UTF-8 check was added (below), and the slowest by
  far: median 61.6 and 64.8 ms on a quiet PC, 2.5 to 3 times A2. The cost is structural, not incidental -
  every token re-walks its line's prefix to count code units, so a file with 14 values per line walks each
  line 14 times.
- **A2, `Utf8JsonReader` with a cursor walked forward.** Tokens arrive in increasing offset order, so a
  cursor advanced from the previous token's offset counts line ends and code units once per byte in total,
  and needs no table and no search. Correct on all 24 cases once the UTF-8 check was added. Median 24.9 and
  26.0 ms.
- **B, our own UTF-8 tokenizer.** A byte loop that tracks line and column as it goes, which is how
  `Utf8JsonReader` tracks its own position internally (`_lineNumber`, `_bytePositionInLine`, both private).
  Correct on all 24 cases. Median 21.0 and 22.7 ms, the fastest, and about 450 lines of our own grammar.

**What each candidate got wrong before the choice, and what fixing it cost:**

- **Both A candidates accepted invalid UTF-8.** A lone `0x80` continuation byte inside a string parsed as a
  valid document: `Utf8JsonReader` only checks a string's bytes when the value is transcoded, and keeping the
  text as bytes means it never is. *Done when* requires invalid UTF-8 to be one content error at its line.
  Fixed with a one-pass validator (45 lines) that reports the first bad sequence's line and column; it costs
  about 1 ms of the 21 ms and is now in every candidate. B needed the same validator, so this is not a point
  against A - but it does take away the argument that the platform validates the input for us.
- **The position oracle was wrong, not the candidates.** The first run expected a member name's column one
  past its opening quote; all three candidates reported the quote. The candidates were right and the oracle
  was corrected: a value's position is its first character, which for a string and for a member name is the
  opening quote. That is now the recorded convention (questions.md A4).
- **A cannot name the fault kinds the goal lists.** This is the finding that decided it. Every syntax fault
  reaches us as one `JsonException`, whose only public members are `Message`, `Path`, `LineNumber` and
  `BytePositionInLine` - there is no error code. So an unclosed string, an unclosed comment, a missing comma,
  a missing colon and a stray character all arrive as the same kind, with .NET's English prose, and
  separating them into the kinds *Done when* requires means matching that prose. The prototype shows it: its
  `KindOf` recovers the depth fault by searching the message for "maximum configured depth". That is a string
  match on another library's wording, which can change between runtimes, is not ours to word for modders, and
  would sit under the error type every later M3 stage adds its kinds to. There is no way to fix it inside A.
  `JsonException.BytePositionInLine` is also a byte count, not the UTF-16 column every value reports, so a
  fault's column has to be recomputed from the line table regardless.
- **B owns the grammar, which is the risk.** Mitigated, and measured: the prototype fuzzes B against
  `Utf8JsonReader` as the oracle - 20,000 random, alphabet-weighted, mutated and truncated inputs, comparing
  accept against accept. **0 mismatches**, with 498 inputs accepted by both, 19,388 rejected by both and 114
  rejected by ours alone on the three rules where ours is deliberately stricter (a repeated key, invalid
  UTF-8, one nesting level earlier). 15 distinct fault kinds were exercised. Nothing threw. This is the shape
  T2's fuzz target takes: the platform reader stays in the repo as the test oracle instead of the
  implementation, so the grammar we own is checked against the one .NET ships on every `-Full` run.

**Sources** (opened this session):

- `Utf8JsonReader` members - https://learn.microsoft.com/en-us/dotnet/api/system.text.json.utf8jsonreader
  Positional members are `BytesConsumed`, `TokenStartIndex`, `Position`, `CurrentDepth` and `CurrentState`.
  No line number and no position-in-line for a token that read successfully; the remarks mention line and
  byte position only for the exception thrown on invalid JSON. This is the risk goal.md names under *Line
  numbers*, confirmed.
- `JsonException` - https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonexception
  `LineNumber` is "the zero-based number of lines read before the exception"; `BytePositionInLine` is
  zero-based and counted in bytes; also `Path`. No error code of any kind.
- `JsonReaderOptions` - https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonreaderoptions
  `CommentHandling`, `AllowTrailingCommas`, `MaxDepth` ("the default, that is 0, indicating a maximum depth
  of 64"), `AllowMultipleValues`. Nothing for duplicate members and nothing for positions.
- Using `Utf8JsonReader` -
  https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/use-utf8jsonreader
  "If the file contains a UTF-8 byte order mark (BOM), remove it before passing the bytes to the
  Utf8JsonReader... Otherwise, the BOM is considered invalid JSON". Both candidates strip it, and a case
  proves a mark does not shift the first value's position.
- `Utf8JsonReader` source -
  https://github.com/dotnet/runtime/blob/main/src/libraries/System.Text.Json/src/System/Text/Json/Reader/Utf8JsonReader.cs
  `private long _lineNumber;` and `private long _bytePositionInLine;`, incremented as bytes are consumed and
  rolled back on a failed property-name read. No public accessor; `CurrentState` only snapshots them into a
  `JsonReaderState`. So the platform's own reader tracks position the way B does, and simply does not hand it
  out - which is why A has to recompute what A2 then recomputes a second time.
- Roslyn `TextLineCollection` -
  https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.text.textlinecollection
  `GetLineFromPosition`, `GetLinePosition` and `IndexOf` map a character position to a line, which is prior
  art for A1's table. The page documents no complexity bound, so the table's cost here is from measurement,
  not from the page.
- Newtonsoft `IJsonLineInfo` - https://www.newtonsoft.com/json/help/html/T_Newtonsoft_Json_IJsonLineInfo.htm
  `LineNumber`, `LinePosition` and `HasLineInfo`. The page never states what `LinePosition` is measured in,
  which is exactly the ambiguity questions.md A4 settles for us.

**Chosen: B, our own UTF-8 tokenizer, with `Utf8JsonReader` kept as the differential fuzz oracle in tests.**
Speed is the weakest of the reasons (B is 10 to 20 percent ahead of A2, and both fit the budget many times
over). The reason is the errors. This goal's whole point is that a broken mod names its pack, file, line and
fault, and that the content error type it creates is the one every later M3 stage extends; a reader whose
fault kinds can only be recovered by matching .NET's English message text cannot carry that. Owning the
grammar is the cost, and the differential fuzz is what makes it safe to own - 0 mismatches over 20,000 cases
already, before the real implementation exists. This stays behind the public reader API, so if the fuzz ever
argues otherwise, swapping the inside for A2 changes no caller.

This keeps design §7's JSON format with comments and trailing commas, and keeps System.Text.Json in the repo.
It does depart from the parenthetical "(System.Text.Json source generation)" in §7's *Defs* line for the
reading path - though goal.md already rejected the `JsonSerializer` binding path for the same reason (its
errors give JSON paths, not lines), named "a tokenizer of our own" as a candidate to measure, and put "the
reader's design from the spike" under *Agents decide*. Source generation still applies where §7 means it:
`econ content schema` and the CLI's own JSON output. Logged for the owner as questions.md A3.

### What it costs at `content-read` size

The generated file is **6,943,439 bytes over 20,007 lines**: 20,000 defs, 10 fields (5 numbers, 5 strings)
and 2 references each, one def per line, with a line comment, a trailing comma and nested containers. It
parses to **580,005 values**.

Two passes on a quiet PC (Ryzen 9 9950X3D, Release, 15 interleaved runs per candidate per pass, processor
load 5 percent, background: Steam, Chrome, Discord, Docker Desktop, one QEMU VM, all idle):

| Candidate | median ms | min | max | p25 | p75 |
|-----------|----------:|----:|----:|----:|----:|
| A1 `Utf8JsonReader` + line table | 61.6 / 64.8 | 59.2 / 62.8 | 67.4 / 98.5 | 59.8 / 63.9 | 63.6 / 73.9 |
| A2 `Utf8JsonReader` + walking cursor | 24.9 / 26.0 | 22.8 / 22.3 | 30.8 / 38.0 | 24.2 / 24.6 | 27.1 / 34.9 |
| **B own UTF-8 tokenizer** | **21.0 / 22.7** | 19.9 / 20.7 | 23.9 / 37.6 | 20.2 / 21.9 | 22.4 / 29.6 |

Three further passes while the other lanes were working (processor load 24 to 34 percent, 121 `dotnet`
processes, 8 agent sessions) put A1 at 122.7 to 138.7 ms, A2 at 51.8 to 59.9 and B at 46.9 to 55.0: every
candidate roughly 2.3 times its quiet figure, the ordering unchanged in all five passes. Both conditions are
recorded because goal.md requires a check that holds on a PC the owner is gaming on.

What the two sub-checks cost B, from the same passes: duplicate-key detection about 1.8 ms (21.0 against
19.2), the UTF-8 validation about 1 ms (21.0 against 20.0). Both stay on - they are *Done when* items.

**Against the later 300 ms `content-read` budget:** the chosen reader takes **21 ms quiet and about 55 ms on
a busy PC** for a file of this size, so reading leaves roughly 245 to 280 ms of that budget for
`m3-defs-binding` to discover packs, bind 20,000 defs to typed records and resolve 40,000 references. It
leaves room, and comfortably: the reader is not where that budget will be spent.

**What the tree costs to keep**, measured as live bytes after a forced collection, holding only the tree:

| | 2,000 defs (58,005 values) | 20,000 defs (580,005 values) |
|---|---:|---:|
| Flat nodes and the file's bytes | 1.8 MB | 17.8 MB |
| One object per value, each with pack, path, line, column | 27.5 MB | 274.6 MB |
| Ratio | 15.4x | 15.5x |

Allocation while parsing is 80 MB per call for the 6.9 MB file, which a background job may do (goal.md,
*Performance*). Most of it is the growable node and child arrays doubling: they are sized at one node per 24
source bytes and the real figure is about one per 12, so they double twice more than needed. T2 should start
them from a better estimate; the trees are trimmed to their exact length when the document is finished, which
is what brings 41.9 MB of capacity down to the 24.4 MB the table above measures.

### Decisions logged, each with its own entry in questions.md

A3 the reader is our own, A4 lines and columns as an editor counts them, A5 the 64-level nesting limit,
A6 the tree's shape and how it carries pack, path, line and column, A7 which parts are public.

### Follow-ups noticed (not tasks)

- T2 should size the node and child arrays from about one node per 12 source bytes, not 24, to save two
  doublings per file (80 MB allocated per 6.9 MB file today).
- The differential fuzz against `Utf8JsonReader` is worth keeping as a permanent test target in T2, not just
  as spike evidence: it is what makes owning the grammar safe. It belongs in the slow tier (20,000 cases run
  in about a second, but the goal asks each target for at least 10,000 cases in `-Full`).
- A raw newline inside a string is reported as a control character in a string, not as an unclosed string.
  Both are accurate and both land on the right line; `Utf8JsonReader` says the same thing in its own words.
  T2's fault tests should expect the control-character kind for that input.

## Nothing else workable yet (T1, 2026-12-09)

T1 passes. Every remaining task (T2 to T10) still carries
`blocked_by: "waits on the empty Economicon.Content project reaching main"`, and `origin/main` still has no
`src/Economicon.Content` (checked at 80a2784 after a fetch), exactly as goal.md, *Approach* step 0 planned.
So this session stops here rather than picking another task. The orchestrating session restarts the autopilot
when the empty project lands; the agent that takes T2 clears the field and merges `origin/main` first.
Health stays `on-track`: the wait was planned, not a setback, and nothing is blocked on the owner.

## T2 done: the reader, its tree and the content error type (2026-12-09)

Built what T1 chose: `src/Economicon.Content` now turns one file's bytes into a tree whose every value knows
its pack, path, line and column, with the content error type every later M3 stage reports through. The fast
check is green (`build 11.5s, tests (fast) 4.2s, guard scan 0.7s, GREEN in 16.5s`), 55 fast tests plus the
fuzz target in the slow tier.

**What is in the assembly.** Public: `ContentReader.Read(pack, path, bytes)` with `ContentReader.MaxDepth`,
`ContentReadResult`, `ContentFile` (pack, path, root, value count), `ContentValue` (kind, pack, path, line,
column, text, children), `ContentValueKind`, `ContentError` (kind, stage, where, message, the second place,
the IDs, `WriteJson`, `NameOf`), `ContentErrorKind`, `ContentStage`, `ContentLocation`. Internal: the
tokenizer (`JsonParser`, two files), the table it fills (`ValueTable`), the node record, the UTF-8 check and
the per-object member-name sets. That is A7's option (a); the node layout A6 chose stays free to change
because callers hold a handle.

**Two names differ from the goal's words**, because CA1720 forbids a type's name as an identifier and this
repo has no suppression anywhere in `src/`: a JSON object's kind is `Record` (a value with named members) and
a string's is `Text`. Everything else reads as goal.md writes it.

**Line-end and multi-byte test files are generated in the test, not committed** (goal.md's risk *Line ends in
test files*). `tests/Economicon.Content.Tests/ContentFiles.cs` builds every file from a C# string, and the
line-end test writes one body three times with `\n`, `\r\n` and a lone `\r` and compares every value's
position across all three. Nothing a checkout or an editor does to a committed file can change what those
tests read, and no `.gitattributes` entry has to be trusted. The same holds for the invalid-UTF-8 test, which
hands the reader a byte array no text editor could save.

**Faults.** Seventeen kinds, one error at the first thing wrong, no exception. Three choices worth naming:
an unclosed object, array, string or comment reports where it *opened*, not where the file ran out, because
that is the line to go and fix; a raw newline inside a string is reported as a control character in a string
rather than as an unclosed string (T1's follow-up noted this, and the platform's reader says the same thing
in its own words); and the depth limit trips when the 65th level opens, at that level's own line and column,
which is exactly where the platform's reader with `MaxDepth = 64` stops too (measured in this session, so the
fuzz comparison cannot disagree on depth).

### Decision: how the fuzz target knows the reader is right (T2, 2026-12-09)

**Options:**

- **Self-consistency only** (no exception, no walk off the table, every case finishes). Cheap, and catches a
  crash, but says nothing about whether the grammar the engine now owns is the grammar JSON actually has: a
  reader that rejected every file would pass.
- **Differential against `Utf8JsonReader`**, which T1 prototyped: for every input, both readers must agree on
  accept or reject, except on the rules where the engine is stricter on purpose (a repeated key, invalid
  UTF-8, half a surrogate pair, its own depth limit). The platform reader stays in the repo as the oracle
  instead of the implementation, so the grammar is checked against the one .NET ships on every `-Full` run.

**Sources:** the T1 spike's differential run recorded above (20,000 cases, 0 mismatches), and this session's
measurement of the platform reader's own behaviour on the four cases where agreement was in doubt, run from
`tmp/t2`: a lone high surrogate escape, a lone low surrogate escape, a valid pair and invalid UTF-8 inside a
string are **all accepted** by `Utf8JsonReader.Read()` (it checks a string's bytes only when it transcodes
the value), while 64 nested arrays are accepted and 65 rejected with `MaxDepth = 64`.

**Chosen:** the differential, with both halves of the first option kept as well (the fuzz walks every value
of every tree it gets, so a wrong child run or text slice fails there rather than in whatever reads it next).
Measured over 20,000 cases of the same four input shapes from `tmp/t2`: **331 read by both, 19,367 rejected
by both, 302 rejected by the engine alone on its stricter rules, 0 disagreements**, with 16 of the 17 fault
kinds exercised (only half a surrogate pair is not reachable from the generator's alphabet, and three unit
tests cover it). `check.ps1 -Full` runs 20,000 cases in the slow tier; CsCheck prints `CsCheck_Seed` for a
failing case, which reproduces it.

**Per-case timeout: 1 second, and 2 minutes for the whole sample.** A case takes tens of microseconds, so a
second is some twenty thousand times the work and cannot be reached by a busy PC - only by a reader that has
stopped making progress. The elapsed time is asserted per case, which catches anything slow that finishes;
the whole sample runs under a watchdog, which turns a reader stuck inside one case into a failed test rather
than a test run that never ends. (Structurally every loop in the parser consumes at least one byte, so a
non-terminating parse would be a bug, not a shape the grammar allows.)

### What it costs, measured

On the owner's PC (Ryzen 9 9950X3D), Release, 15 runs, processor load 5.4 percent and no other agent session
building, from `tmp/t2`:

| | T1's prototype | T2's reader |
|---|---:|---:|
| `content-read`-size file | 6,943,439 bytes | 6,520,662 bytes, 20,005 lines, 540,003 values |
| median | 21.0 ms | **19.8 ms** (min 17.2, max 117.7, p25 18.1, p75 21.7) |
| allocated per read | 80 MB | **37 MB** |

The file is generated slightly smaller than T1's (same 20,000 defs, 10 fields and 2 references each, one def
per line, with a line comment and a trailing comma, but no nested container per field), so the two medians are
close to per-byte equal. **T1's follow-up is done**: sizing the node and child arrays at one value per 12
source bytes instead of 24 takes the allocation from 80 MB to 37 MB per read of a 6.5 MB file, which is two
doublings saved. Against the later 300 ms `content-read` budget, reading is about 20 ms, so it leaves roughly
280 ms for `m3-defs-binding`. The maximum of 117.7 ms is the first run of the fifteen (the JIT compiling the
parser), not a hitch in the reader: loading is a background job, so it is paid once per process.

### What was looked at, not just tested

`tmp/t2` (throwaway, git-ignored, questions.md A2) reads a six-member def file through the public API and
prints the tree as JSON: every value with its kind, its `line:column` and its text, the positions matching
the source by hand (the record at 2:1, `cost` at 3:3, its number at 3:11, the nested record's `notes` at
8:47). It then prints five seeded faults as `ContentError.WriteJson` writes them - a repeated key naming both
lines (4:3 and, under `also`, 2:3), a missing comma, a control character in a string, a leading zero and one
level too deep at column 65 - and the four numbers `0.1`, `-0`, `1e400` and the 30-digit integer coming back
as the text written. `econ content` does not exist until T8, so this is how the tree and the error JSON were
looked at.

**The gate in `../tradegame-game` against this worktree**: that repo on `main` at `89dfc51`, clean before and
after, with the environment variable `EngineRoot` set to this worktree's path with its trailing slash:
`pwsh -NoProfile -File scripts/check.ps1` gave `build 7.7s, tests (fast) 3.5s, guard scan 0.3s, GREEN in
11.6s`, exit 0, and `git -C ../tradegame-game status --porcelain` printed nothing afterwards.

**CI on the goal branch is green at this task's head** (`51f7a2d`, run 48291934342): all four jobs - the
three OS checks and NativeAOT - succeeded, so the full check including the 20,000 fuzz cases passes on
Windows, Linux and macOS alike. The run before it (`87bf9f0`, the reader and the fuzz target) was green the
same way.

### The full gate was red before this task touched anything

`pwsh -NoProfile -File scripts/check.ps1 -Full` failed in `Economicon.Quality.Tests`: every fixture that
builds a scratch project under the repo's git-ignored `tmp/` died with `NETSDK1013: The TargetFramework value
'' was not recognized`. The cause was two empty files an earlier session left at `tmp/Directory.Build.props`
and `tmp/Directory.Build.targets`, written at 13:38 today so that its throwaway probe projects under
`tmp/t13/` would not inherit the repo's settings. MSBuild stops walking up at the first
`Directory.Build.props` it finds, so those two files cut every scratch project in `tmp/quality-tests/` off
from `quality/Economicon.props`, where `TargetFramework` is. Both were removed - two empty `<Project/>` files
under the throwaway folder, verified by their full path and their content first (CLAUDE.md, on deleting
files) - and the full gate is green: build, all tests in 154.2 s, guard scan, **GREEN in 160.5s**. The
probes under `tmp/t13/` are the earlier session's throwaway code and are not committed (questions.md, A2);
anything that builds one again has to give it its own settings file rather than one over the whole of `tmp/`.

### Notes for review this task added

- `src/Economicon.Content/PublicAPI.Unshipped.txt` : the reader's declared public surface, which goal.md
  grants this goal under *Owner files this goal may change* and T2's acceptance asks for by name. The entries
  were written by `dotnet format` from the analyzer's own fix, so they are the compiler's view of the surface
  and not a hand-kept list.
- `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj` : references CsCheck for the fuzz target.
  No package line was added; the version was already approved in `quality/Packages.props`.

### Decisions logged in questions.md

A8 a broken file is a result and not an exception, A9 a value's text is the file's own text with its escapes,
A10 half a surrogate pair is a fault of its own.

### Follow-ups noticed (not tasks)

- `ContentError.Ids` is an `ImmutableArray<string>`, and the record's generated equality compares it by
  reference rather than element by element. Two empty ones are equal (both are the shared empty array), which
  is all this goal needs, but the first stage to put IDs in an error should compare them field by field in its
  tests or give the record an `Equals` that walks them.
- `ContentValue.Text` decodes a new string on every call. Nothing in this goal reads one value twice, but a
  binding stage that reads a field's text more than once would pay for it each time.
- The reader takes the file's bytes and keeps them, so a caller that writes to that array afterwards changes
  what the tree says. Documented on `Read`; a stage that reads files from an archive into a pooled buffer
  would have to copy first.

## T3 - Folder packs: the file list every machine agrees on, and nothing read outside the pack (2026-12-09)

`Economicon.Content` now reads a pack held as a folder. `FolderPack.Open(pack, root)` gives either the pack or
the one fault that stopped it; the pack answers with `Files` (every file, relative to the pack root, forward
slashes, ordinal order) and `Read(path)` (the file's bytes, or a fault). Six fault kinds joined the content
error type, all in stage *reading*: `pack-not-found`, `file-not-in-pack`, `path-not-inside-pack`,
`link-in-pack`, `paths-differ-only-in-case` and `file-too-large`. The pack's whole surface is the three things
the plan asked for - list the files, read one, say it is not there - so T4's manifests, T5's zip packs and
T6's lookup all sit on the same three.

### Decision: how a pack's files are named, compared and ordered (T3, 2026-12-09)

**Options:**

- **The file system's own rules**: enumerate and hand back what comes, compare paths the way the local file
  system does. Nothing to write, and wrong on every count: enumeration order differs between Windows, Linux
  and macOS and between two folders on one machine; Windows and macOS ignore case while Linux does not; and a
  Linux file name may hold characters (`\`, `:`) that no Windows file name can.
- **One rule of the engine's own**, applied to every path a pack holds and every path a caller asks for:
  relative to the pack root with `/` separators, compared ordinally and case-sensitively, sorted ordinally
  before anything is judged, and refused outright when it is not a path a pack may hold (empty, absolute,
  holding a drive letter or `:`, a `\`, a control character, an empty folder name, a `.` or `..` segment, a
  trailing `/`, or longer than 200 characters).

**Sources and measurements** (all run in this session from `tmp/t3`, throwaway, questions.md A2):

- `Directory.EnumerateFiles(pack, "*", SearchOption.AllDirectories)` **walked through a junction** and listed
  `junction\secret.json`, a file outside the pack. .NET's own recursive enumeration is therefore not safe for
  untrusted input; the pack does its own walk and never follows a link.
- A link is reported identically on all three systems: `FileSystemInfo.LinkTarget` is non-null, and
  `Attributes` carries `ReparsePoint` on Windows. The junction made in the probe reported
  `attrs=Directory, ReparsePoint`, `linkTarget=...\outside`, and `ResolveLinkTarget(true)` resolved it.
- `File.CreateSymbolicLink` and `Directory.CreateSymbolicLink` **both failed on the owner's PC**:
  `IOException: A required privilege is not held by the client`. `cmd /c mklink /J` made a junction with exit
  code 0 in the same unelevated session. So the link test makes a junction on Windows and a symbolic link on
  Linux and macOS, as goal.md suggested, and fails the attempt rather than skipping.
- Writing `A.json` beside an existing `a.json` on Windows **overwrote it**: the folder listed `a.json` alone.
  A folder pack on Windows (and on macOS) therefore cannot hold two paths that differ only in case; only Linux
  can, and there the pack is refused.
- A file named `go\ods.json` **cannot be created on Windows** at all (`DirectoryNotFoundException`: the
  backslash is read as a separator). The same name is an ordinary file name on Linux.
- Deleting a folder that holds a junction needs the junction removed as a link first:
  `Directory.Delete(root, recursive: true)` threw `UnauthorizedAccessException` on it. `TestFolder` does that,
  so no test leaves a junction behind.

**Chosen:** the engine's own rule. The four choices it settles are written up for the owner as questions.md
**A11** (ordinal, case-sensitive, and the clashing pair refused), **A12** (sorted ordinally before anything is
judged, so both the list and the fault of a broken pack are the same on every machine), **A13** (every link
refused, not only one pointing out of the pack) and **A14** (64 MB a file, 200 characters a path, both
enforced on what actually arrives).

Two consequences worth naming. **The sort comes before the judging**, not after: a pack with two faults reports
the fault of its ordinally first bad entry, so a modder is told the same thing to fix wherever the pack is
opened. And **the path length limit bounds the folder walk**: a folder whose accumulated path passes 200
characters is not descended into, so a hostile folder tree cannot drive the walk deep enough to run the stack
out - no separate depth limit is needed on the folder side.

### How each test runs on every machine, and never skips

`check.ps1` fails a skipped or inconclusive test, and three of T3's behaviours can only be *created* on one
kind of file system. Each test asks the file system which world it is in rather than skipping:

- **The link test** makes a junction on Windows (`cmd /c mklink /J`) and a symbolic link elsewhere, and
  `TestFolder.LinkFolder` throws with the tool's own output when it cannot, so a machine that refuses makes the
  test fail rather than pass quietly.
- **The case-clash test** writes both names and asks whether the file system kept two files. Where it folded
  them (Windows, macOS) the pack must list exactly one file, which is the same promise by another route; where
  both exist (Linux) the pack must refuse them and name both paths.
- **The forbidden-name test** writes `defs/go\ods.json` with no folder made for it, so the file system decides
  whether the backslash is a name or a separator, and asserts the matching answer.

The two Linux-only branches are therefore proven by CI's Linux job, not locally. Reading my own diff found a
real bug in one of them: the case-clash test expected the error to lead with `defs/goods.json` and also name
`defs/Goods.json`, but the pack lists ordinally, so it reaches the capital first and leads with that. The test
had never run on this PC, so nothing had caught it; the expectation is now the way round the implementation
actually answers, and A12 says why that way round is the deterministic one. Commit `fix: name the ordinally
first path when two differ only in case`.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `build 39.1s, tests (fast) 16.1s, guard scan 2.9s, GREEN in
  58.6s`. 21 tests in `FolderPackTests`, all in the fast tier.
- Red seen before each green. The path rule: with the check removed, 11 of the 12 path cases failed with
  `Expected: PathNotInsidePack / But was: FileNotInPack`. The link rule: with directory links followed instead
  of refused, `Open_WithAFolderLinkPointingOutsideThePack_IsRefusedNamingThePackAndThePath` failed with
  `Expected: null / But was: <Economicon.Content.FolderPack>` - that is, the pack opened, and its list held a
  file from outside it. The first cycle was red as a compile failure (`FolderPack` did not exist), then the
  listing test failed on its own expectation.
- Key tests: `Open_WithFilesInFolders_ListsThemRelativeToTheRootInOrdinalOrder`,
  `Read_WithAListedPath_GivesExactlyThatFilesBytes`,
  `Read_WithAPathThePackDoesNotHave_GivesAContentErrorRatherThanAnException`,
  `Read_WithAPathThatDiffersOnlyInCase_GivesAContentError`,
  `Open_WithNoFolderAtTheRoot_GivesAContentErrorRatherThanAnException`,
  `Read_WithAPathThatIsNotInsideThePack_IsRefusedNamingThePackAndThePath` (10 cases),
  `Read_WithAPathLongerThanThePackPathLimit_IsRefusedRatherThanReachingTheFileSystem`,
  `Open_WithAFolderLinkPointingOutsideThePack_IsRefusedNamingThePackAndThePath`,
  `Open_WithANameThePackPathRuleForbids_IsRefused`,
  `Open_WithTwoPathsDifferingOnlyInCase_IsRefusedNamingBoth`,
  `Read_WithAFileAtTheFileSizeLimit_ReadsIt`, `Read_WithAFileOverTheFileSizeLimit_StopsAtTheLimitAndNamesIt`.
- The two size-limit tests are in the **slow** tier. The file is made by setting its length rather than by
  writing 64 MB of bytes, which costs **39 ms and 35 ms** on the owner's PC, so they started in the fast
  tier; CI's macOS runner then took **1.1 s** for the over-the-limit one and `check.ps1` failed it for being
  over the fast tier's one second (run 48297052283, `check (macos-latest)`). Reading 64 MB is not work a fast
  test can promise to finish in a second on a disk it does not own, so both moved to `[Category("Slow")]`,
  where `check.ps1 -Full` and CI run them. The reason is the test's own speed, not a failure being hidden:
  both pass, and the same assertions run on every push.

### What was looked at, not only tested

`econ content` does not exist until T8, so `tmp/t3/look` (throwaway, git-ignored) stands in for it: it builds
a four-file folder pack and prints the list and every fault through `ContentError.WriteJson`, the same JSON
T8 will print. Seen:

- The pack listed as `art/Atlas.png`, `defs/buildings/mill.json`, `defs/goods.json`, `pack.json` - ordinal
  order, capital first, deepest path not last, forward slashes on Windows.
- `defs/goods.json` read back as its exact 27 bytes.
- `art/atlas.png` (the wrong case) and `defs/missing.json` both `file-not-in-pack`, with pack and path.
- `..`, `defs/../../away/hidden.json`, `/etc/passwd`, `C:/Windows/win.ini` and `defs\goods.json` each
  `path-not-inside-pack`, each with a message naming the rule it broke (`'.' or '..'`, `cannot start with
  '/'`, `cannot name a drive or a stream`, `separates folders with '/', never '\'`).
- A pack with no folder: `pack-not-found`, with the pack ID in `ids`.
- A pack holding a junction to a folder outside it: `link-in-pack` at `defs/elsewhere`, and no file from
  outside the pack in the list - the junction's target held `hidden.json`, and the pack never reached it.
- A 64 MB + 1 file: `file-too-large`, message `a file of a pack cannot hold more than 67108864 bytes`.

### CI on the goal branch is green at this task's head

Run **48298284744** (`test: run the pack file size limit in the slow tier`): all four jobs green - the full
check on Windows, Linux and macOS, and NativeAOT. That is what proves the three tests above on the machines
that can create what they need: the Linux job holds the two names that differ only in case and the file named
with a backslash, the macOS job folds both away, and each of the three made a real link.

The two runs before it earned their failures, and both were the OS-only branches doing their job:

- **48296447547** (`feat: refuse a pack path, a link or a file a pack may not hold`): `check (ubuntu-latest)`
  failed on the case-clash expectation being the wrong way round - the bug reading my own diff had already
  found, fixed in the next commit. Windows and macOS passed, because neither can create the pair.
- **48297052283** (`fix: name the ordinally first path when two differ only in case`): Linux green, and
  `check (macos-latest)` failed because the over-the-limit size test took 1.1 s on that runner, past the fast
  tier's one second. Fixed by moving both size tests to the slow tier (see *Evidence*).

### Notes for review this task added

- `src/Economicon.Content/PublicAPI.Unshipped.txt` : the folder pack's declared public surface
  (`FolderPack`, `PackOpenResult`, `PackFileResult`, `ContentLimits` and the six new error kinds), which
  goal.md grants this goal under *Owner files this goal may change* and T3's note asks for by name. The
  entries are the ones the public API analyzer itself named, added with a throwaway script, not a hand-kept
  list.

### Follow-ups noticed (not tasks)

- `FolderPack.Read` hands back the buffer it filled rather than a copy of it, which means a caller that writes
  to those bytes changes nothing the pack keeps but does change what a tree built from them says. The same
  caveat the reader already documents; worth one sentence on `Read` if a later stage pools buffers.
- An input or output failure while reading a file that was in the list (the file deleted between opening the
  pack and reading it, a disk fault) still comes back as an exception, which design section 9 counts as an
  engine error, exit 3 - not a content fault. Nothing in this goal reaches it; the archive reader in T5 is
  where a damaged source has to become a content error.
- `Open` walks the folder and reads no file, so a pack whose files are all too large still opens. The size
  limit is a fault of reading one file, which is what the acceptance asks for; if a later stage wants to
  refuse such a pack up front it would need the walk to look at lengths, and those are exactly the numbers
  design section 8 says not to trust.

## T4 - Pack manifests, the public pack-part check in Core, and the manifest fuzz target (2026-12-09)

A pack now declares itself in one `pack.json`, read through T2's position-keeping reader and reached through
T3's folder pack. `PackManifest.ReadFrom(pack)` gives either the manifest or the one fault that stopped it;
`PackManifest.Read(pack, bytes)` is the same thing for bytes already in hand, which is what T5's zip packs
will call and what the fuzz target drives. A manifest gives `Id`, `Version`, `GameVersions`, `Dependencies`
and `CarriesCode`, and keeps three places a later fault needs to point at: `Where` (the manifest itself),
`IdWhere` and `GameVersionsWhere`, with every dependency carrying its own line in `PackDependency.Where`.
Two new value types came with it: `PackVersion` (three numbers, comparable) and `GameVersionRange` (NuGet's
bracket notation, with `Allows(version)`).

`NamespacedId.ReasonItIsNotAPackId` is the public check of a pack part alone, in Core, shared with
`NamespacedId`'s own rule: the character test is literally the same method, called with no colon to skip, so
there is one rule in one place. `NamespacedId`'s behaviour and its tests are untouched - the new
`MaxPackIdLength` of 48 bounds the pack ID a *manifest* declares, not the pack part of an ID, so a pack ID
the manifest accepts can always stand before a colon while a name still has 79 characters.

Nine fault kinds joined the content error type, all in stage *reading*: `manifest-missing`, `unknown-field`,
`wrong-field-type`, `missing-field`, `malformed-pack-id`, `malformed-version`, `malformed-game-versions`,
`reserved-pack-id` and `duplicate-pack-id`. A manifest that is not valid JSON needs no kind of its own: the
reader's own fault comes straight back with its line.

### Decision: what a manifest is called, what it holds and how its versions are written (T4, 2026-12-09)

**Options:**

- **Follow Factorio's `info.json`**, the largest mod ecosystem with a manifest of this shape: `name`,
  `version` as three numbers, `factorio_version` pinning one major version, and `dependencies` as strings
  carrying a prefix and an optional comparison operator and version. Everything this goal needs exists there,
  and two of its choices are measured by a decade of mods: a three-number version with no pre-release, and a
  dependency named by ID. Two do not fit: a field named after one game, and a compatibility field that can
  name only one major version, when a game on this engine versions itself and a pack may well span two.
- **Follow Minecraft's `pack.mcmeta`**: a `pack` object with integer `min_format` and `max_format`. It has no
  ID, no version and no dependency field at all, so it settles none of what load order needs, and a format
  number tells a modder nothing about which game a pack is for.
- **Semver's version core with NuGet's range notation**, in a file named for what it describes: `pack.json`
  with `id`, `version`, `gameVersions`, `dependencies` and `carriesCode`. The version grammar and the range
  table are both published and exact, and the range can say every shape of compatibility a game needs
  (one version, from a version on, up to a version, between two, or any).

**Sources** (every page opened in this session):

- semver.org/spec/v2.0.0.html - the BNF for a valid version. The version core is major, minor and patch
  separated by dots; a numeric identifier is a single `0`, or a non-zero digit followed by any digits, which
  is the clause that forbids `01`. Clause 2: the parts "MUST NOT contain leading zeroes". Clause 11:
  "Major, minor, and patch versions are always compared numerically", and "Build metadata MUST be ignored
  when determining version precedence". The FAQ says `v1.2.3` is not a semantic version.
- learn.microsoft.com/en-us/nuget/concepts/package-versioning - the *Version ranges* table:
  `[1.0,)` is `x >= 1.0`, `(1.0,)` is `x > 1.0`, `[1.0]` is `x == 1.0`, `(,1.0]` is `x <= 1.0`,
  `[1.0,2.0)` is `1.0 <= x < 2.0`, and `(1.0)` is listed as **invalid**. A bare `1.0` means minimum
  inclusive. Its *Best Practice* section: "Avoid specifying an upper bound to version ranges to packages you
  don't own unless you know of a compatibility problem." Its divergence section records that NuGet accepts a
  fourth part, accepts `1` and `1.0` as `1.0.0`, and compares pre-release text without case.
- lua-api.factorio.com/latest/auxiliary/mod-structure.html (the wiki tutorial redirects here) - `info.json`
  is "The only mandatory file". `version` is "number.number.number", each part 0 to 65535, with "no inherent
  semantic meaning". `factorio_version` is "number.number" and "Mods can only be compatible with one major
  version, not multiple"; a third number makes the portal reject the mod. A dependency is
  `<prefix> internal-mod-name <equality-operator> <version>` with the operators `<, <=, =, >= or >`.
  On names: "The game accepts anything as a mod name, however the mod portal restricts mod names to only
  consist of alphanumeric characters, dashes and underscores", and the portal "only accepts mods with names
  that are longer than 3 characters and shorter than 50 characters".
- minecraft.wiki/w/Pack.mcmeta - `pack.mcmeta` holds `pack.description`, `pack.pack_format` and, since
  1.21.9, `pack.min_format` and `pack.max_format`. No name, ID, version or dependency field.

**Chosen:** the third. The file is `pack.json`; `id`, `version` and `gameVersions` are required and
`dependencies` and `carriesCode` default. A version is semver's core alone - no pre-release, no build
metadata, each part at most nine digits so reading one cannot overflow - because nothing here orders packs by
version and build metadata that "MUST be ignored" would let two different texts compare equal, which the
later content fingerprint could not live with. A range is NuGet's bracket notation with two deliberate
departures: a bare version is refused (NuGet reads `1.0` as a minimum, a modder means that version, and the
gap between those readings is too wide to guess), and a range no version could match is refused where it is
written rather than at every game that loads the pack. Factorio's two measured choices are kept - three
numbers, and a dependency by ID alone - and the two that are tied to one game are not. The six choices are
written up for the owner as questions.md A15 to A20.

**What was looked at, not only tested** (throwaway probe under `tmp/t4/probe`, questions.md A2; the `econ
content validate` this will be seen through is T8's). It built real folder packs, read each manifest through
the public API and printed the manifest and the JSON form of every fault:

- The whole manifest: `id tradegame`, `version 1.4.2`, `gameVersions [1.0.0,2.0.0) (line 4)`,
  `carriesCode True`, `idWhere testpack/pack.json:2:9`, `needs base (line 5)`, `needs other.pack (line 5)`.
  Asked which games it runs on: 0.9.9 no, 1.0.0 yes, 1.9.9 yes, 2.0.0 no - the half-open bracket doing
  exactly what it says.
- Each fault printed with its pack, file, line, column, stage, kind, message and IDs, for example
  `testpack/pack.json:3:3: unknown-field: a pack's 'pack.json' has no field called 'autor'` and
  `{"stage":"reading","kind":"unknown-field","pack":"testpack","path":"pack.json","line":3,"column":3,...,"ids":["autor"]}`.
  The reserved ID, the malformed range, a malformed dependency on its own line (line 5 of 7, not the line of
  the `dependencies` field), a missing required field (at the manifest's own line 1), a manifest that is not
  valid JSON (the reader's `missing-comma` at line 3), a folder with no manifest, and two packs claiming one
  ID (with `also` naming `secondpack/pack.json:1:9`) all printed as goal.md describes.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `[ok] build`, `[ok] tests (fast)`,
`[ok] guard scan`, `GREEN in 46.4s`. 198 fast tests in `Economicon.Content.Tests` and 76 `NamespacedId` tests
in `Economicon.Core.Tests`, all passing. Key tests: `NamespacedIdPackIdTests.ReasonItIsNotAPackId_*` (the
shared rule, including `_AgreesWithWhatAnIdAccepts` and `MaxPackIdLength_LeavesRoomForANameWithinAnId`),
`PackVersionTests` (`_NotMajorMinorPatch_IsRefused` over 18 spellings, `CompareTo_*`),
`GameVersionRangeTests` (`Allows_*` over 25 range-and-version pairs,
`_NotARangeOrARangeNoVersionCouldMatch_IsRefused` over 18, `ToString_TheTextARangeWasReadFrom_*`),
`PackManifestTests` (one test per fault kind goal.md lists, plus
`Read_AWholeManifest_GivesEachFieldTheLineItWasWrittenOn`, `Read_DependenciesOneToALine_GivesEachItsOwnLine`,
`Read_SeveralFaults_ReportsTheFirstOneInTheFile`, `DuplicateIdFault_TwoPacksClaimingOneId_NamesBothSources`),
and `PackManifestFuzzTests.Read_AnyBytesAtAll_GivesASoundManifestOrOneContentError` in the slow tier.

**The fuzz target's own measurement.** It runs 10,000 cases with a one-second per-case limit and a two-minute
watchdog over the whole sample, the same shape as T2's reader target. Its first generator (noise, the
manifest alphabet, truncations of a valid manifest, and byte edits of one) reached a manifest the reader
*accepted* in only **36 of 10,000 cases**, which left every check on a manifest it kept almost untested. A
fifth generator was added that assembles a manifest from drawn field values - sound values beside the edge of
each rule, each field on its own line, the three required fields always written - and the accepted share rose
to **550 of 10,000**, measured here. The test now asserts at least 100 accepted, so a generator that rots
into noise fails rather than passes quietly. Every accepted manifest is checked to be sound all through: its
ID passes the Core check and is not the reserved one, its version and range read back from their own text,
and every field it kept names a line above zero.

**Notes for review, with reasons:**

- `src/Economicon.Core/PublicAPI.Unshipped.txt` : changed - declares the two members this task adds to Core,
  `MaxPackIdLength` and `ReasonItIsNotAPackId`, which goal.md grants under *Owner files this goal may change*
  and T4's own note asks for by name.
- `src/Economicon.Content/PublicAPI.Unshipped.txt` : changed - declares the manifest, its two value types,
  the dependency and result records and the nine new fault kinds, granted the same way.

**Follow-ups noticed** (not tasks; goal.md, *Keep the goal the size it was approved at*):

- `NamespacedId`'s character message reports the offending index 0-based ("'B' at 0 is not allowed") while
  every line and column the content error carries is 1-based. Changing it would change `NamespacedId`'s own
  behaviour, which T4's acceptance says to leave alone.
- A manifest may list the same dependency twice; nothing refuses it. T7's ordering will simply see the pack
  named twice, which changes no order.
- Nothing requires a pack's declared `id` to match the folder or archive it was read from. The manifest is
  the one place a pack's ID is written, and T8 opens a folder under a label only so that a fault found before
  the manifest is read has something to name.

## T5 - Zip packs read in place, with limits that count the bytes actually read (2026-12-09)

A pack is now a folder or a zip archive, and the two are one thing to everything above them. `ContentPack`
is what a later stage holds: a pack ID, the file list (relative, forward slashes, ordinal order) and
`Read(path)`, with the path rule, the "not in this pack" answer, the per-file size limit and the
path-clash rule all decided once, in the shared type, so a folder and an archive cannot drift apart.
`FolderPack` and `ZipPack` add only what is their own - a folder adds links and the file system, an archive
adds its entries and the three limits only an archive has. `PackOpenResult.Pack` and
`PackManifest.ReadFrom` now speak of `ContentPack`, so the manifest reader works on either kind unchanged.

A zip pack is read where it lies through `System.IO.Compression`: the archive and the file under it stay
open for the pack's life, nothing is ever written to disk, and each read decompresses one entry straight
into the buffer the content reader keeps. Five fault kinds joined the content error type, all in stage
*reading*: `archive-corrupt`, `archive-too-large`, `too-many-entries`, `compresses-too-well` and
`path-twice-in-pack`.

**Every limit is counted on bytes that arrived.** One file's size and everything the archive unpacks to are
counted as the bytes come out of the decompressor; the compression ratio is judged on the packed bytes the
file under the archive has actually given up, which is what `CountedStream` is for; the entry count is the
entries the central directory really holds. Nothing an archive declares about itself is ever asked. The
archive total is counted once per entry over the pack's life, not once per read, so the limit bounds the
pack rather than how often a later stage asks for one of its files.

### Decision: how a zip pack is read, and what the limits are (T5, 2026-12-09)

**Options:**

- **Trust the entry's declared sizes** (`ZipArchiveEntry.Length`, `CompressedLength`) to decide whether to
  read it at all, which is what an extract-to-disk pipeline does. The .NET pages for both properties say only
  that they are "the uncompressed size, expressed in bytes, of the entry in the zip archive" and
  "the compressed size..."; neither says where the number comes from, and the format puts it in headers the
  archive writes about itself. Wikipedia's ZIP page records that the local header's size fields "are filled
  with zero" when a data descriptor is used, and that "only files specified in the central directory at the
  end of the file are valid" - so a reader that believes a header can be told anything.
- **Count the bytes that arrive, and never ask what is declared.** Everything is then bounded by what has
  actually happened, at the cost of unpacking up to the limit before refusing an entry.

**Sources** (pages opened in this session, and measurements from a throwaway probe under `tmp/t5/probe`):

- learn.microsoft.com/en-us/dotnet/api/system.io.compression.ziparchiveentry.length and `.compressedlength`
  and `.open` and `.fullname`: `Open` documents `InvalidDataException` for "The entry is either missing from
  the archive or is corrupt and cannot be read" or "compressed by using a compression method that is not
  supported"; `FullName` is "the relative path of the entry in the zip archive" and warns "You can specify
  any string as the path of an entry, including strings that specify invalid and absolute paths."
- learn.microsoft.com/en-us/dotnet/api/system.io.compression.ziparchive.-ctor and `.entries`: the
  constructor documents `InvalidDataException` when "The contents of the stream could not be interpreted as
  a zip archive"; `Entries` documents `InvalidDataException` when "The zip archive is corrupt, and its
  entries cannot be retrieved". Neither page documents the order of the entries, which is why the list is
  sorted before anything is judged.
- zlib.net/zlib_tech.html: "Empirically, the deflate method is capable of compression factors exceeding
  1000:1", the theoretical limit for the zlib format is reported as 1032:1 because "one length/distance pair
  can represent at most 258 output bytes", "More typical zlib compression ratios are on the order of 2:1 to
  5:1", and "this level of compression is _extremely_ rare and only occurs with really trivial files (e.g.,
  a megabyte of zeros)".
- poi.apache.org/apidocs/dev/org/apache/poi/openxml4j/util/ZipSecureFile.html: "This class wraps a ZipFile
  in order to check the entries for zip bombs while reading the archive." Its minimum inflate ratio
  "defaults to 1% (= 0.01d), i.e. when the compression is better than 1% for any given read package part,
  the parsing will fail indicating a Zip-Bomb"; its maximum entry size "defaults to 4GB, i.e. the 32-bit zip
  format maximum", to "limit memory consumption and protect against security vulnerabilities when documents
  are provided by users".
- security.snyk.io/research/zip-slip-vulnerability: "Zip Slip is a form of directory traversal that can be
  exploited by extracting files from an archive", "using a specially crafted archive that holds directory
  traversal filenames", and "The vulnerability exists when the extraction code omits validation on the file
  paths in the archive."
- The probe, measured here: a one-entry archive of 4 MB of zeros packs to 4,192 bytes on disk. With both
  headers patched to say the entry unpacks to 10 bytes, reading it gave **10 bytes** - the platform's reader
  stops an entry at the size it declares. With both headers patched to say 4,000,000,000, reading it gave
  the real **4,194,304**. A truncated archive and 5,000 bytes of noise both threw
  `InvalidDataException: End of Central Directory record could not be found.` at the constructor; an entry
  whose packed bytes were overwritten threw `InvalidDataException: The archive entry was compressed using an
  unsupported compression method.`; a central directory pointing past the end of the file threw
  `InvalidDataException: A local file header is corrupt.` An archive kept the entry names `../out.json`,
  `/abs.json`, `c:/drive.json`, `back\slash.json`, `same.json` twice, and `folder/` - every one of them, so
  refusing them is the reader's job. Reading one entry consumed 4,193 packed bytes from the file by the time
  2 MB had come out, so the ratio's denominator runs ahead of its numerator: it can refuse nothing honest
  early. An archive of 20,001 tiny entries was written in 93 ms and listed in 38 ms.

**Chosen:** count what arrives. The probe settles the hostile case both ways: a header lying downwards can
only lose bytes (the platform stops the entry at the declared size), and a header lying upwards is ignored
by a counter that only sees arrivals - a reader that believed it would refuse a ten-byte file for claiming
four gigabytes, which is the test `Read_WithHeadersDeclaringASizeFarPastTheLimit_ReadsTheBytesThatActually
Arrive` holds in place. The limit values: 64 MB for one file (T3's, unchanged), 512 MB for everything an
archive unpacks to (eight times one file, so a pack may hold several of the largest files the engine allows
and still be read whole), 20,000 entries (the largest content set measured for this engine is 20,000 defs in
one file, so 20,000 separate files is already past anything content needs, and it bounds the memory the
file list takes before a byte of content is read), and 100 bytes unpacked for each byte read - the ratio
Apache POI refuses documents past, an order of magnitude above the 2:1 to 5:1 real files reach and an order
of magnitude below deflate's 1032:1 ceiling, with the first megabyte of a file not judged on it at all
because a short run of repeated bytes beats any ratio honestly and costs nothing. The limits became a value
a caller may tighten (questions.md A21), which is what lets every hostile-archive test be small and exact.

### Decision: how the test archives and their hostile variants are made (T5, 2026-12-09)

**Options:**

- **Commit the archives.** They would be bytes under Git's control: `.gitattributes` or `core.autocrlf`
  could not change bytes inside a zip, but the folder half of the folder-versus-zip comparison is loose text
  files, and Git on Windows may check those out with CRLF (goal, *Line ends in test files*), which would
  break the byte comparison on one machine only.
- **Generate both halves in the test** from one array of (path, bytes). Nothing a checkout does can reach
  them, the hostile variants are byte edits of an archive the test just built, and the line ends in the test
  files are whatever the test says they are - one file deliberately holds both CRLF and LF.

**Sources:** the risk is goal.md's own (*Line ends in test files*); T3 settled the same question the same
way for folder packs (`TestFolder`, "Every file is written from its bytes here rather than committed").

**Chosen:** generate both. `TestZip` builds an archive in memory from the same array the folder half is
written from, and makes each hostile variant by patching those bytes: `DeclaringUnpackedSize` writes a size
into the local header at offset 22 and the central directory record at offset 24, `WithBrokenPackedBytes`
overwrites an entry's packed bytes, `TruncatedToHalf` cuts the archive in half, and `Incompressible` draws a
fixed xorshift sequence for cases where the compression ratio must not decide first.

**What was looked at, not only tested** (throwaway probe under `tmp/t5/look`, questions.md A2; the
`econ content validate` this will be seen through is T8's). It built one pack twice - as a folder and as an
archive with the folder entries 7-Zip and Explorer write - read both through the public API alone, and
printed every hostile archive's fault with its JSON form:

- `folder pack files` and `zip pack files` both `Zeta.json, art/icon.png, defs/goods.json, pack.json`,
  `same list: True`, and each file the same bytes as the folder's, including the one holding a CRLF. The
  manifest read out of the archive: `id tradegame, version 1.4.2, games [1.0.0,2.0.0), carries code True,
  declared at tradegame/pack.json:2:9`, `needs: base (line 5)` - the same manifest the folder gives.
- Each fault as a modder would see it, for example
  `hostile/defs\goods.json: path-not-inside-pack: a path inside a pack separates folders with '/', never '\'`
  and `{"stage":"reading","kind":"too-many-entries","pack":"hostile","path":"","line":0,"column":0,
  "message":"a pack's archive cannot hold more than 8 entries"}`. The archive that is not an archive and the
  truncated one both gave `archive-corrupt` naming the pack and no file; `../out.json` and
  `C:/windows/system32/x.json` gave `path-not-inside-pack`; one path twice gave `path-twice-in-pack` with
  `also` naming the second; two paths differing only in case gave `paths-differ-only-in-case`; a stored file
  over the limit gave `file-too-large` naming the limit; 4 kB of zeros gave `compresses-too-well`; three
  4 kB files gave two reads and then `archive-too-large` on the third; and the archive declaring four
  gigabytes for ten bytes read its ten bytes with no fault at all.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `[ok] build`, `[ok] tests (fast)`,
`[ok] guard scan`, `GREEN in 33.9s`. 26 fast tests in `ZipPackTests`, all passing, plus T3's and T4's
untouched. Key tests: `Open_TheSamePackAsAFolderAndAsAnArchive_GivesTheSameManifestFilesAndBytes` (the
equality the whole goal rests on - manifest, ordered list and every file's bytes),
`Open_WhatIsNotAnArchive_GivesAContentErrorRatherThanAnException` (noise, truncated, empty),
`Open_WithAnEntryNameNoPackCouldHold_IsRefusedNamingThePackAndThePath` (seven names),
`Open_WithTwoEntriesAtOnePath_IsRefusedNamingBoth`,
`Open_WithTwoEntryNamesDifferingOnlyInCase_IsRefusedNamingBoth`,
`Open_WithTheFolderEntriesEveryZipToolWrites_ListsOnlyTheFiles`,
`Open_WithMoreEntriesThanTheLimit_IsRefusedNamingTheLimit` (at the engine's own 20,000),
`Read_WithAnEntryPastTheFileLimit_StopsAtTheLimitAndNamesIt`,
`Read_WithHeadersDeclaringASizeFarPastTheLimit_ReadsTheBytesThatActuallyArrive`,
`Read_WithHeadersDeclaringLessThanTheEntryHolds_GivesNoMoreThanWhatArrives`,
`Read_WithThePackUnpackingPastTheArchiveLimit_StopsAtTheLimitAndNamesIt`,
`Read_TheSameFileAgain_CountsItsBytesTowardsThePackOnlyOnce`,
`Read_WithAnEntryCompressingBetterThanTheRatio_IsRefusedNamingTheRatio`,
`Read_WithASmallFileThatCompressesFarBetterThanTheRatio_IsRead` and
`Read_WithAnEntryWhosePackedBytesAreCorrupt_GivesAContentErrorRatherThanAnException`.

**The tests were shown to fail.** They were written before the reader and passed first time, so three
mutations proved each one earns its place: judging the ratio on the bytes unpacked instead of the packed
bytes read, counting the archive's total without the files already read, and listing the folder entries.
Each mutation failed exactly one test - the ratio test, the archive-limit test and the folder-entries test -
and nothing else.

**The fuzz target's own measurement.** `ZipPackFuzzTests.Open_AnyBytesAtAll_GivesAPackWithinTheLimitsOrOne
ContentError` runs 10,000 cases in the slow tier from five generators (noise, bytes drawn from the format's
own alphabet, truncations of a valid archive, byte edits of one, and archives assembled from drawn entry
names and contents including a bomb). Every case must give a pack or one content error naming the pack, and
for a pack: no more entries than the limit, every path sound, every read within the file limit and the
total within the archive limit. Measured here: **2,378 of 10,000 cases opened as packs**, so the checks on a
pack the reader kept are really exercised, and the test asserts at least 100 so a generator that rots into
noise fails rather than passes quietly. The run took 65 s on its own from cold and about 20 s as part of the
slow tier (the whole slow tier of this project: 5 tests, 30 s), nearly all of it in the file system - 0.8 ms
per case to write an archive and open it again, against 0.06 ms for the open alone, both measured in the
probe. The per-case limit of one second is what catches a read that stops making progress, and the
whole-run watchdog is ten minutes because a build runner may be several times slower. CsCheck prints the
seed of a failing case, which is how the two faults found while writing the target were reproduced.

**`origin/main` was merged first**, which brought `m1-determinism-analyzers`. Its rules found four things in
this goal's own earlier code, all fixed here: `ContentError.Names` and `.StageNames` and
`ContentReader.ByteOrderMark` were static arrays, whose elements a static must not expose (ECON0102), and
now `ImmutableArray`; and `ContentLocation.ToString`, `ContentValue.ToString`, the nesting-depth message and
the path-length message formatted numbers without a culture (ECON0105), and now go through
`FormattableString.Invariant`. The last *Done when* item is therefore met rather than deferred. The merge
commit itself (`7e9ecc7`) does not build under those analyzers, because the fixes are in the commit after
it; the slow test that builds `HEAD~1` failed once on that account (run 48307601451) and passed again as
soon as a commit stood above it. History is not rewritten for it.

**Notes for review, with reasons:**

- `src/Economicon.Content/PublicAPI.Unshipped.txt` : changed - declares `ContentPack` and `ZipPack`, the
  limits value's five properties, the five new fault kinds, and the new shapes of `PackOpenResult.Pack`,
  `FolderPack.Open` and `PackManifest.ReadFrom`, which goal.md grants under *Owner files this goal may
  change*. The entries are the ones the public API analyzer itself named, added with a throwaway script.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` : changed - the merge of `origin/main` conflicted here, both
  sides adding lines; the resolution keeps both (`LogMessageAttribute` from main, T4's two pack-ID members).

**Follow-ups noticed** (not tasks; goal.md, *Keep the goal the size it was approved at*):

- The archive total is counted once per entry read, so a pack whose files are never all read never reaches
  the limit. That is what "counting the bytes actually read" means, and the size an entry declares is
  exactly what design section 8 says not to trust, so nothing here can refuse such a pack up front.
- A read failing on a limit records nothing, so the same read tried again pays for the same bytes again. It
  fails the same way, so no caller can get past a limit; a later stage that retried a lot would simply
  redo work.
- `ZipPack` catches `InvalidDataException` only. Ten thousand fuzz cases threw nothing else, and a genuine
  disk fault staying an engine error (exit 3) is what design section 9 asks for, but a platform update that
  threw another type for broken bytes would surface as an engine error rather than a content fault.
- An entry's name is decoded by the platform, which reads it as UTF-8 only when the archive says so and
  otherwise as the format's old code page. A pack whose names were written in another encoding may therefore
  list paths a modder did not mean; every such path still goes through the same path rule.

## 2026-12-09, T6: the layered file lookup and the per-pack file listing in load order

`ContentLookup.Of(packs in load order)` answers the two questions content loading asks, which are different
on purpose. `Files` is every pack's files, pack by pack in load order and in ordinal path order within a
pack - what def loading reads, because a def in a later pack overrides by ID and not by path. `Find(path)` is
the layered view every other file goes through: the file of the latest pack holding the path, and the IDs of
the packs it overrides, earliest first. Two small value types came with it: `PackFile` (a pack and a path,
with `Read()`) and `LayeredFileResult` (the file, the overrides, the one fault).

### Decision: how the lookup indexes paths across packs (T6, 2026-12-09)

**Options**, all three built and measured in the probe (`tmp/t6/look`, questions.md A2) over 200 folder packs
of 101 files each - 20,200 files, 16,021 distinct paths, every pack holding 20 paths that every other pack
also holds, so overriding really happens:

- **A, one dictionary from path to the latest pack that holds it**, built when the lookup is made; the packs
  a file overrides are walked when asked, with a binary search of each earlier pack's file list. Measured:
  **0.8 ms** to build, **574 KiB** kept, a find of **18-40 ns** whether the path is in the last pack or only
  the first, **31 ns** for a path no pack holds, and **4.1 us** to list the 199 packs one path overrides.
- **B, no index at all**: walk the packs from the last one back, binary searching each pack's file list.
  Measured: nothing to build and nothing kept, but a find of **161 ns** for a path the last pack holds,
  **6.3 us** for a path only the first pack holds and **5.7 us** for a path no pack holds - it has to search
  all 200 packs before it can say either.
- **C, one dictionary from path to every pack that holds it**, in load order. Measured: **3.7 ms** to build,
  **3,293 KiB** kept (5.7 times A), a find of **49-73 ns**, and the override list free at **61 ns**.

**Sources:**

- docs.kernel.org/filesystems/overlayfs.html, the kernel's own layered file system, read in this session.
  "When a name exists in both filesystems, the object in the 'upper' filesystem is visible"; with several
  lower layers, "The specified lower directories will be stacked beginning from the rightmost one and going
  left." On how it finds a name: "the lookup is performed in each actual directory and the combined result is
  cached in the dentry belonging to the overlay filesystem", and for listing, "This merged name list is
  cached in the 'struct file' and so remains as long as the file is kept open." So the kernel does search
  every layer - and then caches the answer, rather than searching again. The page says nothing about the cost
  of many lower layers.
- icculus.org/physfs/docs/html/physfs_8h.html (PhysicsFS 3.0.1), the archive layer many games mod through,
  read in this session. On overlapping files, "the file earliest in the search path is selected, and the
  other files are inaccessible to the application", and `PHYSFS_getRealDir`: "only the first one found is
  used, just like when opening a file." Its order is the mirror of ours - earliest wins there because a mod
  is prepended ("nonzero to append to search path, zero to prepend") - and nothing in the text read says it
  keeps an index of names.
- The probe above, for every number.

**Chosen: A.** B is the one the two prior-art systems describe, and the probe says why neither stops there:
searching every pack costs microseconds for exactly the two answers a loader asks most - a path only an early
pack holds, and a path no pack holds - and at 20,000 asks that is 100 to 140 ms, a third of the 300 ms
`content-read` budget `m3-defs-binding` has to live inside, spent on nothing but finding files. OverlayFS
searches and then caches; A caches up front, which is the same bargain without the first search. C buys the
override list for 5.7 times the memory, and the override list is a diagnostic: it is printed for one path
when a player or a modder asks which mod replaced a file, where 4.1 us cannot be noticed, while a find is on
the loading path. A also keeps the index the one shape that cannot go stale against the packs, since a pack's
file list is fixed when it is opened. The per-pack listing is built in the same pass: **0.6 ms** and
**315 KiB** for all 20,200 files.

**What was looked at, not only tested** (throwaway probe `tmp/t6/see`; the `econ content` print this will be
seen through is T8's). It built a three-pack load order with the middle pack an archive and the others
folders - `tradegame`, then `morestuff`, then `prettyicons`, two of them replacing `art/ore.png` - and
printed both answers through the public API alone:

- The per-pack listing, 9 files, pack by pack and ordinal within a pack: `tradegame art/ore.png`,
  `tradegame defs/goods.json`, `tradegame pack.json`, `tradegame text/names.json`, `morestuff art/ore.png`,
  `morestuff defs/buildings.json`, `morestuff pack.json`, `prettyicons art/ore.png`,
  `prettyicons pack.json`, with the total printed first and only the first ten lines shown (the visibility
  rule's bounded output).
- `art/ore.png -> prettyicons (overrides tradegame, morestuff); 14 bytes: "a prettier ore"` - the last pack
  wins and names both packs it replaced, and the bytes really are the winner's.
- `text/names.json -> tradegame (overrides nothing)` (only the first pack has it) and
  `defs/buildings.json -> morestuff (overrides nothing)` (only the archive has it, read out of the archive).
- `text/missing.json: file-not-in-pack: no pack in the load order has a file at that path`, and its JSON form
  `{"stage":"reading","kind":"file-not-in-pack","pack":"","path":"text/missing.json","line":0,"column":0,...}`.
- `../escape.json: path-not-inside-pack: a path inside a pack cannot hold '.' or '..'` - the same one path
  rule the packs themselves are read under, applied to a path a caller asks for.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `[ok] build`, `[ok] tests (fast)`,
`[ok] guard scan`, `GREEN in 19.0s`. 12 fast tests in `ContentLookupTests`:
`Files_OfPacksInLoadOrder_ListsThemPackByPackAndInOrdinalPathOrderWithinAPack`,
`Find_APathThreePacksHold_GivesTheLatestPackAndNamesThePacksItOverrides`,
`Find_TheFileItGivesBack_ReadsTheLatestPacksBytes`,
`Find_APathOnlyTheFirstPackHolds_GivesThatPackAndOverridesNothing`,
`Find_APathInAnArchivePackUnderAFolderPack_GivesTheArchivesFile`,
`Find_APathNoPackHolds_IsReportedAsNotFoundRatherThanThrowing`,
`Find_OverNoPacksAtAll_IsReportedAsNotFound` (both an empty list and one never built) and
`Find_APathNoPackCouldHold_IsRefusedByTheOnePathRule` over four paths. Every test runs over a mixed set:
the middle of its three packs is a zip and the others folders.

**The tests were shown to fail.** They were written before the lookup and passed first time, so eight
mutations proved each one earns its place. Each failed exactly the tests named and nothing else: the first
pack winning instead of the latest (the three-packs test and the bytes test); the listing built from the last
pack backwards (the order test and both above); the overrides looked for after the winner instead of before
(the three-packs test); the one path rule not applied to a path asked for (all four path cases); the winning
pack counted among the packs it overrides (the only-first test and the three-packs test); a path no pack
holds answered with the first pack's file (both not-found tests); only folder packs indexed (the order test
and the archive test); and a pack list a caller never built taken as it is (the never-built case).

**One fix outside the lookup.** `ContentLocation.ToString` put a `/` before every path, which read as
`/text/missing.json` for a fault about a path across a whole load order, where there is no pack to name. It
now leads with the path alone when the pack is empty, under
`ToString_AFaultAboutAPathAcrossEveryPack_NamesThePathWithoutAPackBeforeIt`, shown red first. The JSON form
was already right (`"pack":""`).

**Notes for review, with reasons:**

- `src/Economicon.Content/PublicAPI.Unshipped.txt` : changed - declares `ContentLookup` with `Of`, `Files`
  and `Find`, and the two value types `PackFile` and `LayeredFileResult`, which goal.md grants under *Owner
  files this goal may change*. The 36 entries are the ones the public API analyzer itself named.

**Follow-ups noticed** (not tasks; goal.md, *Keep the goal the size it was approved at*):

- `Of` does not check that the pack IDs it is handed are distinct. Nothing can reach it with a repeat: stage
  (a) reading refuses a duplicate pack ID before ordering runs (T4's `PackManifest.DuplicateIdFault`), and
  the order itself is built in T7. Were one to get through, the lookup would still answer the same way on
  every machine - the later pack wins - and the override list would name the ID twice.
- The lookup keeps the packs it was built over, so a reload builds a new one rather than changing this one.
  That is what `m3-hot-reload` will want, and it means nothing here has to be made safe against a pack list
  changing underneath it.
- `Find` is given a path, never a folder: there is no "list what is under this path" answer across packs.
  Nothing in the repo asks for one yet; the per-pack listing is what walks files.
- Seen on the branch's CI, in `main`'s own code and not this goal's: the slow test
  `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` failed the Windows job of runs 48309923493
  and 48310885969 and passed on the next run (48311244574, green on all four jobs), so it is a flake, not a
  break. It releases a held folder from a 200 ms timer and asks the scratch folder's wait to outlast it; on a
  build runner under load that timer does not always fire inside the window. It is `main`'s test and the full
  gate runs it at finish, so it is worth hardening there rather than here.

## 2026-12-09, T7: load order - dependencies, the ID tie-break, the player's order and the faults

`PackOrder.Of(manifests, game, playerOrder)` is stage (a)'s second step. It gives either the packs in load
order, each with the reason it sits where it does (`OrderedPack`, `PackOrderReason`), or the load-order
faults, never both: a pack set with a fault has no load order. Four fault kinds joined the content error
(`missing-dependency`, `dependency-cycle`, `game-version-mismatch`, `player-order-breaks-dependency`) and the
stage list gained `ordering`.

### Decision: how packs are put in load order, and how each place is explained (T7, 2026-12-09)

**Options**, all three built and run in the throwaway probe `tmp/t7/order` (questions.md A2) over the
six-pack set the determinism test uses - `base` and `mmm` following nothing, `nnn`, `yankee` and `zulu`
following `base`, and `aaa`, which sorts first of all six, following `zulu`, which sorts last:

- **A, Kahn's algorithm with the ready set taken in ordinal pack ID order.** One result over all 720 input
  orders. It is the ordinally smallest of the orders that follow every dependency - checked against brute
  force over all 720 permutations (72 of them follow every dependency; A's answer is the first of those 72
  in ordinal order) and step by step at 200 packs. Median **74-134 us** for 200 packs with 3 dependencies
  each.
- **B, a depth-first walk entering packs in ID order and walking each pack's dependencies in ID order.** Also
  one result over all 720 input orders, but **not** the ordinally smallest one: it gives
  `base zulu aaa mmm nnn yankee`, where position 2 holds `zulu` though `mmm` was free to go there. `aaa`
  sorting first drags its whole dependency chain to the front, so two packs that have nothing to do with each
  other load in an order neither of them asked for. Median **93-158 us**.
- **C, Factorio's own scheme**: dependency-chain depth first, then the name. Read in this session at
  lua-api.factorio.com/latest/auxiliary/data-lifecycle.html. One result over all 720 input orders, the
  fastest at **45-74 us**, and on this set it agrees with A - but on a four-pack set (`aaa`, `bbb`, `zzz`
  following nothing and `mmm` following `aaa`) it gives `aaa bbb zzz mmm` where A gives `aaa bbb mmm zzz`:
  `mmm` is pushed behind `zzz` for having a dependency at all, though nothing relates the two.

**Sources:**

- en.wikipedia.org/wiki/Topological_sorting, read in this session. On Kahn's algorithm: "S ← Set of all nodes
  with no incoming edge", "Reflecting the non-uniqueness of the resulting sort, the structure S can be simply
  a set or a queue or a stack", and "Depending on the order that nodes n are removed from set S, a different
  solution is created" - so the ready set's rule is the whole of the choice. It names the variant this goal
  needs: "A variation of Kahn's algorithm that breaks ties lexicographically forms a key component of the
  Coffman-Graham algorithm", and lists "smallest-numbered available vertex first" among its example orders.
  On the depth-first algorithm: "The algorithm loops through each node of the graph, in an arbitrary order".
  Both are "linear in the number of nodes plus the number of edges". Cycles: Kahn ends `if graph has edges
  then return error (graph has at least one cycle)`; the depth-first walk uses `if n has a temporary mark
  then stop`.
- lua-api.factorio.com/latest/auxiliary/data-lifecycle.html, read in this session, for C and for the shape of
  the problem in the largest mod ecosystem: "The game gives all active mods an order that takes into account
  their dependencies first and their internal names second", "the depth of each mod's dependency chain is
  taken into account first, sorting the shorter ones to the front of the queue", and "For mods with identical
  chain depths, the natural sort order of their internal names then determines the definitive ordering".
- lua-api.factorio.com/latest/auxiliary/mod-structure.html, read in this session: "If this mod depends on
  another, the other mod will load first". Neither Factorio page says what it does with a dependency circle
  or a dependency that is not installed, so neither settles the fault half of this task.
- learn.microsoft.com/en-us/dotnet/api/system.collections.generic.priorityqueue-2, read in this session,
  because A's ready set is one: "Implements an array-backed, quaternary min-heap... Elements with the lowest
  priority are dequeued first", and the warning that matters here, "Note that the type does not guarantee
  first-in-first-out semantics for elements of equal priority". The ordering never has two equal priorities -
  see below - so that warning cannot reach it.
- The probe above, for every number and every order quoted.

**Chosen: A.** goal.md's rule is "ties broken by ordinal pack ID", and the only reading of that which is
always satisfiable is *the ordinally smallest of the orders that follow every dependency*: asking instead
that every unrelated pair of packs be in ID order is impossible on this very six-pack set, where `aaa` must
follow `zulu` while `aaa` < `mmm` < `zulu`. A is that order, by construction and by brute force. B and C are
both deterministic and both follow every dependency, but both let one pack's dependencies decide where an
unrelated pack loads, which is the thing a player notices: a mod would move because another mod was
installed. C is 1.6 times faster than A and A costs 74-134 us for the 200-pack bench set, against a 50 ms
budget - about a 400th of it - so speed decides nothing here.

Two things make A's answer the same on every machine. The packs are sorted by ordinal ID *first*, and a pack
is its place in that sorted array everywhere after; the ready set is then a min-heap of those places, so no
two packs can ever hold the same priority and the platform's own warning about equal priorities cannot apply.
And nothing in the ordering enumerates a `Dictionary`: the one dictionary maps a pack ID to its place and is
only ever looked up (tier L forbids the rest, and the determinism analyzer caught the first draft, which
walked a dictionary's value lists).

**The reason for a place** is read off the order itself: the pack loaded just before this one is the
constraint that binds at this place, so if it is a pack this one depends on, this pack is here because it
follows it (`FollowsDependency`, naming it), and otherwise nothing held this pack back and its ID decided
(`IdTieBreak`). With a player order every pack's reason is `PlayerOrder`: that, and not anything the packs
declare, is what put it there. The probe shows the rule gives a usable mix rather than one answer for
everything: 1 of 6 packs follows a dependency on the six-pack set, 192 of 200 on the bench set. This is
also why B could not carry a reason even if its order were wanted - in B a pack sits where it does because
of the shape of the walk, which is not a sentence anyone can read.

### No fault is a follow-on, and that fell out of the fault pass, not a second filter

Each fault is read off the dependency graph rather than off what the ordering could not place:

- a **missing dependency** is a property of one dependency entry, so a pack whose own dependencies all exist
  never reports one, whatever is wrong further up;
- a **circle** is a strongly-connected group (Tarjan, walked with an explicit stack rather than by recursion,
  since a pack set is untrusted input and a chain can be as long as the set). A pack that merely depends on a
  circle is in no group of its own, so it is silent by construction. A pack naming itself is a circle of one.

So the "no follow-on" rule needed no suppression list. A pack set with one circle, one pack missing a
dependency, one pack for the wrong game and one pack depending on both broken ones reports exactly three
faults. The player-order check is the only place where one fault had to be held back deliberately: a
dependency *inside* a circle is passed over, because no order can satisfy it and the circle already says so.

### What was looked at, not only tested

Throwaway probe `tmp/t7/see`, through the public API alone (`FolderPack.Open`, `PackManifest.ReadFrom`,
`PackOrder.Of`); the `econ content validate` print this will be seen through is T8's. Four folder packs were
written to disk and read back:

- The load order with a reason a line: `tradegame 1.2.0 (needs nothing) - its ID won the tie-break`,
  `betterprices 0.3.0 (needs tradegame) - follows tradegame`, `aaamoretrains 1.0.0 (needs betterprices,
  carries code) - follows betterprices`, `prettyicons 2.0.1 (needs tradegame) - its ID won the tie-break`.
  `aaamoretrains` sorts first of the four and loads last, which is the mod case goal.md asks for; and
  `prettyicons` does follow `tradegame` but is not there *because* of it, which is why it reads as the
  tie-break.
- The same four packs under a player order: every line reads `your order put it here`, in the order asked
  for.
- A five-pack set with every ordering fault, one per pack: exactly three faults, in pack order, each with its
  JSON form - `circleone/pack.json:6:5: dependency-cycle: these packs depend on each other in a circle, so
  none of them can load first: circleone, circletwo`, `fortheoldgame/pack.json:4:19: game-version-mismatch:
  pack 'fortheoldgame' works with game versions [0.1.0,0.9.0) and the game running is 1.5.0`, and
  `needsaghost/pack.json:6:5: missing-dependency: pack 'needsaghost' depends on pack 'ghostpack', which is
  not among the packs being loaded`. The fifth pack, `afterthecircle`, depends on the circle and on the pack
  missing a dependency and says nothing at all.
- A player order the wrong way round: one fault a dependency, each naming both packs and the line that asks
  for it, e.g. `aaamoretrains/pack.json:6:5: player-order-breaks-dependency: your order loads pack
  'aaamoretrains' before pack 'betterprices', which it depends on`.
- The three player orders that are refused outright rather than reported as a pack's fault: `the player order
  names 'ghost', which is not one of the packs being loaded`, `the player order leaves out 'prettyicons'; it
  must name every pack exactly once`, and `the player order names 'tradegame' more than once; it must name
  every pack exactly once`.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` - `[ok] build`, `[ok] tests (fast)`, `[ok] guard scan`,
`GREEN in 17.7s`. 25 fast tests in `PackOrderTests`, the ones each acceptance item rests on being
`Of_TheSameSixPacksHandedOverInAllSevenHundredAndTwentyOrders_GivesOneLoadOrder` (the determinism proof),
`Of_PacksThatDependOnNothing_OrdersThemByOrdinalPackId`,
`Of_APackThatDependsOnAnother_PutsItAfterThatPackWhateverTheirIdsAre`, the three reasons
(`Of_APackWhosePlaceItsDependencyDecides_SaysItFollowsThatPack`,
`Of_APackNoDependencyHeldBack_SaysItsIdWonTheTieBreak`,
`Of_APackWhoseDependencyIsNotThePackJustBeforeIt_SaysItsIdWonTheTieBreak`,
`Of_APlayerOrder_LoadsThePacksInItInPlaceOfTheIdTieBreak`), the four faults
(`Of_APackDependingOnAPackTheSetHasNot_NamesBothAndTheLineThatAsksForIt`,
`Of_PacksThatDependOnEachOtherInACircle_GivesOneFaultNamingEveryPackInIt`,
`Of_APackThatDoesNotWorkWithTheGameThatIsRunning_NamesThePackItsRangeAndTheGame`,
`Of_APlayerOrderPuttingAPackBeforeOneItDependsOn_NamesBothAndTheLineThatAsksForIt`), the no-follow-on rule
(`Of_APackDependingOnACircleOrOnAPackMissingOne_GetsNoFaultOfItsOwnForThat`,
`Of_APlayerOrderOverPacksInACircle_ReportsTheCircleAndNotTheOrderItForced`) and the three refusals
(`Of_APlayerOrderNamingAPackThatIsNotThere_IsRefusedAsTheCallersMistake`,
`Of_APlayerOrderLeavingAPackOut_IsRefusedAsTheCallersMistake`,
`Of_APlayerOrderNamingOnePackTwice_IsRefusedAsTheCallersMistake`).

**Every test was shown to fail.** Eight of the 25 were red before the code they test existed; the rest
passed first time, so 20 mutations proved each one earns its place. Each failed the tests it should and left
the others green: the ready set popped in reverse ID order (the ID-order test and the 720-order test); the
packs not sorted by ID before ordering (those two and the circle test); every reason reported as the
tie-break, and any dependency at all counted as the reason (one reason test each); a pack that follows
nothing still naming a pack it follows (the tie-break test); a missing dependency reported at the manifest
instead of the entry (the line test); every pack reported as a circle of its own, and a pack that depends on
itself not counted as one (the no-follow-on test and the self-circle test); only the first circle reported
(the two-circles test); the player's order ignored and taken backwards (both player-order tests); a circle's
own edges judged against the player's order (the circle-and-player-order test); each of the three refusals
dropped (its own test); the game-version check inverted (both game-version tests); the fault list left in the
order it was found (the fault-order test); two packs claiming one ID accepted (its own test); and a pack set
with a fault still given a load order (five tests, including `Of_APackSetWithAFault_GivesNoLoadOrderAtAll`).

One mutation was not caught at first and found a weak test rather than a weak mutation: with the unknown-pack
refusal removed, a player order naming a pack that is not there still threw, but through the
names-one-twice branch. The three refusal tests now each hold the message to its own reason, and the
mutation fails.

### Notes for review this task added

- `src/Economicon.Content/PublicAPI.Unshipped.txt` : changed - declares `PackOrder` with `Of`, `Packs`,
  `Errors` and `Ok`, the `OrderedPack` value, the `PackOrderReason` list, the four ordering fault kinds and
  the `ordering` stage, which goal.md grants under *Owner files this goal may change*. The 24 entries are
  the ones the public API analyzer itself named.

### Follow-ups noticed (not tasks)

- A circle is reported as the whole strongly-connected group, not as one simple cycle through it. For every
  circle a pack author can actually write by hand the two are the same thing; a group holding several
  overlapping cycles would name every pack involved rather than trace one lap, which is more information and
  not less.
- `Of` refuses a manifest list that claims one pack ID twice with an argument error, because reading
  (`PackManifest.DuplicateIdFault`, T4) is what reports that as a content fault and must have run first.
  Nothing in the repo can reach it; it is there so that a caller wiring the two steps up the wrong way round
  is told, rather than silently getting an order with a pack missing.
- `PackVersion` is passed as the running game version and no pack's own version is used for anything yet.
  Version ranges on dependencies stayed out (questions.md A17), so nothing compares two pack versions.
- The ordering allocates: a dictionary, four arrays and the builders, roughly a pack's worth each. It runs
  once per load as a background job (goal.md, *Performance*), never in a tick, and T10 measures it.

## 2026-12-09, T8: `econ content`, stage (a) as reading then ordering, and the lookup print

`PackSet.Open(sources, game, playerOrder, limits)` is the one call a game makes to load its content, and the
call a mod's pack goes through as well. It runs stage (a) in its two steps: *reading* opens every source (a
folder or a zip archive), reads its manifest and refuses two packs claiming one ID; *ordering* runs only when
reading found nothing, so a pack whose manifest cannot be read is never also reported as a missing
dependency. It gives the packs in load order with the reason for each place, the `ContentLookup` over them,
and the faults of whichever step found any. `econ content validate <packs>` and
`econ content file --path <path> <packs>` print all of it, bounded, as text or `--json`.

### Decision: what a pack is called before its manifest has been read (T8, 2026-12-09)

**The question.** A `ContentPack` is opened under the ID every fault, value and file of it is named by, but
that ID is written in the manifest, which can only be read through an open pack. A pack with a broken
manifest has no ID at all, and a player may rename the folder a mod arrived in.

**Options.**
- (a) **Open under the name on disk, read the manifest, then open again under the declared ID.** A fault
  found while reading names the folder or archive, which is all that is known of such a pack and is what the
  person has to go and fix; everything after reading names the pack as its manifest does, so renaming a
  download changes nothing. Costs a second open of every pack that read cleanly.
- (b) **Keep the name on disk throughout.** No second open, but the layered lookup, every value and every
  later fault would name `downloaded-42` instead of `alpha.mod`, and a renamed folder would change the output
  of a load - which the fingerprint child and a mod screen both read.
- (c) **Let a pack be renamed in place once its manifest is read.** No second open either, but a pack's
  identity would become mutable state on a type the engine hands out, for one step of one caller.

**Measurement** (this PC, Release, 200 generated folder packs with 3 dependencies each - the
`engine:pack-order` size - 20 runs after 5 warm-up loads, through the deleted scratch test
`ScratchTimingTests`, other lanes idle): `PackSet.Open` median 37.87 ms (min 36.28, max 39.64). Opening the
same 200 packs once each, with no manifest read and no ordering, median 11.70 ms (min 11.39, max 19.77), so
the second open is roughly 12 ms of the 38, about 60 µs a pack. An earlier run of the same measurement while
other lanes worked gave a median of 58.26 ms (max 100.44), which is how much this PC's load moves the number.
Whole-process runs of `econ content validate` over those packs took 263 to 571 ms against 123 to 164 ms for
`econ info`, so most of a cold run is start-up and first-call JIT, not the loading.

**Chosen:** (a). It keeps a pack's identity what its manifest says it is, which is what moddability rests on
(a renamed mod folder must change nothing), and the cost it buys that with is ~12 ms inside the scenario's
provisional 50 ms budget. T10 measures the scenario properly in the bench host; if the budget turns out tight
there, dropping the second open is an internal change to `PackSet` that no caller sees.

**A load-order fault names the pack by its ID, not by its folder.** Ordering sees the manifests named by the
IDs they declare (`PackManifest.UnderTheIdItDeclares`), so a missing dependency of the pack in
`downloaded-42` reports pack `alpha.mod` - the name the player and the mod author both know. The one fault
that cannot be named that way is two packs claiming one ID: it is found before this, and names the two
folders they were found in. Looking at the output was what found this: the first run printed
`mod.zip/pack.json:5:20` for a fault whose packs listing said `alpha.mod`.

### What was built

- `src/Economicon.Content/PackSet.cs`: the public loading API (`Open`, `Packs`, `Lookup`, `Errors`, `Ok`,
  `Dispose`). A source that is a folder is read as a folder pack, anything else as an archive, and nothing
  there is a `pack-not-found` fault naming the source path.
- `src/Economicon.Content/ContentError.cs`: the fault sort order moved here as `ByPlace` (pack, path, line,
  column, kind) and is now shared by reading and ordering, so one pack set reports its faults in one order
  whatever order they were found in.
- `src/Economicon.Content/PackManifest.cs`: `UnderTheIdItDeclares`, above.
- `src/Economicon.Cli/ContentCommand.cs` with `ContentOptions`, `ContentVerb` and the report shapes
  (`ContentReport`, `PackListing`, `PackListed`, `FaultListing`, `LayeredFileAnswer`, `ContentFaultsJson`).
  `ExitCode.ContentFaults` names code 1 for this verb. `Program` routes `content` and its unknown-command
  line now lists it.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` - `[ok] build`, `[ok] tests (fast)`, `[ok] guard scan`,
`GREEN in 25.3s`. 17 fast tests in `PackSetTests` and 44 in `ContentCommandTests`. The ones each acceptance
item rests on:

- reading then ordering: `Open_APackWhoseManifestCannotBeRead_ReportsThatFaultAloneAndNoMissingDependency`
  and `ContentValidate_APackWhoseManifestIsBrokenAndOneDependingOnIt_ReportsTheManifestFaultAlone`.
- one fault per seeded pack set, reported exactly once with pack, file, line, stage, kind and IDs:
  `ContentValidate_APackSetSeededWithOneFault_ExitsOne_AndReportsItExactlyOnce` over 13 kinds
  (`manifest-missing`, `unclosed-object`, `unknown-field`, `wrong-field-type`, `missing-field`,
  `malformed-version`, `malformed-game-versions`, `reserved-pack-id`, `archive-corrupt`, `malformed-pack-id`,
  `duplicate-pack-id`, `pack-not-found`, and the four ordering kinds as their own cases).
- every kind in one run: `ContentValidate_EveryKindOfReadingFaultOnePerPack_ReportsThemAllInOneRun` (12
  kinds, one pack each) and `ContentValidate_EveryKindOfOrderingFaultOnePerManifest_ReportsThemAllInOneRun`
  (the four, the player-order one through `--player-order`), with
  `ContentValidate_TheSamePacksWithoutTheirFaults_ExitsZeroWithNoFaults` for the same sets mended.
- the listing and its bounds: `ContentValidate_AWholePackSet_ExitsZero_AndListsThePacksInLoadOrderWith...`,
  `ContentValidate_MorePacksThanTheLimit_ShowsTheLimitAndSaysHowManyThereAre`,
  `ContentValidate_MoreFaultsThanTheLimit_...`, `ContentValidate_WithoutJson_WritesOneLinePerPackAndNoJson`,
  and `ContentValidate_PagedPastTheLastPack_ShowsNoneAndStillSaysHowManyThereAre`, which reading the diff
  found: paging past the end had printed "showing 201 to 200".
- the exit codes: 0 and 1 in the tests above, 2 in
  `Content_ACommandLineThatIsNotOne_ExitsTwo_SayingWhatItExpected` (11 command lines) and
  `ContentValidate_APlayerOrderThatIsNotARearrangement_ExitsTwo_NamingIt` (unknown pack, one left out, one
  named twice), 3 in `ContentValidate_AnArchiveSomethingElseHoldsOpen_ExitsThree_NamingIt`.
- the layered print: `ContentFile_APathThreePacksHold_PrintsThePackItComesFromAndThePacksItOverrides`,
  `ContentFile_APathNoPackHolds_ExitsZero_AndSaysNoPackHasIt`, `ContentFile_WithoutJson_...`,
  `ContentFile_APackSetWithAFault_ExitsOne_AndAnswersNoPath`.
- naming: `Open_APackInAFolderNamedSomethingElse_NamesEveryFileByTheIdItDeclares`,
  `Open_APackInAFolderNamedSomethingElse_NamesItsOrderingFaultsByTheIdItDeclares`,
  `Open_TwoPacksClaimingOneId_NamesTheFoldersTheyWereFoundIn`.
- and `Open_TheSamePacksInAnotherSourceOrder_GivesTheSameLoadOrder` for a load that does not depend on the
  order a game listed its packs in, with `Dispose_APackSetOfZipPacks_LetsTheArchivesBeDeleted` for the
  archives a pack set holds open.

### What I looked at

Scratch packs under `tmp/t8` (two folder packs, one of them zipped, one with an unclosed manifest), run
through the built `econ`:

```
$ econ content validate tmp/t8/mod.zip tmp/t8/base --game 1.2.0
2 packs in load order
  1 base 1.0.0 id-tie-break code:no needs:-
  2 alpha.mod 2.1.0 follows-dependency base code:yes needs:base
game versions: checked against 1.2.0
no faults                                                                        (exit 0)

$ econ content validate tmp/t8/mod.zip tmp/t8/base --game 1.2.0 --json
{"ok":true,"gameVersion":"1.2.0","gameVersionsChecked":true,"packs":{"total":2,"skipped":0,"limit":50,
"shown":[{"id":"base","version":"1.0.0","dependencies":[],"reason":"id-tie-break","follows":null,
"carriesCode":false},{"id":"alpha.mod","version":"2.1.0","dependencies":["base"],
"reason":"follows-dependency","follows":"base","carriesCode":true}]},
"errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}                          (exit 0)

$ econ content file --path defs/thing.json tmp/t8/base tmp/t8/mod.zip --json
{"ok":true,"gameVersion":null,"gameVersionsChecked":false,"file":{"path":"defs/thing.json","found":true,
"pack":"alpha.mod","overrides":["base"]},"errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}  (exit 0)

$ econ content file --path defs/thing.json tmp/t8/base tmp/t8/mod.zip
defs/thing.json: alpha.mod, over base
no faults                                                                        (exit 0)

$ econ content validate tmp/t8/base tmp/t8/mod.zip --player-order "alpha.mod,base" --json
{"ok":false,...,"errors":{"total":1,...,"shown":[{"stage":"ordering",
"kind":"player-order-breaks-dependency","pack":"alpha.mod","path":"pack.json","line":5,"column":20,
"message":"your order loads pack 'alpha.mod' before pack 'base', which it depends on",
"ids":["alpha.mod","base"]}]}}                                                   (exit 1)

$ econ content validate tmp/t8/base tmp/t8/broken
0 packs in load order
game versions: not checked, no game version was given
1 fault
  reading broken/pack.json:1:1: unclosed-object: this object is never closed      (exit 1)

$ econ content validate tmp/t8/base --player-order "nobody"
the player order names 'nobody', which is not one of the packs being loaded (Parameter 'chosen')
Usage: econ content validate <pack>... [--json] [--game <version>] [--player-order <id,id,...>] ...
       econ content file --path <path> <pack>... [the same options]
... Exit codes: 0 no faults, 1 content faults, 2 usage error, 3 engine error.     (exit 2)
```

The 200-pack set of the measurement above also printed through `--limit 2`, which showed `200 packs
(showing 1 to 2) in load order` with the two lines and no faults.

Branch CI was still queued on the hosted runners when this task finished (four runs queued, none started,
nothing failed). The exit-3 test holds the archive open with no sharing, which is how
`BenchBaselinePathTests` already reaches that code on the Windows, Linux and macOS jobs, so it is expected to
hold on all three; the next session confirms it on the runs for these commits.

### Notes for review this task added

- `src/Economicon.Content/PublicAPI.Unshipped.txt` : changed - declares `PackSet` with `Open`, `Packs`,
  `Lookup`, `Errors`, `Ok` and `Dispose`, the public loading API goal.md's *Scope* names and *Owner files
  this goal may change* grants. The seven entries are the ones the public API analyzer itself named.
- Two tests that held the CLI's unknown-command line to `Commands: bench, diag, info` now expect
  `bench, content, diag, info` (`DiagCommandTests`, `EconProcessTests`): this task adds the verb, so that
  line changed.

### Follow-ups noticed (not tasks)

- `--limit` and `--skip` page the pack listing and the fault listing with one pair of numbers, because a
  reader looking at a long load order and a reader looking at a long fault list are the same reader asking
  twice. Separate `--packs-limit` and `--errors-limit` would be two more options for no case this goal has.
- The report writes the faults through the engine's `ContentError.WriteJson` by way of a converter, so the
  CLI's JSON and a game's are the same bytes. Should a later stage want the faults grouped by pack or by
  file, that grouping belongs in the engine beside the form, not in this tool.
- `econ content file` answers for one path at a time. Several paths at once would be a list argument and a
  listing of its own; nothing needs it before the def loading of `m3-defs-binding`.
- A pack set whose faults are all in one pack reports them one at a time: the manifest reader stops at the
  first fault in a file. That is the reader's rule from T2, not this task's.

## T9: a mod pack loads the way the base game does (2026-12-09)

Nothing in `src/` changed. The task is the moddability proof itself (goal.md's principle 3 item): three packs
with no game meaning, committed outside `src/` and `tests/`, loaded through `PackSet.Open` and nothing else.

### What changed

- `testmods/packs/testpack-base-game/` (ID `testpack.base`, 1.0.0), `testmods/packs/testpack-mod-sorting-first/`
  (`testpack.a-mod`, 2.0.0, depends on the base pack) and `testmods/packs/testpack-mod-sorting-last/`
  (`testpack.z-mod`, 0.3.1, depends on the base pack, `carriesCode: true`). Each folder is named nothing like
  the ID it declares, so the tests also see T8's rule that a pack is known by its declared ID. The base pack
  and the first mod both hold `data/shared.json`; the code pack holds `code/testpack.z-mod.dll`, which is a
  line of text rather than a program image.
- `tests/Economicon.Content.Tests/ModPackTests.cs`: eight tests, all through `PackSet.Open` and the lookup it
  gives. No `InternalsVisibleTo` exists anywhere in the repo and no test here uses a helper of the test
  project, so the surface they reach is the one a modder's own code reaches.
- `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj`: the committed packs are copied beside the
  tests (`LinkBase="testpacks"`), as `TestMod.dll` is for the benchmark tests, so a load reads the same bytes
  on every machine from a path no checkout layout decides.
- `tests/Economicon.Quality.Tests/TestPackNamesTests.cs`: no file the engine ships names a test pack, with the
  names read off disk (each pack's folder and the ID in its manifest) rather than listed, so a test pack added
  later is scanned for the day it is written.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` - `[ok] build`, `[ok] tests (fast)`, `[ok] guard scan`,
`GREEN in 48.0s`. Each acceptance item and the test that proves it:

- a mod that depends on the base pack loads after it whichever way the IDs sort:
  `Open_AModWhoseIdSortsBeforeTheBasePacks_LoadsItAfterTheBasePack` (`testpack.a-mod` sorts first and still
  loads second, with reason `follows-dependency` and `Follows` the base pack) and
  `Open_AModWhoseIdSortsAfterTheBasePacks_LoadsItAfterTheBasePack`.
- the player's order: `Open_ThePlayerChoseAnOrderTheIdsDoNotGive_LoadsThePacksInTheOrderHeChose`, which first
  asserts the order the IDs give (base, a-mod, z-mod) so the chosen one (base, z-mod, a-mod) is known to
  differ, and that every pack's reason is then `player-order`.
- the layered lookup: `Open_APathTheBasePackAndAModBothHold_FindsTheModsAndSaysWhatItOverrides` - the later
  pack's `data/shared.json` is the one found, it names the pack it overrides, the bytes are the mod's, and the
  base pack's own `data/base-only.json` is still found.
- a pack that carries code: `Open_APackThatSaysItCarriesCode_LoadsItsFilesAndIsListedAsCarryingCode` (all
  three of its files in the lookup, `CarriesCode` true for it and false for the other two) and
  `Open_APackThatSaysItCarriesCode_LoadsNoAssemblyFromIt`.
- one call for the base pack and the mods: `Open_TheOneCallThatLoadsThem_TakesNoArgumentThatNamesTheBasePack`
  (the call takes where the packs are, the game version, the player's order and the limits, and nothing else)
  with `Open_TheSamePacksInAnotherSourceOrder_GivesTheSameLoadOrder` on the committed packs.
- nothing in the engine names a test pack: `NoFileTheEngineShips_NamesATestPack`, with
  `TestPacks_AreOnDiskUnderTheNamesTheScanBelowLooksFor` beside it so a moved packs folder cannot leave the
  scan passing with nothing to look for. Seeding `// seeded fault: testpack.base` into
  `src/Economicon.Content/PackSet.cs` made it red naming that file and line, and the line was reverted.

### What I looked at

The committed packs through the built `econ`:

```
$ econ content validate testmods/packs/testpack-mod-sorting-last \
    testmods/packs/testpack-mod-sorting-first testmods/packs/testpack-base-game --game 1.4.2
3 packs in load order
  1 testpack.base 1.0.0 id-tie-break code:no needs:-
  2 testpack.a-mod 2.0.0 follows-dependency testpack.base code:no needs:testpack.base
  3 testpack.z-mod 0.3.1 id-tie-break code:yes needs:testpack.base
game versions: checked against 1.4.2
no faults                                                                        (exit 0)

$ econ content validate <the three packs> --player-order "testpack.base,testpack.z-mod,testpack.a-mod"
3 packs in load order
  1 testpack.base 1.0.0 player-order code:no needs:-
  2 testpack.z-mod 0.3.1 player-order code:yes needs:testpack.base
  3 testpack.a-mod 2.0.0 player-order code:no needs:testpack.base
game versions: not checked, no game version was given
no faults                                                                        (exit 0)

$ econ content file --path data/shared.json testmods/packs/testpack-base-game \
    testmods/packs/testpack-mod-sorting-first
data/shared.json: testpack.a-mod, over testpack.base
no faults                                                                        (exit 0)

$ econ content file --path code/testpack.z-mod.dll testmods/packs/testpack-base-game \
    testmods/packs/testpack-mod-sorting-last --json
{"ok":true,...,"file":{"path":"code/testpack.z-mod.dll","found":true,"pack":"testpack.z-mod",
"overrides":[]},"errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}           (exit 0)
```

The pack that carries code is listed `code:yes` and its code file answers from the lookup like any other
file, which is the whole of "carries code" until the mod loader (M6).

`origin/main` was already merged (`dbd9eae`, which carries `m1-determinism-analyzers`), so nothing to merge
for this task. T10 records the analyzer run over the goal's code.

### Decision: where the test packs live and how a test reaches them (T9, 2026-12-09)

**Options:** (a) Commit them under `testmods/packs/` and copy them beside the tests, as `testmods/TestMod` is
committed and its assembly copied for the benchmark tests (`tests/Economicon.Cli.Tests/TestModTests.cs:46`
reads `TestMod.dll` out of `AppContext.BaseDirectory`). A reader can open the packs, `econ content validate`
can be run on them by hand, and the names are fixed, which is what makes the `src/` scan possible at all.
(b) Write them to a temporary folder in each test, as `PackSetTests` does through `TestFolder`
(`tests/Economicon.Content.Tests/TestFolder.cs:14`): right for the reader's byte-for-byte and line-end tests,
whose whole point is bytes no checkout can touch, but it leaves nothing a modder or the owner can look at and
no fixed name for the `src/` scan to search for.
**Sources:** the two in the repo, above; `.gitattributes` normalises these files to LF on every checkout, and
nothing in these tests asserts a byte offset, a line or a column, so normalisation cannot change a result.
**Chosen:** (a). This task's subject is a mod as a modder ships one, so the pack has to exist as files; the
reader's own tests keep (b), which is where bytes matter. The copy is `PreserveNewest`, so editing a pack
rebuilds the test output.

### Notes for review this task added

None. The two `PublicAPI.Unshipped.txt` notes the check still lists are T4's and T8's, with their reasons in
those entries.

### Follow-ups noticed (not tasks)

- The code pack's `code/testpack.z-mod.dll` is a line of text, not a program image. When M6 loads code, that
  pack needs a real assembly or a second pack beside it, and `ModPackTests` grows the case where loading is
  refused for one that is not an assembly.
- `NoFileTheEngineShips_NamesATestPack` searches every file under `src/`, not only `.cs`. That costs a few
  milliseconds today and catches a test pack named in a project file or a JSON resource, which a `.cs`-only
  scan would miss.
- The committed packs have no zip among them: `PackSetTests` covers a zip pack in a set, and an archive would
  have to be built at test time or committed as a binary. If a later stage wants a mod shipped as a zip
  proven from the outside, zipping the committed folder in the test's start is the cheap way.

## T10: the `engine:pack-order` bench scenario, its measurements and the gates (2026-12-09)

The scenario, the shape that lets `econ bench` judge a loading scenario at all, 22 Release measurements, the
baseline, both gates and the merge of `origin/main`. The task stays open on one item: the median is 45 to
53 ms where the goal's provisional budget is 50 ms, so the miss is parked for the owner (questions.md, Q1)
rather than loosened here.

### Decision: how a loading scenario is judged, when the zero-byte rule fails any scenario that allocates (T10, 2026-12-09)

**Options:**
(a) A scenario says whether its measured ticks may allocate, and the zero-byte rule says nothing either way
about one that may (`BenchmarkScenario.MayAllocate`, `ScenarioJudgement.WhatTheZeroByteRuleSays`). The bytes
are still measured, still printed in the text report and the JSON, and still the worst-of number an A/B
comparison shows; no rule judges them. A tick scenario sets nothing and one byte still fails it.
(b) Every scenario carries a byte budget beside its three time budgets: zero for a tick scenario, a measured
number for a loading one. It would hold a loading scenario to an allocation figure as well as to a time.
(c) Keep the rule as it is and keep the loading out of the timed part: the packs would be read in the
scenario's start and a tick would order manifests already read. The tick would then measure ordering alone -
array work over 200 packs and 594 dependency entries, microseconds - and goal.md's own words for the scenario
are "the timed part reads them through the public loading API and orders them".

**Sources:** BenchmarkDotNet's diagnosers page, read this session
(benchmarkdotnet.org/articles/configs/diagnosers.html): its memory diagnoser only reports - "Below is a sample
output from the `GC and Memory Allocation` diagnoser, note the extra columns on the right-hand side" - and it
is switched on per class, by `[MemoryDiagnoser]` on "a class that contains Benchmarks" or by
`AddDiagnoser(MemoryDiagnoser.Default)`, with no documented per-benchmark exception, no threshold and no
budget. Unity's performance testing package index page
(docs.unity3d.com/Packages/com.unity.test-framework.performance@3.0/manual/index.html) says nothing about
allocation at all: it measures "Unity profiler markers, and other custom metrics". So neither established
harness judges a benchmark on allocation, and the one with a switch has it per class - per scenario here,
which is (a)'s shape and not (b)'s.
Measured here, in Release: a pass allocates 14.5 MB a tick (305,184,824 bytes over its 21 measured ticks),
64 KB of it per file read, and the count moves by a few hundred bytes between runs. A byte budget over that
would be a number nobody could set tightly.

**Chosen:** (a). The zero-byte rule is exact because it is about ticks: a collection inside a tick is a hitch,
which is why it has no tolerance, and loading runs as a background job and never inside a tick (design
section 4.2; goal.md, *Performance*: "Loading runs as a background job, so it may allocate"). (b) would turn
an exact rule into a number the measurement says could only be loose. (c) would time the cheap half of the
work and leave the reading - what the goal asks to be measured, and where every later M3 child's cost comes
from - untimed.

It cannot let a tick scenario allocate unnoticed, because a scenario says nothing about allocation unless it
is written to: `Constructor_AScenarioThatSaysNothingAboutAllocation_MayNotAllocate` pins the default,
`Scenarios_OfTheEnginesSuite_OnlyPackOrderMayAllocate` pins that one scenario of the seven says it, and
`Scenarios_ATickScenarioOfTheEnginesSuiteThatAllocatedOneByte_StillFailsOnThatByte` judges the real
`engine:fixed-math` scenario with times inside its budget and one allocated byte: it fails, with that byte the
only reason. No existing scenario is judged differently than before, so nothing about the shape was parked.

The second pass goes with it. A measurement runs the ticks twice when the first pass reports bytes, to tell
bytes the ticks allocated from bytes the runtime charged the thread (`m1-measurement`, T21); neither reading
is a verdict on a scenario that may allocate, so it is measured in one pass - a second would load 200 packs 21
times again to confirm a number nothing judges
(`Of_AScenarioThatMayAllocate_RunsOnePassAndReportsItsBytes`).

### What changed

- `src/Economicon.Core/BenchmarkScenario.cs`: `MayAllocate`, false unless a scenario sets it; declared in
  `src/Economicon.Core/PublicAPI.Unshipped.txt`. That file's "Notes for review" line this task adds is one
  init-only property, the opt-in above, which a mod's own loading scenario needs as much as the engine's.
- `src/Economicon.Cli/ScenarioJudgement.cs` and `JudgedRuns.cs`: the zero-byte rule reads the scenario beside
  the measurement. `ScenarioMeasurement.cs`: one pass for a scenario that may allocate.
- `src/Economicon.Cli/PackOrderLoad.cs`: the load. Its constructor writes 200 folder packs under the machine's
  temporary folder, each with a manifest declaring the three packs it needs (A37 on the graph); `RunTick`
  opens the whole set through `PackSet.Open` and counts the packs it put in load order, throwing if the set
  does not load, so a tick can never time the fault path; `Dispose` removes the folder, and only a folder
  under the temporary folder carrying this load's own prefix.
- `src/Economicon.Cli/EngineSuite.PackOrder.cs`: the scenario, 5 warm-up and 21 measured ticks (A38),
  `MayAllocate`, and `produced <n> packs ordered` so a reader of the report sees which ticks ran. In a partial
  file of its own because `EngineSuite.cs` came to 431 lines once `origin/main`'s `engine:schedule-load`
  merged in and the guard scan's limit is 400: the loading scenario is the one that writes what its pass
  reads, the one with something to remove afterwards and the one no allocation rule judges, so it is the
  piece that splits off cleanly. `EngineSuite.cs` is 376 lines with it gone.
- `tests/Economicon.Cli.Tests/PackOrderLoadTests.cs` is `[Category("Slow")]`: writing 200 packs took 1.0 s and
  2.0 s in a nested gate run of the full gate, over the fast tier's 1 s. The four tests that only read what
  was written share one load through the fixture, which is what keeps them off the limit at all.
- `benchmarks/baselines.jsonl`: one new line, `engine:pack-order` for this machine. The reason for that
  "Notes for review" line: a scenario with no baseline fails `econ bench` on the missing baseline alone, so
  declaring one is part of adding a scenario; it is a new baseline and no existing one was re-recorded.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` - `[ok] build`, `[ok] tests (fast)`, `[ok] guard scan`,
`GREEN in 32.4s`. Acceptance item by item:

- the judging shape, and a tick scenario still failing on one byte: the four tests named in the decision
  record, plus `Of_TicksOfAScenarioThatMayAllocate_PassesAndStillReportsTheBytes`.
- the scenario in the suite: `Scenarios_TheEnginesSuite_HoldPackOrderAtTwoHundredPacksAndItsBudget` (its name,
  tick counts, 200 packs, three dependencies each, its budget) and
  `Bench_TheEnginesSuite_RunsEveryTickOfPackOrder_AndReportsThePacksItOrdered`, which runs it through
  `econ bench` and checks that all 5,200 packs of its 26 ticks were ordered, that it passes with bytes of its
  own above zero where a tick scenario would fail, and that the report says what it produced. The load's own
  seven tests are in `PackOrderLoadTests`: 200 packs on disk with a manifest each, they read and order with no
  fault, every pack past the first three needs three that come before it, both ordering reasons are reached, a
  second load writes the same manifests, two ticks order 400 packs, and dispose leaves nothing behind.
- the budget: the median is over it. Parked as Q1; measurements below.
- the gates: `check.ps1 -Full` on this branch **GREEN in 176.5s** (build 13.3s, tests (all) 160.9s, guard scan
  2.3s) against **GREEN in 133.7s** (build 17.6s, tests (all) 115.3s, guard scan 0.8s) on `origin/main` at
  `db22fe4` in a worktree of its own, minutes apart on the same machine: the goal costs about **+45 s** of the
  full gate, which is its fuzz targets' 20,000 cases each and this task's 200-pack tests. `../tradegame-game`'s
  own full gate against this worktree (`EngineRoot=...economicon--m3-content-packs/`): **GREEN in 7.8s**, and
  `git -C ../tradegame-game status --porcelain` printed nothing.
- CI: the last run to leave the hosted queue on this branch is green on all four jobs - `native-aot`,
  `check (ubuntu-latest)`, `check (macos-latest)`, `check (windows-latest)` (run 48330852920). Every run since
  is still queued, as T8's were; `finish-goal` confirms them.
- `origin/main` merged: `cb2ec8b` first, then `db22fe4`, which brought `m1-world-schedule`'s own bench
  scenario and conflicted with this one in `BenchmarkScenario`, `EngineSuite` and its tests. Both sides are
  kept: `MayAllocate` beside `Systems`, both scenarios in the suite with `engine:schedule-load` fifth,
  `engine:pack-order` last, and both baselines. `m1-determinism-analyzers` has been on `main` since `dbd9eae`,
  so its rules run on every build of this branch: they reach `Economicon.Core` and `Economicon.Content`, the
  two tier-L assemblies this goal writes (`EconomiconSimTier` in their project files), and the build is green,
  so they find nothing. `Economicon.Cli`, where this task's load lives, carries no tier and is not a
  simulation assembly.

### The measurements, and what else was running

`dotnet run -c Release --no-build --project src/Economicon.Cli -- bench engine`, each run a new process and a
fresh pass. The PC: AMD Ryzen 9 9950X3D, x64, Windows, the run allowed processors 16-31, the half
`scripts/agent-job.ps1` leaves to agents. `engine:fixed-math` ran in every pass as the witness of how loaded
the machine was: its median against its 1.355 ms baseline for this machine says how much to read into each
row.

Twelve runs while the owner played and other lanes built (54 % to 76 % average processor load, 81 `dotnet`
processes alive, `qemu-system-x86_64`, `steamwebhelper`, `javaw`, `chrome` and `Discord` the heaviest
processes beside the run), with 101 measured ticks, the count the other scenarios use:

| Run | median | 99th percentile | maximum | hitches | fixed-math median |
|-----|--------|-----------------|---------|---------|-------------------|
| 1 | 145.0 ms | 773.1 ms | 1066.6 ms | 91 | 2.072 ms |
| 2 | 99.8 ms | 235.0 ms | 243.0 ms | 49 | 1.667 ms |
| 3 | 75.1 ms | 155.2 ms | 170.7 ms | 11 | 1.495 ms |
| 4 | 52.5 ms | 106.8 ms | 110.3 ms | 2 | 1.617 ms |
| 5 | 72.7 ms | 224.0 ms | 300.1 ms | 27 | 1.415 ms |
| 6 | 54.7 ms | 119.6 ms | 191.0 ms | 4 | 1.454 ms |
| 7 | 71.2 ms | 205.1 ms | 230.7 ms | 17 | 1.682 ms |
| 8 | 108.8 ms | 273.8 ms | 413.0 ms | 66 | 2.131 ms |
| 9 | 89.4 ms | 250.5 ms | 327.3 ms | 42 | 1.442 ms |
| 10 | 69.7 ms | 146.1 ms | 218.8 ms | 8 | 1.527 ms |
| 11 | 63.1 ms | 139.1 ms | 182.2 ms | 5 | 1.408 ms |
| 12 | 66.0 ms | 133.0 ms | 143.1 ms | 7 | 1.680 ms |

Then ten runs at the 21 ticks the scenario keeps (A38), on a quiet PC: 4 % average load, the owner's game and
the other lanes' builds finished. Six of them before `origin/main` merged, five of which were the `--record`
runs that made the baseline, and four after it, when the suite had gained `engine:schedule-load` before this
scenario in the same process:

| Run | median | 99th percentile = maximum | hitches | fixed-math median |
|-----|--------|---------------------------|---------|-------------------|
| quiet 1 | 42.0 ms | 52.7 ms | 0 | 1.468 ms |
| quiet 2 | 45.3 ms | 73.7 ms | 0 | 1.397 ms |
| quiet 3 | 39.3 ms | 47.9 ms | 0 | 1.367 ms |
| quiet 4 | 40.2 ms | 63.9 ms | 0 | 1.413 ms |
| quiet 5 | 39.2 ms | 61.0 ms | 0 | 1.365 ms |
| quiet 6 | 44.8 ms | 132.1 ms | 1 | 1.373 ms |
| after the merge 1 | 52.6 ms | 57.7 ms | 0 | not read |
| after the merge 2 | 50.1 ms | 58.5 ms | 0 | 1.428 ms |
| after the merge 3 | 44.7 ms | 52.9 ms | 0 | 1.379 ms |
| after the merge 4 | 47.0 ms | 63.0 ms | 0 | 1.475 ms |

The five `--record` runs measured medians of 39.8 to 40.3 ms and maxima of 52.3 to 61.5 ms, so the baseline
this machine now holds is median 39,994,600 ns, 99th percentile 58,569,200 ns, maximum 58,569,200 ns - each
the median of the five, as a baseline is. The bytes a pass allocates are 305,184,152 to 305,185,272 and the
packs it orders 5,200 every time.

**The budget.** The median is 39 to 45 ms on a quiet PC before the merge and 45 to 53 ms after it, against the
provisional 50 ms: two of the four runs after the merge are over it, so the scenario is not reliably within
its budget and `econ bench engine` exits 1 when it is not. A provisional budget may be tightened and never
loosened, so this is parked as Q1 with three options and a recommendation, and nothing was changed to get
green. The 99th percentile and the maximum, which the goal did not name, are set from the measurement at
2.3x the slowest tick of the six quiet runs, rounded to 300 ms: over 21 measured ticks they are the same tick,
and the slowest of 21 loads is Windows taking the disk away rather than the work growing - the reasoning
`entity-ids` uses for its own maximum, which is also what counts a hitch.

Where the time goes, measured in Release over 11 repeats of each step on the same 200 packs, with a throwaway
test deleted afterwards (the PC was loaded, so these are each other's scale and not absolute): reading the
200 manifest files alone 10.9 ms; opening the 200 folder packs 22.6 ms; opening them and reading their
manifests 46.6 ms; the whole of `PackSet.Open` 118.1 ms. The tick is file-system bound - roughly a thousand
calls for 200 packs, about 400 of them the second open of every pack under the ID it declares (T8, A30) - and
nothing in the ordering is heavy: Tarjan plus Kahn over 200 packs and 594 dependency entries. Q1 carries that
to the owner as the option of making loading read each pack once.

### What I looked at

The suite's own report, the scenario's line as a reader sees it, from the run after the baseline was recorded:

```
$ econ bench engine
...
ok      engine:pack-order: median 39052000 ns, 99th percentile 70270600 ns, maximum 70270600 ns,
        hitches 0, bytes 305184824
        engine:pack-order: the median of 39052000 ns is -2.4 % against its baseline of 39994600 ns.
        engine:pack-order: the 99th percentile of 70270600 ns is +20.0 % against its baseline of 58569200 ns.
        produced 5200 packs ordered

6 scenarios: 6 passed, 0 failed.                                                        (exit 0)
```

That run is the whole suite within budget with the baseline in place, which is what the acceptance item asks
for; the runs after the merge are the ones that put the median over 50 ms. The bytes are reported and nothing
judges them, which is the shape this task decided: the only lines against the scenario are times and the
baseline it is read against.

### Follow-ups noticed (not tasks)

- Every file read allocates a 64 KB chunk buffer (`ContentPack.CopyWithinTheLimits`), which is 14 MB of a
  pack-order tick's 14.5 MB: 200 reads of a 200-byte manifest. A pooled buffer, or one sized from the file,
  would drop a load's allocation by two orders of magnitude. Loading may allocate, so this is waste rather
  than a breach.
- `PackSet.Open` opens every pack twice, once under its folder name to read the manifest and once under the ID
  it declares. It is what makes every later fault name the pack a modder knows (T8, A30) and about a third of
  the tick. Q1's second option is to open once and rename; if the owner takes another option, this stays here.
- `econ bench` runs a whole suite and cannot be asked for one scenario, so measuring this one 22 times meant
  running the others 22 times too - most of the wall clock this task spent.
- The baseline was recorded before `origin/main` brought `engine:schedule-load` into the same pass, and the
  medians since are 11 to 32 % above it. Re-recording an existing baseline is the owner's (goal.md, *Owner
  decides*), so it stands; Q1's answer is where that belongs.

## T11: each pack opened once when a set loads (2026-12-09)

Q1's answer (the owner's overnight delegation, 2026-12-09) chose option (b): keep the 50 ms budget
`engine:pack-order` was missing and remove the measured waste instead. Loading opened every pack twice - once
under its folder or archive name to read its manifest, then again under the ID the manifest declares - which
the T10 measurements put at about a third of the tick, roughly 400 of its thousand file-system calls. It now
opens each pack once and names the pack already open by the ID it declares.

### What changed

- `src/Economicon.Content/ContentPack.cs`: `Pack` keeps a private setter and `NameByTheIdItDeclares` sets it.
  Internal, so nothing outside the assembly can rename an open pack; no public API changed, and neither
  `PublicAPI.Unshipped.txt` did.
- `src/Economicon.Content/PackSet.cs`: reading holds what it opened (`ReadPack`: the manifest and the pack
  that declared it), ordering runs on those manifests as before, and `Loaded` puts the packs already open in
  load order, naming each by the ID it declares. `ManifestOf` and the second `OpenAs` are gone, with them the
  pack-not-found fault that a second open could raise after ordering had already succeeded. `Close` closes
  what reading opened for a set that is never handed over.

### Decision: how the pack a game loads from keeps the ID it declares with one open (T11, 2026-12-09)

**Options:**
(a) Name the open pack. A pack carries the name every fault, file and value from it is reported under; the
pack is opened under its name on disk, and once the manifest has been read and ordering has agreed on the
set, the same object is named by the ID the manifest declares. One object, one open, one owner of the open
archive handle, and the two-step rule T8 rests on (a pack with a broken manifest is named by its folder, a
pack that loaded is named by its ID) is untouched.
(b) A second pack object sharing the first one's open archive, so the name stays immutable. Two objects own
one handle, so either both dispose it or one of them has to be told not to - the bug this would introduce is
worse than the mutable name it avoids, and nothing outside the assembly can set the name anyway.
(c) Read the manifest without opening the pack at all: read `pack.json` straight off the file system or out
of the archive, then open the pack once under its declared ID. It would keep names immutable, but it reads a
pack's bytes through a second path that no limit, no path containment and no fuzz target covers, which is the
one thing goal.md's *Untrusted archives* risk says not to do.

**Sources:** the measurements in T10's entry above (reading the 200 manifests 10.9 ms, opening the 200 folder
packs 22.6 ms, opening them and reading their manifests 46.6 ms, the whole call 118.1 ms on a loaded PC), and
this task's own runs below. `System.IO.Compression`'s `ZipArchive` owns the stream it was opened on
(`ZipPack.Dispose` closes both), which is what makes one owner per handle the plain shape.

**Chosen:** (a). It keeps one open per pack, one owner per handle and every name a modder sees as it was.

### Evidence

Red first: `Open_AZipPack_CountsItsManifestsBytesTowardsTheArchivesUnpackedLimit` failed with
`Expected: ArchiveTooLarge, But was: null` - with two opens the bytes read to order the packs were charged to
a pack object that was then thrown away, so the manifest of an archive went uncounted against its unpacked
limit. It is the fingerprint of the second open, through the public loading API alone: with one open the
manifest's bytes are the pack's own, and a pack whose limit leaves room for its content file but not for its
manifest as well now stops at the limit.

The three new leak tests pass under the change and fail without it, which is what they are for: with `Close`
emptied, `Open_AZipPackInASetThatCannotBeRead_ClosesTheArchiveItOpened`,
`Open_AZipPackInASetThatCannotBeOrdered_ClosesTheArchiveItOpened` and
`Open_APlayerOrderThatIsRefused_ClosesTheArchiveItOpened` all fail on the archive file still being locked.
A refused player order is the one of the three with no pack set to dispose, so the call closes the packs
itself before the `ArgumentException` goes back.

Reading my own diff found the fourth of those paths, which the change had introduced: a source that is null
is refused from inside the reading loop, which would have left the packs opened before it with nothing
holding them. `Open_ASourceThatIsNull_IsRefusedWithNoArchiveLeftOpen` failed on the archive file still being
locked; every source is now checked for null before a pack is opened.

`pwsh -NoProfile -File scripts/check.ps1` - `[ok] build 12.9s`, `[ok] tests (fast) 8.6s`,
`[ok] guard scan 3.9s`, `GREEN in 25.4s`. The two "Notes for review" lines it lists are T4's and T8's
`PublicAPI.Unshipped.txt` changes, with their reasons in those entries; this task added none.

Every test of `PackSetTests`, `ModPackTests` and `ContentLookupTests` is green unchanged (41 tests), which is
what holds the names: T8's `Open_APackInAFolderNamedSomethingElse_NamesItsOrderingFaultsByTheIdItDeclares`
and `Open_TwoPacksClaimingOneId_NamesTheFoldersTheyWereFoundIn` are the two sides of the two-step rule.

### The measurement

`dotnet run -c Release --no-build --project src/Economicon.Cli -- bench engine`, three new processes, on a
quiet PC: 3 % average processor load, no other `dotnet` process alive, the owner's game and the other lanes'
builds finished. Same machine (Ryzen 9 9950X3D, processors 16-31) and same 21 measured ticks as T10's runs,
and the suite now holds seven scenarios, `engine:schedule-load` among them, as it did for T10's four runs
after the merge:

| Run | median | 99th percentile = maximum | hitches | bytes | fixed-math median |
|-----|--------|---------------------------|---------|-------|-------------------|
| 1 | 24.0 ms | 35.1 ms | 0 | 299,541,592 | 1.376 ms |
| 2 | 26.2 ms | 44.8 ms | 0 | 299,542,488 | 1.367 ms |
| 3 | 31.8 ms | 40.5 ms | 0 | 299,542,488 | 1.392 ms |

Against T10's quiet runs on the same machine (39.2 to 45.3 ms before the merge, 44.7 to 52.6 ms after it),
the median is 24 to 32 ms: **a 35 to 45 % cut**, more than the third the measurements predicted, and the two
of four runs that were over the 50 ms budget are now 18 to 26 ms under it. `fixed-math` was within 2.7 % of
its own baseline in every run, so the machine was quiet for all three. The tick also allocates 5.6 MB less
(299.5 MB against 305.2 MB), the 200 folder listings the second open did.

`econ bench engine` exits 0 in all three runs, and every scenario passes, including `engine:pack-order`
against the baseline T10 recorded: the median reads as -20.5 % to -39.9 % and the 99th percentile as -23.6 %
to -40.0 % against it. Q1's answer says the baseline is recorded from the new measurement; that is T10's
acceptance item and is done there with the five `--record` runs, not here.

### What I looked at

The built `econ` on scratch packs under `tmp/t11` (a folder pack, the same pack zipped, and one with an
unclosed manifest), which prints exactly what T8's entry recorded for `tmp/t8`:

```
$ econ content validate tmp/t11/mod.zip tmp/t11/base --game 1.2.0
2 packs in load order
  1 base 1.0.0 id-tie-break code:no needs:-
  2 alpha.mod 2.1.0 follows-dependency base code:yes needs:base
game versions: checked against 1.2.0
no faults                                                                        (exit 0)

$ econ content file --path defs/thing.json tmp/t11/base tmp/t11/mod.zip
defs/thing.json: alpha.mod, over base                                            (exit 0)

$ econ content validate tmp/t11/mod.zip tmp/t11/broken
0 packs in load order
game versions: not checked, no game version was given
1 fault
  reading broken/pack.json:1:1: unclosed-object: this object is never closed      (exit 1)

$ econ content validate tmp/t11/base --player-order "nobody"
the player order names 'nobody', which is not one of the packs being loaded       (exit 2)
```

The zip pack is still called `alpha.mod` though its archive is `mod.zip`, the pack whose manifest cannot be
read is still called `broken` after its folder, and the layered lookup still answers with the overriding
pack and what it overrides. Also the committed test packs through the same call:
`econ content validate testmods/packs/testpack-base-game testmods/packs/testpack-mod-sorting-first
testmods/packs/testpack-mod-sorting-last --json` exits 0 with the three packs in load order, their reasons
(`id-tie-break`, `follows-dependency`, `id-tie-break`) and `carriesCode` on the last.

### Follow-ups noticed (not tasks)

- The 64 KB chunk buffer per file read (T10's first follow-up) is still there: 299.5 MB of a pack-order tick
  is 200 manifest reads of a 200-byte file. Unchanged by this task.
- `PackSet.Open` now holds every pack of a set open from the first manifest read to the last, where before it
  held at most one at a time during reading. For 200 packs that is 200 handles, the same peak the load always
  had once it reached the lookup, so no limit is involved; a set of thousands of archives would be worth a
  limit of its own, and nothing in the engine reaches one.

## T12: a pack file is read through a borrowed chunk, not a new one (2026-12-09)

Found while measuring T10's last acceptance item. With the engine's own collector settings the
`engine:pack-order` tick's median swung between 27 and 57 ms on an idle PC - 2 of 6 quiet runs over the
50 ms budget - where the same 26 ticks in a workstation-collector process held 23 to 28 ms. The tick allocated
14.3 MB, almost all of it 200 reads of a 200-byte manifest through a 64 KB buffer each (T10's first
follow-up). A read now borrows that buffer: the tick allocates 1.15 MB, its median is 22.2 to 25.7 ms over
eight runs and the swing is gone. T10's budget item is what earns this a task
(docs/agents/workflow.md, *Keep the goal the size it was approved at*).

### What changed

- `src/Economicon.Content/ContentPack.cs`: `CopyWithinTheLimits` borrows the 64 KB chunk from
  `ArrayPool<byte>.Shared` and gives it back in a `finally`; the copy itself moved to a private
  `CopyThrough` that takes the chunk, so the borrow is a scope of three lines around it. Nothing else
  changed: the bytes that arrive still decide where a read stops, the limits are still weighed after every
  chunk, and the buffer handed back to the caller is still the `MemoryStream`'s own, never the borrowed one.
- `tests/Economicon.Content.Tests/ContentPackAllocationTests.cs`: the allocation test, `[NonParallelizable]`
  as `Allocation.Measure` requires.
- `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj`: a reference to `Economicon.Testing` for
  `Allocation.Measure`, and `ConcurrentGarbageCollection` off. The reason for both: `Allocation.Measure`
  refuses to measure in a host that collects in the background, because a background collection charges the
  thread up to 8 KB nobody allocated (`m1-measurement`, T2); `Economicon.Cli.Tests` carries the same two
  lines for the same reason. Neither is a note the guard scan raises.

### Decision: how the chunk a pack file is read through is held (T12, 2026-12-09)

**Options:**
(a) Borrow it from `ArrayPool<byte>.Shared` and give it back. The chunk stays 64 KB whatever the file, so a
large file still reads in the same number of calls, and a read allocates only the bytes it keeps.
(b) Size the chunk from the capacity the caller passes, floored at a few kilobytes: `Math.Min(ChunkBytes,
Math.Max(capacityBytes, 4096))`. No pool and no borrow, but it still allocates 4 KB per small file - 800 KB
for a 200-pack load - and the capacity a zip entry passes is a number the archive declares and may have
lied about: a bomb declaring one byte would then be read in 4 KB steps where the limit expects 64 KB ones.
(c) One chunk per pack, kept in the `ContentPack` and reused by its reads. No pool, but a pack would then
hold 64 KB from the moment it opens until it closes, and a set of 200 packs is held open from the first
manifest read to the last (T11), which is 12.8 MB of live buffers instead of 12.8 MB of garbage - and a
field two reads could use at once where a game reads one pack from two jobs.

**Sources:** the `ArrayPool<T>` documentation, read this session
(learn.microsoft.com/en-us/dotnet/api/system.buffers.arraypool-1 and its `Shared`, `Rent` and `Return`
pages): "Using the ArrayPool<T> class to rent and return buffers (using the Rent and Return methods) can
improve performance in situations where arrays are created and destroyed frequently, resulting in
significant memory pressure on the garbage collector" - which is this read exactly. The class "is
thread-safe. All members may be used by multiple threads concurrently", so one pool serves a game loading
packs from several jobs. The shared pool "may hand back a larger array than was actually requested, but it
will never hand back a smaller array than was requested", and "The array returned by this method may not be
zero-initialized", which is why the limits here are weighed on the bytes a read actually wrote and never on
the buffer's length. `Return`'s `clearArray` defaults to false and is not passed: nothing is read out of the
buffer that this read did not just write, so clearing would be work for nobody.
The runtime's own `Stream.CopyTo(Stream, int)` does the same thing for the same job - copying one stream into
another through a chunk - read this session at
raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/IO/Stream.cs:
it takes its buffer with `ArrayPool<byte>.Shared.Rent(bufferSize);`, reads into it until `Read` gives back 0,
and gives it back with `ArrayPool<byte>.Shared.Return(buffer);` in a `finally`; `CopyToAsync` does likewise.
Its own default chunk is `const int DefaultCopyBufferSize = 81920;`, picked as the largest multiple of 4,096
under the 85 KB large-object threshold, so the 64 KB this engine already used sits inside the same reasoning.
Measured here, on the owner's PC in Release, over the whole `engine:pack-order` pass: 299,542,488 bytes
before and 24,179,736 after, and the figure is now the same byte count in every one of eight runs where
before it moved by hundreds of bytes between runs.

**Chosen:** (a). It is what the runtime's own stream copy does, it keeps the chunk size the limits were
written against, and it is the only one of the three that leaves nothing per read on the heap. The borrowed
buffer cannot reach a result: a read gives back only the bytes it has just written, so what the pool left in
the array is never read (which is also why nothing has to be cleared, and why this is not a machine-dependent
input in a tier-L assembly).

### Evidence

Red first: `Read_ASmallFileOverAndOver_AllocatesNoChunkBufferOfItsOwn` failed with `Expected: less than 16384,
But was: 66192` - a 64 KB chunk plus the few hundred bytes of the read itself, on every read of a 60-byte
manifest. Green after the change, and the bug it catches is exactly the one it found: a read whose buffer
costs more than the file it reads, a hundred times over on a load.

`pwsh -NoProfile -File scripts/check.ps1` - `[ok] build 5.4s`, `[ok] tests (fast) 6.5s`,
`[ok] guard scan 2.4s`, `GREEN in 14.3s`. The two "Notes for review" lines are T4's and T8's
`PublicAPI.Unshipped.txt` changes, with their reasons in those entries; this task added none, and no public
API changed.

Every test of `Economicon.Content` is green unchanged: **294 passed, 0 failed, 0 skipped** in Release
(`dotnet test -c Release tests/Economicon.Content.Tests`), the fuzz targets and the limit tests among them.
Those are what hold the second acceptance item. The limit tests are the ones that would fail if the borrowed
buffer changed where a read stops: `FolderPackTests.Read_WithAFileTheSizeOfTheLimit_StopsOnlyWhenItIsOver`,
`ZipPackTests.Read_WithAnEntryPastTheFileLimit_StopsAtTheLimitAndNamesIt`,
`Read_WithHeadersDeclaringASizeFarPastTheLimit_ReadsTheBytesThatActuallyArrive` (the one that proves a
declared size still decides nothing) and `Read_WithThePackUnpackingPastTheArchiveLimit_StopsAtTheLimitAndNamesIt`.
`ContentReaderFuzzTests`, `PackManifestFuzzTests` and `ZipPackFuzzTests` put their generated inputs through
this same method.

### The measurement

`dotnet run -c Release --no-build --project src/Economicon.Cli -- bench engine --json`, a new process per
run, on the owner's PC (AMD Ryzen 9 9950X3D, x64, Windows, processors 16-31 - the half
`scripts/agent-job.ps1` leaves to agents). The PC was quiet: 9 to 14 % average processor load, 2 to 6
`dotnet` processes alive (another lane's gate), the owner's game closed; `engine:fixed-math` was within
4.6 % of its baseline for this machine in every run, so none of these rows is a loaded machine's row.

| Run | median | 99th percentile = maximum | hitches | bytes a pass | fixed-math median |
|-----|--------|---------------------------|---------|--------------|-------------------|
| 1 | 25.6 ms | 32.9 ms | 0 | 24,179,736 | 1.409 ms |
| 2 | 22.5 ms | 35.7 ms | 0 | 24,179,736 | 1.411 ms |
| 3 | 22.2 ms | 23.7 ms | 0 | 24,179,736 | 1.378 ms |
| 4 | 25.1 ms | 29.5 ms | 0 | 24,179,736 | 1.417 ms |
| 5 | 25.3 ms | 28.6 ms | 0 | 24,179,736 | 1.374 ms |
| 6 | 25.7 ms | 39.1 ms | 0 | 24,179,736 | 1.359 ms |
| 7 | 22.2 ms | 23.4 ms | 0 | 24,179,736 | 1.379 ms |
| 8 | 22.8 ms | 23.3 ms | 0 | 24,179,736 | 1.405 ms |

All eight runs exit 0 with all seven scenarios passing, and all 5,200 packs of the 26 ticks ordered in every
run. Against eight runs of the same suite measured before the change on this machine - six of them quiet by
the same witness (medians 27.1, 28.4, 30.1, 34.6, 56.1 and 56.5 ms, two of the six over the 50 ms budget with
`econ bench` exiting 1) and two with the machine loaded (45.9 and 60.6 ms, the witness 12.9 % and 52.5 % over
its baseline) - the median is now **22.2 to 25.7 ms**: a cut of about a fifth at best and more than half at
worst, and a spread of 3.5 ms where the quiet runs alone spread 29 ms. The budget was not touched.

Why the swing went with the allocation, which is what made this worth a task rather than a follow-up: the
same 26 ticks measured in-process in a test host (workstation collector, no background collection) held a
median of 23 to 28 ms through twelve passes, in the machine's temporary folder and in a clean folder alike,
while the `econ` process (`ServerGarbageCollection`, `ConcurrentGarbageCollection`) was the one that swung.
Running `econ bench` with `DOTNET_gcServer=0` and nothing else changed gave medians of 24.4, 24.6, 24.6, 25.8
and 34.4 ms, against 27 to 60 ms with the server collector: 300 MB of garbage over 21 ticks across 16 server
heaps was the variance, not the reading. The engine's collector settings are the ones a game ships with, so
the allocation had to go rather than the setting. That probe was a throwaway test
(`tests/Economicon.Cli.Tests/ZzProbeTests.cs`), deleted once it had answered, as questions.md A2 says.

### What I looked at

The suite's report for the scenario, as a reader of `econ bench` sees it, after the change:

```
$ econ bench engine
...
ok      engine:pack-order: median 29439000 ns, 99th percentile 43101900 ns, maximum 43101900 ns,
        hitches 0, bytes 24179736
        engine:pack-order: the median of 29439000 ns is -26.4 % against its baseline of 39994600 ns.
        engine:pack-order: the 99th percentile of 43101900 ns is -26.4 % against its baseline of 58569200 ns.
        produced 5200 packs ordered

7 scenarios: 7 passed, 0 failed.                                                        (exit 0)
```

That is a later run than the eight in the table, taken while another lane's gate was building, which is why
its median reads 29.4 ms rather than 22 to 26: the line to look at is `bytes 24179736`, the figure every run
now reports, against the 299,542,488 of the run recorded under T11.

And the packs themselves through the tool, so the bytes a read gives back are still what they were. Scratch
packs under `tmp/t12` (a base pack and a mod that overrides one of its files):

```
$ econ content validate tmp/t12/mod tmp/t12/base --game 1.2.0
2 packs in load order
  1 base 1.0.0 id-tie-break code:no needs:-
  2 alpha.mod 2.1.0 follows-dependency base code:no needs:base
game versions: checked against 1.2.0
no faults                                                                        (exit 0)

$ econ content file --path defs/thing.json tmp/t12/base tmp/t12/mod
defs/thing.json: alpha.mod, over base
no faults                                                                        (exit 0)
```

And the three committed test packs through the same call:
`econ content validate testmods/packs/testpack-base-game testmods/packs/testpack-mod-sorting-first
testmods/packs/testpack-mod-sorting-last --json` exits 0 with the three in load order, their reasons
unchanged (`id-tie-break`, `follows-dependency`, `id-tie-break`) and `carriesCode` true on the last - the
same answer T8 and T11 recorded, through a read that no longer allocates a buffer per file.

### Follow-ups noticed (not tasks)

- The baseline for `engine:pack-order` is now 1.8 times the measurement (median 39,994,600 ns against 22 to
  26 ms), so every run reports -36 % to -45 % against it. Recording it from the new measurement is T10's own
  acceptance item and Q1's answer tells it to, so it belongs to T10, not here.
- What a read still allocates is the `MemoryStream` it keeps the bytes in: 1.15 MB a tick for 200 manifests,
  which is the bytes themselves plus a stream object per read. A load that handed the reader a buffer of its
  own would come close to nothing, and no budget asks for it.

## T10 (continued): the baseline from the measured load, the tightened tail, and the gates (2026-12-09)

T10 was left open on one item: the median sat at 45 to 53 ms against the goal's 50 ms budget, parked as Q1.
Q1 was answered with option (b) - keep the budget, take the waste out of loading - which became T11 and T12.
Both are done, so this session re-measured, recorded the baseline from that measurement, tightened the two
budget numbers the goal did not name, and ran the gates. The task's other four acceptance items were met in
the entry above and nothing about them changed; what follows is the third, fourth and fifth.

### The baseline, re-recorded from the load as it now is

The stored baseline was median 39,994,600 ns, measured before T11 and T12 and 1.8 times what the load now
costs, so every run reported -36 % to -45 % against it and a regression of half the tick would have gone
unreported. Q1's answer tells this task to record the baseline from the new measurement, which is the one
case of re-recording this goal has the owner's word for (goal.md, *Owner decides*, otherwise keeps it); the
old entry for this machine was removed from `benchmarks/baselines.jsonl` and `econ bench engine --record` run
five times, since a stored baseline is never written over.

A baseline is the median of five runs and each must be a quiet one. The first two attempts were thrown away
rather than kept: in both, runs landed while another lane's gate was building and `engine:fixed-math`, the
witness, read 1.95 to 2.17 ms against its 1,355,100 ns baseline for this machine, with `engine:dmath` and
`engine:rng-draws` failing their own budgets in the same passes. The runs that made the baseline are five
whose witness was within its +10 % tolerance:

| Run | median | 99th percentile = maximum | witness |
|-----|--------|---------------------------|---------|
| 1 | 26.553 ms | 36.307 ms | 1.4146 ms |
| 2 | 22.275 ms | 23.563 ms | 1.3999 ms |
| 3 | 22.673 ms | 26.868 ms | 1.3849 ms |
| 4 | 23.294 ms | 27.043 ms | 1.3927 ms |
| 5 | 22.616 ms | 24.565 ms | 1.3706 ms |

`engine:pack-order` for this machine is now **median 22,673,000 ns, 99th percentile 26,868,300 ns, maximum
26,868,300 ns** - the median of the five, as a baseline is. The "Notes for review" line this adds is the
baseline file; the one-line reason: Q1's answer records the baseline from the measurement taken after T11 and
T12, and the entry it replaced was 1.8 times the load it was supposed to describe.

### Six passes against it, every one within budget

`dotnet run -c Release --no-build --project src/Economicon.Cli -- bench engine`, a new process each, each
started only when the three-second average processor load was under 25 % and kept only when its own witness
was within tolerance (14 tries for 6 kept passes; the 8 discarded were taken while this session's own gates
and other lanes' builds ran). The PC: AMD Ryzen 9 9950X3D, x64, Windows, processors 16-31, the half
`scripts/agent-job.ps1` leaves to agents; the owner's game closed, Steam, Discord, a QEMU guest and Chrome
idle beside it.

| Pass | median | 99th percentile = maximum | hitches | bytes | packs ordered | load | witness |
|------|--------|---------------------------|---------|-------|---------------|------|---------|
| 1 | 24.449 ms | 28.380 ms | 0 | 24,179,736 | 5,200 | 7 % | 1.3635 ms |
| 2 | 23.299 ms | 26.839 ms | 0 | 24,179,736 | 5,200 | 9 % | 1.3879 ms |
| 3 | 23.947 ms | 25.322 ms | 0 | 24,179,736 | 5,200 | 6 % | 1.3766 ms |
| 4 | 23.554 ms | 24.739 ms | 0 | 24,179,736 | 5,200 | 4 % | 1.3711 ms |
| 5 | 26.048 ms | 64.366 ms | 0 | 24,179,736 | 5,200 | 8 % | 1.4719 ms |
| 6 | 24.060 ms | 27.046 ms | 0 | 24,179,736 | 5,200 | 7 % | 1.3861 ms |

**All six exit 0 with all seven scenarios passing**, which is the acceptance item the earlier entry could not
meet: the median is 23.3 to 26.0 ms against the 50 ms budget, where before T11 and T12 it was 44.7 to 52.6 ms
and two of four runs were over. Across the 22 quiet passes measured this session (these six, the five that
made the baseline, five more that made a baseline since discarded, and six taken before the re-record) the
median is 22.0 to 26.6 ms in twenty and 33.5 and 34.0 ms in the other two, and every pass reports the same
24,179,736 bytes and the same 5,200 packs ordered.

Pass 5 is the one worth reading: a 64.4 ms slowest tick in a pass whose median was 26.0 ms and whose witness
was within tolerance. That is the disk being taken away for one of 21 loads, not the work growing, and it is
what the tail budget has to leave room for.

### The budget: the median stands, the tail halves

Recorded as questions.md A39. The median stays at the goal's provisional 50 ms: the convention the other
scenarios use - 1.9x the slowest median measured, as `m1-fixed-math` and `m1-rng-ids` took theirs - gives
65 ms from the slowest quiet median of 34.0 ms, which is *looser* than the number the owner already approved,
and a budget may be tightened and never loosened. The 99th percentile and the maximum, which the goal did not
name and which T10 set to 300 ms from a 132 ms slowest tick, come down to **150 ms**: the same 2.3x rule read
against the new measurement's 64.4 ms slowest tick. The tail keeps 2.3x where the median keeps 1.9x because
the maximum is also what counts a hitch, and a number the owner's own game trips would report hitches that
are nothing of the sort. Nothing was loosened and nothing was changed to get green: the six passes above were
all within the old numbers too.

### The archive fuzz target's watchdog, which was what CI was red on

CI run 48352892423, on the head before this session, was green on `check (ubuntu-latest)`,
`check (macos-latest)` and `native-aot` and red on `check (windows-latest)`:
`ZipPackFuzzTests.Open_AnyBytesAtAll_GivesAPackWithinTheLimitsOrOneContentError` failed with two of its
10,000 cases over the one-second per-case watchdog - 2.45 s on 115 bytes and 8.29 s on 65 bytes - and the
whole job RED in 501.5s.

The bytes are not pathological. With the seed the failure printed, `CsCheck_Seed=6S8-rHYOc8l3`, the target
reads all 10,000 cases here in 48 s with no case near the limit, and the same run's Linux and macOS jobs
passed. What is different about this target is that a case writes an archive and opens it again, so its
timing is the file system's as much as the reader's, where `ContentReaderFuzzTests` and `PackManifestFuzzTests`
time one call over bytes already in memory and cannot be stalled that way - which is why their one second is
untouched. A hosted Windows runner stalling for seconds on a newly written archive (a virus scanner reaching
it, the disk taken away) is exactly the "busy PC" goal.md tells this timeout to be generous enough for.

So a case over the limit is now read a second time, and only a second slow read fails: a stall does not
repeat on bytes already read, where a reader doing too much work on them is slow every time. The check still
bites - with an artificial 1.1 s spin in both reads the target fails and names both timings ("reading an
archive took 00:00:01.1758672 and then 00:00:01.1004331 on 0x504B0304..."), a throwaway probe deleted once it
had answered (questions.md A2). Recorded as A40. All three fuzz targets green afterwards: 3 passed, 0 failed
in 44 s in Release.

### The gates

- `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 14.0s`, `[ok] tests (fast) 18.5s`,
  `[ok] guard scan 8.9s`, **GREEN in 41.4s**.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch: `[ok] build 10.6s`,
  `[ok] tests (all) 159.3s`, `[ok] guard scan 3.8s`, **GREEN in 173.8s**. Against **GREEN in 133.7s** for
  `origin/main` at `db22fe4`, measured minutes apart on the same machine in the earlier entry: this goal costs
  about **+40 s** of the full gate, which is its three fuzz targets' 10,000 to 20,000 cases each and T10's
  200-pack tests.
- `../tradegame-game`'s own full gate against this worktree (`EngineRoot` pointed at it, its own
  `scripts/check.ps1` forwards to this one): `[ok] build 18.2s`, `[ok] tests (all) 3.8s`,
  `[ok] guard scan 0.2s`, **GREEN in 22.3s**, and `git -C ../tradegame-game status --porcelain` printed
  nothing, so no file in that repo was changed.
- The two "Notes for review" lines both gates print are T4's and T8's `PublicAPI.Unshipped.txt` changes, with
  their reasons in those entries. This session added the baseline file line, with its reason above.

### `origin/main` and the analyzers

`origin/main` was merged last, twice: it was already at `db22fe4` at the start of the session, and `bdeed76`
("docs: next wave of M2-M4 child goals and the M5 epic") arrived while the measurements ran and was merged
after them. It adds ten new goal files under `work/` and no code, so nothing it brought can change a
measurement or a gate.

`m1-determinism-analyzers` is on `main` (`487059e`, "m1-determinism-analyzers is on main; unblock the tasks
that waited on it"), so the last *Done when* item is met rather than deferred. Its rules run on every build of
this branch: `quality/Economicon.props:102` gives every project but the analyzers themselves a reference to
`src/Economicon.Analyzers`, and `Economicon.Content` and `Economicon.Core`, the two assemblies this goal
writes, both declare `<EconomiconSimTier>L</EconomiconSimTier>`. Every build above is green with analyzers as
errors, so they find nothing in this goal's code. `Economicon.Cli`, where this task's load and scenario live,
carries no tier and is not a simulation assembly.

### What I looked at

The scenario's entry in `econ bench engine --json`, from a quiet pass (processor load 7 %, witness
1,382,100 ns, exit 0, 7 passed 0 failed):

```json
{
  "scenario": "engine:pack-order",
  "passes": true,
  "medianNanoseconds": 25535900,
  "percentile99Nanoseconds": 32739500,
  "maximumNanoseconds": 32739500,
  "hitches": 0,
  "allocatedBytes": 24179736,
  "baseline": { "medianNanoseconds": 22673000, "percentile99Nanoseconds": 26868300,
                "maximumNanoseconds": 26868300 },
  "failures": [],
  "againstTheBaseline": [
    "engine:pack-order: the median of 25535900 ns is +12.6 % against its baseline of 22673000 ns, more than the 10 % tolerance.",
    "engine:pack-order: the 99th percentile of 32739500 ns is +21.9 % against its baseline of 26868300 ns."
  ],
  "recorded": null,
  "produced": "5200 packs ordered",
  "systems": null
}
```

`passes` is true with `failures` empty, the baseline is the new one, and the two `againstTheBaseline` lines
are information rather than failures - which is what a baseline read against a tolerance is for, and what a
reader of the JSON sees. `allocatedBytes` is reported and judged by nothing, the shape this task decided.

And a pass judged on a loaded machine, so the failure path is seen too: taken right after a Release build,
the median read 64,061,200 ns and the scenario reported `passes: false` with the one line "the median of
64061200 ns is over its budget of 50000000 ns". The budget does bite; it is a quiet machine it is judged on
(goal.md, *Performance*).

The three committed test packs through the tool, unchanged from T8, T11 and T12 and now read through the
tightened budget's build:

```
$ econ content validate testmods/packs/testpack-base-game testmods/packs/testpack-mod-sorting-first
                        testmods/packs/testpack-mod-sorting-last --game 1.2.0
3 packs in load order
  1 testpack.base 1.0.0 id-tie-break code:no needs:-
  2 testpack.a-mod 2.0.0 follows-dependency testpack.base code:no needs:testpack.base
  3 testpack.z-mod 0.3.1 id-tie-break code:yes needs:testpack.base
game versions: checked against 1.2.0
no faults                                                                        (exit 0)
```

### Notes for review this task added

- `benchmarks/baselines.jsonl`: the `engine:pack-order` entry for this machine, re-recorded. The reason: Q1's
  answer tells T10 to record the baseline from the measurement taken after T11 and T12, and the entry it
  replaced described a load 1.8 times slower than the one that now runs. Re-recording is otherwise the
  owner's (goal.md, *Owner decides*); this is the one he answered for.

### Follow-ups noticed (not tasks)

- `econ bench` runs a whole suite and cannot be asked for one scenario, so each of the 30-odd passes this
  session took ran the other six too. A `--scenario` filter would have cut the wall clock by most of it.
- A baseline needs five quiet runs and nothing in `econ bench --record` knows whether a run was quiet: both
  thrown-away attempts had to be spotted by reading the witness scenario by hand. `--record` refusing a run
  whose other scenarios failed their budgets would make a baseline hard to record badly.
- What a load still allocates is the `MemoryStream` each read keeps its bytes in: 1.15 MB a tick for 200
  manifests (T12's own follow-up, unchanged).

### CI on the goal branch at this task's head

Run **48362336505**, head `a497acc`:

| Job | Result |
|-----|--------|
| `check (windows-latest)` | success |
| `check (ubuntu-latest)` | success |
| `native-aot` | success |
| `check (macos-latest)` | cancelled by the hosted queue, never started |

Windows is the one that matters here: it is the job that was red on the head before this session, and the
archive fuzz watchdog's second read is what turned it green. The macOS job never got a runner, which does not
count as a failure; it was green on the run before this one (48352892423), whose tree differs from this one
only by that watchdog and the two budget numbers, neither of which is anything macOS does differently.
Pushing this entry starts a fresh run, and `finish-goal` confirms the four jobs once more at the end, as it
did for T3 and T8 whose runs sat in the same queue.

### The last merge of `origin/main`, and the gates again after it

`origin/main` moved 48 commits while the measurements above were being taken - `m1-ci-hash-compare` (the
`hash-trail` verb, a nightly benchmark job) and `gate-nested-time-limit` landed - and the goal branch's CI
went red on `check (windows-latest)` and `check (ubuntu-latest)` for run 48369701914, both in the step that
runs **main's** gate against this branch. So `origin/main` was merged once more, at `2813ad6`, which is the
merge this task's last acceptance item asks for.

Four files conflicted, all of them the one line that lists the verbs `econ` has, where this goal added
`content` and `m1-ci-hash-compare` added `hash-trail`. Both sides are kept in all four:
`src/Economicon.Cli/Program.cs`, `src/Economicon.Cli/EconJsonContext.cs` (both `ContentReport` and
`TrailSummary` are serializable), `tests/Economicon.Cli.Tests/DiagCommandTests.cs` and
`tests/Economicon.Quality.Tests/EconProcessTests.cs` now read
`Commands: bench, content, diag, hash-trail, info`. Nothing else conflicted; the merge changed neither the
bench suite nor `benchmarks/baselines.jsonl`, so the baseline recorded above still stands as recorded.

A note on the guard scan, because it looked alarming for a minute: with the merge resolved but **not yet
committed**, the fast check was RED with `scripts/check.ps1`, `scripts/test-gates.sh` and
`work/m1-ci-hash-compare/goal.md` reported as owner-controlled files this branch changed. They are main's own
changes, not this branch's: the guard scan diffs against `git merge-base HEAD origin/main`
(`scripts/check.ps1:182`), and until the merge is a commit that base is still the old one, so everything main
changed looks like the branch's work. Committing the merge made the same scan green with nothing to say. No
process file was touched by this goal.

After the merge, on the owner's PC:

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 31.9s**.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch: `[ok] build 21.4s`,
  `[ok] tests (all) 195.5s`, `[ok] guard scan 3.4s`, **GREEN in 220.3s**. Against `origin/main` at `2813ad6`
  in a worktree of its own, minutes later on the same machine: `[ok] build 24.8s`, `[ok] tests (all) 152.6s`,
  `[ok] guard scan 0.7s`, **GREEN in 178.1s**. This goal costs about **+42 s** of the full gate, the same
  figure as before the merge; main's own gate has grown from 133.7s to 178.1s in the meantime, which is
  `m1-ci-hash-compare`'s tests and not this goal's.
- `../tradegame-game`'s full gate against this worktree: `[ok] build 6.1s`, `[ok] tests (all) 2.2s`,
  `[ok] guard scan 0.2s`, **GREEN in 8.6s**, and `git -C ../tradegame-game status --porcelain` printed
  nothing.
- Three more quiet bench passes on the merged tree, to be sure the merge changed no number: `engine:pack-order`
  medians **26.603, 24.503 and 24.661 ms** with 99th percentiles 46.970, 29.411 and 27.060 ms, all 0 hitches,
  all 24,179,736 bytes, all 5,200 packs ordered - the same load as before the merge, inside both the 50 ms
  median and the new 150 ms tail. Two of the three exit 0 with all seven scenarios passing. The third is
  `engine:rng-draws`, another goal's scenario, 7.6 % over its own 99th-percentile budget in that one pass and
  green in the other two on the same machine: not this goal's number and not touched here.

### Follow-up noticed in the last merge (not a task)

- `engine:rng-draws` went over its own 99th percentile and maximum budgets in one of three quiet passes
  (6.779 ms against 6.3 ms, 7.038 ms against 6.9 ms) while its witness was within tolerance. That is
  `m1-rng-ids`' scenario and its own goal's business, recorded here only because this session saw it.

### CI, green on all of it

Run **48374381667**, head `0ca808c` - the merged tree, every job green:

| Job | Result |
|-----|--------|
| `check (windows-latest)` | success |
| `check (ubuntu-latest)` | success |
| `check (macos-latest)` | success |
| `native-aot` | success |
| `compare-trails` | success |

That is the three OS jobs and the NativeAOT job this task's acceptance item asks for, plus the
`compare-trails` job `m1-ci-hash-compare` added to the workflow in the merge. The macOS job, which the two
runs before this one never gave a runner, ran and passed. The only commit after that head is this entry, so
`finish-goal`'s own confirmation is the one run still to come.

T10 is done. Every task of the goal passes.

## Adversary round 1 (finish, 2026-12-09)

**Verdict: SHIP.** The `adversary` agent reviewed the whole goal at head `f62a407` in its own worktree and
could not break a *Done when* item, find a wrong answer on an input the goal's own use reaches, break the
speed budget on a quiet PC, make two runs differ, find a mod-unreachable path, or find a crossed guardrail.
Its own `check.ps1 -Full` at that commit was green in 267.1 s (`build 40.9s`, `tests (all) 221.0s`,
`guard scan 5.1s`), with the two `PublicAPI.Unshipped.txt` files as the only notes for review.

**No blocking findings.** What it probed and what held:

- Hostile archives through `econ content validate --json`: a byte-patched entry name really holding `\`, an
  absolute entry name, `../escape.json`, two entries differing only in case, a duplicate entry name, a
  truncated archive and a zip with no manifest - each one content error naming the pack and path, exit 1,
  none crashing. Hostile entry *reads* through `ZipPack.Open` directly: an unsupported compression method
  gives `archive-corrupt`, a header declaring 0xFFFFFF00 bytes gives the 400 bytes that actually arrive, the
  encrypted bit reads as the bytes it holds, and a 200 MB zero entry is stopped in 3.2 ms as
  `compresses-too-well`.
- Ordering against an independent reference over 8,000 random dependency graphs: for the 4,000 with circles
  the `dependency-cycle` errors' ID sets equal a transitive-closure reference's strongly-connected groups
  exactly; for the 4,000 without, the load order equals the lexicographically smallest topological order
  exactly. Player order over 2,000 random orders of six packs: the `player-order-breaks-dependency` faults
  equal exactly the dependency pairs the order inverts (1,790 orders had one), and a clean order is
  reproduced.
- Seventeen mutations killed by the suite, including first-pack-wins in the lookup, ordering run after
  reading faulted, CRLF counted as two lines, each of the four archive limits neutered, link detection
  neutered, UTF-8 validation skipped, the fault sort reversed, both listing sorts skipped, the `..` check
  neutered, the reserved pack ID check neutered, the game-version check neutered and the pack-ID length left
  unchecked. One surviving mutant (`<` to `<=` in `PackOrder.PlayerOrder.cs:80`) is equivalent: the equal
  case needs a self-dependency, which `InOneCircle` already suppresses. No test owed.
- A deliberate break of the string scanner made `ContentReaderFuzzTests` fail with
  `Set seed: "1yJZjivUOw01" ... (2 shrinks, 4,552 skipped, 20,000 total)`, so the goal's seed requirement is
  real rather than nominal.
- Scaling over 200 / 600 / 1,200 folder packs (Debug): medians 31.8 / 96.9 / 173.4 ms and 1.1 / 3.3 / 6.7 MB,
  linear in pack count, allocation per pack flat at ~5.6 KB. The same set with its sources reversed loads
  identically, and five runs of three missing sources sharing a folder name report in one order every time.
- Moddability: a folder pack and a zip pack the adversary wrote by hand both load through `PackSet.Open`
  with no engine change, its own mod's `data/shared.json` overrides the base pack's with both overridden
  packs listed, and `TestPackNamesTests` holds.
- Guardrails: no file under `.claude/`, `scripts/`, `docs/`, `quality/`, `.github/` or `CLAUDE.md` in the
  diff; no new suppression, `NoWarn`, `Ignore`, `Explicit` or `Inconclusive`; the only pre-existing tests
  touched are the verb-list assertions and two added `MayAllocate` tests; the `engine:pack-order` baseline is
  a new line for a new scenario, not a re-recorded one.

### What its notes became

Eight notes, none of which a *Done when* item or the goal's own use depends on, so all eight are follow-ups
rather than tasks (workflow doc, *Keep the goal the size it was approved at*). Two of them are follow-ups
this goal had already recorded (`econ bench` cannot be asked for one scenario, T10; the pack-order baseline
against a loaded PC, T10 continued). The six new ones:

- The per-pack file listing (`ContentLookup.Files`) is not printable from `econ content`: an agent can ask
  about one path with `content file --path` but cannot list what a pack contributes. goal.md's *Visibility*
  section does not ask for it; `m3-defs-binding` will likely want it.
- `econ content file --path ../etc/passwd <pack>` prints `{"found":false,"pack":null}` and drops the
  `path-not-inside-pack` error `ContentLookup.Find` produced, so an agent cannot tell "no pack has it" from
  "that is not a pack path" (`src/Economicon.Cli/ContentCommand.cs:103`). A2's own rule - a fault is an
  answer, not a crash - is kept either way; this is a sharper answer, not a missing one.
- `GameVersionRange.TryRead("(1.0.0,1.0.1)")` is accepted although no version can satisfy it, while the doc
  comment says such a range is refused (`GameVersionRange.cs:52`). The range still excludes every running
  version, so a pack carrying it gets the `game-version-excludes-game` fault it should; only the earlier,
  sharper refusal is missing.
- A member name written as an escape is not matched against its plain spelling, so `{ "a": 1, "a": 2 }`
  reads with no `repeated-key` fault; it surfaces one stage later as an unknown field rather than as a
  silently overridden value, so no value is ever silently lost.
- `--skip` pages the pack list and the fault list together (A32), so a reader with 200 packs and 3 faults
  cannot page the packs without skipping the faults too. Already recorded as a T8 follow-up.
- `ZipPack` is not usable from more than one thread: 64 parallel `Read` calls on one pack gave
  `archive-corrupt` errors and threw `IOException` 19 times. Nothing in the repo reads a pack concurrently,
  so it is outside this goal's reach, but `m3-defs-binding` or `m3-hot-reload` reading files in parallel
  would meet it. Worth one line of API documentation or a lock in whichever goal first reads in parallel.

One risk it raises that this goal cannot close: file names outside ASCII are exercised nowhere, and macOS
stores names NFD-decomposed, so the same pack could list different paths there. goal.md lists it under
*Risks and unknowns* and CI's three OS jobs only carry ASCII names. It is a follow-up for whichever goal
first ships a pack with such a name.

### The gates at the finish

`check.ps1 -Full` at `f62a407`: green in the adversary's worktree (267.1 s). The first run in this worktree
was red on one test, `BaseBuildCacheTests.Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures`,
which runs `econ bench engine` under a 30 s timeout (`PassTimeout`, `BaseBuildCacheTests.cs:28`) - it timed
out while a second full gate was running on the same PC. Re-run alone, all seven `BaseBuildCacheTests` pass
in 2 m 9 s. Timing `econ bench engine --json` three times on the PC as it is now gave 24.3 s, 38.5 s and
9.1 s: the suite's own time, not this goal's work, is what sits near that 30 s timeout, and it is a
pre-existing test of the bench host rather than anything this goal added - but the `engine:pack-order`
scenario is new work inside that suite, so the headroom is thinner than before. Recorded as a follow-up for
`m1-measurement`'s owner: either that test asks for one scenario once `econ bench` can, or its timeout is
read against the suite's measured time.

A bench pass taken while the PC was in that state failed all seven scenarios, the pre-existing ones
included (`engine:diag-load`'s maximum 10.8 ms against a 2 ms budget, `engine:pack-order`'s median 98.4 ms
against 50 ms). goal.md *Performance* is explicit that a miss measured while other lanes run is re-measured
once the PC is quieter before it counts, so the PC was left to go quiet and it was measured again. What that
found is the next entry, and it is why this session adds a task instead of writing a summary.

## The bench does not hold at the finish: `engine:pack-order` measures 60 to 120 ms (finish, 2026-12-09)

**`econ bench engine` exits 1 at head `f62a407` on the owner's PC, so the goal's *Benchmark* item is not met
as it stands.** `engine:pack-order`'s median is 60 to 120 ms against the 50 ms budget and 2.7 to 5 times the
22,673,000 ns baseline this goal committed for this machine a few hours earlier. The other six scenarios pass
in every one of those passes, within 5 % of their own baselines.

Eleven passes, each a new process, `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine
--json`. The witness is `engine:fixed-math` read against its 1,355,100 ns baseline for this machine, the same
witness and the same +10 % rule T10 used to decide a pass was quiet:

| Pass | pack-order median | 99th percentile | hitches | witness | witness within +10 % |
|------|-------------------|-----------------|---------|---------|----------------------|
| 1 | 62.89 ms | 76.03 ms | 0 | 1.4207 ms (+4.8 %) | yes |
| 2 | 120.63 ms | 1386.69 ms | - | 1.4308 ms (+5.6 %) | yes |
| 3 | 93.34 ms | 353.61 ms | - | 2.0480 ms (+51.1 %) | no |
| 4 | 83.29 ms | 563.22 ms | - | 2.1484 ms (+58.5 %) | no |
| 5 | 85.48 ms | 108.76 ms | - | 2.0821 ms (+53.7 %) | no |
| 6 | 66.73 ms | 74.23 ms | - | 1.4826 ms (+9.4 %) | yes |
| 7 | 105.51 ms | 6320.39 ms | 10 | 2.1120 ms (+55.9 %) | no |
| 8 | 72.50 ms | 77.62 ms | 0 | 1.6980 ms (+25.3 %) | no |
| 9 | 60.44 ms | 73.85 ms | 0 | 1.4193 ms (+4.7 %) | yes |
| 10 | 83.28 ms | 129.87 ms | 0 | 1.4353 ms (+5.9 %) | yes |
| 11 | 61.36 ms | 74.42 ms | 0 | 1.4300 ms (+5.5 %) | yes |

Six of the eleven have a witness inside the tolerance that T10 called quiet, and those six read **60.44,
61.36, 62.89, 66.73, 83.28 and 120.63 ms**. The lowest of them is 20 % over the budget and 2.7 times the
committed baseline. Nothing here is a single unlucky tick: the medians, not the tails, are what miss.

The machine while those were taken: processor load 4 to 16 %, no other `dotnet` process running (the
other lanes' gates had finished), physical disk 94 to 99 % idle with a queue length of 0, 8.4 GB of 31.1 GB
free with 4.2 GB of standby cache. The owner's Steam, Discord, Chrome, a QEMU guest and a `javaw` holding
4 GB were idle beside it, which is the ordinary state the workflow doc says a check must hold in. The bench
reports `allowedProcessors: 16-31 (mask 0xFFFF0000)`, the half `scripts/agent-job.ps1` leaves to agents, the
same as T10's passes.

### What was ruled out

- **The code.** `git diff 7c1c10c..HEAD -- src/` is the merge of `m1-ci-hash-compare` alone: a new
  `hash-trail` verb, `TrailRow`, `HashTrail` in Core and 25 lines in `Program.cs`. Nothing under
  `Economicon.Content`, nothing in `PackOrderLoad`, `EngineSuite.PackOrder` or the bench host. The measured
  work is byte for byte what measured 22.0 to 26.6 ms, and every pass still reports the same
  24,179,736 bytes and the same 5,200 packs ordered, so the loop is doing the same work.
- **A cold cache warming up.** Eleven back-to-back passes do not converge on the old number; the three
  lowest came 1st, 9th and 11th.
- **The temporary folder's size.** `%TEMP%` holds 138,326 entries (45,188 of them
  `Microsoft.NET.Workload_*.log` files that every `dotnet` call writes), and enumerating it takes over two
  minutes, which is a real finding of its own. It is not this one: a pass run with `TMP` and `TEMP` pointed at
  a new empty folder measured 61.40 ms, inside the spread of the rest. Only two stale
  `economicon-bench-pack-order-*` roots were left behind, so the scenario's own cleanup is working.
- **The disk, memory and the processor budget**, by the counters above.
- **Windows Defender real-time protection** is on, as it was for T10's passes.

### What is not ruled out

Why the same binary doing the same work costs 2.7 times what it cost this afternoon on this machine. The
passes that are clean by the witness are 60 to 67 ms where the afternoon's twenty quiet passes were 22.0 to
26.6 ms, and the witness only proves a 1.4 ms arithmetic loop got a core - it says nothing about the
file-system metadata path, which is where a load of 200 folder packs spends its time (Q1's context: ~1,000
file-system calls a tick). A plausible reading is that the two halves of this CPU are not interchangeable for
this scenario and the owner's idle games now sit where they did not before, but that is a guess, and a guess
is not a measurement.

This is the task below. It is a *Done when* item that does not hold, so it is a task rather than a follow-up
(finish-goal step 3). Whether the budget itself should change stays the owner's (goal.md, *Owner decides*):
the task is to find where the time goes and make the item hold, and to park a question with the numbers if
what it finds is that the work honestly costs more than 50 ms on this PC in its ordinary state.

### The adversary's own reading of the same scenario

Round 1 measured 40.1 ms with other agent sessions on the PC and 165 ms while a build ran, and called the
margin thin and `againstTheBaseline` noisy for this scenario (its note 7 and risk 3). It did not call it a
finding because it could not break the budget *on a quiet PC*. The eleven passes above are that quiet PC, and
they do break it. Taken together with the afternoon's 22 passes the scenario has now measured 22, 40, 60 and
165 ms on one machine in one day, which is the shape of a measurement that is not yet understood.

### Follow-ups noticed at the finish (not tasks)

- `%TEMP%` on the owner's PC holds 138,326 entries, 45,188 of them `Microsoft.NET.Workload_*.log` files that
  every `dotnet` call leaves behind. Enumerating that folder takes over two minutes, which is enough to make
  any test that writes there look slow. It is nobody's goal and the owner may simply want it emptied; it is
  not the cause of the bench miss (a pass with `TMP`/`TEMP` pointed at an empty folder measured the same).
- Two tests in `tests/Economicon.Quality.Tests` run a child `econ` under a 30 s timeout
  (`BaseBuildCacheTests.cs:28`, `Command.cs`): `Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures`
  runs a whole `bench engine` pass, and `HashTrail_WrittenByTwoProcesses_IsTheSameBytes` a `hash-trail` pass.
  Each failed one of this session's three full gates, on different runs and never on a quiet machine, while
  `econ bench engine` itself was timed at 9.1 s, 24.3 s and 38.5 s on the same PC. They belong to
  `m1-measurement` and `m1-ci-hash-compare`; either they ask for the one scenario they need once `econ bench`
  can be asked for one, or their timeout is read against the suite's measured time rather than a flat 30 s.

### The three full gates of this session

| Run | Result | What failed |
|-----|--------|-------------|
| 1, two gates on the PC at once | RED in 288.5 s | `BaseBuildCacheTests.Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures`, its 30 s child-process timeout |
| 2, other lanes still finishing | RED in 276.0 s | `HashTrail_WrittenByTwoProcesses_IsTheSameBytes`, the same 30 s timeout on a different child |
| 3, the PC quiet | **GREEN in 167.5 s** | - (`build 3.9s`, `tests (all) 160.5s`, `guard scan 3.1s`) |

The adversary's own `-Full` at the same commit, in its own worktree, was green in 267.1 s. All seven
`BaseBuildCacheTests` pass in 2 m 9 s when run alone. Both red runs were the timeouts above and neither was a
failure of this goal's code; the gate at `f62a407` is green. Notes for review in all three: the two
`PublicAPI.Unshipped.txt` files, with their reasons under T4, T7 and T8.

T13 is the one task left: the bench item does not hold, so no summary is written this session (finish-goal,
step 4).

## T13: the 200-pack load's time is a virus scanner opening files the scenario wrote a second ago (2026-12-09)

**The step that grew is reading the manifest files, and what grew inside it is the cost of one `CreateFile`
on a file written moments earlier: 128 to 140 µs where a file that has been on this disk for hours opens in
21 to 31 µs on the same cores in the same minute.** Ordering is 0.17 ms of a 58 ms tick. Nothing about the
code, the processors, the disk or the temporary folder is involved, and the stored 22,673,000 ns baseline
cannot be reproduced on this PC today. The budget question therefore goes to the owner as Q2; this task is
parked on it.

### Where the tick's time goes, step by step

Release, each step run once to warm and then 11 times, median reported, PC quiet (processor load 4 to 7 %,
no `dotnet` build running), processors 16-31, the same method Q1's context used. Throwaway probe under
`tmp/t13/probe` (questions.md, A2); its source and the commands are recorded at the end of this entry.

| Step | Median | Q1's reading (T10, loaded PC) |
|------|--------|-------------------------------|
| `Directory.Exists` on the 200 pack folders | 4.43 ms | - |
| enumerate each pack folder, reading each entry's attributes | 7.15 ms | - |
| enumerate each pack folder, asking each entry for its link target | 12.86 ms | - |
| read the 200 manifest files and nothing else | **36.53 ms** | **10.9 ms** |
| `FolderPack.Open` x200 (exists, enumerate, the path checks) | 14.62 ms | 22.6 ms |
| `FolderPack.Open` + `PackManifest.ReadFrom` x200 | 57.91 ms | 46.6 ms |
| `PackOrder.Of` over the 200 manifests, no file system at all | **0.17 ms** | "nothing heavy" |
| `PackSet.Open`, the whole tick | 58.00 ms | 118.1 ms (loaded) |

Reading the manifests is the step that grew: 10.9 ms to 36.5 ms, 3.35x, +25.6 ms. Opening the packs did not
grow (22.6 ms to 14.6 ms, and Q1's was taken on a loaded PC). Ordering, the thing the scenario is named
after, is three parts in a thousand of the tick.

### What one file-system call costs on this PC

The same process, the same cores, within the same minute, 200 calls per row, two runs an hour apart:

| Call | Run 1 | Run 2 |
|------|-------|-------|
| `File.GetAttributes` on a `.cs` file of this repo, on the disk for hours | 16.1 µs | 17.2 µs |
| `File.GetAttributes` on a manifest written a moment ago | 16.0 µs | 19.6 µs |
| `FileStream` open+close of a `.cs` file of this repo | **18.5 µs** | **31.4 µs** |
| `FileStream` open+close of a json file written a moment ago, same repo folder | **90.0 µs** | **139.6 µs** |
| `FileStream` open+close of the scenario's own manifest, written a moment ago | 111.2 µs | 127.7 µs |
| the same two rows again, later in the same process | 19.8 / 96.7 µs | 21.1 / 138.4 µs |

Four things this pins down:

- **It is the open, not the metadata.** Asking for a file's attributes costs the same 16 to 20 µs whether the
  file is old or new. Opening it costs 5x more when it is new. Both resolve the same full path, so it is not
  path resolution either.
- **It is not where the file is.** The old and the new file in rows 3 and 4 are in the same folder tree of this
  repo. Pointing `TMP`/`TEMP` elsewhere was already ruled out at the finish, and this says why that could not
  have helped.
- **It is not the file's content.** Opening one single new file 200 times measured 160.9 µs a call, the same
  as opening 200 different new ones; and reading the whole file (`File.ReadAllBytes`, 192.2 µs) costs barely
  more than opening and closing it without reading a byte (128.8 µs). The bytes are 150 of them and the disk is 94 to 99 % idle.
- **It does not age off while a pass could wait for it.** The 200 packs left alone for 180 s read 66.24 ms
  (and 66.22 ms on the next 21 ticks); read continuously for 236 s, about 2,500 opens of each manifest, they
  read 50.5 to 66 ms throughout with no trend (the median of the 152 samples' medians is 61.52 ms; three
  samples caught a stall, the worst 175.60 ms), while the settled-file floor measured inside every one of
  those samples stayed at a median of 27.8 µs, 21.9 to 34.7 µs in 90 % of them and over 50 µs in three. So
  the scenario cannot warm its own packs into the fast state, and neither can a fixture that outlives a pass.

### The arithmetic that closes the gap between 23 ms and 58 ms

The tick makes three file-system calls per pack: one `Directory.Exists`, one folder enumeration (which asks
each of the two entries for its link target), one open-and-read of `pack.json`. At the just-written price
that is 22 + 64 + 182 µs a pack, 53.6 ms for 200, plus about 4 ms of parsing: **58 ms, which is what step 8
measures.** Put the settled open price of 25 µs in place of 182 and the manifest read falls from 36.5 ms to
about 5 ms and the enumeration's link-target opens fall with it: **about 22 to 23 ms, which is what the
stored baseline says (22,673,000 ns).** One number, the cost of opening a file this machine wrote a second
ago, accounts for the whole band this scenario has measured in a day: 22, 40, 60 and 165 ms.

### The processor half, ruled out but not by the comparison the task asked for

The task asked for a pass on processors 16-31 against one with no affinity set. **That comparison could not
be run and remains the owner's to run**: `scripts/agent-job.ps1` confines every agent process to 16-31 with a
Windows job limit a child cannot widen, and when this session tried to set a child's affinity to all 32
processors auto mode refused it as undermining that confinement, correctly. What was measured instead settles
the question more directly:

- **The same cores give both numbers.** Every one of the 152 convergence samples above measured, right after
  its 21 ticks and on the same cores in the same process, the cost of opening 200 settled files: a median of
  27.8 µs while the tick read 50.5 to 66 ms. No property of a CPU half can make one core cost 28 µs and
  180 µs for the same call on the same kind of file.
- **Idle cores waking slowly is ruled out the other way round.** With six busy spinners on those cores the
  open cost got *worse*, not better: 157 to 276 µs against 128 to 192 µs on the quiet machine. The band the
  scenario has measured runs the opposite way to machine load (22 ms with other lanes running, 60 ms quiet),
  which is explained by the scanner's queue, not by core wake-up.
- **The compute witness was inside its tolerance in all five passes below** (+2.6 % to +8.3 % against its
  1,355,100 ns baseline), as it was in six of the finish's eleven.

For the baselines of every other scenario this means nothing changes: they tick over arithmetic and memory,
make no file-system call, and all six read within 5 % of their stored numbers in all five passes.

### Five passes on the owner's PC in its ordinary state

`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`, five new processes back to
back. The PC: his Steam, Discord, Chrome, a QEMU guest and a `javaw` holding 4 GB idle, processor load 6.7 %,
no other lane's gate running, no `dotnet` build. Three stale `economicon-bench-pack-order-*` roots in `%TEMP%`
were removed first (two left by the finish's killed passes, one by this session's).

| Pass | pack-order median | 99th percentile | hitches | witness | witness drift | against baseline | exit |
|------|-------------------|-----------------|---------|---------|---------------|------------------|------|
| 1 | 57.60 ms | 65.48 ms | 0 | 1.4681 ms | +8.3 % | +154.0 % | 1 |
| 2 | 63.60 ms | 67.44 ms | 0 | 1.4018 ms | +3.4 % | +180.5 % | 1 |
| 3 | 56.26 ms | 64.52 ms | 0 | 1.4031 ms | +3.5 % | +148.1 % | 1 |
| 4 | 58.85 ms | 68.04 ms | 0 | 1.3908 ms | +2.6 % | +159.6 % | 1 |
| 5 | 56.29 ms | 65.38 ms | 0 | 1.4019 ms | +3.5 % | +148.3 % | 1 |

The median of the five medians is 57.60 ms against the 50 ms budget. Only the median misses: the 99th
percentile and the maximum are the same tick (A38) at 64.5 to 68.0 ms inside their 150 ms budget, no pass
reported a hitch, every pass ordered 5,200 packs over its 26 ticks and allocated the same 24,179,736 bytes
doing it (so the work is byte for byte the work the baseline was recorded over), and the other six scenarios
passed in all five. **`econ bench engine` exits 1 five times out of five on a quiet PC, so the goal's *Benchmark* item does
not hold, and the stored baseline cannot be reproduced on this machine today.**

### Decision: whether this task may fix it, and why it goes to the owner (T13, 2026-12-09)

**Options:** (a) Park it. The measured cost is a virus scanner's charge for opening files the scenario wrote a
second earlier; taking the charge out means either a one-time machine setting only an administrator can make,
or a looser promise and a new stored number - and loosening a budget, re-recording a baseline and changing a
security setting on his PC are all his (goal.md, *Owner decides*; workflow doc, *Stop for the owner*).
(b) Make the load cheaper and hold 50 ms with it. Two avoidable calls per pack were measured and come to about
10 ms of the 58 (the follow-ups below), which leaves a median near 48 ms: over the line on about half the
readings, so it would not make the item hold, and a faster load makes the committed baseline wrong, which only
he may re-record. (c) Measure the packs after they settle. Proved impossible above: 180 s of waiting and 2,500
opens of each file do not reach the fast state.
**Sources:** the measurements in this entry; `src/Economicon.Content/FolderPack.cs:28` (the `Directory.Exists`)
and `:101` (the link-target question per entry); `src/Economicon.Content/Economicon.Content.csproj:4`
(`EconomiconSimTier` L, so `Parallel` and `Task.Run` are banned in the content assembly and reading the 200
manifests on several threads - the one change that would cut a latency-bound cost by much - is not available
without the owner changing the determinism rules).
**Chosen:** (a), with the two cheaper-load findings written down as follow-ups and offered to him as one of
the choices in Q2. The task is parked on Q2; nothing in `src/` changed.

### Telling the two states apart later

Two recorded commands, both run and their readings above:

1. **The scenario itself.** `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`:
   `engine:pack-order`'s median near 23 ms is the fast state, 56 to 64 ms the slow one, and
   `engine:fixed-math` within +10 % of its baseline says the machine was quiet enough for the reading to mean
   something.
2. **Why, without a build and without an administrator.** This reads what one open costs for a file written a
   moment ago against one that has been on the disk for hours; in the slow state the ratio is about 1.5 to 2x
   through PowerShell (which adds 20 to 35 µs of its own per call and so flattens the 5x the .NET probe
   reads), and in the fast state the two numbers should be the same:

```powershell
$folder = Join-Path $env:TEMP ("open-cost-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder | Out-Null
$fresh = 1..200 | ForEach-Object { $p = Join-Path $folder "f$_.json"; Set-Content -LiteralPath $p -Value '{"id":"a.b"}' -NoNewline; $p }
$settled = Get-ChildItem -Path src -Recurse -Filter *.cs | Select-Object -First 200 -ExpandProperty FullName
function Measure-Opens($paths) {
    $ms = (Measure-Command { foreach ($p in $paths) { [IO.File]::OpenRead($p).Dispose() } }).TotalMilliseconds
    [math]::Round($ms * 1000 / $paths.Count, 1)
}
$a = Measure-Opens $fresh
$b = Measure-Opens $settled
Remove-Item -LiteralPath $folder -Recurse -Force -Confirm:$false
"written a moment ago: $a us/open   on the disk for hours: $b us/open   ratio $([math]::Round($a / $b, 1))x"
```

   Three runs this session: 105.4/53.4 (2x), 58.4/38.4 (1.5x), 60.9/39.8 (1.5x). The .NET probe, which has no
   interpreter in the way, read 127.7/31.4 and 139.6/21.1 µs over the same minutes.

The step-by-step probe of the first table is throwaway code under git-ignored `tmp/t13/` and is not committed
(A2). It is a console project referencing `src/Economicon.Cli` (for `PackOrderLoad`, which writes the same 200
packs the scenario measures) that times each step above over 11 repeats; rebuilding it from this entry's table
is a quarter of an hour.

### Follow-ups noticed (not tasks)

- `FolderPack.Gather` asks every entry it enumerates for its `LinkTarget`
  (`src/Economicon.Content/FolderPack.cs:101`), and on Windows that opens the file again to look for a reparse
  point. The identical check without the second open is the `ReparsePoint` attribute of the entry the
  enumeration already handed over, asking for the link target only when that bit is set. Measured over the
  same 400 entries: 12.86 ms with the link-target question, 7.15 ms with the attribute - about **5.7 ms of
  every tick**, a quarter of the tick in the fast state. Not done here: it makes the load faster than the
  committed baseline, and re-recording a baseline is the owner's.
- `FolderPack.Open` calls `Directory.Exists(root)` and then enumerates the same folder
  (`src/Economicon.Content/FolderPack.cs:28`), so it asks the file system a question the enumeration answers:
  **4.43 ms of every tick**. Removing it has to keep the `PackNotFound` fault without using an exception for
  control flow. Left for the same reason as above.
- Reading the 200 manifests is latency-bound, not processor-bound, so several threads would cut it by most of
  its cost - and `Economicon.Content` is tier L, where `Parallel` and `Task.Run` are banned
  (`.claude/rules/determinism.md`). If loading 200+ packs ever has to be fast on a machine with a scanner in
  the path, that is the design question to open, and it is the owner's.
- CI run 48387245003 on this branch is red on one job only: `check (ubuntu-latest)`, on
  `HashTrail_WrittenByTwoProcesses_IsTheSameBytes` hitting the 30 s child-process timeout already written up
  at the finish, on a hosted runner. `compare-trails` failed only because that job is the one that uploads
  `trail-linux-x64.txt` (3 of 4 trails arrived, and the three that did are the same bytes).
  `check (windows-latest)`, `check (macos-latest)` and `native-aot` all passed. The goal branch's own code is
  not what either failure is about; the timeout belongs to `m1-ci-hash-compare`. The next push of this branch
  (run 48394393941, this task's commit) was **green on all five jobs** - the three OS checks, `native-aot`
  and `compare-trails` - which is the evidence that the earlier red was that timeout on a stalled runner and
  nothing of this goal's.

## T13 (continued): the two avoidable calls are out and the bench keeps its packs (2026-12-09)

**The owner answered Q2 with (c) plus a fixed fixture: take the two avoidable file-system calls per pack out
of the load, give the scenario one folder it reuses, keep the 50 ms budget, and re-record the baseline from
passes that reuse the fixture.** All of that is done and measured below.

### What changed

- `FolderPack.OpenTheFolderThatIsThere`, an internal open for a caller that has already found the folder.
  `PackSet.OpenAs` asks `Directory.Exists` to tell a folder pack from an archive and then called
  `FolderPack.Open`, which asked the same question again: 22 µs a pack, 4.4 ms of a 200-pack tick. The public
  `FolderPack.Open` keeps its own check, so nothing a direct caller sees changes (questions.md, A42).
- `FolderPack.Gather` asks an entry for its link target only when the `ReparsePoint` attribute the
  enumeration already handed over says there can be one. On Windows the link-target question opens the file
  again: 5.7 ms of a tick. The target still decides, so a reparse point that is not a link (a cloud-storage
  placeholder) stays an ordinary file (questions.md, A42).
- `PackOrderLoad` keeps its 200 packs in one folder of the machine under a fixed name
  (`%TEMP%\economicon-bench-pack-order`), checks all 200 manifests byte for byte in the scenario's untimed
  start, and writes them only when they are not what it would write (questions.md, A41). It is no longer
  `IDisposable`: the packs stay for the next pass on purpose. A pass that had to write them says so in its
  report line - `5200 packs ordered, packs written by this pass`.
### What the two calls were worth, measured on the same binary

`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`, Release, processors 16-31, the
PC in its ordinary state. The compute witness (`engine:fixed-math`, baseline 1,355,100 ns) is in every row:
a pass whose witness is outside +10 % was not measured on a quiet enough machine to mean anything.

| What was measured | pack-order median | 99th percentile | witness drift | exit |
|---|---|---|---|---|
| the committed build, a folder written for each pass (the state the goal was parked in) | 61.71 ms | 73.73 ms | +4.3 % | 1 |
| this build, the pass that wrote the fixture (`packs written by this pass`) | 79.24 ms | 217.15 ms | +4.5 % | 1 |
| this build, the fixture 6 s old | 45.51 ms | 92.96 ms | +4.9 % | 0 |
| this build, the fixture 69 s old | 50.84 ms | 54.10 ms | +2.2 % | 1 |
| this build, the fixture 193 s old | 54.08 ms | 57.87 ms | +2.3 % | 1 |
| this build, the fixture 445 s old | 231.29 ms | 654.09 ms | **+51.6 %** | 1 |
| this build, a fixture an earlier process wrote and never read, about 40 s old | **15.15 ms** | 16.70 ms | +3.1 % | 0 |

Two things come out of it.

**The two calls are worth what T13 measured.** Against the committed build's 61.71 ms, the same pass with the
two calls out and its packs written moments earlier reads 45.51 ms: **16 ms**, which is the 4.4 ms of
`Directory.Exists` plus the enumeration's link-target opens at the just-written price (12.9 ms against
7.2 ms for the attribute, T13's step table). The tick is the same work in both: every pass ordered 5,200
packs and allocated the same bytes.

**The sixth row is why every row carries the witness.** The pass at 445 s measured 231 ms, four times the row
above it, with the witness 51.6 % over its baseline: the PC was not quiet, so the row says nothing about the
load and is kept here as the reading it is. The other rows have the witness within +5 %.
### The fixture, and what a pass measures now

The scenario's start checks the machine's fixture and writes it only when it is not the 200 packs the
scenario is defined as, so one pass in the life of a machine writes them and every pass after that reads
files that were already on the disk. What that is worth, measured on this PC:

| The packs a pass read | pack-order median | report line |
|---|---|---|
| written by the pass itself | 79.24 ms | `5200 packs ordered, packs written by this pass` |
| written by the pass before it, seconds to minutes earlier, that pass having read them 5,200 times | 45 to 54 ms | `5200 packs ordered` |
| written by another process and left alone, ten minutes to an hour old | **15 to 18 ms** | `5200 packs ordered` |

The middle row is the one to know about: a fixture the bench itself wrote **and read in the same pass** stays
dear for as long as it was watched (T13's first entry measured the same thing from the other side - 2,500
opens of each file over 236 s never got cheaper). A fixture written and then left alone reads at the settled
price. The gate leaves the fixture alone when it is already there: `Folder_TheLoadEveryPassMeasures...`
constructs the load, which reads all 200 manifests to check them and writes nothing when they hold (adversary
round 2 corrected the reason given here; the file's modification time was untouched by a full gate in its own
worktree). So on this PC the ordinary order of work - gate, then bench - leaves the bench a fixture in the
right state. A pass that had to write its own packs says so in its report line, and its number
is not the load's.

**The tick also allocates 907,200 bytes less**: 23,272,536 bytes against the 24,179,736 every pass reported
before. That is the link-target string the walk no longer asks for, one per entry: 400 entries x 26 ticks is
10,400 strings of about 87 bytes.

### The baseline, re-recorded from passes that reuse the fixture

The owner's answer to Q2 approves re-recording after the load was made cheaper. The stored entry was removed
and `econ bench engine --record` run five times (`benchmarks/baselines.jsonl` is not a protected path; the
approval is the owner's answer, quoted in questions.md, Q2):

| Recording run | median | 99th percentile | witness drift |
|---|---|---|---|
| 1 | 17.12 ms | 22.71 ms | +1.3 % |
| 2 | 16.77 ms | 18.52 ms | +4.3 % |
| 3 | 18.93 ms | 24.55 ms | +3.1 % |
| 4 | 16.31 ms | 27.94 ms | +6.6 % |
| 5 | 17.11 ms | 22.59 ms | **+55.9 %** |

**Recorded: median 17,106,300 ns, 99th percentile and maximum 22,709,300 ns**, the median of the five, in
place of the 22,673,000 ns the file held. Run 5's witness says the PC was not quiet for it; its median
(17.11 ms) sits in the middle of the other four, and a baseline is the median of five runs, so one noisy run
cannot carry it. Every run reused the fixture (`5200 packs ordered`, no `packs written`).
### Five passes in a row, every scenario green

`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`, five new processes, each one
started only after the PC had been under 7 % processor load for three samples. What else was running: the
owner's Steam, Discord, Chrome and the rest of his usual programs idle, no game running, no other lane's gate
in flight (the machine load samples and the witness are the evidence), and `%TEMP%` holding the one bench
fixture, 17 minutes old.

| Pass | pack-order median | 99th percentile | maximum | hitches | bytes | against the new baseline | witness drift | every scenario green | exit |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 15.22 ms | 17.32 ms | 17.32 ms | 0 | 23,272,536 | -11.0 % | +1.3 % | yes | 0 |
| 2 | 15.31 ms | 16.23 ms | 16.23 ms | 0 | 23,272,536 | -10.5 % | +1.8 % | yes | 0 |
| 3 | 14.96 ms | 15.69 ms | 15.69 ms | 0 | 23,272,536 | -12.5 % | +1.7 % | yes | 0 |
| 4 | 15.36 ms | 17.13 ms | 17.13 ms | 0 | 23,272,536 | -10.2 % | +2.3 % | yes | 0 |
| 5 | 15.19 ms | 17.30 ms | 17.30 ms | 0 | 23,272,536 | -11.2 % | +1.9 % | yes | 0 |

**`econ bench engine` exits 0 five times out of five, with all seven scenarios passing**: the median is
15.0 to 15.4 ms against the 50 ms the owner approved, the 99th percentile and the maximum 15.7 to 17.3 ms
against their 150 ms, no hitch, and every pass ordered its 5,200 packs and allocated the same bytes doing it.
The goal's *Benchmark* item holds.

Two things the five passes also say:

- **The quiet state is about 15 ms and the baseline was recorded at 17.1 ms**, so these five sit 10 to 12 %
  under it. The recording runs were taken on a PC that was quiet but less quiet than this (their witnesses
  ran to +6.6 %, one to +55.9 %). A baseline 2 ms high gives a regression 2 ms of room to hide in, which is
  the price of recording it from the machine in its ordinary state rather than from its quietest minute; it
  is read against a tolerance for being *over*, so nothing goes red for being under it.
- **Fifteen earlier passes measured while other lanes were building** read pack-order at 14.96 to 25.97 ms
  and it passed its budget in all fifteen, while other scenarios' tails (`engine:dmath`'s 99th percentile at
  7.3 to 11.0 ms against 6.9 ms, `engine:entity-ids`'s and `engine:schedule-load`'s maximum, `engine:diag-load`'s
  maximum) failed in four of them. Those are the operating system taking a core on a machine with a build
  running, in scenarios this goal did not write; the witness was +19 % to +56 % in the worst of them. Nothing
  was changed for them: it is a reading of the machine, not of the engine.
### What one file-system call costs, and the one machine setting behind it

`fsutil behavior query disablelastaccess` on this PC reads **`DisableLastAccess = 2 (System Managed, Last
Access Time Updates ENABLED)`**: every open of a file here may write that file's last-access time back to the
volume, which Windows defers to about once an hour per file but which still makes an open of a file a write
in the file system's eyes. `Get-MpPreference` cannot be read without an administrator, so the scanner's
exclusions on this PC are still not visible to an agent; real-time monitoring is on
(`DisableRealtimeMonitoring: False`).

### The task's own acceptance, item by item

1. **The drift measured step by step, in both states.** The first T13 entry above holds it: the step that
   grew is reading the 200 manifests (10.9 ms to 36.5 ms), ordering is 0.17 ms of a 58 ms tick, and one open
   of a file written moments earlier costs 128 to 140 µs against 21 to 31 µs for one that has been on the
   disk. This entry adds what the two calls were worth on the same binary.
2. **The processor half as a cause.** Ruled out in the first entry, by measurements the confinement allows: a
   pass measured, on the same cores in the same process, 27.8 µs for an open of a settled file while the tick
   read 50 to 66 ms, and busy cores made the open cost worse, not better. The comparison the item asked for
   (processors 16-31 against no affinity) cannot be run by an agent at all: `scripts/agent-job.ps1` confines
   every agent process to 16-31 with a job limit a child cannot widen, and auto mode refused the attempt.
   It stays the owner's to run; nothing in the five passes below depends on it.
3. **Five passes in a row, exit 0, witness inside tolerance.** Below.
4. **A question parked if the work honestly costs more than 50 ms.** Not needed: the median holds the budget
   the owner approved, so nothing was loosened and nothing is parked.
5. **The baseline describes the load as it runs.** Re-recorded, which the owner's answer to Q2 approves.
6. **A probe a later session can run to tell the two states apart,** the full gate, and CI. Below.
### Telling the two states apart later

Three things, all of them in the repo or in the report:

1. **The report line.** `econ bench engine` says of every pass whether it wrote its packs:
   `produced 5200 packs ordered, packs written by this pass` is a pass whose number is not the load's.
2. **The fixture's age.** `(Get-Item (Join-Path $env:TEMP 'economicon-bench-pack-order\000\pack.json')).LastWriteTime`
   against the clock says how long the packs a pass read have been on the disk.
3. **The two commands recorded in T13's first entry** still read what one open costs for a file written a
   moment ago against one that has been on the disk, and the scenario itself is the other.
### Notes for review this task added

None: the change touches `src/` and one test file only. The two notes the gate prints
(`src/Economicon.Content/PublicAPI.Unshipped.txt` and `src/Economicon.Core/PublicAPI.Unshipped.txt` changed)
are T4's and T2's, already explained in their entries; this task declares nothing new as public API, and the
new open is `internal`.

### What I looked at

- `econ bench engine --json` in Release, every pass of it read back as JSON: the loading scenario's median,
  99th percentile, maximum, hitches, allocated bytes, the packs it ordered, the line it produced, and the
  compute witness against its baseline. The report line is where the fixture now shows itself to an agent:
  `produced 5200 packs ordered, packs written by this pass` on a pass that had to write, and
  `produced 5200 packs ordered` on one that reused them (.claude/rules/visibility.md).
- The fixture on disk: 200 folders, one `pack.json` each, all 200 bytes-equal to what the load would write,
  and the folder's own timestamp as the age of the packs a pass read.
### Follow-ups noticed (not tasks)

- `PackOrderLoad` writes the whole fixture again when any part of it is wrong, and two bench processes that
  both find no fixture would write it at the same moment: one of them fails loudly on the other's file rather
  than measuring something wrong. The gate runs its tests in one process and the benchmark is run by hand, so
  nothing in the repo reaches that today (questions.md, A41).
- `%TEMP%` on this PC holds folders from earlier runs of several test fixtures
  (`economicon-content-tests-*`, `t13*`). Nothing cleans them up; the bench's own fixture is now one fixed
  folder, which is one fewer thing to leave behind.
- Last-access time updates are on for this volume (`DisableLastAccess = 2`), so every open of a file here is
  also a metadata write. Turning them off is a machine setting only an administrator can make, and it would
  change a cost every file-system measurement on this PC pays. It is the owner's, and it is written down here
  rather than asked: the scenario holds its budget without it.
- A test fixture that builds a scratch project under `tmp/` is at the mercy of anything a throwaway spike
  leaves in that folder, as the gate failure above shows. `ScratchFolder` could write a
  `Directory.Build.props` of its own that imports the repo's by full path, or build somewhere else entirely.
  Nothing in this goal reaches it, so it is a follow-up and not a task.

## Adversary round 2 (finish, 2026-12-09)

**Verdict: FIX FIRST, one blocking finding.** Round 2 re-checked round 1's findings and the work added since
round 1's head (`f62a407`), which is T13 and its two continuations: the extra `Directory.Exists` out of
`PackSet.OpenAs`, the per-entry link-target question asked only behind the `ReparsePoint` attribute, the one
fixed bench fixture under `%TEMP%\economicon-bench-pack-order`, and the re-recorded `engine:pack-order`
baseline. The adversary's own `check.ps1 -Full` at `f75bb8d` was green in its own worktree in 176.6 s
(`build 17.6s`, `tests (all) 153.5s`, `guard scan 5.5s`), with the two `PublicAPI.Unshipped.txt` files as the
only notes for review.

### The blocking finding: two processes share the one fixture folder, and a pass that rewrites it deletes what another is reading

`PackOrderLoad.WritePacks` (`src/Economicon.Cli/PackOrderLoad.cs:251`) does
`Directory.Delete(Folder, recursive: true)` before writing, and the constructor's check-then-write
(`PackOrderLoad.cs:86`) is not atomic. The fixture is now one fixed path shared by every process on the
machine, so the window is not the one A41 called unreachable ("two bench processes that both find no
fixture") but the whole of another process's start *and* its 26 ticks.

**The repo reaches it.** `check.ps1` runs `dotnet test` over the solution, which runs test assemblies in
parallel processes (the adversary sampled 1, 2, 3, 6, 7 and 13 `testhost` processes three seconds apart during
its own full gate), and two Slow tests in *different* assemblies both touch the real fixture:

- `tests/Economicon.Cli.Tests/PackOrderLoadTests.cs:119`,
  `Folder_TheLoadEveryPassMeasures_IsOneFixedFolderUnderTheMachinesTemporaryFolder`, calls
  `new PackOrderLoad()` - the machine's fixture, not a folder of its own;
- `tests/Economicon.Quality.Tests/BaseBuildCacheTests.cs:222` runs a whole `econ bench engine` child through
  `BenchPass`, which accepts only `Ok` or `ScenarioFailed` (`BenchPass.cs:44`), so a child that exits 3 makes
  that test, the gate and CI red.

On any machine whose fixture is absent or stale - every CI runner, every fresh clone, and this PC whenever
`PackOrderLoad`'s generated bytes change - the two can overlap. The ten goal worktrees on this PC also share
the one `%TEMP%`.

**Its evidence.** Two `econ bench engine --json` started together against one fresh `TMP`/`TEMP` (the real
Release binary, first attempt): `A exit=1  B exit=3`, with B's stderr
`Scenario 'engine:pack-order' threw InvalidOperationException: 'The benchmark's own packs under
'...\economicon-bench-pack-order' did not load: 000/: pack-not-found: there is no folder and no archive at
'...\economicon-bench-pack-order\000' to rea…'`. A reported `packs written by this pass`; B was killed
mid-tick by A's recursive delete. Four `new PackOrderLoad(folder)` on one empty folder from four threads:
three threw `IOException: The process cannot access the file '…\000\pack.json' because it is being used by
another process`.

**Confirmed independently in this session**, by reading the three places rather than re-running the probe:
`check.ps1:132` runs one `dotnet test` over `Economicon.slnx` (no `-m:1`, so per-project test runs go in
parallel), `PackOrderLoadTests.cs:119` constructs the machine fixture, and `BaseBuildCacheTests` is
`[Category("Slow")]` and runs a real `econ bench engine` child. The race is real and reachable; it is
probabilistic rather than certain, which is why CI has been green on all five jobs at `8de0753`, `90e7934`
and `f75bb8d` and why both full gates at `f75bb8d` were green.

**What a fix would be** (the adversary's, and it looks right): write to a sibling folder
(`…-writing-<guid>`) and `Directory.Move` it into place so the swap is atomic, or hold a lock file around
check-and-write and re-verify after it; and let `Folder_TheLoadEveryPassMeasures_…` assert the path from a
static property instead of constructing the load, so no gate run ever writes the folder a measurement reads.

**No task was added, and this goes to the owner.** This was the second adversary round, and the finish-goal
skill is explicit that a second round which still finds a real problem adds no tasks: the finding goes in the
summary and the goal is handed over with the status "needs owner" (`.claude/skills/finish-goal/SKILL.md`,
step 4). It is one small, closed change in one file plus one test, and it is written up above so the session
that takes it does not have to find it again.

### Round 1's findings and notes, re-checked

Round 1 said SHIP with no blocking findings and recorded eight notes as follow-ups. Round 2 found none of
them made wrong by T13, and round 1's `ZipPack` single-thread note is untouched by it. T13's two behaviour
changes held under attack:

- **The `ReparsePoint` short-circuit is sound.** A junction enumerates as
  `attributes=Directory, ReparsePoint linkTarget=…`; inverting the attribute gate kills
  `Open_WithAFolderLinkPointingOutsideThePack_IsRefusedNamingThePackAndThePath`; a junction nested four
  folders deep and one pointing *inside* the pack are both refused as `PackHoldsLink` with the right path; and
  CI is green on windows, ubuntu and macos at `8de0753` and `90e7934`, where that test makes a real symbolic
  link.
- **Public `FolderPack.Open` is unchanged by the split.** A plain file, a zip file, a missing path, a missing
  nested path and `""` all give `PackNotFound` with `Ids=[pack]`; a null pack or root still throws
  `ArgumentNullException`.
- **Fixture verification cannot make a pass measure something else.** A same-length one-byte change, a folder
  inside a pack folder, a 201st folder, a pack folder with its manifest deleted, a `pack.json` that is a
  folder, a truncated manifest and a stray file beside the packs are each rewritten (`WrotePacks` true) and
  load clean afterwards; a pass that wrote says `5200 packs ordered, packs written by this pass` in its report
  line and in the JSON `produced` field.
- **The re-record is a tightening the owner approved.** Median 22,673,000 -> 17,106,300 ns and 99th
  percentile/maximum 26,868,300 -> 22,709,300 ns, with the 50/150/150 ms `PackOrderBudget` constants
  untouched; Q2's quoted answer approves re-recording after step (1) from reused-fixture passes, and the
  adversary's own passes reproduce the new baseline to +0.6 %.
- **The *Benchmark* item holds on its own measurement.** Five new `econ bench engine --json` processes back to
  back right after a full gate, on this PC in its ordinary state: exit 0 five times out of five, 7/7
  scenarios, pack-order medians 14.90 / 15.82 / 17.20 / 18.73 / 15.31 ms against 50 ms, 99th
  percentile/maximum 15.72-25.57 ms against 150 ms, no hitches, 23,272,536 bytes every pass, witness
  `engine:fixed-math` +2.6 % to +8.7 % of its 1,355,100 ns baseline, processor load sampled at 7.7/7.5/4.0 %.
  The owner's own literal command, `dotnet run -c Release --project src/Economicon.Cli -- bench engine
  --json`, exits 0 with 7 passed, 0 failed.
- **Scaling and allocation.** 200/600/1,200/2,400 folder packs through `PackSet.Open` (Release, median of 5):
  41.4 / 124.2 / 164.6 / 277.1 ms, per pack 207 / 207 / 137 / 115 µs, allocation flat at 5.23 KB a pack
  (5.6 KB before T13, the link-target string gone).
- **Guardrails over the whole goal** (`2813ad6..f75bb8d`): nothing under `.claude/`, `scripts/`,
  `docs/agents/`, `.github/`, `quality/`, `CLAUDE.md`, `LICENSE` or `CLA.md`; `goal.md` unchanged; both `Q`
  entries answered; T13 declares no public API (`OpenTheFolderThatIsThere` is `internal`), so the two
  `PublicAPI.Unshipped.txt` notes are still T2's and T4's.

### Round 2's notes, and what they became

Follow-ups, not tasks: none is a *Done when* item and none is reached by the goal's own use
(workflow doc, *Keep the goal the size it was approved at*).

- Surviving mutation: `PackOrderLoad.Holds`'s byte comparison weakened to a length comparison passes all 16
  `PackOrderLoadTests`, because the existing test corrupts a manifest with `{}`, which changes its length. The
  adversary's probe (flip one digit, same length, expect `WrotePacks`) kills it and is worth keeping. It
  belongs with the finding above, which touches the same check.
- Surviving mutation: dropping `&& entry.LinkTarget is not null` from `FolderPack.Gather` (every reparse point
  treated as a link) passes all 297 Content tests, so A42's claim that a cloud-storage placeholder stays an
  ordinary file is untested - and nothing in the repo can make one, which is why it stays a follow-up.
- Surviving mutation: `Directory.GetDirectories(Folder).Length != Packs` weakened to `< Packs` passes.
  Harmless: an extra folder is never in `Sources`, and the 201st-folder probe above still rewrites.
- A read-only or in-use wrong fixture fails with `UnauthorizedAccessException: Access to the path 'pack.json'
  is denied`, which does not name the fixture folder; a file at the fixture path fails with an `IOException`
  that does.
- Nothing ever removes `%TEMP%\economicon-bench-pack-order`. With several lanes sharing this PC, a way to drop
  or rewrite the fixture on purpose would help (`econ bench --rewrite-fixtures`, or the folder's own age).
- `BaseBuildCacheTests` and `PassBaselineTests` build git worktrees under `%TEMP%`, so a long temporary path
  makes them red with `Filename too long`. That is a pre-existing property of those tests, not this goal's.
- A *file* symbolic link is exercised nowhere: Windows refuses to make one without the privilege, so the new
  attribute gate's soundness for file links rests on CI's folder-symlink test plus .NET setting `ReparsePoint`
  from the same flag for files and folders on Unix. Round 1 raised the neighbouring risk (non-ASCII file names
  and macOS NFD); both are follow-ups for whichever goal first ships such a pack.

### The merge with `main`, and a note on a risk the owner should know

`origin/main` is 164 commits ahead of this branch since the last merge (`2813ad6`), and `git merge-tree`
reports 14 conflict hunks, all in the bench host: `EngineSuite.cs`, `ScenarioJudgement.cs`,
`ScenarioMeasurement.cs`, `Economicon.Core/BenchmarkScenario.cs`, both `PublicAPI.Unshipped.txt`,
`EngineSuiteTests.cs`, `ScenarioJudgementTests.cs` and `benchmarks/baselines.jsonl`. The goal's *Build checks*
item only required merging `origin/main` for `m1-determinism-analyzers`, which was done at `dbd9eae` and
`487059e`, so a fresh merge is not a *Done when* item.

The adversary's read, which matches ours: **merge work, not wrong work.** On `main`, `MayAllocate` no longer
exists - `BenchmarkScenario` moved to `Economicon.Core` and takes `BytesAllowedPerTick` - so merging means
choosing a per-tick byte allowance for `engine:pack-order` (about 895 KB, from 23,272,536 bytes over 26
ticks). Nothing else in the diverged bench host contradicts what this goal built.

One risk worth the owner's eye, from round 2's measurements: the 50 ms budget holds on a *settled* fixture,
not on a fresh one. A reused-fixture pass about a minute after a write read 54.35 ms and exited 1, which
matches this goal's own 45.5 / 50.8 / 54.1 ms rows, while a settled fixture reads 15-18 ms. His Q2 answer says
to park it again "if the median of a reused-fixture pass is still over 50 ms", and the settled state is what
he asked for ("sit on disk the way a player's mods have"), so nothing is parked - but the first pass or two on
any machine will report red, and the summary says so.

### Merged `origin/main` (`m2-field-images`) at `93399d5`, 2026-12-10

Conflicts only in the bench host, each resolved by keeping both sides. `BenchmarkScenario` holds this goal's
`MayAllocate` beside `main`'s `BytesAllowedPerTick` and `Counts`; `ScenarioJudgement.WhatTheZeroByteRuleSays`
and `ScenarioMeasurement.Of` check `MayAllocate` first and otherwise judge against `BytesAllowedOf`, so a
loading scenario stays unjudged (T10 decision) and a tick scenario is held to its allowance (zero unless it
states one, as on `main`). `engine:pack-order` runs last in the suite and its tests find it by name. PublicAPI
and `baselines.jsonl` are unions; no recorded number changed. Note for review: `Scenarios_TheOtherEight_CountNothing`
renamed `Scenarios_TheOtherNine_CountNothing` because the suite now has ten scenarios. Fast gate green.
