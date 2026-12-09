# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the 11 *Done when* items of goal.md copied verbatim as outcomes, and 9 tasks whose
acceptance criteria trace back to them. Four tasks can be worked now (T1 to T4); five wait on other children
reaching `main` and carry that reason in `blocked_by` (goal.md, *Approach*, step 0: this is not an owner
question).

**Why 9 and not 8** (`plan-goal` allows up to 10 with a reason). goal.md's *Approach* asks for four tasks that
need nothing new (step 1 research, step 2 registration and checking, step 3 overflow) plus five [waits] tasks
(step 4), which is 8 if steps 2 and 3 are one task each. Step 2's own *Done when* item, "Registering and
checking invariants", carries seven checkable sub-items (registering, listing, the interval, when checks run,
the cost of a passing check, a failed check, checks off), well past the five-criteria limit for one task, so it
is two: **T2** registers and lists them and takes the interval, **T3** runs them and reports a failure. Nothing
else was split.

Order and why:

1. **T1** is *Approach* step 1, the spike, and it is first because every later task is built on what it
   decides: the registration call, the invariant's shape, where in the tick a check runs, the failure
   exception's fields, and the engine's overflow ID. It also measures what catching overflow round the tick's
   system loop costs on `engine:schedule-load` before that handler is built, which is goal.md's *Risks and
   unknowns* item "Catching overflow in the tick". The prototype is throwaway, in git-ignored `tmp/t1/`.
2. **T2** is the registration surface and what can be read back off a built world (the list in check order,
   the interval), with the duplicate-ID load error. It leaves the repo green and useful on its own: a module
   can state its invariants and an agent can read them off `World`, before any of them runs.
3. **T3** turns checking on: the interval's tick arithmetic, the one point in the tick, the public failure
   exception over every invariant that failed in that check, the engine-error path for anything that is not an
   overflow, and the 0-byte proof of a passing check.
4. **T4** is *Approach* step 3: overflow reported through the same exception, with a test per source
   (`Fixed64`, a `DMath` money helper, `checked long`, an invariant), the checks-off behavior, TestMod's
   invariant and overflow in-process (the whole "A mod can use it (in-process)" item, which the mod reaches
   through the public API alone), and the `--against` bench judgement that proves the handler cost nothing.
   The game repo's full check runs here too, because this is the last task whose public API additions are not
   waiting on another child.
5. **T5 to T9** are *Approach* step 4's five tasks in its order: the shared debug switch with read-only
   invariants and overflow in a job chunk (`m1-table-stores-hashing`, `m1-jobs`); the budget scenario and its
   first baseline (`m1-acceptance`); the report fields, scenario settings and exit codes (`m2-run-reports`);
   the bundles themselves (`m2-replays`, `m2-run-reports`); and the bundle form of `econ replay` with fuzzed
   reading and TestMod's failure through the CLI (`m2-replays`, `m2-run-reports`).

**Outcome coverage.** Item 1 → T2, T3. Item 2 → T4. Item 3 (a mod in-process) → T4. Item 4 (gates) → the game
repo's full check in T4 and again in T9; the full check here and CI on the branch are confirmed once by
`finish-goal`, which is why there is no gate-only task. Item 5 → T5. Item 6 → T5. Item 7 → T6. Item 8 → T7.
Item 9 → T8. Item 10 → T9. Item 11 → T9.

**Owner files the tasks will change** (goal.md, *Owner files this goal may change*; each with a one-line reason
in this file when it happens):

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` in T2 (the registration call, the invariant's shape, the world's
  list, the interval) and T3 (the failure exception), and in the [waits] tasks for the bundle reader and writer.
- `benchmarks/baselines.jsonl` in T6, for the first baseline of this goal's bench scenario on the owner's PC
  only. No existing baseline is re-recorded.

No process file is needed by any task.

**Nothing parked for the owner.** goal.md's header says no choice here clears the owner's bar, and every
[waits] task is blocked by upstream work rather than by a question. questions.md holds one assumption (A1) from
planning; the rest come out of T1's decision records.

## T1 spike: how invariants register and run, and what one handler round the tick costs (2026-12-09)

The research task of *Approach* step 1. No `src/` change: the output is the four decision records below, the
prototype's numbers, and the list of what the [waits] tasks must not foreclose. The throwaway prototype is
`tmp/t1/T1Probe` (git-ignored, not committed).

### Decision: how a module registers an invariant, and what an invariant is (T1, 2026-12-09)

**Options:**

- **(a) A declaration object added through `ModuleBuilder`, checked by the world** — `ModuleBuilder.AddInvariant(InvariantDeclaration)`
  beside today's `AddSystem(SystemDeclaration)` (`src/Economicon.Sim/ModuleBuilder.cs:56`), the declaration
  carrying the `pack:name` ID and an `IInvariant` whose `Check(in InvariantContext)` the world calls. This is
  the shape .NET Code Contracts gives an invariant: a method the author writes and the system calls at a
  fixed point, not an assertion the author places. Its invariant methods are "identified by being marked with
  the [ContractInvariantMethodAttribute] attribute" and "must contain no code except for a sequence of calls
  to the [Invariant] method, each of which specifies an individual invariant", and "During runtime checking,
  invariants are checked at the end of each public method"
  (https://learn.microsoft.com/en-us/dotnet/framework/debug-trace-profile/code-contracts). Checking is gated
  by a build symbol rather than always on: "Invariants are conditionally defined by the CONTRACTS_FULL
  preprocessor symbol" (same page). Unity's ECS gates its own extra checks the same way, "in the Editor and
  when safety checks are enabled", and warns that "in runtime builds there aren't any guarantees that these
  cases won't cause crashes or memory corruption"
  (https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/concepts-safety.html). A declared,
  engine-called check is also what a mod can be given: Unity's declaration style for what a job may touch is
  an attribute on the accessor, "Always declare ComponentLookup objects as read-only unless you want to write
  to the components you access"
  (https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-looking-up-data.html), which is
  the shape T5's read-only invariants need.
- **(b) Assertions written inside the systems themselves** — the TigerBeetle style: "Assert all function
  arguments and return values, pre/postconditions and invariants", "The assertion density of the code must
  average a minimum of two assertions per function", and on a failure "The only correct way to handle corrupt
  code is to crash"
  (https://github.com/tigerbeetle/tigerbeetle/blob/main/docs/TIGER_STYLE.md). TigerBeetle pairs this with a
  simulator that "can find both logical errors in the algorithms and coding bugs in the source"
  (https://docs.tigerbeetle.com/concepts/safety/; the old `/about/vopr` page now only redirects there). Its
  own write-up of the simulator describes whole-cluster properties being checked, "all the while checking
  strict serializability" (https://tigerbeetle.com/blog/2023-07-06-simulation-testing-for-liveness/), not a
  registry a module adds to. Age of Empires' lockstep is the same shape at the other end: the checks were
  check-sums spread through the code — "As much as we check-summed the world, the objects, the pathfinding,
  targeting and every other system" — and a mismatch halted the game, "Any simulation that ran differently was
  tagged as 'out of sync' and the game stopped"
  (https://www.gamedeveloper.com/programming/1500-archers-on-a-28-8-network-programming-in-age-of-empires-and-beyond).

**Sources:** the five pages linked above, all opened in this session. Two of them answered less than hoped and
the record says so: TIGER_STYLE never states whether assertions are on in release builds, and neither
TigerBeetle page nor the liveness post gives the seed-and-commit reproduction command the search summaries
claim, so nothing here rests on it. The Age of Empires article gives no check interval and no cost numbers.

**Chosen:** (a), with the engine calling a declared invariant. (b) is what `Debug.Assert` and the design's own
`checked` arithmetic already give inside engine code, and it cannot meet this goal's *Done when* items: an
assertion inside a system has no `pack:name` ID to list on `World`, no module to name in a failure, no
interval, and a mod cannot add one to another module's code. The two shapes are not rivals in the end — a
system still asserts its own preconditions, and the registry is what makes a *world's* rules listable,
intervalled and reportable. What the engine's registry takes from (b) is that a broken invariant stops the
run rather than being logged and stepped over, and from Code Contracts and Unity that the checking is gated
rather than always on (this goal's interval N, and T5's one switch with M1's access check).

**The shape, in full:**

- `ModuleBuilder.AddInvariant(InvariantDeclaration invariant)`, the same call engine and mod code use, next to
  `AddSystem`. Registration carries the module's ID the way `AddSystem` does
  (`src/Economicon.Sim/ModuleBuilder.cs:17`), so a failure names the module without a module naming itself.
- `InvariantDeclaration`: a sealed class with a positional constructor `(NamespacedId id, IInvariant invariant)`
  and `init` properties for anything later, mirroring `SystemDeclaration`
  (`src/Economicon.Sim/SystemDeclaration.cs:12`). T5 adds the declared store reads as one more `init`
  property, so no member changes when it lands.
- `IInvariant`: `void Check(in InvariantContext context)`, mirroring `ISystem.Run(in SystemContext)`.
- `InvariantContext`: a `readonly struct` passed `in`, holding the tick, the invariant's own ID, and a
  `Fail(string message)` call. It is what the invariant is handed, so an invariant needs nothing from a
  static.
- **A passing check allocates nothing**: a passing invariant makes no call, so no message is built; the
  context is a struct; the world's list of this check's failures is taken once at build and `Clear()`ed at the
  start of each check. Nothing on the passing path allocates, which is what the 0-byte test in T3 proves.
- **A failing one reports by calling `Fail`**, which the world collects. Collecting rather than throwing per
  invariant is what lets one check list every invariant that failed, in check order, and lets one invariant
  report more than one broken rule, as Code Contracts' invariant method holds "a sequence of calls to the
  [Invariant] method".

### Decision: where in the tick a check runs, and on which ticks for interval N (T1, 2026-12-09)

**Options for the point in the tick:** (a) goal.md's default, after the tick's last system and before the
tick's metric sample (`src/Economicon.Sim/World.cs:131`, between the system loop and `Metrics.Sample(tick)`);
(b) after the metric sample, so the failing tick still has a sample in the report; (c) at the start of the
next tick, which is what a system-shaped invariant in `Publish` would amount to.

**Options for which ticks:** (a) goal.md's default, after each tick whose number is a multiple of N
(`tick % N == 0`), which checks tick 0; (b) after each Nth tick counted from the first (`(tick + 1) % N == 0`),
which checks ticks N-1, 2N-1 and never tick 0.

**Sources:** the design's own tick order, `Publish` being where the tick "sends events out, samples metrics and
takes hashes" (docs/design/2026-12-04-engine-design.md, section 4.4), and the shipped loop in
`src/Economicon.Sim/World.cs:109-137`. Code Contracts' rule that invariants are "checked at the end of each
public method" is the same idea at method scale: one fixed point per unit of work, not scattered
(https://learn.microsoft.com/en-us/dotnet/framework/debug-trace-profile/code-contracts).

**Chosen:** (a) and (a), goal.md's defaults.

- After the last system and before the sample: an invariant then sees everything every phase of that tick
  wrote, including `Publish`, which is what "a test's invariant reads a value a system wrote earlier in the
  same tick" asks for; the check's own time lands in no system's measured time, so `World.GetSystemTime` stays
  what it says; and a tick that fails has not finished, so publishing its metric sample as if it had would be
  a lie the run report would then carry. (b) buys the failing tick's sample and (c) buys nothing: both make
  the failing tick's state one tick old by the time anything reads it.
- `tick % N == 0` checks tick 0, so a world that is already broken when it is built fails on its first tick
  rather than N-1 ticks later; it is also the arithmetic a reader can check against a tick number without
  counting from one. Over 30 ticks at N = 7 it checks ticks 0, 7, 14, 21 and 28, which is the list T3's test
  asserts.
- **Deterministic by construction:** the point is a fixed place in the loop, the predicate reads only the
  world's own tick number and the interval it was built with, and the invariants run in one order fixed at
  build (ordinal by ID). Nothing in the path reads a clock, a thread or a hash code.

### Decision: the failure exception, its fields, and the engine's overflow ID (T1, 2026-12-09)

**Options:** (a) one exception type carrying a list of failures, each failure a small record; (b) one exception
per failed invariant, with the check throwing on the first failure; (c) `AggregateException` over one exception
per failed invariant.

**Sources:** goal.md's *Done when* ("`Advance` throws one public exception. It lists every invariant that
failed in that check, in check order, each with its ID, its module, the tick and its message"), what T7 has to
put in `report.json` ("each failed invariant with its ID, module, tick and message, plus the system for an
overflow"), and the repo's own exception style, `WorldLoadException`
(`src/Economicon.Sim/WorldLoadException.cs`), which carries a message and an inner cause and nothing else.

**Chosen:** (a).

- `InvariantFailedException : Exception`, thrown by `Advance`, with `long Tick` and
  `IReadOnlyList<InvariantFailure> Failures` in check order. Its `Message` names the tick and every failure, so
  a reader who only prints the exception still sees all of them.
- `InvariantFailure`: `Invariant` (the invariant's ID, or `engine:overflow`), `Source` (the ID of the system or
  invariant the failure came from; the same as `Invariant` for a failed check), `Module` (the module that
  registered `Source`), `Tick`, `Message`. Two ID fields because goal.md's overflow item wants both the
  engine's overflow ID and the ID of the part that overflowed; for an ordinary failed invariant they are equal
  and `report.json` prints `Source` only for an overflow.
- The engine's overflow ID is **`engine:overflow`**, goal.md's default. `engine:` is already the pack the
  engine's own IDs use (`src/Economicon.Cli/RngDrawsLoad.cs:24`).
- For an overflow the original `OverflowException` is the exception's `InnerException`, so the operation that
  overflowed keeps its own stack.
- (b) loses every failure after the first, which the two-failing-invariants test forbids. (c) would make the
  one thing a caller catches an `AggregateException`, whose `Message` is the runtime's own text and whose
  culture and wording this repo does not control, against the test that the text is identical under
  `tr-TR`.
- **Culture:** every piece of text the engine composes is built with `FormattableString.Invariant` or
  `CultureInfo.InvariantCulture`, as the shipped load errors are (`src/Economicon.Sim/WorldBuilder.cs:86`), so
  the message is the same under the culture-neutral, `en-US` and `tr-TR` cultures. The only text the engine
  does not compose is the invariant's own message, which it passes through byte for byte.

### Measured: what catching overflow round the tick's system loop costs (T1, 2026-12-09)

goal.md's *Risks and unknowns* asks whether "An exception handler around the system loop can block inlining or
cost time on the path that does not throw". `tmp/t1/T1Probe` answers it before the handler is built. It is a
copy of `World.Advance`'s loop (`src/Economicon.Sim/World.cs:109`) on the `engine:schedule-load` shape - 200
systems that do nothing, the log context, a profiler zone and a clock reading each, and the tick's metric
sample - in four placements, measured with `engine:schedule-load`'s own tick counts (100 warm-up, 10,001
measured) and `econ bench`'s own nearest-rank percentile rule (`src/Economicon.Cli/ScenarioMeasurement.cs:91`).
`Economicon.Sim`'s `Schedule` and `SystemContext` are internal, so the loop is replicated rather than called;
everything the real loop does per system is done in the same order. Eleven passes of each placement,
interleaved, so a machine that gets busier moves every placement alike. Release, owner's PC, other lanes
building beside it.

| Placement | Median of 11 pass medians | Pass medians | 99th percentile | Worst tick | Bytes |
|---|---|---|---|---|---|
| no handler (today's loop) | 12.7 us | 11.9 - 14.1 us | 18.3 us (15.2 - 24.1) | 121.7 us (25.4 - 1967.2) | 0 |
| one handler round the whole system loop | 13.1 us (+3.2 %) | 11.9 - 14.5 us | 16.8 us (14.2 - 26.4) | 101.8 us (22.4 - 3274.4) | 0 |
| one handler round each system's `Run` | 13.0 us (+2.4 %) | 11.9 - 14.4 us | 17.6 us (15.4 - 22.6) | 92.2 us (26.2 - 1406.4) | 0 |
| handler round the loop plus the off-path flag check | 13.1 us (+3.2 %) | 11.7 - 14.0 us | 15.1 us (14.3 - 24.2) | 54.9 us (29.0 - 2482.1) | 0 |

**What it says.** No placement costs anything a measurement on this machine can see: every difference (+2.4 %
to +3.2 %) is smaller than the spread of one placement's own passes (11.7 to 14.5 us, about +/- 10 %), and an
earlier five-pass run of the same probe put the handler round the loop 5.8 % *below* no handler at all, which
settles it as noise rather than a cost. All four allocate exactly 0 bytes over 10,001 ticks. The 200-region
placement is not measurably worse than the one-region placement, so the choice is free and is made on what a
failure can report rather than on speed. For comparison, `engine:schedule-load`'s budget is a 22 us median and
`econ bench`'s regression tolerance is 10 % of the median (`src/Economicon.Cli/EngineSuite.cs`), so the whole
measured band sits inside the tolerance.

**Chosen placement:** one handler round the system loop, with the loop index hoisted so the `catch` names the
system that threw, and a second handler round the invariant pass, so an overflow from an invariant is reported
against the invariant's own ID rather than the last system's. Two regions, not 201: the measurement says the
count is free, and two is the fewest that can name the right part. The probe also shows the handler doing its
job and not only costing nothing: a `checked long` overflow through the loop handler reports
`'probe:system000' overflowed on tick 0.`, and a `Fixed64` overflow carries its own message, `Fixed64 multiply
overflowed: the exact result is outside the range a Fixed64 holds.`, which is the "naming the operation" the
overflow item asks the report to carry.

**The off path** is one comparison: `_checkInterval > 0` short-circuits before the tick arithmetic, which is
the single flag check T3 has to cite a line for, and the fourth row above is what a world with checks off pays
for it.

### What the [waits] tasks must not foreclose (T1, 2026-12-09)

- **One switch** (T5). Nothing in T2 to T4 gets a switch of its own. The interval is a world property with no
  default beyond 0 until `m1-table-stores-hashing` lands, and T5 then sets the default from the switch M1's
  access check uses. There is no `#if DEBUG` and no environment read anywhere in this goal's code.
- **Invariants declare the stores they read and never write** (T5). `InvariantDeclaration` is a class with
  `init` properties, so T5 adds `Reads` without changing a member; `InvariantContext` is the only thing an
  invariant is handed, so the access check has one place to go through; and no part of T2 to T4 hands an
  invariant anything writable.
- **An overflow rethrown from a job chunk** (T5). The handler round the system loop catches whatever the
  system's own call stack throws, so a job scheduler that rethrows a chunk's `OverflowException` to the
  caller is caught by the system's own handler and named with the scheduling system's ID. If `m1-jobs` ships
  it wrapped, `InvariantFailure.Source` is still the scheduling system and T5 unwraps to find the
  `OverflowException`; nothing in the exception's shape has to change for that.
- **A bundle format beside the replay format** (T8, T9). Nothing in this goal's exception or failure record
  holds a stream, a file or a path, so the bundle writer reads a failure rather than being handed one.
  `InvariantFailure`'s five fields are exactly what `report.json` and a bundle need to carry.
- **The budget scenario** (T6). The check point is in `Advance`, so a bench scenario turns checks on by
  building its world with an interval and nothing else.

## T2 registration, the world's list of invariants, and the check interval (2026-12-09)

The surface T1's first decision record settled, built and nothing more: a module states its rules, a built
world lists them, and whoever builds the world says how often they are checked. Nothing checks yet; T3 turns
checking on.

**What changed.**

- `ModuleBuilder.AddInvariant(InvariantDeclaration)` beside `AddSystem`, the same call engine and mod code
  use, carrying the registering module's ID the way `AddSystem` does
  (`src/Economicon.Sim/ModuleBuilder.cs:73`).
- `InvariantDeclaration(NamespacedId id, IInvariant invariant)`, a sealed class with get-only properties, so
  T5 can add the declared store reads as an `init` property without changing a member.
- `IInvariant.Check(in InvariantContext)` and `InvariantContext` (the tick and the invariant's own ID,
  a `readonly struct` passed `in`). `InvariantContext.Fail` is T3's: there is nothing to collect a failure
  into until something runs a check, so it is not here.
- `Invariants` (internal) holds the IDs and modules in check order, sorted by `NamespacedId`'s ordinal
  comparison, which is also what lands two invariants sharing an ID next to each other
  (`src/Economicon.Sim/Invariants.cs:41`). It holds the IDs and modules only: T3 adds the `IInvariant` array
  when the tick calls them, rather than this task holding a field nothing reads.
- `World.InvariantCount` and `World.GetInvariant(order) -> RegisteredInvariant` (ID and module), mirroring
  `SystemCount`/`GetSystem`, so reading the whole list allocates nothing and the shape matches
  `RegisteredSystem`.
- `WorldBuilder.CheckInterval`, an optional `init` property (no `required`, default 0, so every existing
  required property is untouched), read back as `World.CheckInterval`. A negative interval is a
  `WorldLoadException` before any module runs, beside the `TimedTickCapacity` check
  (`src/Economicon.Sim/WorldBuilder.cs:85`).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 18.0s` (build, fast tests, guard scan).
`dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~Invariant"`: 14 passed. The tests:

- `WorldInvariantTests.Build_WithAModulesInvariants_ListsThemWithTheirIds`,
  `Build_WithAnInvariant_NamesTheModuleThatRegisteredIt`,
  `Build_WithTheInvariantsRegisteredInReverse_PutsThemInTheSameCheckOrder` (two modules handed over in the
  reverse of their ID order, each adding its own in reverse, same list out), `Build_WithNoInvariants_ListsNone`,
  `GetInvariant_PastTheLastInvariant_IsRefused`.
- `WorldInvariantTests.Build_WithACheckInterval_GivesTheWorldThatInterval` (0, 1, 7),
  `Build_WithNoCheckInterval_GivesTheWorldAWorldThatNeverChecks`,
  `Advance_WithNoCheckInterval_ChecksNoInvariantEvenOneThatWouldFail` (a `BrokenInvariant` that counts its
  checks and then throws: three ticks, no throw, 0 checks).
- `WorldBuilderInvariantErrorTests.Build_WithTwoModulesSharingAnInvariantId_FailsNamingTheIdAndBothModules`,
  `..._SaysTheSameWhicheverRegisteredFirst` (the two messages are equal, so what a host prints does not depend
  on registration order), `Build_WithOneModuleRegisteringAnInvariantIdTwice_FailsNamingThatModule`,
  `Build_WithANegativeCheckInterval_FailsNamingTheInterval`.

Each test was seen red first: the listing and interval tests as missing types and members, the three
duplicate-ID tests with `Invariants.Of`'s duplicate scan passed empty arrays
(`Expected: <Economicon.Sim.WorldLoadException>`, 3 failed), then green with the scan restored.

**Looked at, not only tested.** `tmp/t2/T2Probe` (git-ignored, throwaway, not committed) builds a world
through the public API alone, as a game or a mod would, from two modules that each add two invariants in the
reverse of check order:

```
{"checkInterval":7,"tick":2,"invariants":[{"id":"engine:aa-first","module":"engine:core"},
{"id":"engine:zz-last","module":"engine:core"},{"id":"mod:aa-first","module":"mod:pack"},
{"id":"mod:zz-last","module":"mod:pack"}],"invariantCount":4}
```

Check order is ordinal by ID across both packs, the interval is read back off the world, and two ticks ran
without the never-kept rules firing (`--0` prints the same list with `"checkInterval":0`). A negative interval
prints `A world's check interval is a number of ticks, 0 for one that never checks, not -3.` and no world.
`econ` has no verb that builds a world from named modules yet (`bench`, `diag`, `info`), so the world's
invariants reach an agent through `World` itself until T7 puts them in `report.json`.

**Notes for review.** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: it declares this task's public
surface (`AddInvariant`, `IInvariant`, `InvariantContext`, `InvariantDeclaration`, `RegisteredInvariant`,
`World.InvariantCount`, `World.GetInvariant`, `World.CheckInterval`, `WorldBuilder.CheckInterval`), which
goal.md lists under *Owner files this goal may change*.

**Follow-ups noticed** (none earns a task):

- Three or more invariants sharing one ID name the first two in the message. Nothing in the repo reaches it,
  and the ID and a module to go to are still named.
- An invariant ID may equal a system ID. They are separate kinds with separate lists, and nothing in the goal
  asks for one namespace over both.
