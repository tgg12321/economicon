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
| BF1 | Primitive round trips | - | - | - | unrun | - |
| BF2 | Generated round trips | - | - | - | unrun | - |
| BF3 | Canonical bytes | - | - | - | unrun | - |
| BF4 | Bounds and allocation checks | - | - | - | unrun | - |
| BF5 | 100,000-case slow fuzz runs | - | - | - | unrun | - |
| BF6 | Golden bytes across platforms | - | - | - | unrun | - |
| BF7 | Generator diagnostics and caching | - | - | - | unrun | - |
| BF8 | NativeAOT generated serialization | - | - | - | unrun | - |
| BF9 | serialize-load | - | - | - | unrun | - |
| BF10 | TestMod's generated struct | - | - | - | unrun | - |

#### `m2-field-images`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| FI1 | PNG structure and CRCs | - | - | - | unrun | - |
| FI2 | Decoded pixels and orientation | - | - | - | unrun | - |
| FI3 | Mapping edges and culture-independent descriptions | - | - | - | unrun | - |
| FI4 | Pixel fingerprints and goldens | - | - | - | unrun | - |
| FI5 | 2,048 x 2,048 rendering | - | - | - | unrun | - |
| FI6 | Grid registration and unchanged hashes | - | - | - | unrun | - |
| FI7 | Reused-buffer allocation | - | - | - | unrun | - |
| FI8 | TestMod images | - | - | - | unrun | - |

#### `m2-run-reports`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| RR1 | Catalog and scenario refusals | - | - | - | unrun | - |
| RR2 | Selectors and assertions | - | - | - | unrun | - |
| RR3 | Complete reports and logs | - | - | - | unrun | - |
| RR4 | Repeat-run equality | - | - | - | unrun | - |
| RR5 | Every exit path | - | - | - | unrun | - |
| RR6 | Bounded hitch capture including 10,000 captured hitches | - | - | - | unrun | - |
| RR7 | 32-world sweep-load for 100 ticks on one 8-worker pool with solo-trail equality | - | - | - | unrun | - |
| RR8 | Regular/native equality | - | - | - | unrun | - |
| RR9 | TestMod runs and sweeps | - | - | - | unrun | - |

#### `m2-commands-events`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| CE1 | Command ordering | - | - | - | unrun | - |
| CE2 | Queue limits | - | - | - | unrun | - |
| CE3 | Actions and access checks | - | - | - | unrun | - |
| CE4 | Deterministic rejection and reporting | - | - | - | unrun | - |
| CE5 | Same-tick and outbound events | - | - | - | unrun | - |
| CE6 | Tunables | - | - | - | unrun | - |
| CE7 | Generated payloads and fuzzing | - | - | - | unrun | - |
| CE8 | Entity targets and structural changes | - | - | - | unrun | - |
| CE9 | Full command-load: 1,000 commands per tick, 10 % rejected, 10,000 events published and read | - | - | - | unrun | - |

#### `m2-play-sessions`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| PS1 | Transport ordering, limits and isolation | - | - | - | unrun | - |
| PS2 | Next-tick and delayed turns | - | - | - | unrun | - |
| PS3 | Waiting for a turn | - | - | - | unrun | - |
| PS4 | 100,000-case message fuzzing | - | - | - | unrun | - |
| PS5 | Runs inside sessions | - | - | - | unrun | - |
| PS6 | Scripted-command refusals | - | - | - | unrun | - |
| PS7 | Identical logs and bounded buffering for 1,000,000 commands | - | - | - | unrun | - |
| PS8 | The four-slot order-sensitive scenario | - | - | - | unrun | - |
| PS9 | Full-size session overhead and allocation | - | - | - | unrun | - |

#### `m2-multi-peer-checks`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| MP1 | Every eligible shipped scenario as 2 and 4 peers at k = 2 | - | - | - | unrun | - |
| MP2 | Checkpoint and assertion equality | - | - | - | unrun | - |
| MP3 | Injected table and component mismatches | - | - | - | unrun | - |
| MP4 | Module and tier refusals | - | - | - | unrun | - |
| MP5 | Message fuzzing | - | - | - | unrun | - |
| MP6 | TestMod peers | - | - | - | unrun | - |
| MP7 | Full peers-load against four solo worlds on one 8-worker pool | - | - | - | unrun | - |

#### `m2-snapshots`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| SN1 | Boundary-copy measurements | - | - | - | unrun | - |
| SN2 | Content-reference and ID-table bytes | - | - | - | unrun | - |
| SN3 | Every store and non-store state item | - | - | - | unrun | - |
| SN4 | Tick-boundary refusals | - | - | - | unrun | - |
| SN5 | Cross-thread continuation | - | - | - | unrun | - |
| SN6 | Bounded chunks and fuzzing | - | - | - | unrun | - |
| SN7 | Compression and background progress | - | - | - | unrun | - |
| SN8 | Continued ticking during writing | - | - | - | unrun | - |
| SN9 | Full autosave-load with all ten snapshots restored and checked | - | - | - | unrun | - |

#### `m2-saves`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| SV1 | Save bytes and metadata | - | - | - | unrun | - |
| SV2 | ID remapping | - | - | - | unrun | - |
| SV3 | Migration chains and refusals before mutation | - | - | - | unrun | - |
| SV4 | Inconsistent-store rejection | - | - | - | unrun | - |
| SV5 | 100,000-case fuzz runs over both the file and the uncompressed payload | - | - | - | unrun | - |
| SV6 | Background progress | - | - | - | unrun | - |
| SV7 | Full-size save round trip and staged load timing | - | - | - | unrun | - |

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
