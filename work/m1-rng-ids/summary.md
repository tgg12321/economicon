# Repeatable random numbers and names

## For the owner
**What changed for you:**
- Random numbers that come out the same on every PC and in every run
- One naming rule for every part the engine and mods add
- A million random numbers in half the time of one frame

**Before you merge:**
- Eleven choices were made for you, listed below; you can reverse any of them
- The speed check tool reports both new engine numbers; the mod's own needs a one-off run

## Details

### What was built

Five public types in `Economicon.Core`, all tier L and integer-only:

- **`NamespacedId`** - a `pack:name` ID. Lowercase ASCII letters, digits, `_`, `-` and `.` on each side of one
  colon, at most 128 characters; anything else throws an `ArgumentException` quoting the text and naming the
  reason (a test per reason). Ordinal equality and order, proved identical under the invariant, `en-US` and
  `tr-TR` cultures. A 64-bit `Key` computed by FNV-1a plus the Moremur finalizer, never `string.GetHashCode`,
  pinned against constants. `ToString()` round-trips through `Parse`. `BenchmarkScenario` and `MetricSampler`
  now validate through this rule and the internal `PackName` helper is gone.
- **`WorldSeed`** and **`RandomSource`** - a counter-based stream derived from (world seed, system ID key,
  entity ID or chunk index, tick) and the draw index, using Widynski's `squares64` (five rounds,
  arXiv:2004.06278) over a linear fold into one counter space, with separate salts for entity and chunk lanes.
  The n-th draw is a pure function of the key and n: 10,000 keys drawn forwards, backwards and from 8 threads
  give identical values. Three draw kinds: `NextBits` (64 bits), `NextLong(min, max)` (Lemire's
  multiply-and-reject, `ArgumentOutOfRangeException` when `min >= max`) and `NextFraction` (a `Fixed64` on one
  of the 2^32 steps of 2^-32 in `[0, 1)`, built on `Fixed64.FromRaw`). Creating a stream and every draw
  allocate 0 bytes.
- **`EntityId`** and **`EntityIdAllocator`** - a 32-bit slot index with a 32-bit reuse counter, one allocator
  per world, no static state, most-recently-freed reused first. Liveness is the counter's parity, so no
  live-flag array exists. `ToString()` prints `slot#reuse`, culture-invariant, parsing back equal. Total order
  by slot then reuse. Both ceilings (live IDs, 2^31 reuses of one slot) throw an `InvalidOperationException`
  naming the limit and its value. Allocate and remove are 0 bytes after warm-up.

Behind them: a 1,000,000-key cross-machine fingerprint with a row per draw kind, a row for a fixed list of ID
keys and a row for the allocator's hand-outs, all pinned against constants and green on Windows x64, Linux x64
and macOS ARM64; five chi-squared tests over a million draws each; a 1,000,000-cycle allocator soak; a source
scan that fails if `float`, `double`, `decimal`, `System.Math` or `System.Random` appears in any of the five
sources, finding a new file by its declaration rather than by a list.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
```

The suite is **`engine`**: it reports `engine:rng-draws` and `engine:entity-ids` with their numbers and
baselines. `econ bench testmod` exits 2 - `econ` knows only the engine's scenarios until the mod loader lands
in M6 - so TestMod's `testmod:sampling` was measured and baselined through a throwaway host (the numbers and
the command are in progress.md, T16 and T17), the same way `m1-fixed-math` did it.

The *Done when* grep, as goal.md asks:

```
$ git grep -nE '\b(float|double|decimal|System\.Math|System\.Random)\b' -- \
    src/Economicon.Core/RandomSource.cs src/Economicon.Core/WorldSeed.cs \
    src/Economicon.Core/NamespacedId.cs src/Economicon.Core/EntityId.cs \
    src/Economicon.Core/EntityIdAllocator.cs
src/Economicon.Core/EntityIdAllocator.cs:29:    // arrays double from here up to that bound.
```

One hit in five files, the English word "double" in a comment about arrays doubling in size. The grep cannot be
both clean and useful over these files (section numbers, the arXiv id and the SPDX header all match a wider
pattern), which is why the real check is the scan that reads the code with comments and literals blanked.

### Benchmarks (owner's PC, Release, 16 cores pinned)

| Scenario | Median | 99th | Slowest tick | Budget (median) | Was provisional | Bytes |
|---|---|---|---|---|---|---|
| `engine:rng-draws` - 1,000,000 entity streams, one draw each | 2.347 ms | 2.410 ms | 2.436 ms | 4.6 ms | 6.9 ms | 0 |
| `engine:entity-ids` - 1,000 allocate + 1,000 remove at 100,000 live | 7.3 us | 10.4 us | 80.1 us | 14 us | 100 us | 0 |
| `testmod:sampling` - the mod drawing from its own streams | 17.5 us | 19.1 us | 26.2 us | 34 us | - | 0 |

Both provisional budgets were **tightened, never loosened**. A draw costs about **2.1 ns** including deriving a
fresh stream for it (2.347 ms for a million, against the same loop's 0.25 ms of own overhead), so the million
draws are 51 % of the 4.6 ms budget and about a third of a 144 fps frame. All three baselines are first
records: `benchmarks/baselines.jsonl` gained exactly three lines, none deleted or modified.

### The adversarial review

**Round 1: FIX FIRST.** 15 mutations of the goal's production code against the full Release suite; 13 were
caught. The two survivors were both in `EntityIdAllocator.IsAlive` (its parity half and its slot bound) - the
shipped code was right, the tests that hold it there were missing. That became T19: three tests, no production
change. Round 1 also re-derived every pinned constant from an independent Python reimplementation of
`squares64`, proved stream separation by reducing the fold's lattice, and ran the scenarios at 1x, 4x and 16x
at 0 bytes throughout.

**Round 2: SHIP.** Re-ran both mutations itself; each now turns the suite red, the parity one through both of
the tests T19 claims (including a `LiveCount` of -1, the corruption showing itself). Its own extra mutation
(inverting the parity test) fails 10 of 15, so the class is not tuned to the two reported mutations. No finding
survives. **No disagreements with either round are on the record.**

### The choices made for the owner (reversible; questions.md holds each in full)

| | Question | What was chosen |
|---|---|---|
| A1 | Proof that needs the owner's PC or the build server | Recorded output in progress.md, not a test |
| A2 | What happens to research prototypes | Their notes and numbers are kept; the throwaway code is not |
| A3 | How the same-bits check grows | One fingerprint row per piece, so a new piece adds a row |
| A4 | One metric test's uppercase name, now illegal | Becomes a legal name that still proves ordinal ordering |
| A5 | Streams before entity IDs | A stream is keyed by an entity's plain number, so it can be |
| A6 | How the culture tests run | Three culture names, with a source scan as the part with teeth |
| A7 | A metric test whose escaping can no longer trigger | Kept under its old name, now proving it cannot be needed |
| A8 | What the spread tests refuse | A result too even for chance as well as one too lumpy |
| A9 | Where the live-ID ceiling comes from | A world states how many entities it may hold; no default |
| A10 | Keying a stream by an entity | Both an ID and a plain number work, and both stay |
| A11 | What the draw speed check reports | The one sum that proves every draw really ran |

### Decision records in progress.md

- **T1** which counter-based function, keyed how: `squares64` (5 rounds) over a linear fold, against Philox-4x64-10 (9.15 ms, misses the frame) and a mixed counter; with each candidate's published test results and a joint-neighbour screen that separated them 10,699,634.9 to 330.6.
- **T2** the ID's character rule and 128-character limit: strict on purpose, because loosening later breaks no existing name.
- **T3** the 64-bit key: FNV-1a over the bytes plus the Moremur finalizer, with what a collision would mean.
- **T4** what happens to the two tests the stricter rule rejects: both got stricter, neither was loosened.
- **T6** the range method: Lemire's multiply-and-reject, against power-of-two masking, +2.4 ns a draw.
- **T7** which bits become the fraction: the generator's top 32 bits through `Fixed64.FromRaw`.
- **T9** what "passes" means for the spread tests: which statistic, and both tails.
- **T10** the entity ID layout and reuse order: slot plus reuse counter, most-recently-freed first, against a never-reused counter; with the 7.2x gap between a slot index and a hash lookup that `m1-entities` will inherit.
- **T11** how an entity ID reads as text and keys a stream.
- **T12** how the soak proves no removed ID ever reads as alive again.
- **T13** what the allocator's fingerprint row folds, and how the floating-point ban is read out of the sources.
- **T14 / T15** what a tick of each scenario does.
- **T16** what the mod's own piece does, and which part of its report is read.

### Owner-controlled files changed under the goal's grant

- `src/Economicon.Core/PublicAPI.Unshipped.txt` (granted): 53 declarations added for the five types and their
  members. Nothing removed or switched off.
- `benchmarks/baselines.jsonl`: three lines added, each a first record where no baseline existed. No existing
  entry changed - which goal.md's *Owner decides* reserves, and which did not happen.

Nothing under `quality/`, `.github/`, `scripts/`, `.claude/` or `docs/agents/` changed, and no package was
added. Both adversary rounds audited this independently.

### Parked questions

None. No `Q` entry is open; every question this goal raised was an assumption it decided and recorded.

### Follow-ups

Full list in progress.md, section 6 of T18 (37 lines, grouped by the child that will meet each). The ones worth
the owner's eye:

- A `readonly RandomSource` field or an `in RandomSource` parameter silently copies the struct and repeats its
  draws forever. Deterministic but wrong, and nothing catches it; an analyzer would.
- A spent slot is never retired: once one slot's 2^31 reuses are gone, every later `Allocate` throws even with
  free slots left. Nothing in the repo reaches a slot's two-billionth allocation.
- A stream keyed by the default `NamespacedId` draws from system key 0, so two systems that forgot their ID
  would share one. The place to refuse it is where a system is handed its sources, not in the hot path.
- The allocator exposes no way to read back or restore its state, which `m1-table-stores-hashing` and M2's
  snapshots will need; and it does not report its highest slot, which a slot-indexed store will want.
- `engine:entity-ids`' maximum budget is 41x its median because a 7 us tick sits near the timer's resolution,
  and the maximum is also what counts a hitch, so a hitch under 300 us reads as none.
- Two tests older than this goal are flaky on the Windows CI runner (a nested-gate test that fails when *any*
  fast test overruns 1 s on a loaded runner, and a file-lock race in `Economicon.Testing.Tests`). Both went red
  once each on this branch and green on every other run.
- Every baseline in the file is this one PC; another machine reports a missing baseline until one is recorded
  there.

### The checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` here: **GREEN in 70.5s** (build 1.9s, tests (all) 67.0s,
  guard scan 1.6s), and **GREEN in 78.5s** in the reviewer's own fresh worktree at the branch tip.
- `../tradegame-game`'s own full gate against this worktree: **GREEN in 8.2s**, exit 0, that repo's
  `git status --porcelain` empty before and after, its engine dll byte-identical to this worktree's and
  carrying all five new public types.
- CI: run [48226141002](https://github.com/tgg12321/economicon/actions/runs/48226141002) on `ec5d836` - the
  three OS jobs and the NativeAOT job all success. The tip is a docs-only commit on top of it.
- `econ bench engine`: 5 of 5 scenarios ok, exit 0, 0 bytes and 0 hitches each, no baseline touched.
- The goal added **223 test cases** (3,568 against 3,345) for **+2 s on the full gate and +1.3 s on the fast
  one**, of which +1.2 s is the guard scan reading this branch's 38-commit diff and lands on no one after the
  merge.
