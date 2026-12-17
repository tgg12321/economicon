# Progress

## 2026-12-16 - Planned 10 tasks

The eight *Done when* items became ten tasks, two over the usual six to eight. Why: the first item alone
maps every *Done when* item and subclause of the M2 epic and sixteen merged child goals, whose goal.md and
summary.md files are about 650 KB together - more than one session can read. The matrix is split into four
family tasks of four children each (T2 bytes/images/reports/commands, T3 sessions/peers/snapshots/saves,
T4 replays/diff/bisect/invariants/queries, T5 control API/tier A/decimal math/faulted world), so each
session reads four children's *Done when* sections and summaries, reruns those proofs at full size and
fills its own rows. The remaining items are one task each; the three that are nearly whole goals of their
own (TestMod across every path, the scenarios working together, full-size CI) are not split further
because each needs one build and one set of worlds in front of it.

Order follows the goal's *Approach*: T1 pins the ground truth and measures the whole engine suite on the
owner's PC first, so a budget miss or a missing baseline shows before any CI wiring. The family tasks are
independent of each other and only need T1's matrix format. TestMod (T6) comes before the combined run
(T7), which snapshots and restores a TestMod world. CI wiring (T9) comes after the combined cases exist,
so it wires cases that have already run here. The trading-game job (T10) depends only on T1 and can be
taken whenever a session has the machine free, since it spends most of its time waiting on two gates.

No task is blocked. All of M1 and every one of the sixteen listed children are on `main` already (checked
with `git log origin/main --grep "finish <child>"` on 2026-12-16), and `origin/main` is an ancestor of this
branch, so the *Decisions already made* "waits on `<child>` reaching main" case does not arise. T1 records
the merge commits as the goal's closure item asks.

What the first session will find waiting for it, from the survey done while planning (each to be confirmed
in the session, not taken from here):

- `benchmarks/baselines.jsonl` holds 54 entries for this PC covering 53 scenario names; `engine:id-keys` is
  the one registered scenario with no entry. T1's fourth criterion is that gap.
- The nightly job runs `econ bench engine` over the whole suite with no filter, so M2 benchmarks are
  covered by construction; T1's fifth criterion is the test that keeps it that way.
- `.github/` is marked `open` in `quality/protected-paths.txt`, so the two CI tasks are the agents' to do
  with a reason here. `scripts/` is not: neither CI task may change the gate script.
- The game finds the engine by walking up for a folder named `economicon` holding `Economicon.slnx`
  (`tradegame-game/Directory.Build.props`, `scripts/check.ps1`), and `Directory.Packages.props` imports
  `quality/Packages.props` from the same place. T10's checkout layout has to satisfy both; locally that
  means `-p:EngineRoot=` pointing at this worktree.
- Help is already table-driven (`src/Economicon.Cli/Verbs.cs` is read by both `Program` and `HelpCommand`),
  and `HelpCommandTests` covers much of item 4. T8's work is the subcommands, the verbs added outside M2,
  the exit-code coverage and the deliberate-failure demonstration.
- Follow-up 24 lists budgets already at or past their limit on the owner's PC (content read, publish,
  sprites). `econ bench engine` exits non-zero on any of them, so T1 may meet a miss that is not M2's.
  A miss is remeasured on a quieter PC; if it stands, it is a narrow fix or a parked question, never a
  loosened budget.

## 2026-12-17 - T1: the acceptance ground truth, the whole engine suite measured, the nightly guard

Pinned what the rest of the goal proves against: the proof matrix and its rules, the environment the
measurements were taken in, the engine suite measured whole on the owner's PC, and a test that keeps the
nightly job judging that whole suite.

### Decision: how the proof matrix is kept, and how a row with no result fails acceptance (T1, 2026-12-17)
**Options:**
- *Markdown tables in progress.md, `unrun` in the Actual column until a task fills it.* The matrix lives
  where the goal's second acceptance criterion says it must, and every later task edits it in the same file
  it already appends its entry to. A row with no result carries the literal word `unrun` in its Actual cell,
  so counting table lines whose Actual cell is still that word -
  `grep -cE '^\|.*\| unrun \|' work/m2-tooling-acceptance/progress.md` - is the mechanical gate:
  `finish-goal` cannot close the goal and summary.md cannot claim an item passes
  while the count is above zero. The pattern is anchored at the table's own leading pipe so that prose
  about the matrix (this record included) never counts as an unfinished row. Cost: a 154-row table
  is edited by hand, and a typo in a row id is caught by nothing.
- *A machine-readable `matrix.json` beside progress.md plus a test that fails on any row with no result.*
  Gives schema checks and a red gate instead of a grep, but progress.md must still carry the matrix the
  criterion asks for, so every row would be maintained twice - two sources of truth over 154 rows, and the
  one the owner reads would be the one that drifts.

**Sources:** the goal's own acceptance text (`work/m2-tooling-acceptance/plan.json`, T1 criteria 1 and 2,
and `work/m2-commands-persistence/goal.md` *Done when*); the repo's existing habit of keeping per-goal
evidence as committed text under `work/<goal>/`; measured here: the anchored gate over the written skeleton
returns 154, one per row, while an unanchored `grep -c unrun` returns 164 - the ten extra lines are prose
about the matrix, which is why the gate is anchored at the leading pipe of a table row.

**Chosen:** Markdown tables in progress.md with `unrun` as the no-result marker. One source of truth, the
owner reads it without opening anything else, and the grep is as mechanical a gate as a test would be.

**Rows carry:** `#` (the row id; a subclause written later as `E4.1` when an item splits), the item or proof
family in the epic's or the goal table's own words, the proof (the test name, the command or the artifact
that shows it), the inputs it was given, the expected result, the actual result (`unrun` until a task fills
it), and the evidence path.

**Evidence lives** under `work/m2-tooling-acceptance/evidence/<task>/`: small textual reports (JSON reports,
gate output, command transcripts) are committed there; anything large or binary (snapshots, saves, PNG field
images) is referenced by path and size and not committed. The Evidence column holds that path.

### The environment the matrix was pinned in

| What | Value |
|------|-------|
| Tested commit | `6e93cd95dda503971b3b8c967d308c8b57791ebb` (2026-12-16T21:54:29-06:00, "docs: plan m2-tooling-acceptance"), branch `goal/m2-tooling-acceptance` |
| SDK | .NET SDK 10.0.405, commit 13555f31c6, MSBuild 18.9.25+13555f31c; host 10.0.16 x64 |
| Platform | Windows 11 Pro 10.0.26300, RID `win-x64` |
| CPU | AMD Ryzen 9 9950X3D 16-Core Processor, 16 cores / 32 logical, 4.3 GHz max, 33,345,097,728 bytes of RAM |
| Processors the agent job sees | 16 (`scripts/agent-job.ps1` holds this session to CPUs 16-31; the stored baselines were recorded with the same 16, which is why they match) |

M1 and the sixteen children land on `main` by fast-forward, so there is no merge commit per child: the
commit that closes a child is its own `docs: finish <child>` commit. Those, in merge order:

| Goal | Closing commit on `main` | Date |
|------|--------------------------|------|
| `m1-measurement` | `0f9b9e1a` | 2026-12-06 |
| `m1-fixed-math` | `83e1dc07` | 2026-12-08 |
| `m1-rng-ids` | `be5209cf` | 2026-12-08 |
| `m1-entities` | `e2572230` | 2026-12-09 |
| `m1-table-stores-hashing` | `9e82b84e` | 2026-12-09 |
| `m1-world-schedule` | `d844294e` | 2026-12-09 |
| `m1-determinism-analyzers` | `b75be0f6` | 2026-12-09 |
| `m1-ci-hash-compare` | `b6a119a4` | 2026-12-09 |
| `m1-jobs` | `cf23b916` | 2026-12-10 |
| `m1-acceptance` (closes M1) | `10cb3ba2` | 2026-12-10 |
| `m2-binary-format` | `37c404b0` | 2026-12-09 |
| `m2-field-images` | `e807d5fb` | 2026-12-09 |
| `m2-run-reports` | `1aca3753` | 2026-12-10 |
| `m2-commands-events` | `a56aa8ef` | 2026-12-10 |
| `m2-play-sessions` | `463f8b1c` | 2026-12-11 |
| `m2-snapshots` | `2bc0585d` | 2026-12-11 |
| `m2-replays` | `2d4fcc82` | 2026-12-12 |
| `m2-multi-peer-checks` | `b74a253e` | 2026-12-15 |
| `m2-invariants-bundles` | `50cb6295` | 2026-12-15 |
| `m2-queries-watches` | `22d6d6e3` | 2026-12-15 |
| `m2-control-api` | `b553ff3c` | 2026-12-15 |
| `m2-faulted-world` | `d262744e` | 2026-12-15 |
| `m2-saves` | `cef2a311` | 2026-12-16 |
| `m2-diff-bisect` | `9c37e012` | 2026-12-16 |
| `m2-tier-a-stores` | `1b070470` | 2026-12-16 |
| `m2-decimal-math` | `2b03bad8` | 2026-12-16 |

The M1 epic folder `work/m1-core-sim-runtime/` holds only goal.md and status.md: the epic itself was closed
by `m1-acceptance`. Five children were touched again after their closing commit by later fixes
(`m2-play-sessions` `a60e6ce8`, `m2-faulted-world` `3bc6dcb8`, `m2-saves` `5e3982d7`, `m2-diff-bisect`
`1bd1808b`, `m2-tier-a-stores` `f336af72`); the matrix proves behaviour at the tested commit above, which
contains all of them.

### The proof matrix (skeleton)

Every row is filled by the task that runs its proof; until then the actual result is the word unrun.

### The epic's eleven *Done when* items

| # | Item | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|------|-----------------------------------|--------|----------|--------|----------|
| E1 | All fourteen children merged, CI green on main (three OS, NativeAOT, hash comparison, multi-peer); econ bench exits 0 on the M1 and M2 suites on the owner's PC with a stored baseline for every *Performance* scenario | - | - | - | unrun | - |
| E2 | **Record and replay.** Every sample records a replay; econ replay exits 0 with equal checkpoints and final trail, at 1 and 8 threads in both directions and regular-to-NativeAOT; a changed command exits 1 naming the first differing checkpoint; a foreign version or module list is refused with a documented code | - | - | - | unrun | - |
| E3 | **Continuing a loaded world.** Multi-slot and TestMod worlds, snapshotted and saved at tick 300, match uninterrupted ticks 301-600 at 1 and 8 threads, one case with commands already received for tick 301 or later; the non-store state checklist survives the round trip; command buffers and the sim event queue are empty at a boundary | - | - | - | unrun | - |
| E4 | **Desync found automatically.** Three shipped desync scenario files; econ bisect --json reports tick 537 with the store (and the entity); econ diff of the two tick-537 snapshots lists exactly the changed field by pack:name; two equal runs report no divergence and exit 0; all through the binary's entry point | - | - | - | unrun | - |
| E5 | **Many peers.** Every sample as 2 and 4 in-process peers at k = 2 with peer 0 ordering; equal checkpoint hashes and passing assertions; CI on three operating systems; an altered peer fails naming tick and store; a tier A system and a differing module list are refused by name | - | - | - | unrun | - |
| E6 | **Autosave.** autosave-load: 1,000 ticks, 8 workers, a save every 100; no tick over 13.9 ms; non-save ticks keep core-load's median and p99; zero bytes on the sim thread and tick workers; compression and writing on the host's background worker with progress; background allocation reported and flat in world size; GC count and total pause reported with no generation 2; all ten saves restore to the run's hash at their tick | - | - | - | unrun | - |
| E7 | **Saves.** Snapshot plus design section 6 metadata plus commands received for later ticks; a different store order loads through the ID table with every store hash unchanged; a version 1 store loads under version 2; missing modules and a newer format version are refused by name; truncated, oversized and fuzzed files are refused without a crash or unbounded allocation; loading reports progress on the background worker | - | - | - | unrun | - |
| E8 | **Claude at the controls.** The complete econ serve sequence in a test run: per-run token start, step 1 tick, run to tick 100, paged table and entity JSON, grid PNG matching the documented mapping, watched field change with tick and system, tunable and command taking effect next tick, snapshot queried by econ inspect giving the live JSON of that tick; a tokenless request refused; loopback or user-limited pipe only; nothing listens unless a host starts it | - | - | - | unrun | - |
| E9 | **Mods.** testmods/TestMod through the public API only: its command recorded, replayed and rejected identically with the rejection event in the report; its event read in the same tick; its tunable set over the control API and replayed; its invariant's bundle reproduced by econ replay at the same tick; its version 1 store loads under version 2; a save made with it refused when it is missing, naming TestMod and its version; its stores in diff, queries and field images by pack:name; its scenario passing as several peers; no engine file names the mod | - | - | - | unrun | - |
| E10 | **Visibility.** run, sweep, replay, diff, bisect, inspect and serve each have --json and design section 9's exit codes with a test per code; econ help --json lists every verb with its options and exit codes, checked against the verbs the binary has; each run writes runs/<id>/ with report.json, log.jsonl and trace.json when asked; a slowed test tick appears as a hitch with its zones and the writer flushes as it goes; every listing has a default limit, a total and paging, shown by a 1,000,000-row query; any failed run writes a bundle that econ replay <bundle> reproduces with that one command | - | - | - | unrun | - |
| E11 | pwsh scripts/check.ps1 -Full passes in tradegame-game built against main, with no file in that repo changed | - | - | - | unrun | - |

### The child goals' proof families

#### `m2-binary-format`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| BF1 | Primitive round trips | `ByteFormatRoundTripTests`, `ByteFormatOneByteFormTests` (Core, fast) | every fixed- and variable-size kind, at its bounds and at random values | every value reads back as written; one byte form a kind | 35 cases passed, 0 failed | `evidence/t2/tests-Core.txt` |
| BF2 | Generated round trips | `ByteFormatMarkedStructTests`, `ByteFormatRoundTripTests.MarkedStruct_AnyValue_ReadsBackAsWritten`, `Economicon.Analyzers.Tests/ByteFormatGeneratorTests` | structs marked for the generator, with the reader and writer the generator emits compiled from source | a generated pair round-trips every member of its struct | 4 + 8 = 12 passed, 0 failed | `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Analyzers.txt` |
| BF3 | Canonical bytes | `ByteFormatGoldenTests` against its three recorded golden files | the fixed-size kinds, the variable-size kinds and the marked structs; win-x64, Release | the bytes equal the recorded goldens | 5 passed, no golden changed | `evidence/t2/tests-Core.txt` |
| BF4 | Bounds and allocation checks | `ByteFormatAllocationTests`, `ByteWriterTests`, `ByteReaderRefusalTests`, `ByteReaderVariableSizeRefusalTests` | buffers too short, lengths claiming up to 2 GB, text that is not Unicode, repeated writes over one buffer | refused without a crash, under 16 KB held on a claim of 2 GB, 0 bytes over a round trip | 115 passed, 0 failed | `evidence/t2/tests-Core.txt` |
| BF5 | 100,000-case slow fuzz runs | `ByteFormatFuzzTests` slow tier (`Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory`, `SlowCases = 100_000`) | 100,000 random and damaged cases for each of the 18 kinds, plus records with a damaged id; Release, full size | every case is refused or read inside its time and memory, never a crash | 39 of 39 passed in 6.7 s, exit 0 | `evidence/t2/bf5-fuzz.txt` |
| BF6 | Golden bytes across platforms | the `check` job of `.github/workflows/ci.yml` on three operating systems, running the golden tests with `-Full` | ubuntu-latest, windows-latest, macos-latest at `e2c09359`, this branch's merge base | the same goldens pass on all three | all three `check` jobs green; this branch's own run had ubuntu and macos cancelled by the hosted queue, so the cross-platform pass is re-recorded under T9 | GitHub run 49970465748 |
| BF7 | Generator diagnostics and caching | `ByteFormatRefusalTests`, `ByteFormatGeneratorCachingTests` (Analyzers) | a member of a type the format has no kind for, a member the generated reader cannot set, a name clashing with a generated method; a second compilation with nothing changed | ECON0120-0122 reported at the member; the generator's output is reused, not generated again | 27 passed, 0 failed | `evidence/t2/tests-Analyzers.txt` |
| BF8 | NativeAOT generated serialization | the `native-aot` CI job (publish, run `Economicon.Benchmarks --serialize-load`, compare against the recorded sample); locally `SerializeLoadCheckTests` | 110,000 records through the published ahead-of-time binary | the ahead-of-time bytes equal the recorded sample | job green at the merge base and on this branch (49975340473); 4 local checks passed | GitHub runs 49970465748 and 49975340473, `evidence/t2/tests-Benchmarks.txt` |
| BF9 | serialize-load | `econ bench engine` scenario `engine:serialize-load`; `SerializeLoadTests` | 1,000 records of a 32-byte payload a tick, 2 warm-up and 8 measured ticks; Release, 16 processors, three passes | median <= 50 us, p99 <= 100 us, max <= 300 us, 0 bytes a record | 13.5/20.5/48.0, 13.7/23.8/47.3 and 13.7/23.9/49.4 us median/p99/max, 0 bytes, 10,101,000 records written, 7.5 % under its baseline; the child recorded 14.5-16 us at the median. 17 shipped checks passed | `evidence/t1/bench-engine.json`, `bench-engine-run2.json`, `bench-engine-run3.json`, `evidence/t2/tests-Cli.txt` |
| BF10 | TestMod's generated struct | `WidgetSaleTests` against its recorded golden | TestMod's own marked struct, written and read through the public API only | the mod's struct round-trips and its bytes equal the golden | 3 passed, golden unchanged | `evidence/t2/tests-Cli.txt` |

#### `m2-field-images`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| FI1 | PNG structure and CRCs | `Crc32Tests`, `PngEncoderTests`, `PngEncoderErrorTests` (Core) | images from one pixel to 2,048 x 2,048, with and without alpha, rows of every byte multiple; a dimension below one and pixels of the wrong length | the file has the structure and the checksums a PNG reader expects; wrong sizes throw naming both lengths | 38 passed, 0 failed | `evidence/t2/tests-Core.txt` |
| FI2 | Decoded pixels and orientation | `PngDecoderTests`, `PngDecoderRefusalTests`, `PngDecoderAllocationTests`, `PngDecoderFuzzTests` (slow, 10,000 cases), `Sim.Tests/GridStoreImageTests` | every written image read back; damaged, truncated and foreign PNGs; 10,000 fuzzed files; row-major orientation of a grid store | every pixel comes back in row order; a damaged file is refused without unbounded allocation | 120 passed, 0 failed | `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Sim.txt` |
| FI3 | Mapping edges and culture-independent descriptions | `FieldRasterizerTests`, `FieldImageJsonTests` (Core) | values on, below and above each end of the scale; the description read under several cultures | an out-of-scale value takes the nearer end's colour; the description reads the same in every culture | 33 passed, 0 failed | `evidence/t2/tests-Core.txt` |
| FI4 | Pixel fingerprints and goldens | `FieldImageFingerprintTests`, `FieldImageGoldenTests` (Core), `Cli.Tests/DecimalFieldImageGoldenTests` | the bowl, the orientation grid and the fixed-point diagonal; win-x64, Release | the pixels and their fingerprint equal the recorded goldens | 19 + 1 = 20 passed, no golden changed | `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Cli.txt` |
| FI5 | 2,048 x 2,048 rendering | `econ bench engine` scenario `engine:field-image`; `PngEncoderTests.Write_TwoThousandAndFortyEightSquare_RoundTripsEveryPixel` (slow); `FieldImageLoadTests`; `EngineSuiteTests` | 2,048 x 2,048 = 4,194,304 cells, 5 warm-up and 101 measured ticks; Release, 16 processors, three passes | median, p99 and max <= 500 ms (the child's tightened budget), the picture's bytes unchanged | 52.5/62.2/64.1, 57.4/65.6/66.7 and 56.2/65.6/66.3 ms median/p99/max, 2,347,158 bytes of PNG every pass; the child recorded 54.3/89.2/89.9 ms and the same byte count. 9 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Cli.txt` |
| FI6 | Grid registration and unchanged hashes | `Sim.Tests/TableStoreGridShapeTests`, `GridStoreImageTests` | a table store registered with and without a grid shape, before and after the shape was added | a grid store draws row-major; a store with no shape is refused; every store hash is what it was before the shape | 28 passed, 0 failed; `engine:hash-load` still at its unchanged baseline | `evidence/t2/tests-Sim.txt`, `evidence/t1/bench-engine.json` |
| FI7 | Reused-buffer allocation | `FieldImageAllocationTests`, `FieldRasterizerTests` (the reused-buffer checks); the `engine:field-image` allowance | the same picture drawn over and over into one buffer, at 1,024 x 1,024, 2,048 x 2,048 and 4,096 x 4,096 | rasterizing and filtering allocate 0 bytes; a picture costs no more than the 512 bytes a tick the scenario allows | 5 passed; the scenario held 28,280 bytes of the 51,712 allowed over 101 ticks, which is 280 bytes a picture - the number the child recorded, flat in picture size | `evidence/t2/tests-Core.txt`, `evidence/t1/bench-engine*.json` |
| FI8 | TestMod images | `FloorPictureTests`, `InspectImageTests`, and the new `RunSnapshotImageTests` (T2) | TestMod's workshop floor as a grid store, drawn through `econ inspect --image`: from a world in process, and from the snapshot `econ run --snapshot` left of a scenario of the mod's own | the picture is the mod's grid at the tick it was taken, addressed by `pack:name`, with no engine file naming the mod | 21 + 2 = 23 passed, 0 failed | `evidence/t2/tests-Cli.txt`, `evidence/t2/fi8-run-snapshot-image.txt` |

#### `m2-run-reports`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| RR1 | Catalog and scenario refusals | `RunCommandTests`, `SweepCommandTests`, `Sim.Tests/ModuleVersionTests` | a scenario file that is missing, unreadable, of a foreign format version, naming a module or a version the catalog has not, with a seed range that is not one, with a command line the binary does not know | each is refused by name with exit 2 and the usage, and nothing is run | 53 + 23 = 76 passed, 0 failed | `evidence/t2/tests-Cli.txt`, `evidence/t2/tests-Sim.txt` |
| RR2 | Selectors and assertions | `ScenarioAssertionTests`, `EntitySelectorTests`, `RunAllocationTests` | selectors over stores, entities and fields, including state the world has not and values a field cannot hold; assertions that hold and assertions that fail | a passing claim exits 0; a failing one exits 1 naming the selector and the tick; a malformed one exits 2 | 43 passed, 0 failed | `evidence/t2/tests-Cli.txt` |
| RR3 | Complete reports and logs | `RunReportTests`, `RunFolderTests`, `RunSummaryTests`, `TickTimesTests`, `CoreLoadScenarioTests` (slow); `econ bench engine` scenario `engine:core-load-run-report` | a run writing its own folder with the report, the log and the trace; 100,000 entities over 1,301 recorded ticks at 8 workers | the report carries every field the format names; recording costs at most a tenth of core-load's median and the writer holds no more than its flush bound | 47 passed; recording added 11,300, 48,400 and 14,700 ns to a median of about 1,940,000 against the ~193,000 allowed, and the writer never held more than 4,134 bytes over 1,301 ticks - the child recorded +11,200 ns and the same 4,134 bytes | `evidence/t2/tests-Cli.txt`, `evidence/t1/bench-engine*.json` |
| RR4 | Repeat-run equality | `RunReportTests` (the repeat-run check), `WorkerThreadsTests` (slow) | the same scenario run twice, and run at 1 and 8 worker threads | both runs give the same trail, report and assertions | 6 passed, 0 failed | `evidence/t2/tests-Cli.txt` |
| RR5 | Every exit path | `RunCommandTests`, `ScenarioAssertionTests`, `RunSummaryTests`, `RunReportTests`, `SweepCommandTests`, `HelpCommandTests` | a run that passes, a claim that fails, a usage error and a module that throws, for both `run` and `sweep` | exit 0, 1, 2 and 3 each reached by a test, with its message on the right stream | 47 passed, 0 failed, every exit path covered | `evidence/t2/tests-Cli.txt` |
| RR6 | Bounded hitch capture including 10,000 captured hitches | `HitchCaptureTests`, including `MostBytesBuffered_OfARunOfTenThousandHitches_IsNoMoreThanOfARunOfAHundred` | runs capturing 100 and 10,000 hitches against a 13,900 us budget with 64 listed at most | a run of 10,000 hitches never holds more bytes waiting than a run of 100, because each goes onto the file as it is written (bound 8 KiB) | 12 passed, 0 failed; the bench run's writer held at most 4,134 bytes, the number the child recorded | `evidence/t2/tests-Cli.txt`, `evidence/t1/bench-engine*.json` |
| RR7 | 32-world sweep-load for 100 ticks on one 8-worker pool with solo-trail equality | `econ bench engine` scenarios `engine:sweep-load` and `engine:sweep-load-solo`; `EngineSuiteTests` (the pair's definition); `SweepCommandTests` (slow, solo equality at a smaller size) | 32 worlds of seeds 1-32, 100 ticks each, on one pool of 8 workers, against the same 32 seeds run one at a time; Release, 16 processors, three passes | the swept time is at most 1.1 x the summed solo time and every swept world's trail equals that seed's trail alone | ratios 0.994, 0.995 and 1.001 of the 1.1 allowed (3.514/3.529, 3.566/3.545, 3.564/3.630 s); all 32 trail hashes byte-identical between swept and solo in every pass; the child recorded 0.994. 53 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t2/tests-Cli.txt` |
| RR8 | Regular/native equality | the `native-aot` job (core-load through the managed library and the ahead-of-time binary, trails compared) and the `compare-trails` job of `.github/workflows/ci.yml`; locally `CoreLoadTrailTests`, `TestModTrailTests` | `core-load` at 2 threads through both builds; the three operating systems' trails against the linux reference | the trails are byte-identical between the managed and the ahead-of-time build and across the three operating systems | both jobs green at the merge base and `native-aot` green on this branch; 8 local checks passed | GitHub runs 49970465748 and 49975340473, `evidence/t2/tests-Cli.txt` |
| RR9 | TestMod runs and sweeps | `TestModScenarioTests`, `RunSnapshotTests` | TestMod's shipped scenarios run and swept through the public API only, one of them to a snapshot `econ inspect` then reads | the mod's runs pass their claims and its stores are reachable by `pack:name` | 12 passed, 0 failed | `evidence/t2/tests-Cli.txt` |

#### `m2-commands-events`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| CE1 | Command ordering | `Sim.Tests/WorldCommandTests` | commands submitted out of order, in the same tick, from several slots | they apply in slot then sequence order, the same on every machine | 12 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE2 | Queue limits | `WorldCommandRefusalTests`, `WorldCommandTests` (the queue limit) | a queue filled to its limit and past it, with payloads at and over their size | the command past the limit is refused by name and nothing is allocated for it | 15 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE3 | Actions and access checks | `WorldActionAccessTests`, `WorldActionCallTests`, `CommandRegistrationTests` | actions reading and writing stores they declared and stores they did not; a command type registered twice or not at all | an undeclared access is refused naming the store; a bad registration is refused by name | 18 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE4 | Deterministic rejection and reporting | `WorldCommandRejectionTests`, `WorldRejectedCommandTests`, `WorldRejectionEventTests` | commands a module refuses, more rejections than the report lists, the same run twice | the same commands are rejected with the same reason in the same order, counted and listed in the report | 19 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE5 | Same-tick and outbound events | `WorldEventTests`, `WorldEventRefusalTests`, `WorldEventRegistrationTests`, `WorldOutboundEventTests`; `Cli.Tests/DispatchTests` | events published and read in the same tick, events leaving the world for a host, an unregistered event type | a same-tick event is read in that tick; an outbound event reaches the host; an unregistered one is refused by name | 27 + 12 = 39 passed, 0 failed | `evidence/t2/tests-Sim.txt`, `evidence/t2/tests-Cli.txt` |
| CE6 | Tunables | `WorldTunableTests`, `WorldSetTunableTests`, `TunablesStoreReadBackTests` | a tunable set in the middle of a tick, read back, and set to a value outside its range | the new value takes effect next tick, never inside the tick it was set in; an out-of-range value is refused | 25 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE7 | Generated payloads and fuzzing | `CommandPayloadFuzzTests` (fast 200 cases, slow 50,000), `CommandPayloadTests` | 50,000 payloads of up to 48 random bytes, bytes added and lost, bits flipped; 16 ticks of hashes kept | a payload that is not a valid order changes nothing and is reported with the engine's reason, never a crash | 13 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE8 | Entity targets and structural changes | `WorldEntityCommandTests` | commands naming an entity, including one removed in the same tick, and commands that add or remove entities | a command for an entity that is gone is rejected by name; structural changes land at the tick boundary | 10 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE9 | Full command-load: 1,000 commands per tick, 10 % rejected, 10,000 events published and read | `econ bench engine` scenario `engine:command-load`; `Sim.Tests/CommandLoadTests`; `EngineSuiteTests` (the definition and the full-size suite line) | core-load's 100,000 entities plus 1,000 commands a tick with 100 of them rejected and 10,000 sim events published and read, over 1,301 ticks at 8 workers; Release, three passes | at most 1 ms over core-load's median and 0 bytes on the tick thread and the pool | added 178,600, 191,600 and 187,700 ns of the 1,000,000 allowed, 0 bytes; 900,900 applied, 100,100 rejected, 10,010,000 events published and 10,010,000 read; the child recorded +213,700 to +366,500 ns. 4 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t2/tests-Sim.txt`, `evidence/t2/tests-Cli.txt` |

#### `m2-play-sessions`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| PS1 | Transport ordering, limits and isolation | `Net.Tests/LoopbackTransportTests`, `LoopbackTransportRefusalTests`, `LoopbackTransportAllocationTests`, `NetStaticStateTests` | messages between one and several peers; a message over the 64-byte limit; an inbox filled past its 1,024-byte capacity; 2,000 measured send-and-receive rounds after 100 warm-up rounds | each peer sees only its own messages, in the order sent, exactly once; an over-sized message and a full inbox are refused by name; sending and receiving allocate nothing and no state is shared between transports | 24 passed, 0 failed, 0 skipped | `evidence/t3/tests-Net.txt` |
| PS2 | Next-tick and delayed turns | `Session.Tests/PlaySessionTurnDelayTests`; also PS6's `ScriptedCommandTests` and MP1's `ScenarioPeersTests` (slow) end to end | a turn delay of 0 (next tick) and of 2 ticks, 11 ticks run first | a command submitted at tick t applies at t + delay, the same on every machine | 2 passed, 0 failed | `evidence/t3/tests-Session.txt` |
| PS3 | Waiting for a turn | `Session.Tests/PlaySessionWaitingTests` (helper `HeldTransport`) | 2 slots, 11 ticks, a transport held open so one peer's turn never arrives | the session waits on the named tick instead of advancing, and goes on when the turn arrives | 5 passed, 0 failed | `evidence/t3/tests-Session.txt` |
| PS4 | 100,000-case message fuzzing | `Session.Tests/PeerMessageFuzzTests` (fast 2,000 cases, slow 100,000), `Persistence.Tests/CommandLogFuzzTests` (slow) | 100,000 generated peer messages and command-log records: bytes added, lost and flipped | every bad message is refused with the engine's reason, changes nothing and never crashes | 4 passed, 0 failed; both 100,000-case slow variants ran here in Release at full size | `evidence/t3/tests-Session.txt`, `evidence/t3/tests-Persistence.txt` |
| PS5 | Runs inside sessions | `Cli.Tests/RunSessionTests`, `SweepCommandTests` | `econ run` with a session over 20 ticks, and a sweep of sessioned worlds | the run inside a session leaves the same trail as the same run without one | 36 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| PS6 | Scripted-command refusals | `Cli.Tests/ScriptedCommandTests`, `RunCommandTests` | scripted commands naming an unknown slot, an unknown command type, a bad payload, and a tick past the run | each is refused by name before the run starts, with the slot or type in the message | 33 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| PS7 | Identical logs and bounded buffering for 1,000,000 commands | `Persistence.Tests/CommandLogTests`, `CommandLogWriterCostTests` (slow, 1,000,000 commands through a 4 KiB buffer); `Session.Tests/PlaySessionCommandLogTests` | 1,000,000 commands written through a 4 KiB buffer and through the 64 KiB default | every peer's log is byte-identical and the writer never holds its buffer capacity or more | 16 passed, 0 failed; the child recorded that over 1,000,000 commands the writer never held the buffer capacity or more (`work/m2-play-sessions/progress.md:834-838`) | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Session.txt` |
| PS8 | The four-slot order-sensitive scenario | `Cli.Tests/TurnOrderScenarioTests`, `TurnOrderAllocationTests` | the shipped four-slot scenario, 20 marks in file order, commands arriving in every order | the trail is the recorded 912345678912 every time and the run allocates nothing | 9 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| PS9 | Full-size session overhead and allocation | `econ bench engine` scenario `engine:core-load-in-session`; `Cli.Tests/EngineSuiteTests` (`Scenarios_...HoldCoreLoadInASessionAtItsSizeWithTheGoalsAllowanceOverIt`, slow `BenchJson_...RunsCoreLoadInASessionAfterCoreLoad_AndLeavesTheSameStateHash`); `Session.Tests/PlaySessionAllocationTests`; `Cli.Tests/RunAllocationTests` | core-load's 100,000 entities run inside a session for 1,301 ticks at 8 workers, against the same run without one; Release, 16 processors, three passes | at most 50 us over core-load's median, 0 bytes, the same final state hash | added median -3,000, +900 and -400 ns of the 50,000 allowed; 99th percentile +70,800, -43,300 and -21,500 ns; 0 bytes; 1,301 turns gathered, 0 commands recorded; final hash `0x6CF0D71E08FB928E`, equal to core-load's; the child recorded median +3,900 ns (`work/m2-play-sessions/progress.md:1047`). 8 shipped checks plus both suite lines passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Session.txt`, `evidence/t3/tests-Cli.txt` lines 1437 and 1486 |
| PS10 | A mod can use sessions | `Cli.Tests/TestModScriptedCommandTests`, `TestModScenarioTests` | TestMod's scripted commands and scenarios run in a session through the public module API only | the mod's commands apply at the delayed tick and its scenario claims pass | 11 passed, 0 failed | `evidence/t3/tests-Cli.txt` |

#### `m2-multi-peer-checks`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| MP1 | Every eligible shipped scenario as 2 and 4 peers at k = 2 | `Cli.Tests/EveryScenarioAsPeersTests` (fast and slow), `ScenarioPeersTests` (slow); the `multi-peer` CI job on windows, ubuntu and macos (`.github/peered-scenarios.ps1 -Folder scenarios -Peers 2,4 -Threads 2`) | every shipped scenario eligible for peers, run as 2 peers and as 4, turn delay 2, 2 threads | every peer of every scenario ends on the same state hash with no mismatch, and each peer's claims match | 37 passed, 0 failed; the `multi-peer` job succeeded on all three operating systems | `evidence/t3/tests-Cli.txt`, GitHub run 49980791594 |
| MP2 | Checkpoint and assertion equality | `Session.Tests/PeerHashCheckTests`, `PeerGroupTests`; `Cli.Tests/PeerReviewRegressionTests`, and MP3's `RunPeersTests` (slow) | peers compared every k = 2 ticks at checkpoints and at each scenario assertion | every checkpoint compares and agrees; a peer that drifts is caught at the first checkpoint after it drifts and named | 30 passed, 0 failed | `evidence/t3/tests-Session.txt`, `evidence/t3/tests-Cli.txt` |
| MP3 | Injected table and component mismatches | `Cli.Tests/RunPeersTests` (slow); `Session.Tests/PeerHashCheckTests` (the injected `play:stock` and `play:tons` drifts, helper `PeerDriftModule`) | a table value and a component changed on one peer only, mid-run | the mismatch is reported with the tick, the peer and the store, and comparing stops after it | 16 passed, 0 failed (the injected PeerHashCheck cases are counted in MP2) | `evidence/t3/tests-Cli.txt`, `evidence/t3/tests-Session.txt` |
| MP4 | Module and tier refusals | `Session.Tests/SessionStartCheckTests`, and MP2's `PeerGroupTests`; MP3's `RunPeersTests` | peers whose module lists differ by version, by a missing or an extra module, or carry 257 modules; a world with an authority-tier system or a decimal store | the group refuses to start and names exactly what differs | 7 passed, 0 failed | `evidence/t3/tests-Session.txt` |
| MP5 | Message fuzzing | `Session.Tests/SessionStartClaimFuzzTests` (fast 2,000 cases, slow 100,000), `SessionStartClaimTests`; PS4's `PeerMessageFuzzTests` | 100,000 generated session-start claims and 100,000 generated peer messages | every bad claim is refused by name and none starts a group | 8 passed, 0 failed; the 100,000-case slow variant ran here in Release | `evidence/t3/tests-Session.txt` |
| MP6 | TestMod peers | `Cli.Tests/TestModPeersTests` (all but its first case slow) | TestMod's scenarios as peers, 2 slots it plays, turn delay 2, 5 ticks | a mod's own content runs as peers through the public API and every peer agrees | 10 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| MP7 | Full peers-load against four solo worlds on one 8-worker pool | `econ bench engine` scenarios `engine:peers-load` and `engine:core-load-4-worlds`; `Cli.Tests/PeersLoadScenarioTests` (slow), `PeersLoadAllocationTests`; `EngineSuiteTests` (`Scenarios_...HoldFourWorldsAloneAndTheSameFourAsPeers`, `Scenarios_...MeasureTheFourWorldsAloneBeforeTheSameFourAsPeers`, slow `BenchJson_TheFourWorldsAndTheSameFourAsPeers_ReportTheAddedCostAndTheSameState`) | four solo worlds and the same four as peers on one pool of 8 workers, 400,000 live entities, 100 measured ticks after 5 warm-up; Release, 16 processors, three passes | at most 1.1 x the four worlds alone, every checkpoint compared with no mismatch, 0 bytes on the caller and all eight workers | medians 8,627,300, 9,456,300 and 9,437,000 ns; added -63,600, +130,700 and -84,400 ns of the 869,090 to 952,140 allowed; 105 checkpoints compared, 0 mismatches, 400,000 live entities, 0 bytes; hash `0xF4311D0C293E113D`; the child recorded ratio 0.95 of the 1.1 allowed (`work/m2-multi-peer-checks/progress.md:609-620`). 5 shipped checks plus all three suite lines passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Cli.txt` lines 1580 to 1582 |
| MP8 | Peers carried on from a save of every peer (the combined path no child test proved) | `Session.Tests/PeeredSaveContinuationTests`, added by this task | 4 peers, 4 slots, turn delay 2, checkpoints every 50 ticks: play to tick 1,000, save every peer, play that group on to 3,000; a second group of 4 peers built from those four saves and played to 3,000 | the loaded game's peers agree at every checkpoint, run only the ticks after the save, and every peer ends on the state hash the uninterrupted run ended on | 1 passed in 392 ms in Release and 193 ms in the fast tier; fails when the session restore is removed (1 failed, 161 ms) | `evidence/t3/tests-Session.txt` line 150 |

#### `m2-snapshots`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| SN1 | Boundary-copy measurements | no shipped test: the child's measurement at `work/m2-snapshots/progress.md:51-166` (a throwaway harness, re-measured by its reviewer at :2111-2113); its result is carried today by `engine:autosave-load`'s per-save cost (SN9) | 36,524,528 bytes over 8 stores copied at a tick boundary, 50 copies of each of the two ways | the copy fits in the tick budget's slack and the chosen way allocates nothing | the child measured medians 1.485, 1.510 and 1.500 ms with 0 bytes (the chosen way) against 11.48 ms of slack; the rerun here is SN9's 13 full-size saves of 36,524,945 bytes each, 4,480 background bytes a save and no hitch | `work/m2-snapshots/progress.md:51-166`, `evidence/t1/bench-engine*.json` |
| SN2 | Content-reference and ID-table bytes | `Content.Tests/ContentRefTests`, `ContentRefGoldenTests`, `IdTableTests`, `IdTableBytesTests`, `IdTableFuzzTests` (fast 300 cases, slow 100,000); `Sim.Tests/ContentRefInStateTests`, `TableStoreReadBackTests` | content references held in state, the ID table's bytes against its golden, 100,000 generated tables | a reference survives the round trip by stable ID, the table's bytes match the golden, and a malformed table is refused with a bounded allocation | 68 passed, 0 failed; the child recorded 100,000 cases with 14,570 read whole and at most 9,264 bytes allocated (`work/m2-snapshots/progress.md:177-180`) | `evidence/t3/tests-Content.txt`, `evidence/t3/tests-Sim.txt` |
| SN3 | Every store and non-store state item | `Persistence.Tests/WorldSnapshotTests` (the item-by-item list test), `WorldRestoreTests`; `Core.Tests/EntityIdAllocatorRestoreTests`; helper `WorldLook.EveryPieceOutsideTheStores` | a full world snapshotted and restored, every store and every item of the checklist below compared | the restored world equals the original item by item, with nothing outside the stores left behind | 40 passed, 0 failed; see the checklist below for the item-by-item mapping | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Core.txt` |
| SN4 | Tick-boundary refusals | `Persistence.Tests/WorldSnapshotTests` and `WorldRestoreTests` (their refusal cases) | a snapshot asked for mid-tick, with a sim event waiting, or with a spawn waiting; a restore into a running world | each is refused by name before anything is copied or mutated | 27 passed, 0 failed (the same two classes counted in SN3; the refusals are `WorldSnapshotTests.cs:152-203` and `WorldRestoreTests.cs:97-191`) | `evidence/t3/tests-Persistence.txt` |
| SN5 | Cross-thread continuation | `Persistence.Tests/RestoredWorldContinuationTests` (fast and slow), `RestoredHashTrailTests`; `Cli.Tests/TestModSnapshotTests` | a snapshot taken on the tick thread and restored on another, then ticked on | the restored world's trail continues the original's, hash for hash, whichever thread restored it | 29 passed, 0 failed | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SN6 | Bounded chunks and fuzzing | `Persistence.Tests/SnapshotBytesTests`, `SnapshotBytesRefusalTests`, `SnapshotBytesFuzzTests` (fast 300 cases, slow 100,000) | chunk sizes 64, 256 and 1 MiB; nine malformed-byte refusals; 100,000 generated chunk streams | every chunk size round trips, each refusal names its reason within 4 KiB, and no case allocates over 192 KiB or crashes | 19 passed, 0 failed; the 100,000-case slow variant ran here in Release | `evidence/t3/tests-Persistence.txt` |
| SN7 | Compression and background progress | `Persistence.Tests/BackgroundSaveTests`; `Cli.Tests/SnapshotWriteThreadTests`; the child's compression measurement at `work/m2-snapshots/progress.md:1000-1094` (a throwaway harness) | Brotli quality 1, window 22, 256 KiB chunks over a full-size world; progress read while the write runs | the write reports its progress as it goes and the save file is a fraction of the raw bytes | 9 passed, 0 failed; the child measured a 29,251,025-byte file (80.1 % of raw) in 140 chunks, write median 76.3 ms, read back 138.2 ms, 32 bytes a save; this build writes the same 36,524,945 bytes in the same 140 chunks to a 7,711,288-byte file (21.1 % of raw), which agrees with SN9's 7.73-7.86 MB and is 3.8 times smaller than the child's figure - see the note on it below the matrix | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt`, `evidence/t1/bench-engine*.json` |
| SN8 | Continued ticking during writing | `Persistence.Tests/BackgroundSaveAllocationTests` (8 threads), `PooledCopyFirstSaveAllocationTests`, and SN7's `BackgroundSaveTests`; `Cli.Tests/LoadedQueuedCommandAllocationTests` | the world ticked on while a save is written in the background, including a save of a world with queued commands | ticking continues, the save is of the boundary it was asked at, and the tick thread allocates nothing | 5 passed, 0 failed | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SN9 | Full autosave-load with all ten snapshots restored and checked | `econ bench engine` scenario `engine:autosave-load`; `Cli.Tests/BenchAutosaveLoadReportTests` (every save restored to the world of its own tick), `AutosaveLoadAllocationTests` (slow) | the full-size world autosaved while it ticks, ten measured saves at ticks 500 to 1,400; Release, 16 processors, three passes | every measured save restores to the world of its own tick, the tick stays inside the frame budget, and the tick thread allocates nothing | medians 1,850,400, 2,004,600 and 2,067,700 ns, maxima 4,819,300, 5,927,900 and 5,187,500 ns, all under 13.9 ms; 13 saves written, 0 refused; each 36,524,945 bytes uncompressed to 7.73-7.86 MB with 4,480 background bytes and 97-112 ms of background work; all ten measured saves restored and checked; 0 bytes on the tick thread; hash `0x048840F5B07C2948`; the child recorded median 1.4977 ms, 13 saves, 0 refused (`work/m2-snapshots/progress.md:2262-2267`). 7 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Cli.txt` |
| SN10 | `autosave-load` as a shipped scenario file | `Cli.Tests/AutosaveLoadScenarioTests` (slow, 100,000 entities) | the shipped autosave-load scenario file run by `econ run` at its full size | the scenario runs through the same path a mod's scenario file would and reports the grid and the saves it claims | 3 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| SN11 | A mod can use snapshots | `Cli.Tests/TestModSnapshotTests` | TestMod's world snapshotted, written, restored and inspected through the public module API only | the mod's stores survive the round trip and stay reachable by their pack-qualified names | 10 passed, 0 failed (the same class as SN5) | `evidence/t3/tests-Cli.txt` |

#### `m2-saves`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| SV1 | Save bytes and metadata | `Persistence.Tests/SaveTests` (golden `Save.Bytes.verified.txt`), `SaveReaderTests`; `Cli.Tests/HelpCommandTests` (the documented save verbs); `docs/formats/save-file.md` | a save's header, metadata and body bytes against the golden; the reader over each field | the bytes are exactly the documented format and the reader reads back every field | 14 passed for the bytes and the reader, 47 for the documented verbs, 0 failed | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SV2 | ID remapping | `Sim.Tests/WorldRestoreRemapTests`, `WorldRestoreGroupingTests` | entity IDs that collide with the loading world's, free slots and reuse counters, a save whose grouping differs | every reference is remapped to the loaded world's IDs; a different grouping is refused by name rather than remapped (assumption A10) | 10 passed, 0 failed | `evidence/t3/tests-Sim.txt` |
| SV3 | Migration chains and refusals before mutation | `Sim.Tests/StoreMigrationTests`; `Persistence.Tests/SaveStoreVersionTests`, `SavedModuleTests`, and SV1's `SaveReaderTests`; `Cli.Tests/StockroomSaveTests` | a save two store versions behind, a chain of migrations, a missing migration, a module version the build does not have | the chain runs in order; a missing or impossible migration is refused by name before any mutation of the world | 18 passed, 0 failed | `evidence/t3/tests-Sim.txt`, `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SV4 | Inconsistent-store rejection | `Sim.Tests/WorldRestoreDisagreeingStoresTests` | a save whose stores disagree about the same entity | the load is rejected with the store and the entity named, before anything is mutated | 3 passed, 0 failed | `evidence/t3/tests-Sim.txt` |
| SV5 | 100,000-case fuzz runs over both the file and the uncompressed payload | `Persistence.Tests/SaveBytesFuzzTests` (fast 300 cases, slow 100,000 over the whole file and a second slow 100,000 over the uncompressed payload), `SaveLimitTests`, `BadSaveTests` | 100,000 generated save files and 100,000 generated uncompressed payloads: bytes added, lost and flipped | every bad save is refused with the engine's reason, inside its read limits, and never crashes | 14 passed, 0 failed; both 100,000-case slow variants ran here in Release | `evidence/t3/tests-Persistence.txt` |
| SV6 | Background progress | `Persistence.Tests/BackgroundLoadTests` (profiler zones `save:read`, `save:decompress`, `save:check`, `save:remap`, `save:restore`) | a load run in the background while the caller goes on | progress is reported stage by stage and the caller is never blocked | 7 passed, 0 failed | `evidence/t3/tests-Persistence.txt` |
| SV7 | Full-size save round trip and staged load timing | `econ bench engine` scenario `engine:save-load`; `Persistence.Tests/FullSizeSaveRoundTripTests` (slow), `LoadCostTests` (slow); `Cli.Tests/SavedWorldLoadTests`, `ScenarioSessionContinuationTests`, `EngineSuiteTests` (`Scenarios_...HoldSaveLoadAtAutosaveLoadsSaveAndTheLoadBudget`, slow `BenchJson_TheSaveLoadScenario_ReportsEveryStageTheSaveAndAHashOfEveryLoad`); `Session.Tests/PlaySessionSaveTests` | the full-size world saved and loaded nine times with every stage timed; Release, 16 processors, three passes | every load ends on the state hash it was saved at, inside the 2-second budget, with every stage reported | medians 99,222,900, 104,719,300 and 103,000,200 ns; 9 of 9 loads to hash `0xF0CA63AB8486FB84` at tick 100 from 7,461,422 bytes of 36,524,528 over 282 chunks; stages read 18.6-19.3, decompress 835-837, check 9.8-10.0, remap 4.1-5.1, restore 41.8-68.3 ms; the child recorded a load median of 95.3 ms, 21 times inside the budget (`work/m2-saves/progress.md:974-1000`). 14 shipped checks plus both suite lines passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` lines 1446 and 1502, `evidence/t3/tests-Session.txt` |
| SV8 | A mod can use saves | `Cli.Tests/TestModSessionContinuationTests`, and SV3's `StockroomSaveTests` | TestMod's world saved and loaded through the public module API only, then carried on in a session | the mod's save round trips and its scenario carries on from it with the same trail | 4 passed, 0 failed | `evidence/t3/tests-Cli.txt` |

##### The non-store state checklist of `m2-snapshots` and `m2-saves`

Item by item, so the combined run can be judged against it later. Every proof below ran here in Release
(`evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Core.txt`, `evidence/t3/tests-Session.txt`), counted in
rows SN3, SN4, SN8 and SV7.

| Item | Listed in | Proof | Actual |
|------|-----------|-------|--------|
| The tick | `work/m2-snapshots/goal.md:81` | `WorldSnapshotTests.cs:226` (the item-by-item list), `WorldRestoreTests.cs:36` | passed |
| The entity ID allocator's free slots and their order | `work/m2-snapshots/goal.md:82` | `Core.Tests/EntityIdAllocatorRestoreTests.cs:30`, `WorldRestoreTests.cs:36` | passed |
| Every reuse counter | `work/m2-snapshots/goal.md:82` | `Core.Tests/EntityIdAllocatorRestoreTests.cs:43` and its cases at :93-165 | passed |
| The world seed (the random root) | `work/m2-snapshots/goal.md:83` | `WorldSnapshotTests.cs:226`, `WorldRestoreTests.cs:36` | passed |
| The queued commands, in apply order, with their bytes | `work/m2-snapshots/goal.md:84` | `WorldSnapshotTests.cs:226`, `WorldRestoreTests.cs:65`; `Cli.Tests/LoadedQueuedCommandAllocationTests.cs:33` | passed |
| Each store's written mark | `work/m2-snapshots/goal.md:85` | `WorldSnapshotTests.cs:226`, helper `WorldLook.EveryPieceOutsideTheStores` | passed |
| Command buffers and the sim event queue empty at the boundary (checked, never saved) | `work/m2-snapshots/goal.md:218-221` | `WorldSnapshotTests.cs:183` (an event waiting) and :203 (a spawn waiting), both refusals | passed |
| The session's per-slot sequence numbers | `work/m2-saves/goal.md:89-100` | `Session.Tests/PlaySessionSaveTests.cs:44`, over `Plays.EveryPieceOfTheSession` | passed |
| The session's turn bytes | `work/m2-saves/goal.md:89-100` | `Session.Tests/PlaySessionSaveTests.cs:44-48`; the refusal at `PlaySessionSaveTests.cs:58` | passed |

##### The one child figure this build does not reproduce (SN7)

`m2-snapshots` recorded a 29,251,025-byte save file for the full-size world, 80.1 % of its 36,524,845
uncompressed bytes (`work/m2-snapshots/progress.md:1010-1026`). This build writes the same world far smaller.
`econ inspect` on the snapshot this task wrote (`evidence/t3/cli/inspect-summary.json`) reports 36,524,945
uncompressed bytes in the same 140 chunks, in a file of 7,711,288 bytes: 21.1 % of raw, 3.8 times smaller than
the child measured. Two independent measurements here agree on the smaller figure: this CLI run and the
engine suite's own `engine:autosave-load`, whose saves are 7.73-7.86 MB (SN9). The child's own chunk sizes
were about 221 KB where this build's are about 50.6 KB, so the compressor is doing more work per chunk than
it did then. Nothing is worse: the saves shrank and every snapshot test passes. The row records this build's
number as its Actual and keeps the child's as history.

#### `m2-replays`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| RP1 | Hash intervals | - | - | - | unrun | - |
| RP2 | Bounded replay bytes and fuzzing | - | - | - | unrun | - |
| RP3 | Recordings of every sample | - | - | - | unrun | - |
| RP4 | Checkpoint verification at 1 and 8 threads in both directions | - | - | - | unrun | - |
| RP5 | Changed-command mismatch | - | - | - | unrun | - |
| RP6 | Version and module refusals | - | - | - | unrun | - |
| RP7 | Snapshot-start replay | - | - | - | unrun | - |
| RP8 | Regular-to-NativeAOT replay | - | - | - | unrun | - |
| RP9 | The 1,000-tick replay budget | - | - | - | unrun | - |

#### `m2-diff-bisect`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| DB1 | Exact and paged table, component and entity diffs | - | - | - | unrun | - |
| DB2 | All three desync files | - | - | - | unrun | - |
| DB3 | Tick 537 and exact field discovery through the binary entry point | - | - | - | unrun | - |
| DB4 | No divergence | - | - | - | unrun | - |
| DB5 | Checkpoint edges and refusals | - | - | - | unrun | - |
| DB6 | Full snapshot diff | - | - | - | unrun | - |
| DB7 | 10,000-tick bisect counts for D = 1, 99, 100, 101, 5,037 and 9,999 | - | - | - | unrun | - |

#### `m2-invariants-bundles`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| IB1 | Registration | - | - | - | unrun | - |
| IB2 | Order | - | - | - | unrun | - |
| IB3 | Intervals | - | - | - | unrun | - |
| IB4 | Read-only checks | - | - | - | unrun | - |
| IB5 | Overflow on sim and worker threads | - | - | - | unrun | - |
| IB6 | Unchanged trails with checks on and off | - | - | - | unrun | - |
| IB7 | Ten-invariant overhead | - | - | - | unrun | - |
| IB8 | Report and sweep exit codes | - | - | - | unrun | - |
| IB9 | Bounded failure bundles | - | - | - | unrun | - |
| IB10 | Exactly one reconstruction | - | - | - | unrun | - |
| IB11 | One-command reproduction of every failure kind | - | - | - | unrun | - |

#### `m2-queries-watches`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| QW1 | Query grammar and refusals | - | - | - | unrun | - |
| QW2 | Complete stable paging | - | - | - | unrun | - |
| QW3 | A default page and total from 1,000,000 rows | - | - | - | unrun | - |
| QW4 | Exact values across cultures | - | - | - | unrun | - |
| QW5 | Equal live and snapshot JSON | - | - | - | unrun | - |
| QW6 | Snapshot retention and inspection | - | - | - | unrun | - |
| QW7 | Decoded image pixels | - | - | - | unrun | - |
| QW8 | Watch attribution and removal | - | - | - | unrun | - |
| QW9 | Query and watch budgets | - | - | - | unrun | - |

#### `m2-control-api`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| CA1 | Authenticated startup | - | - | - | unrun | - |
| CA2 | Step | - | - | - | unrun | - |
| CA3 | Run to tick 100 | - | - | - | unrun | - |
| CA4 | Paged table and entity queries | - | - | - | unrun | - |
| CA5 | Grid PNG | - | - | - | unrun | - |
| CA6 | Attributed watch change | - | - | - | unrun | - |
| CA7 | Next-tick tunable and command application | - | - | - | unrun | - |
| CA8 | Snapshot and equal inspection JSON | - | - | - | unrun | - |
| CA9 | Token refusal | - | - | - | unrun | - |
| CA10 | Listener restrictions | - | - | - | unrun | - |
| CA11 | Bounded and fuzzed requests | - | - | - | unrun | - |
| CA12 | Serve overhead | - | - | - | unrun | - |

#### `m2-tier-a-stores`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| TA1 | Floating-point table and component layouts | - | - | - | unrun | - |
| TA2 | Unchanged existing integer-store bytes | - | - | - | unrun | - |
| TA3 | Exact IEEE bit preservation including special values | - | - | - | unrun | - |
| TA4 | Snapshot, save and migration round trips | - | - | - | unrun | - |
| TA5 | Store-based multi-peer refusal | - | - | - | unrun | - |
| TA6 | Repeated and 1/8-thread same-machine replay equality | - | - | - | unrun | - |
| TA7 | Exact inspection and images | - | - | - | unrun | - |
| TA8 | Zero allocation | - | - | - | unrun | - |
| TA9 | Million-row hashing cost | - | - | - | unrun | - |
| TA10 | Its tier A test mod | - | - | - | unrun | - |

#### `m2-decimal-math`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| DM1 | Every specified function's allocation and source restrictions | - | - | - | unrun | - |
| DM2 | Million-input fingerprints per function in Debug and Release and in NativeAOT across platforms | - | - | - | unrun | - |
| DM3 | 100,000-input accuracy tests within 1 ULP | - | - | - | unrun | - |
| DM4 | Special values and fixed NaNs | - | - | - | unrun | - |
| DM5 | Unfused arithmetic | - | - | - | unrun | - |
| DM6 | Analyzer coverage | - | - | - | unrun | - |
| DM7 | Both full-size benchmarks | - | - | - | unrun | - |
| DM8 | Tier A mod replay | - | - | - | unrun | - |

#### `m2-faulted-world`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| FW1 | Fault sources and diagnostics | - | - | - | unrun | - |
| FW2 | Refused mutations without further changes | - | - | - | unrun | - |
| FW3 | Allowed reads | - | - | - | unrun | - |
| FW4 | Restore clearing the fault | - | - | - | unrun | - |
| FW5 | Unchanged hash semantics | - | - | - | unrun | - |
| FW6 | 1/8-thread recovery equality | - | - | - | unrun | - |
| FW7 | Zero-allocation recovery | - | - | - | unrun | - |
| FW8 | Healthy-world cost | - | - | - | unrun | - |
| FW9 | Host and TestMod failure behaviour | - | - | - | unrun | - |

Rows at the end of T1: 154, every one of them `unrun`.

### The gate and the engine suite on the owner's PC

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch at the tested commit, before any acceptance
work: **GREEN in 774.9 s** (build 42.0 s, all tests 730.7 s, guard scan 2.2 s), started 03:56:23Z and done
04:09:24Z; no "Notes for review" lines.
Evidence: `work/m2-tooling-acceptance/evidence/t1/full-gate-before.txt`.

`dotnet run --project src/Economicon.Cli -c Release -- bench engine --json` ran three times on an idle PC
(processor load 0 % before the first run, 6 % after the third; nothing of the owner's was playing).
**All three exited 1: 43 of 45 scenarios pass, the same two miss every time.** Every scenario the
*Performance* table names is in the report - `core-load`, `serialize-load`, `field-image`,
`core-load-run-report`, `core-load-served`, `sweep-load` and `sweep-load-solo`, `command-load`,
`core-load-in-session`, `peers-load`, `autosave-load`, `save-load`, `core-load-replay`, `snapshot-diff`,
`core-load-invariants` and `core-load-invariants-off`, `live-query` and `snapshot-query`, `watch-load` and
`watch-load-no-watch`, `hash-load`, `decimal-math-double` and `decimal-math-float` - and so are the
comparison scenarios each budget is measured against.
Evidence: `bench-engine.json`, `bench-engine-run2.json`, `bench-engine-run3.json`, `bench-engine.exit.txt`,
`bench-engine-start.txt`, `machine-load-before.txt`, all under `work/m2-tooling-acceptance/evidence/t1/`.

What the reports carry for the autosave budget (E6): `engine:autosave-load` passes at a median of 1.85 ms
and a p99 of 2.32 ms with a maximum of 4.82 ms, 0 hitches, **0 bytes allocated** on the sim thread and tick
workers, 13 saves written, 36,524,945 bytes of save progress reported, and **no collection of any
generation and 0 ns of collection pause**. `engine:save-load` loaded all 9 saves back to the recorded state
hash `0xF0CA63AB8486FB84`, with its stages reported (read 19.3 ms, decompress 836.0 ms, remap 4.4 ms,
restore 41.8 ms, check 9.9 ms).

#### The two scenarios over budget

| Scenario | Median (3 runs) | Baseline median | Budget it breaks |
|----------|-----------------|-----------------|------------------|
| `engine:publish-load` | 1,035,600 / 1,038,200 / 1,076,100 ns | 626,700 ns (+65 %) | may add 500,000 ns over `engine:publish-load-no-view`; adds 781,000 ns |
| `engine:core-load-invariants` | 2,505,700 / 2,416,500 / 2,509,100 ns | 2,090,300 ns (+20 %) | ten invariants may add 10 % of `engine:core-load-debug-run`'s median (200,340 ns); add 502,300 ns |

Neither is the PC: the scenarios each is measured against are on or under their own baselines in all three
runs (`publish-load-no-view` 254,600-284,500 ns against 255,900 ns; `core-load-debug-run` 2,003,400-2,021,700 ns
against 1,982,600 ns; `core-load` 1,923,300-1,946,000 ns against 2,056,900 ns), both scenarios allocate 0
bytes and report 0 hitches, and the misses repeat within 6 % of each other. The second one is a budget this
goal's *Performance* table names ("Ten invariants checked every tick: adds <= 10% to median tick"); the
first is inherited from presentation, where follow-up 24 already recorded publishing as at its limit.

Recorded, not loosened and not re-recorded (goal.md, *Owner decides*): **T11 is appended** to find what
slowed each path and fix it, because the epic's first *Done when* item needs `econ bench` to exit 0. If the
fix turns out not to be the small integration fix the goal's *Scope* allows, T11 parks it as a question with
the measurements above.

#### First baselines: none were missing

The planning survey expected `engine:id-keys` to be the one registered scenario with no baseline entry. It
is not a benchmark scenario at all: `src/Economicon.Cli/EngineTrail.cs:51` registers it as a **hash-trail
section** (`IdKeys.WriteTo`), and nothing in `EngineSuite.Scenarios()` carries that name. Measured instead:
all 45 scenarios of `bench engine` report a stored baseline for this machine, every `baseline` field in the
report is filled and no `recorded` field is, so **`benchmarks/baselines.jsonl` is unchanged and gains zero
lines** - there is no gap for T1's fourth criterion to fill. The file keeps its 54 entries: 53 recorded with
the 16 processors the agent job allows, and one `engine:diag-load` entry recorded at 32, from outside the
job. That stray entry is left exactly where it is; removing or re-recording a stored baseline is the
owner's (goal.md, *Owner decides*).

#### The nightly job judges the whole engine suite

`NightlyWorkflow_JudgesTheWholeEngineSuite` in `tests/Economicon.Quality.Tests/CiWorkflowTests.cs` reads
`.github/workflows/nightly.yml`, insists on exactly one `bench` invocation, that the word after `bench` is
`EngineSuite.Name`, and that the only options beside the suite are `--against` and `--json`. **No workflow
change was needed**: the shipped job already measures the suite whole, so `nightly.yml` is untouched.

Red before green, by narrowing the shipped job to one scenario
(`bench engine --scenarios engine:core-load --against ...`): the test failed with
`Extra (1): < "--scenarios" >` (`evidence/t1/nightly-guard-red.txt`), and passes with the job as shipped
(`evidence/t1/nightly-guard-green.txt`, 4 of 4 in `CiWorkflowTests`). The bugs it catches: a suite renamed
or swapped (`engine-render` measures two scenarios, not 45), a filter added later, a second bench step added
beside it, and `--baselines` or `--record` appearing in the one job that must read and write no baseline.
It is deliberately not a second copy of `EngineSuiteRegistrationTests`, which already pins all 47 scenario
names in order and so already fails if a scenario is moved out of the `engine:` pack.

### Decisions and notes

- Chose Markdown tables in progress.md with an `unrun` marker over a `matrix.json` twin: see the decision
  record above.
- Chose to re-run the whole suite three times rather than re-measure the two misses alone: `bench` has no
  scenario filter (`src/Economicon.Cli/BenchOptions.cs` takes only `--json`, `--record`, `--baselines`,
  `--pictures`, `--against`), and a suite run costs about 95 s, so three runs were cheaper than adding one.
- No "Notes for review" lines were added: the only file this task changed is a test, `nightly.yml` and
  `benchmarks/baselines.jsonl` are byte-identical to the tested commit, and the fast gate reports none.

### Follow-ups

- 25. The `engine:diag-load` baseline recorded at 32 logical processors (`benchmarks/baselines.jsonl`, last
  line) is the only entry not taken inside the agent job. It compares against a run at 16 and so is a
  looser number than its neighbours. Only the owner can remove or re-record it.
- 26. `econ bench` has no way to measure one scenario, so confirming a single budget costs the whole suite.
  A `--scenario <name>` option would have made this task's remeasurement 2 s instead of 285 s. Out of scope
  here, and the nightly guard above would have to learn that a filter is allowed on the command line but
  never in the workflow.
- 27. `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` breached the 3 s fast-test cap once
  at the end of this task (4.4 s, red gate), then ran in 151 ms on its own and the fast gate was green in
  30.6 s immediately after. It scans every file under `tests/`, so it is disk-bound and breaches the cap
  when the gate's test projects contend for the agent job's cores on a cold file cache. Nothing was changed
  for it here; if it recurs it wants a cheaper scan, not a looser cap.

## 2026-12-17 - T2: the bytes, images, reports and commands proofs rerun at full size

Filled the 36 rows of the four children's proof families in the matrix above (BF1-BF10, FI1-FI8, RR1-RR9,
CE1-CE9): every row now carries its proof, its inputs, what it had to show, what it showed on this machine
at this commit, and where the evidence sits. The `unrun` count went 154 -> 118; the 118 left are the eleven
epic rows and the five later children's families, which belong to T3-T8 and T10.

**Every one of the 36 rows but one is proved by a test that already shipped with its child.** The exception
is FI8: no child test ran a mod's own scenario all the way from `econ run --snapshot` through the report to
a picture of the mod's grid store, which is the one path the four children share. T2 added it
(`tests/Economicon.Cli.Tests/RunSnapshotImageTests.cs`, commit `9f4a36b1`): a two-module TestMod scenario
whose scripted orders carry byte payloads the mod accepts and refuses, run to a snapshot, then drawn with
`econ inspect --image`. Two tests, both shown to discriminate (with `WarmthAfter(0)` substituted for the
expected grid, both go red; restored, both green).

Full-size reruns, all at the pinned commit on the owner's PC in Release, with no `ECONOMICON_CI_ENTITIES`
set, so every scenario ran at its shipped size:

- fast gate green in 31.9 s before the new test and 43.9 s after (build 13.8 s, fast tests 25.0 s, guard 5.0 s).
- Release runs of every test project at both tiers: Core 4,515, Analyzers 341, Benchmarks 35, Sim 1,113,
  Cli 1,702, Persistence 322, all exit 0, 0 failed and 0 skipped. Transcripts under `evidence/t2/tests-*.txt`.
- The 100,000-case byte-format fuzz on its own: 39 of 39 in 6.7 s (`evidence/t2/bf5-fuzz.txt`).
- The three `bench engine` passes recorded under T1 supply every measured number (`evidence/t1/bench-engine*.json`);
  all seven scenarios these four children own pass in all three passes.

Each row's "Actual" count was derived from those transcripts rather than from 36 extra filtered runs:
`evidence/t2/rows/filters.txt` maps a row to its test classes and `rows/count.py` counts Passed/Failed/Skipped
per row out of the transcripts, expanding `TestName` renames. It reports 0 failed and 0 skipped on every row.
Thirty-six more `dotnet test --filter` runs would have cost about 20 minutes and risked `obj/bin` clashes
with concurrent sessions for no extra information.

Acceptance 4 (the child's historical number beside this run's) is in the Actual cell of every measured row:
BF9 14.5-16 us then, 13.5-13.7 us now; FI5 54.3/89.2/89.9 ms then, 52.5-57.4 ms at the median now, the same
2,347,158 PNG bytes; FI7 280 bytes a picture then and now; RR3 +11,200 ns and 4,134 bytes buffered then,
+11,300 ns and the same 4,134 bytes now; RR7 ratio 0.994 then, 0.994-1.001 now; CE9 +213,700 to +366,500 ns
then, +178,600 to +191,600 ns now. No child's measurement regressed.

Acceptance 3 (refusals and deliberate failures) is covered by BF4, BF7, FI1, FI2, RR1, RR2, RR5, CE2, CE3,
CE4, CE7 and CE8: a failing assertion exits 1, a malformed scenario or command line exits 2, a module that
throws exits 3, and every reader refusal is named.

Two rows are proved on CI only and say so: BF6 (the same goldens on ubuntu, windows and macos) and RR8 (the
managed and ahead-of-time trails, and the three operating systems' trails against each other). Both are green
at `e2c09359`, this branch's merge base (GitHub run 49970465748, all eight jobs). This branch's own run
49975340473 has `native-aot` and all three `multi-peer` jobs green; its `check (ubuntu)` and `check (macos)`
were cancelled by the hosted queue, not failed, so the cross-platform pass is recorded from the merge base
and will be re-recorded on this branch under T9.

Looked at the work, not only the tests: ran the new scenario through `econ run --snapshot` and `econ inspect
--image` inside the test and read back the written PNG's width, height and every pixel.

### Decisions and notes (T2)

- Chose to keep `RunSnapshotImageTests` in the fast tier over marking it `Slow` as the task's own acceptance
  wording suggested: `.claude/rules/tests.md` puts a test in `Slow` when it takes over a second, and these
  two take 225 ms and 87 ms. The tier is a time bracket, not a label for integration tests, and a fast test
  runs on every gate instead of only at finish.
- Chose to derive the per-row counts from the committed full-suite transcripts over re-running each row's
  filter: same evidence, 36 fewer builds, and no `obj/bin` contention. The mapping and the counter are
  committed so the derivation can be rerun.
- `evidence/t2/tests-Quality.txt` records one failure, and it is not a defect:
  `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbol...` runs a
  nested `check.ps1`, whose fast-tier cap was breached by two tests (3.5 s and 7.5 s) while sibling Quality
  tests held the agent job's 16 cores. The gate test is about the public API gate, not about timing; the
  same test passes when it is not competing for cores. Follow-up 29.
- No "Notes for review" lines were added by this task: it changed one new test file and the goal's own
  progress, plan and status files.

### Follow-ups (T2)

- 28. `work/m2-field-images/progress.md:908` describes `FieldImageLoadTests` as slow-tier, but the class
  carries no `[Category("Slow")]` and runs on every fast gate. It is cheap (48 x 32), so the note is wrong
  rather than the test; worth correcting when that goal's notes are next touched.
- 29. `PublicApiGateTests` builds and gates the live worktree, so an uncommitted, uncompiling file in the
  tree fails it (it did here until the new test's usings were fixed), and its nested fast-tier cap is
  sensitive to how many cores the outer test run is already using. Both make it the flakiest test in the
  repo under load. A fix would run the nested gate with a tests filter of its own, or against a clean
  export rather than the live tree.

## 2026-12-17 - T3: the sessions, peers, snapshot and save proofs rerun at full size

The four children `m2-play-sessions`, `m2-multi-peer-checks`, `m2-snapshots` and `m2-saves` now have 37 filled
matrix rows (PS1-PS10, MP1-MP8, SN1-SN11, SV1-SV8) and none says `unrun`. The epic's `unrun` count fell from
118 to 86. Five rows beyond T1's skeleton were added where a *Done when* subclause had no row: PS10 and SN11
and SV8 (a mod reaching sessions, snapshots and saves through the test mod), SN10 (`autosave-load` as a
shipped scenario file) and MP8 (the peers-and-save path no child test covered).

**The build the rows are measured on.** `dotnet build -c Release` then `dotnet test -c Release` per project,
transcripts in `evidence/t3/tests-{Net,Session,Persistence,Content,Sim,Cli,Core}.txt` with the exit codes in
`tests-exit.txt` and `tests-exit-rerun.txt`. Every project exited 0: Net 37/37 (1.29 s), Session 173/173
(2.93 s), Persistence 322/322 (17.2 s), Content 1201/1201 (46.2 s), Sim 1113/1113 (10.49 s), Cli 1704/1704
(3.22 min) and Core 4515/4515 (24.86 s). No failure, no skip, nothing inconclusive anywhere. Slow tests are included, so the full-size cases
acceptance 2 lists all ran here: both 100,000-case message fuzz variants, the 1,000,000-command log, the
full-size session overhead and allocation runs, every eligible scenario as 2 and 4 peers, `peers-load` on one
8-worker pool, the boundary-copy and ID-table measurements, `autosave-load` with all ten snapshots restored,
the 100,000-case fuzz over both the save file and its uncompressed payload, and the full-size save round trip
with staged load timing.

Per-row counts were derived from those transcripts the same way T2 did it: `evidence/t3/rows/filters.txt` maps
each row to its test classes and `rows/count.py` counts Passed/Failed/Skipped out of the transcripts. It runs
clean over all 55 rows: 0 failed, 0 skipped, nothing `NOT RUN`. Rows that live inside `EngineSuiteTests` were
read line by line instead, because counting that whole class would have been meaningless: PS9 at
`tests-Cli.txt:1437` and `:1486`, SV7 at `:1446` and `:1502`, MP7 at `:1580-1582`, all Passed.

Acceptance 3 (refusals and injected failures) is covered row by row: PS1r (transport limits and isolation),
PS6 and PS6r (scripted-command refusals), MP2 and MP3 (injected table and component mismatches), MP4 and MP5
(module, tier and claim refusals), SN4 and SN6 (tick-boundary and reader refusals), SV3 and SV3v (migration
refusals before any mutation), SV4 (inconsistent-store rejection) and SV5 (bad and over-limit saves).

Acceptance 4 (the non-store state checklist) is a sub-table of nine items under the snapshot and save
families, each line naming the goal.md line it comes from and the test that proves it, so a combined run can
be judged against it later. Every item is `passed`.

Acceptance 5 (each child's historical measurement linked and rerun): the measured rows carry the child's
number and this build's side by side - session overhead +3,900 ns then and the T1 bench's -3,000/+900/-400 ns
of 50,000 allowed now; `peers-load` ratio 0.95 then, the bench's 8.63-9.46 ms and 400,000 live entities now;
the boundary copy 36,524,528 B over 8 stores at 1.485-1.510 ms and 0 B then and now; save load 95.3 ms then,
the bench's 99.2-104.7 ms now. One child figure does not reproduce and has its own note above: `m2-snapshots`
recorded a 29,251,025-byte save file (80.1 % of raw) where this build writes 7,711,288 bytes (21.1 %) for the
same world, which two independent measurements here agree on. Nothing regressed; the saves got smaller.

**The new integration test.** No shipped test crossed the peers with a save, so
`Session.Tests/PeeredSaveContinuationTests` was added (commit `226003d2`): four peers play to tick 1,000, every peer is
saved, the group plays on to 3,000, and a second group built from those four saves plays to 3,000 and must
agree at every checkpoint, run only the ticks after the save, and end on the same state hash per peer. Red
evidence: with the session restore removed it fails in 161 ms; with it, it passes in 193 ms in the fast tier
and 392 ms in Release.

Looked at the work, not only the tests, all in Release: `econ run scenarios/turn-order.json --peers 4 --json`
(pass, 4 peers, 6 checkpoints compared and agreed, no mismatches), `econ run scenarios/desync-table.json
--peers 2 --json` (pass, 600 ticks, 6 checkpoints agreed - the shipped desync scenario does not drift on its
own as peers, its injection comes from `RunPeersTests`, so no MP3 claim was made from this run), `econ run
scenarios/autosave-load.json --snapshot --json` (pass, 200 ticks, 13 systems, 4 of 4 assertions, 200 invariant
checks, 0 broken rules) and `econ inspect` over the snapshot it wrote (tick 200, 36,524,945 uncompressed bytes,
8 stores by pack-qualified name with bytes and hashes, 140 chunks, the ID sections listed, and the field query
`engine:autosave-grid/1/0` returning the 7 the scenario asserts). Outputs in `evidence/t3/cli/`.
`ECONOMICON_CI_ENTITIES` is unset here, so the scenarios ran at shipped full size.

### Decisions and notes (T3)

- Chose the fast tier over `[Category("Slow")]` for the new test, although acceptance 5 words it as a
  slow-tier test: `.claude/rules/tests.md` puts a test in `Slow` when it takes over a second, and this one
  takes 193 ms. Same reasoning as T2's `RunSnapshotImageTests`, and it now runs on every gate instead of only
  at finish. Costs the fast suite nothing measurable (21.6 s before and after).
- Chose to prove the peers-and-save path at the `PeerGroup` level in `Economicon.Session.Tests` over driving
  it through a shipped scenario file: `ScenarioPeers` keeps its worlds and peers private, and opening them up
  would be new production API for a test's benefit. The group-level test reaches the same code.
- Chose to derive per-row counts from the Release transcripts again rather than re-run 55 filters: same
  evidence, far fewer builds, no `obj/bin` contention with other sessions. The mapping and counter are
  committed next to the transcripts.
- The `evidence/t3/cli/runs/` folder the CLI wrote is not committed: `.gitignore` ignores `runs/`, and its
  `world.snapshot` is 7.7 MB. Its `report.json` was copied out to `evidence/t3/cli/autosave-load-report.json`
  and the rest deleted.
- No "Notes for review" lines were added by this task: it added one test file and wrote the goal's own files.

### Follow-ups (T3)

- 30. The 3.8-fold difference between `m2-snapshots`'s recorded save size and this build's deserves a line in
  that child's own record if anyone revisits it; nothing here depends on it.
- 31. `scenarios/desync-table.json` is named for a drift it does not itself produce when run as peers. A
  scenario that drifts on its own would make the peer mismatch path visible from the CLI.
