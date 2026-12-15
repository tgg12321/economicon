# Broken rules caught and packaged

## For the owner
**What changed for you:**
- Rules a world must keep, checked whenever you or Claude test
- A number too big to hold now stops the run instead of giving a wrong total
- Every failed run leaves a package that replays the failure in one command

**Before you merge:**

## Details

### What was built

Ten tasks, all passing. A module registers invariants through `ModuleBuilder` with the same public call engine
and mod code use, each with a `pack:name` `NamespacedId`; `World` lists them in check order (ordinal by ID) and
`WorldBuilder` takes an optional check interval N. With checks on, every invariant runs after the tick's last
system and before its metrics sample, on exactly the ticks that are multiples of N; a failed check throws one
`InvariantFailedException` listing every failure in check order with its ID, module, tick and message, byte-identical
under the culture-neutral, `en-US` and `tr-TR` cultures, and a passing check allocates 0 bytes. An
`OverflowException` from a system or an invariant - `Fixed64`, a `DMath` money helper, `checked` `long`, or a
chunk the job scheduler ran on a worker thread - is reported through that same exception with the engine's
overflow ID and the original as inner exception, on any tick, check tick or not. Checks and overflow reporting
share M1's one access-check switch, invariants declare the stores they read and may write none, and a world
runs the same hash trail with checks on and off. `econ run` exits 1 on a failed invariant with the failures,
the world's invariants and the check count in `report.json` and the log flushed; `econ sweep` counts it as a
failed check. Any run that fails in a tick writes a failure bundle - the replay, a snapshot re-simulated once
from the run's start, the last log lines with their total, and the hash trail - and `econ replay <bundle>
--json` reproduces the failure and exits as the run did. Truncated, oversized, fuzzed and head-inconsistent
bundles are refused with exit 2. `testmods/TestMod` does all of it through the public API alone; `git grep -i
testmod -- src` finds nothing.

### How to see it working

```
dotnet run --project src/Economicon.Cli -- run <scenario.json>        # exit 1 on a broken rule, bundle written
dotnet run --project src/Economicon.Cli -- replay <run>/failure.ebun --json
dotnet run --project src/Economicon.Cli -- help --json                # the bundle form and its exit codes
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
pwsh -NoProfile -File scripts/check.ps1 -Full
```

### Adversary verdict

**After round 2 (orchestrator, 2026-12-15):** round 2's finding is fixed under the owner's decide-and-log order. A playback past the recording's ticks now throws `ByteFormatException` from `ReplayedRun.PlayUpTo`; `TheFailureMet` no longer swallows it and the bundled-run path refuses with exit 2. Test `Replay_OfABundleWhoseFailingTickAndTicksRunWereForged_IsRefusedNamingTheRecordingBound` failed before the fix and passes after (Codex run 20261215-012707-inv-bundle-fix; reviewed by the orchestrator).

**Round 1 (2026-12-15): FIX FIRST**, one blocking finding - a bundle's head failure tick was trusted, so a
bundle with that one field rewritten simulated up to the forged tick (56 s at 2,000,000, never returning at
20,000,000) and printed a false `differed`. Became T10, which is done: the reader now cross-checks the head's
numbers before a chunk is read and refuses with exit 2, and playback is bounded by the ticks the recording
holds.

**Round 2 (2026-12-15): FIX FIRST**, confirming round 1's fix against round 1's own attack (the forged tick is
refused in 148 ms with exit 2, naming the field; reverting the fix turns 8 tests red; the first-tick
regression the branch found afterwards really holds) and finding the fix incomplete one step out: a head whose
`failure tick` **and** `ticks run` are rewritten *together* satisfies every rule the reader checks, so it is
read. The playback bound then stops it in 10 ms - the denial of service is genuinely gone - but its
`ArgumentOutOfRangeException` is caught by `TheFailureMet`'s `catch (Exception failure)`
(`ReplayCommand.Bundle.cs:74-80`) and reported as the replayed run's own engine error: `"kind":"error"` with
the engine's internal message (`... (Parameter 'last')`) in the user-facing `message` field, a `differed`
line, and exit 1 instead of 2. The goal's *Untrusted input* line asks for refusal with the documented exit
code, so this class is a real gap; the head fuzzer generates it and passes it because the fuzz test reads a
bundle and never plays one.

By the finish-goal rule (two rounds at most, no tasks after a second round) this is **not** fixed on the
branch and the goal's status is **needs owner**. Either fix is small: cross-check the head against the carried
replay in `ReplayCommand.TheBundledRun`, where both are in hand, and throw `ByteFormatException` (that path
already exits 2); or narrow `TheFailureMet`'s blanket catch so a bound from `ReplayedRun` reaches the
damaged-bundle path. The second is smaller and also covers bounds added to `ReplayedRun` later.

**Disagreements recorded, not changed.** Round 1 read the `engine:schedule-load` record as overstating the
overflow handler's cost at "exactly 1.000"; its own pass measured 1.051 (range 1.025-1.074). Both are faithful
records of their own runs, both far inside the suite's tolerance and the scenario's 1 ms budget, and the range
is recorded beside the first number. Round 1 also noted that a failed claim's bundle can hold log lines from
after the failure (goal.md asks for "the last log lines", which is what it keeps) and that a claim's replay is
a state match rather than a re-judgement (A9's recorded choice: a bundle carries no scenario to judge a claim
by).

### Assumptions (reverse any of them)

- **A1** - the waiting tasks say what must be true, not which code they will call, so a merge from `main` cannot
  invalidate their acceptance.
- **A2** - an invariant that crashes gets its own engine error, kept apart from a broken rule.
- **A3** - a world checks its rules wherever it checks what its systems touch: one debug-run switch, the
  interval a number a scenario can pass, the two meeting in one expression.
- **A4** - a rule that reaches for a store it did not declare is an engine error, not a broken rule.
- **A5** - the ten rules' speed limit stays at a tenth of a tick where the epic set it, judged on a quiet pass
  as goal.md's *Performance* section says.
- **A6** - a run that checks rules names its two settings, and a scenario file may say nothing about either and
  get the defaults.
- **A7** - the run's lists of rules are a page with a total; the report file holds them all, with no new paging
  option on `econ run`.
- **A8** - a bundle names its failure in four plain strings and a tick, not a closed kind, so a new kind of
  failure needs no format change.
- **A9** - playing a run back checks its rules unless the bundler turns them off.
- **A10** - a bundle carries the run's check interval, and playback checks on those ticks alone.
- **A11** - what a bundle's head may say about its run, since T10's planned rule was measurably wrong: the
  writer produces `failure tick == ticks run` for a non-claim kind, so that is the rule the reader holds to.

No question is still parked.

### Decisions

- **How a module registers an invariant, and what an invariant is** (T1): a declared invariant the engine
  calls, not an assertion inside a system - an assertion has no ID, module, interval, and no mod can add one.
- **Where in the tick a check runs, and which ticks for interval N** (T1): goal.md's defaults - after the last
  system and before the metrics sample, on ticks that are multiples of N.
- **The failure exception, its fields and the overflow ID** (T1): `InvariantFailedException` with `Tick` and
  `Failures` in check order, its message naming the tick and every failure.
- **The overflow handler's placement** (T4): one handler per system with the filter `when (CheckInterval > 0)`,
  which keeps a world with checks off paying nothing - the filter is evaluated only once an exception exists.
- **How the default interval meets M1's one switch** (T5): the debug-run `bool` the host sets and the interval
  a scenario passes meet in one expression; no second switch.
- **How a chunk's overflow is traced to its system** (T5): nothing in the engine changed; the report names the
  system that scheduled the job and the lowest-numbered failing chunk, so the report is the same at any thread
  count.
- **How the ten rules read the field store's rows** (T6): one unsigned comparison for "at or over zero and
  under two" - the difference between missing the budget by a quarter and meeting it with a quarter to spare.
- **Where a bundle replay starts** (T9): from the run's start, so `matched` true means the recorded run
  reproduces; the snapshot stays a world to look at.
- **Where to bound a forged failing tick** (T10): cross-check the head at read (costs nothing, both numbers are
  already parsed) *and* bound playback by the recording, so no caller can play past the run it replays.

### Notes for review (the four the check prints, each with its reason)

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - declares the goal's public surface: the registration call, the
  invariant's shape, `World`'s list and check count, `WorldBuilder.CheckInterval`, the failure exception.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` - declares the bundle's public surface.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt` - `WhileTheCultureIs` and `Rendezvous` moved here from test
  projects, as test support beside `Allocation` and `Golden`.
- `tests : test removed or renamed: Scenarios_ThatRunAWorld_BuildItNotToCheckStoreAccess` - gone because
  `ScenarioRun` now builds a world that *does* check store access, which is what A3 decided.

One baseline was added for the new *Performance* scenario in `benchmarks/baselines.jsonl`; no existing baseline
was re-recorded.

### Follow-ups (none earns a task)

- `econ run`'s printed summary and `--json` never name the bundle; only `report.json` does.
- `BundleTheFirstFailure` has no boundary of its own and `Program.Dispatch` no top-level catch, so a throw at
  bundle time would leave a stack trace instead of exit 3. Unreachable today (IDs cap at 128 characters).
- `TheLastOfTheLog` allocates `new string[bundleLogLines]` eagerly with no cap on the scenario setting.
- `FailureBundle.ReadFrom` reads the whole bundle into memory, and `TheBundledRun` copies the replay bytes
  again to hand them a stream; a read-only-memory stream over the bundle's buffer would remove the copy.
- `ReplayCommand.Bundle.cs:83-88` derives its ticks from the head - safe now that the head is checked at read,
  but a comment pointing at the reader's rules would help the next reader.
- The replay verb's `milliseconds` comes from the host clock, so on a busy PC it includes what else was running.
- `TicksTheRecordingHolds` grants up to one checkpoint interval of slack (101 ticks by default); the checkpoint
  interval is itself untrusted and allowed up to 16,777,216, so a bundle whose chunk bytes are also edited
  could widen the bound. Nothing in the repo reaches it.
- `TheFailureMet`'s blanket `catch (Exception)` turns any engine-side argument error during playback into a
  reported engine error of the run (round 2's finding is one instance).
- Three or more invariants sharing one ID name only the first two; an invariant ID may equal a system ID; a
  default `InvariantFailure` has a null `Message`; a failed check loses collected failures if a later invariant
  in the same check throws or overflows; `checked` `long` carries the runtime's own message rather than one
  naming the operation.
- A scenario file cannot ask `engine:core-load` for its ten rules, and `ModuleBuilder` has no way for one
  module to read another module's store.
- A per-invariant interval would mean rewriting `Invariants.Check` and `World.CheckTheRulesAt`; a new failure
  kind is cheap (the head's kind is a string, deliberately).
- The fast gate went red several times on this branch purely on the 3 s per-test limit while the full gate had
  the machine; each was green on a quiet re-run.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN** in 729.0 s (build 37.6 s, tests (all) 682.1 s,
guard scan 9.3 s), with the four notes above and no new ones.

CI run 49482608138 on the branch head (`8b5fac71`): **green** on all five jobs - windows, ubuntu, macOS, the
NativeAOT build and the hash-trail comparison.
