# The game hands the picture its data

## For the owner
**What changed for you:**
- A screen gets the newest data each step and never waits for the game
- 100,000 moving things handed over in a third of a millisecond
- Mods hand their own data to their own screens the same way

**Before you merge:**

## Details

**Status: ready.** The second adversarial review found one real problem, and the shared checks on GitHub
found a second (a racy test this goal added, red on the Linux runner). Both were fixed on this branch after
the review, by the orchestrator's instruction (the owner's standing instruction is to fix technical problems
with the recommended option): `34d891e` and `e0a5bda`. See *The final review* and *The checks on GitHub*
below.

### What was built

Eight tasks, plus one the first review added:

- **T1** `PublicationHandover<T>`, a public type of `Economicon.Sim` that hands each finished publication from
  the sim thread to a reader on another thread, through buffers the reader's side owns and a count it passes
  in. A triple buffer swapped with one atomic exchange: neither side blocks, spins or retries, so both wait
  counts are structurally 0. A two-thread stress test over 100,000 hand-overs runs in the fast tier on
  Windows x64, Linux x64 and macOS ARM64, with a larger run in the slow tier.
- **T2** The conversion to floating point happens inside the copy, on the sim thread, through
  `IPublicationWriter<T>` - one call per column over a span of values - implemented by reader-side code in
  assemblies with no sim tier. `Economicon.Core` gained `explicit operator float(Fixed64)`. No tier L
  assembly names a float outside a conversion operator's own declaration, and a test compiles a tier L
  snippet to show ECON0100 still refuses arithmetic on a converted value.
- **T3** Publications are registered under a `NamespacedId` through `ModuleBuilder.AddPublication`, declaring
  the store columns they read. The world owns them, two worlds share none, nothing is static, and `Publish`
  copies only the subscribed ones.
- **T4** Subscribing and unsubscribing by ID from another thread while the world advances, taking effect at
  the next copy; opt-in previous values delivered row for row beside the current ones with the tick of each.
- **T5** The hash trail is identical with no subscriber, with every publication subscribed, and with a reader
  holding a buffer for 50 ticks; a publication cannot write a store; the sim thread allocates 0 bytes a tick.
- **T6** `testmods/TestMod` publishes its own store with previous values, and the new
  `testmods/TestMod.Presentation` (created here, reader only, no render reference, no sim tier, AOT-compatible)
  subscribes by ID and reads it on another thread. No engine file names either mod.
- **T7** Entity publications over `m1-entities`' archetype tables: a row per entity carrying its `EntityId`,
  ascending within each archetype and archetypes in their recorded order, with previous values across spawns,
  removals and skipped ticks.
- **T8** `engine:publish-load` and `engine:publish-load-no-view` in `EngineSuite` with committed baselines,
  the copy's median, 99th percentile, maximum, rows, bytes, publications and both wait counts in
  `econ bench engine --json`, and the same four numbers as world metric series on `MetricSampler`.
- **T9** (from the first review) every publication's copy starts from a clean slate, so a tick whose reader's
  writer threw does not poison every later tick of that publication.
- **After the final review** a tick's publications are handed over all or nothing (`e0a5bda`), and the racy
  subscription test drains the hand-over before subscribing again (`34d891e`).

**How to see it working**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` - `engine:publish-load` reports
  the copy's times, its rows and bytes, the publications copied and both wait counts
- `dotnet test tests/Economicon.Sim.Tests --filter FullyQualifiedName~Publication` - 77 tests
- `dotnet test tests/TestMod.Presentation.Tests` - the mod reading its own publication on another thread

### Measured on the owner's PC (Ryzen 9 9950X3D, Windows 11 x64, Release, a busy machine)

- `econ bench engine --json`: **26 scenarios, 26 passed, 0 failed**; no existing baseline re-recorded.
- `engine:publish-load` adds **360,500 ns** of median tick time over the unwatched pass, against the
  500,000 ns the budget allows, and allocates **0 bytes** a tick.
- The world's own metric series in that run: copy median **355,000 ns** (99th 369,400, max 396,500),
  **100,000 rows** and **3,200,000 bytes** a tick, **1** publication copied, **sim waits 0, reader waits 0**,
  1,301 reader takes.
- Both passes end on the same final state hash, `0xB927F6CD922FC1C5`, over the same 1,401 ticks.
- The copy of a 100,000-row table store with previous values: about 20 us for the previous half, the whole
  copy about a quarter of the budget in a quiet minute (T2, T4, T5 records).

### The final review

**Round 1 (recorded in progress.md): FIX FIRST.** One finding taken as a task (T9, done): a tick whose copy
threw left the publication's per-tick row counts behind, so every later tick failed with a misleading
capacity error. A second finding - CI red on `check (windows-latest)` - was judged a pre-existing hosted-runner
flake in `RepoCopyTests`, a file this goal does not touch, which `main`'s own run fails the same way.

**Round 2: FIX FIRST**, and this was the second round. T9's fix was confirmed right and fully tested (no
mutation of it survived), and the CI flake verdict was confirmed. But round 2 found the same bug class one
layer down, in the hand-over:

> **A tick that fails wedges the world when more than one publication is subscribed**
> (`src/Economicon.Sim/PublicationHandover{T}.cs:189-193`, `src/Economicon.Sim/PublishStep.cs:84-88`).
> `PublishStep.Run` copies and hands publications over one at a time, and `World.Advance` re-runs the *same
> tick number* after a failure. A publication already handed over on the failed tick has advanced its
> hand-over's tick watermark, so on the retried tick its own `Publish` throws `"Tick N is not after tick N"` -
> from the *good* publication, naming neither the real cause nor the real publication. Two probes were red at
> the head: one where a second publication's buffers are too small (the capacity refusal goal item 6 chose
> turns into the watermark error on the retry), and one where a second publication's writer throws.

It is reachable because goal item 3 supports several publications in a world and item 5 puts a mod's
publication, whose writer may throw, beside the engine's. Every test and `publish-load` pass because the
engine's own use today subscribes one publication per world. The suggested fix, recorded in progress.md: make
the tick's hand-over all-or-nothing - every publication's copy pass first, the hand-over pass after it - or
have a publication skip a repeat of a tick number it already handed over. Relaxing the watermark alone is not
enough, because the retried tick's previous values would then become its own.

**Fixed after the review** (`e0a5bda`, `fix: hand a tick's publications over all or nothing`), by the
orchestrator's instruction, with the recommended option. `PublishStep.Run` copies every subscribed
publication first and hands them over only once all copies succeeded; the columns-cover-the-same-rows check
moved into the copy pass, so the hand-over itself cannot refuse. A failed tick hands nothing over, and the
retry fails with the real cause or advances normally. Three new tests in `WorldPublicationTests`, each red
before the fix with the watermark error on the retry: a second publication whose buffers are too small, one
whose writer throws, and one whose columns cover different rows. All new members are internal; no public API
file, baseline or budget changed, and the zero-allocation test passes unchanged.

**No disagreements with either round.** Round 1's and round 2's other findings were accepted as non-blocking
and are in the follow-up list below.

### Assumptions made (questions.md; any can be reversed)

- **A1** Three facts no test can prove - `publish-load`'s numbers, the 100,000-row copy cost, and the sibling
  game repo's gate - are proven by recorded command output with the machine named, not by tests.
- **A2** The presentation architecture test already on `main` was extended to cover both mod projects, rather
  than a second test of this goal's own being added.
- **A3** `float` is this goal's readers' form (half the bytes, what a GPU takes); `Economicon.Core` carries a
  conversion to each, so a reader that needs more precision declares a row of doubles.
- **A4** The copy reaches the reader's conversion one call per column (102.2 us median at 100,000 rows)
  rather than one call per row (384.3 us).
- **A5** A publication hands over both states of each row in one buffer, with the tick of each, so a reader
  can never pair a current row of one tick with a previous row of another.
- **A6** `TestMod.Presentation` references `TestMod` for the publication's ID and the floor's size, which is
  the presentation -> simulation direction the rule allows, rather than repeating them.
- **A7** `publish-load` builds its own 100,000-entity world at `core-load`'s shape, which is the fallback
  goal.md names, rather than changing a world whose speed is already recorded.

### Decision records (progress.md)

- **T1** How a publication crosses threads: a triple buffer swapped with one `Interlocked.Exchange`, over a
  sequence lock (whose reader retries, which the goal counts as a wait) and a queue; the memory ordering it
  relies on is named, with measurements at `publish-load`'s size.
- **T2** How the conversion sits inside the copy: one call per column into a reader-side writer interface,
  `float`, round-to-nearest-even, with ECON0100's admitted boundary read from the analyzer's own source; and
  where `m4-game-host` will take the engine's writer from.
- **T3** Where the copy sits: an engine step after every other Publish-phase system, before the hash trail
  and the tick's metric close, so it reads the stores as the tick's last system left them and its numbers
  land in the tick's own sample. Subscriptions cross threads through one reference field, written with
  `Volatile.Write` and taken with one `Interlocked.Exchange`; neither side waits.
- **T3/T5** How a publication is kept from writing: its API makes it impossible (no store, no context, no
  world; `Reads` and no writes), with the declared-access check as a second line that names the publication,
  its module and the store.
- **T4** The interpolation format a blend reads: both states in the one handed-over buffer, about 20 us at
  `publish-load`'s size, which is also what Godot, Defold and Unity hold for the same job.
- **T5** The copy's own cost is read off the world's system time for `engine:publish`, not a stopwatch around
  `Advance`, which would carry the tick's other systems and its hash.
- **T7** When the entities outgrow the reader's buffers the copy fails, naming the publication, the entities
  it has and the rows the reader keeps, rather than growing buffers on the sim thread.
- **T8** `publish-load` publishes the scenario's own world; the 0.5 ms is enforced as the difference between
  a watched and an unwatched scenario, with the copy's own median, 99th and maximum reported beside it; and
  an outbound sim event channel (design section 4.7) would sit beside the published data without changing a
  publication's public API. No event channel is built.

### Notes for review in the full check, with their reasons

- `tests` - test renamed: `FixedMathSources_NameFloatingPointOnlyWhereFixed64ConvertsOutForDisplay` is now
  `..._NameFloatingPointOnlyWhereFixed64ConvertsOut`, and its allowlist holds both conversions out rather
  than one. T2 adds a second conversion of exactly the kind that test exists to allow; every other float in
  those sources still fails it.
- `.github/macos-gate.slnf` - changed (CI): the new `TestMod.Presentation` project added to the filter,
  because `GateSolutionTests` holds the filter to every project of the solution but the three needing a GPU.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` - `explicit operator float(Fixed64)` (T2) and
  `ScenarioPublications` with `BenchmarkScenario.Publications` (T8).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - the hand-over and published rows (T1), the writer seam and
  `Publication<T>` (T2), the declaration, `ModuleBuilder.AddPublication` and the `World` members (T3), the
  previous-values opt-in and `World.Unsubscribe` (T4), the entity row and components (T7), and the four
  metric series names with `PublishLoadModule` (T8).
- `testmods/TestMod.Presentation/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` - the new project's
  declared public API: nine lines, which is the whole reader.
- `benchmarks/baselines.jsonl` - two lines added for the two new scenarios, each the median of five
  `--record` runs; no existing line touched.

### Still parked for the owner

- **Q1** (T2) The fast gate fails any passing fast test over 1 second, and on this PC under the owner's own
  load a different set of unrelated tests crosses it every run. Should the limit scale with how loaded the
  machine is? `scripts/check.ps1` is a process file, so the constant is not an agent's to change. No task is
  blocked by it.

### Follow-ups (not tasks; recorded in progress.md)

- The wait counts are compile-time `0`, so no test would notice a spin added later.
- A table publication that outgrows the reader's buffers fails mid-tick without naming the publication, where
  the entity path names it; a table store's row count is known at build time, so `World.Subscribe` could
  refuse it up front.
- The four publication metric series are only reachable through `econ bench engine`; nothing `econ run` loads
  registers a publication. T6 left the same gap for the mod's floor picture.
- Subscribing one `Publication<T>` to two IDs, or to two worlds, is not refused and fails later from the
  hand-over; a view registry that refuses it is `m4-game-host`'s.
- A `PublishedRows<T>` span stays readable after `Release()`; a presentation-side wrapper is
  `m4-game-host`'s.
- The copy costs 3.9 ns a row at 100,000 but 7.2 ns a row at 800,000, so a world four times the size wants
  re-measuring.
- The entity publication's per-tick entity and archetype lists survive a failed tick consistently, but no
  test names that invariant.
- A publication cannot filter on a component it does not copy, and a published component holds one `Fixed64`
  or one count; a component of several fields would need a field number or a strided copy.
- `PublishedPlace` is 24 bytes where 16 would do; `publish-load` should declare its own reader row.
- The per-column copy makes one strided pass over the row array per column; a struct-of-arrays shape might
  win at larger rows, and nothing measures which.
- `Trail.EntriesOf` and `WorldTrail.Of` are two test helpers for the same job; one should go.
- `FloorView` is the mod's reader and its writer in one type; a host reading several publications wants them
  apart.
- `PublishLoad`'s move is single-threaded where `core-load`'s visits are chunked, deliberately, so the
  scenario measures the copy and not the visit.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree after both fixes: **GREEN in 256.2s**
(build 14.5 s, all tests 239.4 s, guard scan 2.3 s), with the six notes above; before them, at round 2,
**GREEN in 395.9s**. After the fixes `engine:publish-load` still adds 345,300 ns against the 500,000 allowed,
allocates 0 bytes a tick and ends on the same state hash (progress.md). `tradegame-game` on `main` at `89dfc51`, built
against this worktree: **GREEN in 9.7s**, exit 0, no file in that repo changed. The fast check after
the fixes is `GREEN in 17.2s`. CI on the branch head: see below.

### The checks on GitHub

Run 48866394489 on `477ee22` (the branch head the review ran against): `check (windows-latest)`,
`check (macos-latest)` and `native-aot` **green** - round 1's Windows `RepoCopyTests` flake did not recur -
and `check (ubuntu-latest)` **red**, with `compare-trails` red only as a consequence (the red job uploads no
trail, so its step saw three trails instead of four; the three that arrived were byte-identical).

**The Linux failure is this goal's own test, and it is racy.** Inside
`PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
which runs a nested fast gate, that nested run went red on
`WorldSubscriptionTests.SubscribeAndUnsubscribe_FromTheReadersThreadWhileTheWorldAdvances_StartAndStopTheCopy`
(`tests/Economicon.Sim.Tests/WorldSubscriptionTests.cs:140`):
`Assert.That(firstAfterResubscribing, Is.GreaterThanOrEqualTo(away.To))` - `Expected: greater than or equal
to 3123, But was: 2370`.

The quiet stretch allows the reader to take **nothing** (`away.Took <= 1`). When it takes nothing, the
publication the hand-over still holds from before the `Unsubscribe` is never taken, and the first `TryTake`
after re-subscribing returns that one instead of a fresh copy. The hand-over is right - it holds the newest
publication until a reader takes it, and re-subscribing throws none away - so the assertion is too strong,
not the code under test. On the hosted Linux runner the reader thread was descheduled for the whole stretch
(the world ran from tick 2370 to 3123, 753 ticks where the stretch asks for 50), the case goal.md's *Risks*
names: "timing tests judge only counts and order, never wall time."

**Fixed after the review** (`34d891e`, `test: drain the hand-over before subscribing again`), by the
orchestrator's instruction, with the recommended option: the test's helper takes once more after the quiet
stretch, before re-subscribing, so the publication kept from before `Unsubscribe` is never the first one
taken afterwards. Every assertion is unchanged, `firstAfterResubscribing >= away.To` included, and the
drained take is held to `away.Took <= 1` and `away.Newest <= away.From` too. With the drain held off and the
reader yielding through the stretch, the test failed locally the way CI did; with it, it passes. Nothing was
skipped, loosened or suppressed. CI on `a017bc5` (runs 48872937558 and 48872946344, the push and the pull request
for the same commit): `check (ubuntu-latest)` and `native-aot` green in both, `check (macos-latest)` and
`check (windows-latest)` green in one each. Each red job was a timeout inside
`PublicApiGateTests`' nested gate, not one of this goal's tests: on Windows `git add --all was stopped after
00:01:00` in a repo copy (round 1's hosted-runner flake, which `main`'s run 48738296171 shares), on macOS the
nested gate `was stopped after 00:05:00` in a 1,449 s test run. `compare-trails` was red only because each
red job uploads no trail; the three trails that arrived were byte-identical in both runs. No test this goal
added or changed failed anywhere.
