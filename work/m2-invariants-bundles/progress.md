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

## T3 checking every N ticks, and one failure over every rule the tick broke (2026-12-09)

What T1's second and third decision records settled, built: the world checks its invariants at one point in
the tick on the ticks the interval names, a broken rule is reported rather than thrown, and one exception
carries every rule that check found broken. Overflow is T4's; nothing here reads a build symbol or an
environment variable, so T5's one switch still has nothing to compete with.

**What changed.**

- `World.Advance` checks after the tick's last system and before `Metrics.Sample`, guarded by one comparison:
  `if (CheckInterval > 0 && tick % CheckInterval == 0)` (`src/Economicon.Sim/World.cs:177`). That is the
  single flag check a world with checks off pays, as the *Checks off* item asks: `CheckInterval > 0`
  short-circuits before the tick arithmetic and before any call. A tick that broke a rule throws from there,
  so it publishes no metric sample and `World.Tick` still names it: the tick did not finish.
- `Invariants.Check(tick)` runs every invariant once in check order, each handed an `InvariantContext` of its
  own (`src/Economicon.Sim/Invariants.cs:67`). `Invariants` now holds the `IInvariant` array too, which T2
  left out until something called them.
- `InvariantContext.Fail(string)` is how an invariant reports, collecting into one `List<InvariantFailure>`
  the world takes at build and clears at the start of each check. Reporting rather than throwing is what lets
  one check list every rule the tick broke, and lets one invariant report more than one broken rule.
- `InvariantFailedException` (`Tick`, `Failures` in check order) and `InvariantFailure` (`Invariant`,
  `Module`, `Tick`, `Message`). Its `Message` is composed culture-invariantly over every failure, so a host
  that prints only the exception still sees all of them.
- `InvariantThrewException` (`Invariant`, `Module`, `Tick`, inner exception) for an invariant that throws
  instead of reporting: questions.md A2's engine error, thrown from the one boundary round the invariant's
  own call.

**Decisions inside T1's records** (neither is a new mechanism, so neither gets its own record):

- **`InvariantFailure` ships the four fields every failed check has, not T1's five.** T1's record named a
  fifth, `Source`, for the overflow case where the part that overflowed is not the invariant that reported.
  Nothing in T3 can tell the two apart, so a `Source` here would be a field equal to `Invariant` in every
  test. T4 adds it with the overflow that distinguishes it; adding a member to this struct is an addition to
  `PublicAPI.Unshipped.txt`, not a change to one.
- **The check catches every exception, not only the ones that are not overflows.** T3 has no overflow path
  and so no test that could tell the filter from the plain catch. T4 narrows the same `catch`
  (`src/Economicon.Sim/Invariants.cs:81`) when it has a test for the other half.
- **Both exceptions take the standard `(string message, Exception? innerException = null)` constructor
  publicly**, as `WorldLoadException` does, because `RCS1194` is a build error without it. The engine's own
  failures come out of the internal constructors that fill the fields.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 19.5s` (build 11.9s, fast tests 6.5s,
guard scan 1.0s). `dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~Invariant"`: 27
passed. The tests this task added, in `WorldInvariantCheckTests` unless said otherwise:

- `Advance_WithACheckEveryTick_ChecksOnEveryTickOfTheRun` and
  `Advance_WithACheckEverySeventhTick_ChecksOnTheTicksThatAreMultiplesOfSeven` read the ticks an invariant was
  checked on off the invariant itself over 30 ticks: every tick 0 to 29 at N = 1, and exactly 0, 7, 14, 21,
  28 at N = 7, and no others.
- `Advance_WithAnInvariantReadingWhatASystemWrote_ReadsThisTicksValue`: `SameTickWitness` is a system and an
  invariant in one, the system writing the tick it ran on and the invariant reporting a failure unless it
  reads that same tick back. Thirty ticks with no failure is the check seeing what a system of its own tick
  wrote.
- `WorldInvariantTests.Advance_WithNoCheckInterval_ChecksNoInvariantEvenOneThatWouldFail` now advances 100
  ticks rather than three (the *Checks off* item's number), with the never-kept rule still never checked.
- `Advance_WithTwoBrokenRules_ThrowsOneFailureListingBothInCheckOrder` reads both failures out of one
  exception with their IDs, modules, tick and messages, from two modules whose registration order is not
  check order. `Advance_WithARuleThatBreaksBetweenTwoChecks_ReportsTheTickThatCheckedIt` breaks a rule at
  tick 5 with N = 7 and gets tick 7: the failure belongs to the check, not to the tick the state went wrong
  on.
- `Advance_WithBrokenRules_SaysTheSameInEveryRunAndCulture` builds two worlds, breaks both and compares each
  message against the expected text under the culture-neutral, `en-US` and `tr-TR` cultures: six assertions
  over one literal.
- `Advance_WithABrokenRule_LeavesTheTickUnfinished`: `World.Tick` still names the failed tick.
- `Advance_WithAnInvariantThatThrows_IsAnEngineErrorNamingTheInvariantAndItsModule`: an invariant that throws
  an `InvalidOperationException` gives an `InvariantThrewException`, not a failure, naming the invariant, its
  module and the tick, with the original as the inner exception.
- `Fail_OutsideACheckTheWorldAskedFor_IsRefused` and `Fail_WithNothingToSay_IsRefused` (null and empty): a
  default context belongs to no check, and a failure with nothing to say is refused. Misusing the context from
  inside an invariant arrives as the engine error above, which is what the second test reads.
- `WorldAllocationTests.Advance_CheckingEveryRuleEveryTick_AllocatesNothing`: 20 load systems plus 10 rules
  each kept by a system of its own, checked every tick, 100 warm-up and 10,000 measured ticks, **0 bytes**.
  The test has teeth: one `new object()` added to the check loop made it read 240,000 bytes, which is 24 bytes
  a tick, and the line was taken back out.

Each test was seen red first: the whole file as missing members (`InvariantContext` has no `Fail`,
`InvariantFailedException` does not exist), then the one real failure,
`Advance_WithARuleThatBreaksBetweenTwoChecks...` reporting tick 0 because N = 7 checks tick 0 as well, which
the test now says out loud.

**Looked at, not only tested.** `tmp/t3/T3Probe` (git-ignored, throwaway, not committed) builds a world
through the public API alone from two packs, `engine:core` and `mod:pack`, each registering a system and two
rules that read what it wrote, and prints the failure as JSON. At N = 7 with the rules breaking from tick 3:

```
{"checkInterval":7,"tick":7,"invariants":[{"id":"engine:aa-stock","module":"engine:core"},
{"id":"engine:zz-money","module":"engine:core"},{"id":"mod:aa-stock","module":"mod:pack"},
{"id":"mod:zz-money","module":"mod:pack"}],"failed":[
{"invariant":"engine:aa-stock","module":"engine:core","tick":7,"message":"warehouse 4 holds -2 grain after tick 7"},
{"invariant":"engine:zz-money","module":"engine:core","tick":7,"message":"money is 3 short of the 700 the world started the tick with"},
{"invariant":"mod:aa-stock","module":"mod:pack","tick":7,"message":"warehouse 4 holds -2 grain after tick 7"},
{"invariant":"mod:zz-money","module":"mod:pack","tick":7,"message":"money is 3 short of the 700 the world started the tick with"}],
"message":"The world broke 4 of its rules on tick 7: invariant 'engine:aa-stock' of module 'engine:core' says
\"warehouse 4 holds -2 grain after tick 7\"; ... invariant 'mod:zz-money' of module 'mod:pack' says \"money is
3 short of the 700 the world started the tick with\"."}
```

A mod's rules and the engine's are listed and reported through the same path, in one ordinal check order
across both packs, and the broken rules of tick 3 to 6 are not reported because no check ran on them. The
run stopped at tick 7 with `"tick":7`: the failed tick did not finish. At N = 1 with the rules breaking from
tick 0 the same four come out at tick 0, and at N = 0 all 30 ticks run with `"failed":[]`. `econ` still has
no verb that builds a world from named modules (`bench`, `diag`, `info`), so a world's rules and its failures
reach an agent through `World` and the exception until T7 puts them in `report.json`.

**Notes for review.**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: it declares this task's public surface
  (`InvariantContext.Fail`, `InvariantFailure` and its five members, `InvariantFailedException` with `Tick`
  and `Failures`, `InvariantThrewException` with `Invariant`, `Module` and `Tick`, and both standard
  constructors), which goal.md lists under *Owner files this goal may change*.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt` changed: `WhileTheCultureIs` moved there from
  `tests/Economicon.Core.Tests` and became public, because the culture test this task owes is in
  `Economicon.Sim.Tests` and the code-quality rule forbids a near-duplicate of a helper that already exists.
  Three files in `Economicon.Core.Tests` gained a `using`, and `tests/Economicon.Sim.Tests` gained the
  `PredefinedCulturesOnly` setting the helper needs, with the same comment `Economicon.Core.Tests` carries.

**Follow-ups noticed** (none earns a task):

- A default `InvariantFailure` has a null `Message` while the property is declared non-null, as any struct
  with a reference field does. Nothing makes one; the engine's come from a check.
- An invariant that held on to a context from an earlier check and called `Fail` after it would be collected
  into the next check's list. Nothing in the repo does, and the clear at the start of each check bounds it.
- A failed check loses the failures it had collected if a later invariant in the same check throws: the engine
  error wins. That is the right order (a bug in an invariant is worse than a broken rule), but the report
  says nothing about what had already been found.

## T4 a number a tick could not hold, the mod's own rule, and the tick judged against main (2026-12-09)

What design section 5 asks for, built: while the world is checking its rules, an overflow anywhere in a tick
is one of those rules broken rather than an engine error, reported through T3's exception with the part that
overflowed named. The stand-in mod now states a rule of its own and keeps a count in the engine's exact
arithmetic, so a mod's broken rule and a mod's overflow both come out under the mod's own IDs. Nothing here
reads a build symbol or an environment variable: T5's one switch still has nothing to compete with.

**What changed.**

- `World.Advance`'s system loop moved into `World.RunSystems` (`src/Economicon.Sim/World.cs:175`), where each
  system's `Run` sits inside `catch (OverflowException overflowed) when (CheckInterval > 0)`
  (`src/Economicon.Sim/World.cs:198`). The loop was extracted because `Advance` with the handler in it was
  51 lines against MA0051's 50; the two now read as "run the tick's systems" and "close the tick".
- `Invariants.Check` catches an `OverflowException` ahead of its general catch
  (`src/Economicon.Sim/Invariants.cs:83`), so a number an invariant could not hold is a broken rule and
  anything else it throws is still T3's `InvariantThrewException`.
- `InvariantFailure` gained `Source` (the ID of the system or invariant the failure came out of, equal to
  `Invariant` for a rule an invariant reported) and `InvariantFailure.Overflow`, the engine's overflow ID
  `engine:overflow`.
- `Schedule` holds each system's module (`src/Economicon.Sim/Schedule.cs:43`), taken at world build, so a
  failing tick names the module without a lookup and without allocating.
- `testmods/TestMod`: `WorkshopModule` registers `testmod:within-capacity` through `AddInvariant` and takes
  two numbers a mod would tune, `Capacity` (the widgets the workshop has room for in one tick) and
  `WidgetsAlreadyBuilt`. `Workshop` publishes `Batch` for the rule to read and keeps `Built` through
  `DMath.Add`, so a workshop carried over full cannot add this tick's batch.

### Decision: the handler's placement, against T1's record (T4, 2026-12-09)

**Options:** (a) T1's chosen placement, one handler round the whole system loop with the loop index hoisted
out of it so the `catch` can name the system; (b) one handler round each system's `Run`, which T1 measured
beside (a); (c) (a) duplicated into a checked and an unchecked copy of the loop, to keep the handler off the
path of a world with checks off.

**Sources:** T1's own measurement in this file (eleven interleaved Release passes a placement: no handler
12.7 us median, handler round the loop 13.1 us, handler round each `Run` 13.0 us, all four placements 0
bytes, every difference inside one placement's own 11.7-14.5 us spread); and this task's
`econ bench engine --against 2813ad6` below, which puts `engine:schedule-load`'s median ratio at exactly
1.000 with the handler in.

**Chosen:** (b), with the filter `when (CheckInterval > 0)` doing what (c) wanted. T1 chose (a) only because
it is the fewest regions that can name the right part; with the handler inside the loop the `catch` has
`order` in hand, so nothing has to be hoisted and the loop body is written once. The filter is what keeps a
world with checks off paying nothing at all: a filter is evaluated only when an exception is already in
flight, so the off path has no comparison, no handler and no second copy of the loop, and the overflow leaves
`Advance` exactly as it did before this goal. (c) would have duplicated 20 lines of tick for a path the
measurement says costs nothing.

### Measured: `econ bench engine --against 2813ad6` (T4, 2026-12-09)

`dotnet run -c Release --project src/Economicon.Cli -- bench engine --against 2813ad6 --json`, on the owner's
PC (AMD Ryzen 9 9950X3D, 16 logical processors allowed, mask 0xFFFF0000), base commit `2813ad6` =
`origin/main` built by the run itself. **Exit code 0**, 6 scenarios passed, 0 failed, every scenario within
its own budget and at 0 bytes, 12 pairs each, 5 % tolerance:

| Scenario | main's median | this build's median | ratio (interval) | 99th | worst tick | bytes |
|---|---|---|---|---|---|---|
| `engine:schedule-load` | 10.7 us | 10.7 us | 1.000 (0.991 - 1.000) | 13.3 us | 89.3 us | 0 |
| `engine:diag-load` | 52.8 us | 52.8 us | 1.000 (0.996 - 1.006) | 66.3 us | 176.5 us | 0 |
| `engine:entity-ids` | 6.7 us | 6.7 us | 1.000 (0.986 - 1.015) | 11.0 us | 100.1 us | 0 |
| `engine:fixed-math` | 1.3873 ms | 1.3846 ms | 0.998 (0.989 - 0.999) | 1.6166 ms | 2.0846 ms | 0 |
| `engine:dmath` | 4.1721 ms | 4.1836 ms | 1.003 (1.000 - 1.007) | 5.1503 ms | 5.5088 ms | 0 |
| `engine:rng-draws` | 2.1483 ms | 2.0912 ms | 0.973 (0.966 - 0.984) | 3.0070 ms | 3.9946 ms | 0 |

`engine:schedule-load` is the scenario this task's handler is on the path of - 200 systems a tick, nothing but
the loop - and its median is the same nanosecond count as main's, with an upper bound of 1.000. So catching
overflow round every system and the off-path flag check cost no world scenario its budget, which is the
*Overflow is an invariant failure* item's **Speed** line. The run was made with other lanes building beside
it, and it passed as measured.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 21.6s` (build 13.6s, fast tests 6.8s,
guard scan 1.2s). `dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~Overflow"`: 11 passed.
`dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~TestMod"`: 29 passed. `git grep -i
testmod -- src` prints nothing: no engine file names the mod. The tests this task added:

- `WorldOverflowTests.Advance_WithASystemThatOverflowsOnATickNoCheckRunsOn_ReportsItAsABrokenRule`: N = 7 and
  the system overflows on tick 3, which is no multiple of seven. The failure carries `engine:overflow`, the
  system's ID as `Source`, its module, tick 3, the operation's own message and the `OverflowException` as the
  inner exception.
- `Advance_WithASystemThatOverflows_CarriesTheMessageOfTheOperationThatOverflowed`, one case per source the
  goal names: `Fixed64` multiply ("Fixed64 multiply overflowed: the exact result is outside the range a
  Fixed64 holds."), `DMath.Add` ("DMath Add overflowed: the exact sum is outside the range a long holds.")
  and `checked` `long` ("Arithmetic operation resulted in an overflow.", the runtime's own words, which the
  engine passes through rather than composing).
- `Advance_WithAnInvariantThatOverflows_ReportsItAgainstTheInvariantAndNotTheLastSystem`: the fourth source,
  an invariant, with a system of another module in the tick before it, so a report against the last system
  would have failed the test.
- `Advance_WithASystemThatOverflows_SaysTheSameInEveryRunAndCulture`: two worlds, one literal, under the
  culture-neutral, `en-US` and `tr-TR` cultures.
- `Advance_WithChecksOffAndASystemThatOverflows_LetsTheOverflowItselfEscape`: N = 0 and the same system
  gives a plain `OverflowException` with the helper's own message - it still fails rather than wrapping, and
  it escapes `Advance` as it did before this goal.
- `Advance_WithASystemThatThrowsSomethingOtherThanAnOverflow_LetsItEscapeAsItIs`: an
  `InvalidOperationException` from a system with checks on is still an `InvalidOperationException`, never a
  broken rule.
- `Advance_WithASystemThatOverflows_LeavesTheTickUnfinished`: `World.Tick` still names the failed tick.
- `TestModRuleTests.World_OfTheMod_ListsTheModsRuleUnderItsOwnIdAndModule`,
  `Advance_WithTheModsRuleKept_RunsEveryTickAndChecksIt`,
  `Advance_WithTheModsRuleBrokenOnTheTickTheTestPicked_ReportsItUnderTheModsIds` (the test picks tick 4 by
  giving the workshop room for four widgets, and reads the mod's ID, the mod's module and the mod's own
  words out of the failure) and `Advance_WithTheModsSystemOverflowing_ReportsItNamingThatSystem` (`Source` is
  `testmod:workshop`).
- The two allocation tests T3 left carry this task too: `Advance_AfterWarmUp_AllocatesNothing` is the
  checks-off path through the new `try` and `Advance_CheckingEveryRuleEveryTick_AllocatesNothing` the
  checks-on path, both still **0 bytes** over 10,000 measured ticks, and `WorkshopTests.RunTick_AfterWarmUp_
  AllocatesNothing` covers the mod's tick with its new count in it.

Each test was seen red first: the whole overflow file as a missing member (`InvariantFailure` has no
`Source`), and the mod's as missing `WorkshopModule.Capacity`.

**Looked at, not only tested.** `tmp/t4/T4Probe` (git-ignored, throwaway, not committed) builds worlds from
the engine's `diag:load` module and TestMod's through the public API alone and prints what comes out as JSON.
Five worlds, abridged:

```
{"what":"the mod's rule broken at the tick the probe picked, N = 1","checkInterval":1,"ticksRun":4,
 "invariants":[{"id":"testmod:within-capacity","module":"testmod:mod"}],
 "failed":{"tick":4,"broken":[{"invariant":"testmod:within-capacity","source":"testmod:within-capacity",
 "module":"testmod:mod","tick":4,"message":"the workshop built 5 widgets on tick 4, more than the 4 it has
 room for"}],"inner":null}}
{"what":"an overflow in the mod's own system, N = 1","ticksRun":0,
 "failed":{"tick":0,"broken":[{"invariant":"engine:overflow","source":"testmod:workshop",
 "module":"testmod:mod","tick":0,"message":"DMath Add overflowed: the exact sum is outside the range a long
 holds."}],"inner":"OverflowException","message":"System 'testmod:workshop' of module 'testmod:mod'
 overflowed on tick 0, which breaks the world's rule 'engine:overflow': DMath Add overflowed: the exact sum
 is outside the range a long holds."}}
{"what":"the same overflow with checks off, N = 0","checkInterval":0,"failed":null,
 "escaped":"OverflowException: DMath Add overflowed: the exact sum is outside the range a long holds."}
{"what":"an overflow on tick 3 while only every 7th tick is checked","checkInterval":7,"ticksRun":3,
 "failed":{"tick":3,"broken":[{"invariant":"engine:overflow","source":"testmod:workshop",
 "module":"testmod:mod","tick":3,...}]}}
{"what":"the mod's rule kept over 10 ticks, N = 1","ticksRun":10,"failed":null,"escaped":null}
```

A mod's rule is listed on the world with its own ID and module, a mod's broken rule and a mod's overflow both
name the mod, the overflow on tick 3 is reported although no check runs on tick 3, and the same overflow with
checks off comes out as itself with nothing of this goal wrapped round it. The run stops at the failing tick
in every failing case (`ticksRun` is the tick that failed). `econ` still has no verb that builds a world from
named modules, so this reaches an agent through `World` and the exception until T7 puts it in `report.json`.

**The game repo's gate.** `../tradegame-game` on `main` at `89dfc51`, `git status --porcelain` empty before
the run, with the environment variable `EngineRoot` set to this worktree's path with its trailing slash:
`pwsh -NoProfile -File scripts/check.ps1 -Full` gave `GREEN in 7.4s` (build 5.1s, tests 2.0s, guard scan
0.2s), exit 0, and `git status --porcelain` printed nothing afterwards - no file in that repo changed.

**Notes for review.**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: it declares `InvariantFailure.Source` and
  `InvariantFailure.Overflow`, the two members this item's report needs (the ID of the part that overflowed
  and the engine's overflow ID), which goal.md lists under *Owner files this goal may change*.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt` is T3's change, with T3's reason; this task did not touch
  it.

**Follow-ups noticed** (none earns a task):

- `InvariantFailure.Overflow` builds its ID on each read rather than holding it, because `SimStaticStateTests`
  allows a static field only for a constant or a readonly number or string and `NamespacedId` is a struct.
  Nothing reads it inside a tick, so this costs a tick nothing; if T7's report comes to read it per failure,
  a world-held copy would be the place for it.
- An invariant that overflows loses the broken rules the same check had already collected, as T3's note says
  for an invariant that throws.
- `checked` `long` arithmetic carries the runtime's own message, "Arithmetic operation resulted in an
  overflow.", which names no operation; `Fixed64` and `DMath` name theirs. Turning overflow checks on for all
  `long` arithmetic in tier L is the owner's follow-up from `m1-fixed-math` (goal.md, *Out*), and whoever
  takes it could give the engine's own `checked` sites a message of their own.

## Merge of origin/main (2026-12-10)

`origin/main` (M1 complete: entities, the job scheduler and chunk sizes, the core-load world; m2-commands-events:
the `engine:apply-commands` step, events and tunables; M3 content work) merged into this branch. Main's
structure of `World`, `WorldBuilder`, `Schedule` and `ModuleBuilder` kept; this goal's hooks re-applied on top:
`ModuleBuilder.AddInvariant` beside main's stores, actions, events and tunables; `WorldBuilder.CheckInterval`
and its load error; `Schedule` keeps both the module per system (this goal) and the registration per system
(main); in `World`, the invariant check runs after the tick's last system and before main's hash record and
metric close (so a tick that broke a rule records no hash and no sample, as T1 decided), and the overflow
filter wraps each system's run inside main's grant/revoke `try`/`finally`.

Fixes the merge needed, each minimal:

- `World.RunSystems` went over the 50-line method limit with both sides' code: one system's run moved into
  `RunSystem`. `World.cs` and `WorldBuilder.cs` went over the 400-line file limit: the invariant read-back
  members moved to the partial `World.Invariants.cs`, and `WorldBuilder`'s settings and capacity refusals to
  the partial `WorldBuilder.Refusals.cs` (moved as they were, no change).
- `WhileTheCultureIs` lives in `Economicon.Testing` on this branch (T3) while main added members to it and new
  users of it: main's added constructor and `WhereNumbersReadDifferently` are declared in Testing's
  `PublicAPI.Unshipped.txt`, the Cli tests' link to the old file is gone, and main's culture tests import
  `Economicon.Testing`.
- Main's world makes the engine's own metric series on its host's sampler, so one host can build only one
  world; three of this goal's tests that built two worlds on one host now use one host per world, as main's
  own tests do. `WorldHost` takes `checkInterval` beside main's new settings, and the allocation test for a
  passing check counts main's command step among the systems.
- `PublicAPI.Unshipped.txt` (Sim and Testing): the union of both sides; no entry left whose member is gone.

Fast check after the merge: `GREEN`.
## Merge hygiene (orchestrator note, 2026-12-10T18:15Z)

Three lanes merge into main in parallel. Put any new benchmark scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` partial, and keep edits to shared lists (engine suite scenario list, PublicAPI files, baselines.jsonl, .github/macos-gate.slnf) to appended lines.

## T5 one switch with the access check: the debug default, read-only rules, overflow in a chunk (2026-12-10)

The first of the [waits] tasks. `origin/main` (M1 complete, with the table stores, the access check and the
job scheduler) was already merged in on this branch (`19d321b`, `a8f1634`), so this task started from it:
`git merge-base --is-ancestor origin/main HEAD` holds, and `origin/main` is at `a56aa8e`.

**What changed.**

- **One switch.** `WorldBuilder.CheckInterval` is now `int?`. A world built without one gets
  `ChecksStoreAccess ? 1 : 0` - the switch M1's access check uses and no other
  (`src/Economicon.Sim/WorldBuilder.cs:162`, `CheckIntervalOfTheWorld`). The tick still reaches its rules
  through the one comparison T3 cited, now over the resolved number
  (`src/Economicon.Sim/World.cs:295`), and overflow reporting hangs off the same number in the filter round a
  system's run (`src/Economicon.Sim/World.cs:365`). `grep -rn "#if DEBUG\|GetEnvironmentVariable" src`
  finds nothing: there is no build symbol, no environment read and no second switch anywhere in the engine.
  The default interval of a debug run is 1 (goal.md's default), as a constant of the builder's, named for
  what it is.
- **Rules declare the stores they read.** `InvariantDeclaration.Reads` is an `init` property, the same shape
  `SystemDeclaration.Reads` has, resolved to the world's stores when it is built (a store no module
  registered is a `WorldLoadException` naming the invariant and the store, through `WorldStores.Declared`'s
  "Invariant" kind). The check loop enters and leaves each invariant's grants around its own check
  (`src/Economicon.Sim/SystemStoreAccess.cs:219` and `:232`), so a rule may read what it declared and
  nothing else, and may write no store at all
  (`src/Economicon.Sim/SystemStoreAccess.cs:256` and `:286`). `Reading` now asks about the invariant being
  checked before it falls through to "no system is running": a store read between two ticks is still anyone's
  to read, but a store read inside a check is the checking rule's business.
- **Overflow in a job chunk** needed no engine change, which T1 predicted. `ChunkCall.Finish` rethrows the
  lowest-numbered failing chunk's exception with `ExceptionDispatchInfo.Throw`
  (`src/Economicon.Core/Jobs/ChunkCall.cs:105`), so an `OverflowException` a chunk threw on a worker arrives
  on the tick's own thread as itself, inside the scheduling system's `Run`, where the filter round that run
  catches it and reports it with that system's ID and module. Nothing unwraps anything.

### Decision: how the default interval meets M1's one switch (T5, 2026-12-10)

**Options:** (a) a new switch of a debug run's own, with `ChecksStoreAccess` read off it - two names for one
thing while three lanes merge, and goal.md forbids a second switch; (b) a build symbol or an environment
read - ruled out by the design (no ambient state; a Release bench run must still be able to turn checks on);
(c) `CheckInterval` as `int?`, resolved from `ChecksStoreAccess` when the host passed nothing.
**Sources:** `src/Economicon.Sim/WorldBuilder.cs:116` (the switch as `m1-table-stores-hashing` shipped it:
"On unless the host says otherwise, so every test and every development run checks; a host turns it off for
the runs players get and the runs a budget is measured on"); `src/Economicon.Cli/EngineSuite.cs:39` (the bench
suite turns it off for every world it measures); `work/m2-invariants-bundles/progress.md`, T1, *What the
[waits] tasks must not foreclose* (the interval was left with no default until this task).
**Chosen:** (c). The whole "debug run" idea stays one `bool` a host sets, the interval stays a number a
scenario can pass, and the two meet in one expression. Recorded as questions.md A3.

### Decision: how a chunk's overflow is recognized and traced to its system (T5, 2026-12-10)

**Options:** (a) have the job scheduler mark or wrap a chunk's failure so the tick can tell a worker's
overflow from the caller's - a change to `Economicon.Core` for information the tick does not need; (b) catch
it where it already arrives: the scheduler rethrows the chunk's own exception to the thread that made the
call, which is inside the run of the system that scheduled the work, so the existing filter names that
system.
**Sources:** `src/Economicon.Core/Jobs/ChunkCall.cs:67-105` (a chunk's exception is kept, not swallowed, and
`Finish` rethrows the lowest-numbered failing chunk's with `ExceptionDispatchInfo.Throw`);
`src/Economicon.Core/Jobs/JobScheduler.cs:71` ("An exception a chunk throws is thrown here once every chunk
has ended, whichever thread the chunk ran on. When several chunks throw it is the lowest-numbered one's, so
the caller sees the same failure with any number of threads"); the test below, which puts the overflow on a
worker and reads the report.
**Chosen:** (b). Nothing in the engine changed for it. The report names the system that scheduled the job
rather than a thread number or a chunk index, which is the part of the world a reader has to go and look at,
and the lowest-numbered failing chunk rule means the same report with any number of threads.

**Tests** (each seen red first - the default ones as a build error on `int?`, the access ones as a missing
`InvariantDeclaration.Reads`, the chunk one on a system that scheduled nothing):

- `WorldInvariantDefaultTests`: `Build_WithNoCheckInterval_ChecksEveryTick`,
  `Advance_WithNoCheckInterval_ChecksTheRulesOnEveryTick` (ticks 0 to 4, read off the invariant),
  `Build_WithNoCheckIntervalAndTheStoreAccessCheckOff_NeverChecks` (a rule that throws on every check is
  never asked over 100 ticks), `Build_WithACheckIntervalAndTheStoreAccessCheckOff_ChecksAtThatInterval`
  (a scenario turning checks on in a measured run: ticks 0 and 7), and
  `Build_WithACheckIntervalOfZero_NeverChecksThoughTheStoreAccessCheckIsOn`. The same file runs in Debug (the
  fast gate) and in Release (the full gate and CI), which is the proof that the default does not depend on the
  build configuration.
- `EngineSuiteTests.Scenarios_ThatRunAWorld_BuildItToCheckNeitherStoreAccessNorItsRules`: the `diag-load` and
  `schedule-load` worlds `econ bench` measures have `CheckInterval` 0, read off the suite's own
  `DiagLoadCheckInterval` and `ScheduleLoadCheckInterval`.
- `WorldInvariantStoreAccessTests`: `Advance_WithARuleThatReadsTheStoreItDeclared_ChecksIt`,
  `Advance_WithARuleThatReadsAStoreItDidNotDeclare_FailsNamingTheRuleAndTheStore`,
  `Advance_WithARuleThatWritesTheStoreItDeclared_FailsNamingTheRuleAndTheStore`,
  `Build_WithARuleThatDeclaresAStoreNoModuleRegistered_FailsNamingTheRuleAndTheStore`, and
  `Advance_WithTheRulesCheckedAndWithThemOff_LeavesTheSameHashTrail` (100 ticks of a world with a store, a
  system that writes it and a rule that reads it, hashed every tick, with checks on and off: the same trail).
- `WorldOverflowTests.Advance_WithAChunkThatOverflowsOnAWorker_ReportsItAgainstTheSystemThatScheduledIt`,
  with 2 and 4 threads: the failure is `engine:overflow` with the scheduling system as its source, the
  module, tick 0, the `OverflowException` as the inner exception and `DMath`'s own message, and the job
  itself says the overflow happened on a worker and not on the tick's thread. Every thread of the scheduler
  takes a chunk before any of them finishes (`Economicon.Testing`'s `Rendezvous`), so a worker always runs
  one: the test does not depend on which thread wins a race.
- `WorldAllocationTests.Advance_CheckingARuleThatReadsTheStoreItDeclared_AllocatesNothing`: **0 bytes** over
  10,000 measured ticks with the rule's grants, its reads and the access check all in the tick.

Fast check: `GREEN in 14.7s` (build 4.6s, fast tests 8.1s, guard scan 2.0s). The job scheduler's own slow
cases still pass after the helper moved (`dotnet test tests/Economicon.Core.Tests --filter
"FullyQualifiedName~Run_SeveralChunksThrow"`: 8 of 8, the two `Slow` cases among them). Two render tests
(`On_ASmallTarget_Reports...`) failed once on a timing limit while the machine was busy and passed on the
next run; they are untouched by this task.

**Looked at, not only tested.** `tmp/t5/T5Probe` (git-ignored, throwaway, not committed) builds worlds through
the public API alone - a pack with a ledger store, a system that writes it and a rule that reads it - and
prints what comes out as JSON. Eight worlds, abridged:

```
{"what":"a world built with nothing said about checking","checksStoreAccess":true,"checkInterval":1,
 "checks":10,"checkedOnTicks":[0,1,2,3,4,5,6,7,8,9],"ticksRun":10,"failed":null}
{"what":"a measured run: the one switch off, nothing said about checking","checksStoreAccess":false,
 "checkInterval":0,"checks":0,"checkedOnTicks":[],"ticksRun":10,"failed":null}
{"what":"a measured run whose scenario turns checks on at 7","checksStoreAccess":false,"checkInterval":7,
 "checks":2,"checkedOnTicks":[0,7]}
{"what":"a rule that reads a store it did not declare","escaped":"InvariantThrewException: Invariant
 'probe:rows-agree' of module 'probe:pack' threw on tick 0: Invariant 'probe:rows-agree' reads store
 'probe:ledger' without declaring it: an invariant names every store it reads when it is declared."}
{"what":"a rule that writes the store it declared","escaped":"InvariantThrewException: Invariant
 'probe:rows-agree' of module 'probe:pack' threw on tick 0: Invariant 'probe:rows-agree' writes store
 'probe:ledger': an invariant reads the world and changes nothing, so that a run which checks its rules
 leaves the same world behind as a run which does not."}
{"what":"a rule the world breaks on tick 3","failed":{"tick":3,"broken":[{"invariant":"probe:rows-agree",
 "source":"probe:rows-agree","module":"probe:pack","tick":3,"message":"row 1 of the ledger holds -1 where
 row 0 holds 4"}],"inner":null},"ticksRun":3}
{"what":"a chunk that overflows on a worker thread","failed":{"tick":0,"broken":[{"invariant":
 "engine:overflow","source":"probe:posting","module":"probe:pack","tick":0,"message":"DMath Add overflowed:
 the exact sum is outside the range a long holds."}],"inner":"OverflowException"}}
{"what":"100 ticks with the rules checked and with them off","checkedInterval":1,"uncheckedInterval":0,
 "checkedHash":"94972FF7F3570A8E","uncheckedHash":"94972FF7F3570A8E","sameTrail":true}
```

The probe is a Release build, and the world it says nothing to checks every tick: the default follows the one
switch, not the configuration. A measured run checks nothing until its scenario asks for an interval, a rule
that reaches past what it declared is named along with the store it reached for, a worker's overflow is named
with the system that scheduled the work, and 100 ticks with the rules checked leave the same hashes as 100
ticks without them.

**Notes for review.**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: `WorldBuilder.CheckInterval` is now `int?` (a world
  built without one takes the debug run's default) and `InvariantDeclaration.Reads` is declared, the stores a
  rule says it reads. Both are what goal.md lists under *Owner files this goal may change*.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt` changed: `Rendezvous` moved here from
  `tests/Economicon.Core.Tests/Jobs` unchanged but for its namespace and visibility, because the Sim tests
  need it too to put a chunk's overflow on a worker thread without depending on a race. One copy, in the
  project both test suites already reference.
- `tests : test removed or renamed: Scenarios_ThatRunAWorld_BuildItNotToCheckStoreAccess`: renamed to
  `..._BuildItToCheckNeitherStoreAccessNorItsRules` and extended with the check interval, because this task
  makes the bench worlds' rule checking follow the same switch the test was already about.
- Two Sim tests were removed because this task changes the behavior they pinned:
  `WorldInvariantTests.Build_WithNoCheckInterval_GivesTheWorldAWorldThatNeverChecks` and
  `Advance_WithNoCheckInterval_ChecksNoInvariantEvenOneThatWouldFail`. goal.md planned for it ("Until the *On
  in debug runs* item lands, a world built without an interval does not check. That item sets the default"),
  and `WorldInvariantDefaultTests` now covers both sides: a world built without an interval checks every
  tick, and one built with the switch off or with an interval of 0 never checks.
- `tests/Economicon.Sim.Tests/WorldHost.cs` now hands its worlds no check interval unless a test asks for
  one, so the suite's worlds run on the shipped default - "every test run checks" is what the default is for.

**Follow-ups noticed** (none earns a task):

- A rule that spawned or removed an entity would be refused by the component's own write check, but the
  message would say "while no system is running" rather than naming the rule. `InvariantContext` hands an
  invariant no way to spawn, so nothing in the repo reaches it.
- `Rendezvous` is public in `Economicon.Testing` now. It is test support, like `Allocation` and `Golden`
  beside it, but it is the first member there that is only useful with a `JobScheduler`; if `Economicon.Testing`
  is ever split into a sim-facing and a host-facing half, this goes in the host-facing one.

## 2026-12-10 — T6: the budget scenario, `core-load` with ten rules checked every tick

`econ bench` has the goal's *Performance* scenario and the two scenarios it is read against, all three
beside plain `core-load` in one pass of the engine suite:

| Scenario | Rules registered | Debug-run switch | Checks | Budget |
|----------|------------------|------------------|--------|--------|
| `engine:core-load` (already there) | 0 | off | never | the epic's 4 / 6.9 / 13.9 ms |
| `engine:core-load-debug-run` | 0 | on | every tick | none; the row the next one is read against |
| `engine:core-load-invariants` | 10 | on | every tick | at most 10 % over `core-load-debug-run`'s median |
| `engine:core-load-invariants-off` | 10 | off | never | `core-load`'s own, and at most 10 % over its median |

They run in that order in one pass (`EngineSuite.Scenarios`), because each allowance is the difference
between two medians measured minutes apart on one machine.

**The shape of the ten rules.** `CoreLoadModule.FieldBoundInvariants` says how many invariants the module
registers over its own field store; the scenario asks for `ScenarioFieldBoundInvariants` (10) and plain
`core-load` asks for none. Each is an `InvariantDeclaration` of its own ID
(`engine:core-load-field-bound-0` to `-9`), declaring `Reads = [engine:core-load-field]`, and the ten share
one `CoreLoadFieldBound` check object: an invariant holds no state, and a failure is reported under the ID in
the context rather than under the object that checked. One check reads column 0 of the 65,536-row field store
once and walks every row, so a check tick reads 655,360 rows. The bound is the one the field pass itself
keeps - a row is halved and then grown by a draw under one, so it stays at or over zero and under two
(`CoreLoadFold`) - and a row outside it is reported with its row number, the store and the level. The ten are
registered by the module that makes the store, because a module cannot reach another module's store at build
time today (`ModuleBuilder` has no store lookup); a mod registers its rules over its own stores the same way.

**Measured on the owner's PC, Release, `econ bench engine --json`.** The clean pass below exited 0 with all
23 scenarios passing (processors 16-31, mask 0xFFFF0000, the agent job's CCD):

| Scenario | median | 99th pct | maximum | bytes | adds over | its median adds | allowed |
|----------|--------|----------|---------|-------|-----------|-----------------|---------|
| `core-load` | 1,988,000 ns | 2,265,200 ns | 2,653,500 ns | 0 | — | — | — |
| `core-load-debug-run` | 1,999,100 ns | 2,233,100 ns | 2,454,800 ns | 0 | — | — | — |
| `core-load-invariants` | 2,152,400 ns | 2,540,900 ns | 2,635,800 ns | 0 | `core-load-debug-run` | 153,300 ns (**7.7 %**) | 199,910 ns (10 %) |
| `core-load-invariants-off` | 1,993,300 ns | 2,264,600 ns | 2,399,900 ns | 0 | `core-load` | 5,300 ns (**0.3 %**) | 198,800 ns (10 %) |

The off row against plain `core-load` in that same pass: median **+0.27 %**, 99th percentile **-0.03 %** -
inside the regression tolerances the goal names (10 % median, 25 % 99th percentile), which is the third proof
that checks off cost one flag check a tick. All four worlds ended that pass at the same final state hash,
`0x6CF0D71E08FB928E`: a rule reads the world and changes nothing.

Seven consecutive quiet passes measured the ten rules at 134,200 / 138,300 / 138,800 / 141,900 / 142,900 /
144,400 / 153,300 ns added, which is **6.7 % to 7.7 %** of the row they are read against. Passes taken while
the owner's game and a QEMU VM ran beside them measured 15 % to 47 % and failed the allowance; in the worst
of those, 12 to 15 of the suite's 23 scenarios failed, `core-load` itself among them with 17 hitches, so the
pass says nothing about this scenario in particular. The check is the one serial piece of the tick - the
tick's own ten visit passes are split over eight worker threads, the check walks the field store on the tick
thread alone - so background load lands on it harder than on the scenario it is read against, and the
allowance, being a difference of two ~2 ms medians, carries both medians' noise. Judged as the goal says
(*Performance*: a miss is re-measured once the PC is quieter before it counts), the budget is met with about
a quarter of it to spare, and it stands unchanged.

### Decision: how the ten rules read the field store's rows (T6, 2026-12-10)
**Options:** (a) two signed comparisons a row, `level < Fixed64.Zero || level >= Bound`, which reads as the
rule is stated; (b) one unsigned comparison a row, `(ulong)level.Raw >= (ulong)Bound.Raw`, which catches both
ends at once because a negative raw value read unsigned is above every positive one.
**Sources:** the experiment is the scenario itself, `econ bench engine` in Release on the owner's PC: (a)
measured the ten rules at 257,500 ns a tick against an allowance of 197,590 ns, (b) at 146,600 ns in the
next pass and 134,200 to 153,300 ns over the seven quiet passes above. 655,360 rows a tick, so (a) is about
1.9 cycles a row and (b) about 0.9.
**Chosen:** (b). The rule it states is the same one - a `Fixed64` at or over zero and under two - and it is
the difference between a budget missed by a quarter and one met with a quarter to spare. The one line it
costs is the comment saying why the comparison is unsigned.

**Looked at, not only tested.** `econ bench engine --json` in Release, read through the report rather than
through a test: each of the three new scenarios carries its own median, 99th percentile, maximum, zero bytes,
its stored baseline, its 13 systems' times, its world's final state hash and six store hashes, and three
counts of its own - `invariants` (0, 10, 10), `checkInterval` (1, 1, 0) and `liveEntityCount` (100,000). The
counts are what say a variant really checked what its name claims: a world whose rules were not registered,
or one that was not checking them, shows there and not in its times.

**Baselines.** `engine:core-load-debug-run`, `engine:core-load-invariants` and
`engine:core-load-invariants-off` were recorded into `benchmarks/baselines.jsonl` with
`econ bench engine --record`, each the median of five runs on the owner's PC as `BaselineRecording` requires.
No existing baseline was touched: `--record` stores a run only where the missing baseline is the pass's one
failure, and the file grew by exactly three lines. Nine recording runs were needed for five storable ones,
because a pass that broke the 10 % allowance is not a pass a baseline may be taken from.

**Gates.** Fast check `GREEN in 24.0s` (build 13.9s, fast tests 7.9s, guard scan 2.2s). Full check
`GREEN in 322.7s` (build 7.9s, all tests 312.2s, guard scan 2.6s). The full check's first run was red on two
slow tests, both of which pass on their own and neither of which this task touches except the second:
`Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` exited 1 because the test
seeds one baseline per scenario of the suite and had none for the three new ones, which this task added to
it; `Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` measured 240 bytes in the full run and zero
on its own, which is another fixture's allocation reaching it.

**Notes for review.**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: `CoreLoadModule.FieldBoundInvariants`,
  `CoreLoadModule.FieldBoundId(int)` and `const ScenarioFieldBoundInvariants = 10` are declared, which is how
  a host asks the load for the goal's ten rules. `CoreLoadModule` is already public, as `econ bench` and a
  game repo's own scenarios build worlds from it.
- `benchmarks/baselines.jsonl` grew by three lines, the three new scenarios' first baselines for this PC. No
  line in it was rewritten.

**Follow-ups noticed** (none earns a task):

- The three new scenarios build their world through one nested `CoreLoadVariant`, while `core-load`'s and
  `command-load`'s own starts each build theirs in place. If a fifth variant is ever added, those two should
  move onto the same helper.
- `ModuleBuilder` has no way for one module to read another module's store, so a rule about `core-load`'s
  field store has to be registered by `core-load`'s own module. Nothing in the repo needs the other shape
  yet; a mod that wanted to state a rule about the base game's store would.
- The fast gate went red twice in this session on a timing limit, each time on the first run after a cold
  build and on a different test (`CoreLoadVisitTests` at 1.1 s, then
  `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread` at 1.4 s), and green on the next run with
  the same code. Both are untouched by this task. The fast tier's one-second limit is measured with the
  runtime still warming up on the first test to run.
- `Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` (from `main`, not this goal) measured 240
  bytes in a full run and zero on its own. Its fixture is not `[NonParallelizable]`, where every other
  allocation fixture in the repo is, so another fixture's bytes can land in its measurement.
- CI on this push: ubuntu, macOS and the NativeAOT job green; windows red on
  `ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame`, whose `dotnet build` of a
  game solution is stopped at its own one-minute timeout on the hosted runner, and `compare-trails` red
  behind it because the windows trail then never arrives. `main`'s own latest run (a56aa8e) is red on the
  same test with the same timeout, so it is not this goal's and the fix is not this task's to make: the
  timeout is a test's number in `tests/Economicon.Quality.Tests`, and raising it belongs to whoever owns that
  test. The three OS jobs and the hash comparison are a *Done when* item of this goal (item 4), so it has to
  be green before the goal is finished.


## T7 - Failed rules in `econ run` and `econ sweep` (2026-12-11)

`origin/main` with the run folder, the report and the sweep was already merged in at the head of this
branch (`6a1df96`, and `90c48f3` cleared the task's block), so nothing was merged here.

**The scenario's two settings.** `settings.checkInterval` and `settings.bundleLogLines`
(`src/Economicon.Cli/ScenarioSettings.cs`, `docs/formats/scenario-file.md`). The interval is read as
`int?`: a file naming a number gets it, 0 included, and a file silent about it leaves
`WorldBuilder.CheckInterval` null so the one debug-run switch decides (A3). The line count defaults to 100,
the number goal.md names under *Agents decide*. Both refuse a negative value naming the field and the value.
The reasoning and the names are A6.

**What the run does with a broken rule.** `ScenarioRun.AdvanceTick` catches `InvariantFailedException` ahead
of the catch-all, keeps the rules of that one check in a list of its own and flushes the log on that path as
the engine-error path already did (`src/Economicon.Cli/ScenarioRun.cs:255`). A broken rule is not an engine
error: `Errors` stays empty, `Passed` is false and `Finish` answers exit 1, which is also what a claim that
did not hold answers (design section 9). An overflow arrives through the same exception while checks are on,
so it needs no path of its own; with checks off it is still an `OverflowException` and still exit 3.

**What the report says.** Two sections, both in `docs/formats/report-file.md`:

- `invariants`: `interval` (what the world really checked at), `checks` (how many checks ran), `total`, and
  `registered`, every rule with its ID and its module in check order. Written whether a check ran or not: what
  a world is held to is a fact about the world.
- `brokenRules`: each rule with `invariant`, `source`, `module`, `tick` and `message`. For an overflow
  `invariant` is `engine:overflow` and `source` is the system it came out of, which is goal.md's "plus the
  system for an overflow".

`econ run --json` and the printed text carry a page of each with the total and the limit beside it, bounded by
the scenario's `pageSize` as the claims and the errors already were (A7).

**How many checks ran** is read off `World.ChecksRun`, a counter the world keeps, rather than worked out again
in the CLI from the interval and the tick count. Counted before the check runs, so the check that found a
broken rule is counted (`src/Economicon.Sim/World.cs:279`). Deriving it in the CLI would have restated the
tick's own rule in a second place, where a later change to when a check runs would make the report lie.

**A bug inside an invariant stays an engine error** (A2), and the report now names it: no system was running
when the check threw, so `ScenarioRun.Failures.cs`' `TheErrorOf` reads the invariant and its module off
`InvariantThrewException` instead of leaving the report's `system` field empty.

**Sweeps.** A world that broke a rule is counted among the failed worlds and not among the errored ones, so a
sweep whose only failures are broken rules exits 1 and one holding an engine error anywhere still exits 3
(`SweepTotals` needed no change: it counts a world as failed when it did not pass and as errored only when it
met an error). Each world's row gained `brokenRules` and `checks`, and the printed line names the first rule
the world broke, so the seed that breaks is found without opening that world's report.

`econ help --json`'s exit codes for `run` and `sweep` were reworded: 1 is now a claim that did not hold **or**
a broken rule, and 3 is a system **or an invariant** that threw.

**Evidence.** Fast check `GREEN in 32.9s` (build 13.5s, fast tests 15.3s, guard scan 4.0s). 19 new tests in
`tests/Economicon.Cli.Tests/RunInvariantTests.cs`, 3 in `WorldInvariantCheckTests` and 3 in
`SweepCommandTests`. The ones that carry the goal's items:
`Run_OfAScenarioWhoseRuleBreaks_ExitsOne_AndSaysWhichRuleBrokeAndWhen`,
`Report_OfARunWhoseRuleBroke_SaysFail_AndNamesTheRuleItsModuleTheTickAndTheMessage`,
`Run_OfAScenarioWhoseRuleBreaks_HoldsEveryLineWrittenBeforeTheFailure`,
`Run_OfASystemThatOverflowsWithChecksOn_ExitsOne_ReportingTheEnginesOverflowRuleAndTheSystem`,
`Run_OfASystemThatOverflowsWithChecksOff_ExitsThree_AsAnEngineError`,
`Run_OfAModuleWhoseInvariantThrows_ExitsThree_NamingTheInvariantAndItsModule`,
`Report_OfARun_ListsTheWorldsRulesWithTheirIdsAndModules_AndHowManyChecksRan`,
`Sweep_WhereOneWorldBreaksARule_ExitsOne_CountingItAmongTheFailedAndNotTheErrored` and
`Sweep_WhereOneWorldBreaksARuleAndAnotherThrows_ExitsThree`.

**Looked at, not only tested.** `econ run` of a four-tick `core-load` scenario with
`"checkInterval": 2, "bundleLogLines": 25` through the built binary, in a run folder of its own: the summary
read `"invariants":{"interval":2,"checks":2,...}` - the interval the file asked for and the two checks ticks 0
and 2 earned - and `report.json` carried both settings. The mod's own failing rule was run through the CLI's
entry point (`Program.Run`) with TestMod in the catalog, since the `econ` binary's catalog holds no mod: exit
1, and the report said

```json
"invariants": { "interval": 1, "checks": 4, "total": 1,
  "registered": [{ "invariant": "testmod:within-capacity", "module": "testmod:mod" }] },
"brokenRules": [{ "invariant": "testmod:within-capacity", "source": "testmod:within-capacity",
  "module": "testmod:mod", "tick": 3,
  "message": "the workshop built 4 widgets on tick 3, more than the 3 it has room for" }],
"errors": []
```

with the printed line `Rule 'testmod:within-capacity' of module 'testmod:mod' broke on tick 3: the workshop
built 4 widgets on tick 3, more than the 3 it has room for`, and `log.jsonl` ending on tick 3's own lines -
the failed tick's - which is the flush on this path. The throwaway harness that drove it lived in
git-ignored `tmp/t7/` and is not committed.

**Notes for review.**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: `World.ChecksRun` is declared, which is how
  `report.json` says how many checks a run made without the CLI redoing the tick's arithmetic.
- `src/Economicon.Cli/ScenarioRun.cs` was split: what a run makes of a tick that did not finish moved to
  `ScenarioRun.Failures.cs`, because the new list of broken rules took the file over the 400-line limit.

**Follow-ups noticed** (none earns a task):

- A scenario file cannot ask `engine:core-load` for its ten rules: `CoreLoadModule.FieldBoundInvariants` is an
  init property `econ bench` sets, and the scenario format has no per-module settings. So the engine's own
  shipped scenarios have no rules to list, and the mod's module is what proves the listing. A per-module
  settings block in the scenario format would be the shape, and nothing in the repo needs it yet.
- The fast gate went red three times in this session on the one-second limit, on 14, 6 and 6 eight-thread job,
  store and logging tests, a different set each time and none of them this task's; the suite took 60 to 90 s
  in those runs against 15.3 s in the green one. A QEMU VM, Steam and a game were on the PC at the time. The
  limit is measured per test with the agent job held below normal priority and off the game's cores, so a
  loaded machine fails tests that are nowhere near the limit when it is quiet. T6 recorded the same thing.

**What is left.** T8 and T9 stay blocked: they need the replay file, snapshot writing and the bounds-checked
binary reader, and none of that is on `main` yet (there is no `replay` verb in `Verbs.cs` and
`Economicon.Persistence` holds no code). Every task that needs nothing new now passes, so the goal waits on
those sibling lanes landing rather than on anything here.

## T8 - Failure bundles from `econ run` and `econ sweep` (2026-12-14)

`origin/main` with the replay, snapshot and bounds-checked byte reader work was merged in first (see the
merge note above), which is what unblocked this task. A run that fails in a tick now leaves one file beside
its report holding everything needed to look at that failure again, and each failed world of a sweep leaves
its own.

**The bundle's file layout and name** (acceptance 1). The file is `failure.ebun` in the run's own folder
(`RunFiles.Bundle`), beside `replay.erpl`, `log.jsonl`, `commands.ecmd` and `report.json`. It is written with
the binary format's own writer, `Economicon.Core`'s `ByteWriter`, through `FailureBundleWriter.Write`, and
read back with `ByteReader` through `FailureBundle.ReadFrom`. Little-endian; `u32 + bytes` is a byte count
then that many, which is how `ByteWriter` writes a string:

```
head, once, identity first so a refusal needs only the opening bytes
  bytes        "EBUN"
  u8           format version, 1
  u32          simulation version
  u32 + bytes  run ID (the folder's name)
  u32 + bytes  scenario, as pack:name
  u32 + bytes  failure kind: "invariant", "claim" or "error"
  i64          the tick it happened in
  u32 + bytes  the rule, the claim's selector or the system that failed
  u32 + bytes  where it was registered
  u32 + bytes  the module it belongs to
  u32 + bytes  what the failure said
  i64          how many lines the run's log held in all
then chunks to the end of the file, each
  u8           kind: 1 replay stretch, 2 snapshot stretch, 3 one log line, 4 one checkpoint,
               5 the difference a re-simulation found
  u32 + bytes  the chunk's bytes
```

Replay chunks joined in order are `replay.erpl` byte for byte; snapshot chunks joined in order are the bytes
a `SavedWorld` reads from; a log chunk is one line without its newline; a checkpoint chunk is an `i64` tick
and a `u64` hash; a difference chunk is an `i64` tick and two `u64` hashes, the run's then the
re-simulation's, written only where they parted. The writer copies the replay and the snapshot at 256 KiB a
chunk, a size of its own and not the caller's. The full format doc is `docs/formats/failure-bundle-file.md`,
beside the replay's; `docs/formats/report-file.md` and `sweep-report-file.md` gained the bundle each of them
now names.

**What changed.** `Economicon.Persistence` gained the format itself (`FailureBundleFormat`,
`FailureBundleWriter`, `FailureBundle`, `FailureBundleContents`, `BundledFailure`, `FailureBundleReadLimits`)
and `FileChunks`, which is the chunked copy both the writer and the reader use. `Economicon.Cli` gained
`ScenarioRun.Bundle.cs`, which picks the run's first failure (lowest tick; claims, then broken rules, then
errors on a tie), re-simulates the world before it and writes the file, plus `BundledRun` and
`RunReport.Bundle.cs` for what `report.json` says of it. The sweep carries each world's bundle through
`SweptWorld`, counts them in `SweepTotals.Bundled` and names them in each world row of the page.

**The world in the bundle is played again, not kept** (acceptance 3 and 4). `TheWorldBeforeTheFailure` builds
a fresh world from the run's own replay and plays exactly the ticks before the failing one, with
`ReplayWorldHost.ChecksRules = false` so a rule that broke is not broken a second time, then snapshots it. A
failure on tick 0 plays no ticks and bundles the world as built. The run itself keeps no snapshot, so a run
that never fails pays nothing: `_reSimulations` is 0 for a passing run and 1 for a failing one, and
`report.json` carries it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **green in 66.8 s** (build 29.0 s, fast tests 30.1 s,
guard scan 7.7 s). Key tests: `FailureBundleTests`
`ReadFrom_OfABundleOfAFailedRun_GivesBackEveryPartThatWasPutIn` reads the replay, the snapshot, the log lines
with their total and the hash trail back out of a written bundle, beside
`ReadFrom_OfABundleOfAFailureAtTickZero_HoldsTheWorldAsItWasBuilt` and
`ReadFrom_OfABundleWhoseRunWasNotReSimulatedAlike_SaysSoWithBothHashes`. `RunBundleTests`
`Run_OfAScenarioWhoseRuleBreaks_BundlesTheBrokenRuleWithTheRunItBelongsTo`,
`Run_OfAScenarioFailingAClaimBeforeItsRuleBroke_BundlesTheClaim_AndReportsBothFailures`,
`Report_OfARunWhoseRuleBroke_NamesTheBundleAndWhatItCost`,
`Run_OfAScenarioThatHeld_WritesNoBundle_AndReSimulatesNothing`,
`Run_OfAScenarioHashedEveryTick_BundlesTheWorldTheFailingTickWasHanded`,
`Run_OfAScenarioWhoseFirstTickBreaksItsRule_BundlesTheWorldAsItWasBuilt`,
`Run_OfAModuleThatDriftsOnItsSecondBuild_SaysSoInTheBundle_AndKeepsTheRunsOwnExitCode` (a test-only
`DriftingModule` whose system writes `context.Tick + offset` into a store, with a different offset on the
second build), and `SweepCommandTests`
`Sweep_WhoseWorldsFailedTheirClaims_BundlesEachOfThem_AndSaysSoInThePage`. 56 of 56 `Economicon.Cli.Tests`
fast tests pass.

**What was looked at through the CLI.** A throwaway scenario in git-ignored `tmp/t8-look/` claiming a state
hash of zeros at tick 2 of a 5-tick run: `econ run` printed `Ran 'look:breaks': 5 of 5 ticks of 11 systems,
seed 1. Fail.` with `Claim 'hash' at tick 2: expected 0000000000000000, was e4f564b215f1ab88`, and left a
3,304-byte `failure.ebun` beside the other four files, with `report.json` carrying
`"bundle": {"file": "failure.ebun", "milliseconds": 57, "reSimulations": 1, "checkpointsCompared": 2,
"difference": null}`. The same scenario with no claims left no `failure.ebun` at all and a bundle of
`{"file": null, "milliseconds": 0, "reSimulations": 0, ...}`. `econ sweep --seeds 1..3 --json` printed
`"totals":{"worlds":3,"passed":0,"failed":3,"errored":0,"bundled":3,"pass":false}` with `"bundle":
"failure.ebun"` on each listed world and `"worlds":{"total":3,"skipped":0,"limit":20}`, and all three
`seed-N/failure.ebun` files were on disk. The scratch folder was deleted afterwards.

**A red gate that was not this task's, fixed first** (`eb15d8ae`). The seven gamepad fixtures of
`Economicon.Platform.WindowAndInput.Tests` were red on this PC and green on CI: they read SDL's process-wide
device list, so the DualSense plugged into the owner's machine arrived in the input state beside the pad the
fixture injected. Each fixture now turns off the backends that read a real pad before its `App` starts SDL
(`OnlyInjectedPads`). It has to happen per `App` and not once per process, which a probe measured: disposing
the last `App` calls `SDL_Quit`, which clears every hint SDL holds, so a second `App` in one process lists
the DualSense again. 94 of 94 input tests pass with the controller still plugged in.

**Notes for review.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed: the bundle's own public surface
  (`FailureBundle`, `FailureBundleWriter`, `FailureBundleContents`, `BundledFailure`,
  `FailureBundleReadLimits`, `FailureBundleFormat`) is declared, which is the format a game or a tool reads a
  bundle with.
- `tests/Economicon.Cli.Tests/RunsFolder.cs` changed: its `Dispose` refused to delete a run folder holding a
  file it did not know, and `failure.ebun` is a new one.
- `tests/Economicon.Cli.Tests/RunReportTests.cs` changed: the report's field list gained `bundle`, which this
  task adds to `report.json`.
- A test was renamed: `Scenarios_ThatRunAWorld_BuildItNotToCheckStoreAccess` is gone because `ScenarioRun`
  now takes a `ModuleCatalog` rather than built modules (so the run and the re-simulation build the same
  modules from one list), and the behaviour it checked is covered where the catalog is handed over.

**Follow-ups noticed** (none earns a task):

- If a re-simulation throws rather than drifting - a module that fails only on its second build -
  `BundleTheFirstFailure` throws out of `Finish`, so the run reports an engine error instead of its own
  failure. Nothing in the repo reaches that: a module that throws on the second build and not the first does
  not exist, and the drift case acceptance 5 names is tested. Catching it and saying so in the bundle would
  be the shape.
- `FailureBundle.ReadFrom` reads the whole bundle, including every replay and snapshot byte, into memory. A
  reader that only wants the failure and the trail pays for the world too. T9 reads bundles from the CLI and
  is where a header-only read would pay off, if it needs one.

## T9 - `econ replay <bundle>`: the same failure, refused bundles, TestMod through the CLI (2026-12-14)

`econ replay` now takes a failure bundle where it takes a replay, tells the two apart by the four bytes a file
opens with, plays the bundled run again and says whether the same failure came back.
`src/Economicon.Cli/ReplayCommand.Bundle.cs` holds the playback; `Verbs.cs` carries the verb's text, its four
exit codes and `failure.ebun` in the format list; `docs/formats/failure-bundle-file.md` gained a *Playing one
back* section.

**What the verb answers.** `--json` opens with `matched`, carries the failure in the same six fields the bundle
holds (`kind`, `tick`, `rule`, `source`, `module`, `message`) with the run id and scenario beside them, and
closes with `ticks`, `checkpoints`, `checkpointsCompared`, `differed` and `milliseconds`. `differed` is null
where the failure came back and otherwise says what came back instead. Exit codes: 1 where a bundled broken
rule or claim came back (and 1 too where it did not come back, or came back differently), 3 where a bundled
engine error came back, 2 where the bundle was refused.

**Tests** (`tests/Economicon.Cli.Tests/ReplayBundleTests.cs`, `ReplayBundleRefusalTests.cs`):
`Replay_OfABundleOfABrokenRule_MeetsTheSameFailureAndFailsAsTheRunDid`, the same for a failed claim and for an
engine error (one test per failure kind), `Replay_FromTheBundledWorldInsteadOfTheRunsStart_MeetsTheSameFailure`,
`Replay_OfABundleWhoseFailureDoesNotComeBack_FailsSayingNothingFailedInstead`,
`Replay_OfABundleWhoseFailureComesBackDifferently_FailsSayingWhatItMetInstead`,
`Replay_OfABundleCutShort_IsRefusedNamingTheFileAndWhatRanOut` (two truncations),
`Replay_OfABundleOfAnotherEngineVersion_IsRefusedNamingBothVersions`,
`Replay_OfABundleOfAModuleTheCatalogLacks_IsRefusedNamingItAndItsVersion`, and in `HelpCommandTests`
`Help_WithJson_SaysReplayAlsoPlaysAFailureBundleBack` plus the format list's sixth entry.

### Decision: play a bundle back from the run's start or from the world it carries? (T9, 2026-12-14)
**Options:** (a) restore the bundle's snapshot and play the single tick that failed - fastest, and the tick it
plays is exactly the one the bundler re-simulated, but it is not the run, so a failure that depends on an
earlier tick's state would be proven only against a state the bundle already asserted; (b) rebuild from the
bundle's replay chunk and play the run's own ticks to the failure - the recorded commands of every tick, which
is what a replay is for, at the cost of re-playing the ticks before the failure (3 ticks in TestMod's scenario,
2 in the diagnostic one; both under 15 ms on this PC).
**Sources:** the experiment is in the repo. `Replay_FromTheBundledWorldInsteadOfTheRunsStart_MeetsTheSameFailure`
restores the snapshot into a `BundledWorld` of the same catalog, plays one tick, and asserts its broken rule has
the same tick, rule, module and message as the JSON the verb printed playing from the start. Both routes meet
the same failure, so the choice is about what the answer means, not about whether it works.
**Chosen:** (b), from the run's start. `matched` true then means the recorded run reproduces, which is the claim
a bug report needs; the snapshot stays what it is for, a world to look at. The run's check interval travels in
the bundle head because a replay does not record it, and a playback that checks rules on other ticks breaks a
different rule or none.

**Limits and the refusal code.** The CLI reads bundles with the format's default limits
(`FailureBundleReadLimits`: 256 MiB a bundle, 4 MiB a chunk, 150 MB a snapshot, 64 KiB a text field), through
the bounds-checked reader the format already had. Every refusal is exit **2**, the same code a replay this
build cannot read uses: not a bundle, another format version, cut short, over a limit, recorded on another
engine version, or recorded on another module list (including a module the catalog lacks, named with its
version). A refusal names the file and the byte it ran out at - `At byte 1944, reading chunk (Block): needs 134
bytes after its length, 52 left.` - and under `--json` prints `what`, `recorded` and `here`. Nothing a damaged
bundle can say leaves exit 0 behind.

**Where the fuzz and oversize tests live.** Criterion 3's fuzzing, oversize and bounded-allocation half is
proven at the reader, in `tests/Economicon.Persistence.Tests/FailureBundleFuzzTests.cs` and
`FailureBundleRefusalTests.cs`, not a second time at the CLI: `Economicon.Cli.Tests` has no CsCheck reference,
and because the CLI reads at the 256 MiB default, a CLI oversize test would have to write a 256 MiB file for
what a caller limit proves in bytes. The CLI's own share - every `ByteFormatException` becoming exit 2 with the
file named - is proven by the two truncation cases.

**What I looked at** (the real binary, not only the tests). A `diag:load` scenario with a false hash claim:
`econ run` exited 1 and wrote `commands.ecmd failure.ebun log.jsonl replay.erpl report.json`; `econ replay` of
that bundle with `--threads 1 --json` exited 1 with

```json
{"matched":true,"runId":"20261215-033612-f735b3","scenario":"test:bundles","kind":"claim","tick":1,"rule":"hash","source":"","module":"","message":"expected 0000000000000000, and the world held e4f564b215f1ab88","ticks":2,"checkpoints":2,"checkpointsCompared":1,"differed":null,"milliseconds":10}
```

the same without `--json` printed `Met the bundled failure again over 2 ticks, 1 of 2 checkpoints: claim 'hash'
at tick 1.` with the message under it, and the bundle cut to its first 2000 bytes exited 2 with the refusal
quoted above. `econ help --json` lists `failure.ebun` at format version 1 against
`docs/formats/failure-bundle-file.md`, and the verb's `takes` reads `<replay or bundle>`.

**TestMod end to end** (criterion 5). `Replay_OfABundleOfABrokenRule_MeetsTheSameFailureAndFailsAsTheRunDid`
runs TestMod's workshop scenario through `Program.Run` with TestMod in the catalog. The run exits 1 and its
`report.json` says

```json
"invariants":{"interval":1,"checks":4,"total":1,"registered":[{"invariant":"testmod:within-capacity","module":"testmod:mod"}]},
"brokenRules":[{"invariant":"testmod:within-capacity","source":"testmod:within-capacity","module":"testmod:mod","tick":3,"message":"the workshop built 4 widgets on tick 3, more than the 3 it has room for"}],
"errors":[],
"bundle":{"file":"failure.ebun","milliseconds":0,"reSimulations":1,"checkpointsCompared":1,"difference":null}
```

and `econ replay` of that bundle exits 1 with

```json
{"matched":true,"runId":"20261214-080000-942746","scenario":"test:bundles","kind":"invariant","tick":3,"rule":"testmod:within-capacity","source":"testmod:within-capacity","module":"testmod:mod","message":"the workshop built 4 widgets on tick 3, more than the 3 it has room for","ticks":3,"checkpoints":1,"checkpointsCompared":1,"differed":null,"milliseconds":0}
```

- the same rule, module, tick and message the run reported, this time out of a file a bug report can carry.

**Evidence.** `scripts/check.ps1` GREEN in 54.4s after the refusal tests and GREEN in 44.5s after the help and
doc change; `dotnet test tests/Economicon.Cli.Tests --filter ReplayBundleRefusalTests` 4 of 4, the same for
`HelpCommandTests` 30 of 30. The game repo built against this worktree: `../tradegame-game` on `main` at
`89dfc51` with `EngineRoot` pointed here, `scripts/check.ps1 -Full` GREEN in 12.7s, exit 0, and
`git status --porcelain` empty after it - no file in that repo changed.

**Notes for review.** This task added no new note. The four the check prints (a removed test of store access
at scenario build, and the declared public API of `Economicon.Persistence`, `Economicon.Sim` and
`Economicon.Testing`) are T8's and earlier, with their reasons above.

**Follow-ups noticed** (none earns a task):

- `TheBundledRun` copies the bundle's replay bytes (`bundle.Replay.ToArray()`) to hand `Replay.ReadFrom` a
  stream, because a replay is read from a stream and a bundle holds its replay as memory. The copy is bounded
  by the 64 MiB a replay chunk can hold and is freed when the playback ends; a read-only-memory stream over
  the bundle's own buffer would remove it.
- The verb reports `milliseconds` from the host clock, so on a busy PC the figure includes whatever else the
  machine was doing. It is a hint for a bug report, not a budget.

## Adversary round 1 (2026-12-15)

**Verdict: FIX FIRST.** One blocking finding, with the full gate green in the adversary's own worktree at
`cc2c4e93` (1,107.4 s) and CI run 49457891669 green on all five jobs (windows, ubuntu, macos, native-aot,
compare-trails).

### The blocking finding: a bundle's head tick is trusted (-> T10)

`ReplayCommand.Bundle.cs:83-88` takes the number of ticks to play straight from the bundle head's failure
tick, an untrusted `long`, and nothing bounds it. `FailureBundle.Reading.cs:78,112` reads `failure tick` and
`ticks run` with no cross-check between them or against the replay the bundle actually carries, and
`ReplayedRun.PlayUpTo` is not bounded by the recorded run's length. So a bundle whose tick field is damaged by
one bit is not refused: the verb simulates up to the claimed tick and then prints a *false* `differed`, which
reads as a determinism bug in the engine rather than a damaged file.

The adversary's probe rewrote only the head's kind and tick of a real 1,098-byte bundle of a 10-tick run,
leaving every chunk byte identical:

| forged tick | exit | time | what it printed |
|---|---|---|---|
| 5 (the real one) | 1 | 305 ms | matched, 6 ticks |
| 200,000 | 1 | 5,242 ms | `differed`, 200,001 ticks, 6 checkpoints compared |
| 2,000,000 | 1 | 56,145 ms | `differed`, 2,000,001 ticks, 6 checkpoints compared |
| 20,000,000 (kind `error`) | killed at 120 s | - | no output |

Time is linear in the claimed tick (~35,700 ticks/s on the owner's PC), so a flip of bit 40 of that field is
~8,700 hours of CPU. The `claim` kind is no safer: its clamp `long.Min(tick + 1, bundle.TicksRun)` takes its
bound from `ticksRun`, which is the same untrusted head. `FailureBundleFuzzTests` fuzzes only `ReadFrom`, so
the class of head fields that are *valid as bytes but inconsistent with each other* is untested, and
`ReplayBundleRefusalTests` covers only truncation, engine version and a missing module.

This is the *One command reproduces a failure* item's **Untrusted input** line ("Truncated, oversized and
fuzzed (CsCheck) bundles are refused with a clear error and the documented exit code, never with a crash or an
unbounded allocation"), so it earns a task rather than a follow-up: a bundle is untrusted input by the goal's
own words, and this is the goal's own use of it. **T10** added.

### Findings recorded as follow-ups (the goal's own use does not reach them)

- `econ run`'s printed summary and `--json` never name the bundle; only `report.json` does, so an agent has to
  open a file to learn a bundle exists. Worth a line of output in a later goal.
- `BundleTheFirstFailure` has no boundary of its own and `Program.Dispatch` has no top-level catch, so a throw
  at bundle time (a message over the 64 KiB head limit, a replay over `MaxReplayBytes`) would leave a stack
  trace instead of exit 3. Unreachable today: IDs cap at 128 characters and no mod can yet ship a failure
  message that large.
- `TheLastOfTheLog` allocates `new string[bundleLogLines]` eagerly with no cap on the scenario setting, so a
  silly setting is an out-of-memory at bundle time - the same shape as the existing `hitchLimit`.
- Two surviving mutations in `ScenarioRun.Bundle.cs`: `TheEarlierOf`'s `<` -> `<=` (line 152), whose only
  effect is which of several claims failing in the *same* tick the head names, and dropping
  `long.Min(failure.Tick, TicksRun)` (line 55), which is defensive code for an input the CLI already refuses
  ("'assertions[0].tick' is 50, and the run's ticks are 0 to 9"). Neither is reachable from the CLI.
- A per-invariant interval would mean rewriting `Invariants.Check` and `World.CheckTheRulesAt`; one global
  `CheckInterval` is baked into both. A new failure kind is cheap (the head's kind is a string, deliberately).

### Findings the record answers rather than changes

- The adversary read the `engine:schedule-load` record above as overstating the overflow handler's cost at
  "exactly 1.000"; its own `--against` pass measured 1.051 (interval 1.025-1.074, 11,800 -> 12,400 ns). Both
  are faithful records of their own runs and both are far inside the suite's tolerance and the scenario's
  1 ms budget; the figure is run-to-run spread on a PC with other lanes building, not an overstatement. The
  second measurement is recorded here beside the first so the owner sees the range.
- The bundle keeps the run's *last* log lines, so for a failed claim that does not stop the run they can come
  from after the failure. goal.md asks for "the last log lines", which is what it does.
- A failed-claim bundle's replay never re-judges the claim (`met is null && played.FirstDifference is null`
  stands in for it), so `matched:true` for a claim is a state match rather than a re-judgement. That is A9's
  recorded choice, taken because a bundle carries no scenario to judge a claim by.

## T10 - Refuse a bundle whose head disagrees with the run it carries (2026-12-15)

The adversary's one blocking finding: `econ replay` took the ticks to play from the head's `failure tick`, an
untrusted number that travels *beside* the run rather than inside it. A bundle out of a bug report with that
one field rewritten to 2,000,000 simulated 2,000,001 ticks (56 s) and printed `differed` - a forged number
reported as a difference in the run - and at 20,000,000 it never came back.

### The rules the reader now holds to

`FailureBundle.Read` cross-checks the head's own numbers before a chunk is read
(`RefuseAHeadAtOddsWithItself`, `FailureBundle.Reading.cs`). Each is what the writer always produces:

- `failure tick` is not negative: a run has no tick before 0.
- `ticks run` is not negative: that is no run.
- `failure tick <= ticks run`: a run cannot fail at a tick it never reached.
- for a kind other than `claim`, `failure tick == ticks run`: a broken rule or an engine error stops the tick
  it is in, so `TicksRun` (`_world.Tick`, `ScenarioRun.cs:103`) is still the failing tick, never one past it.
  A failed claim is the exception - it does not stop the run, so its tick can be any earlier tick.

Each refusal is a `ByteFormatException` whose `What` is the field and whose message names both numbers, so the
CLI exits 2 as it does for any damaged bundle.

### Why at read and not at playback

A reader is the only place that sees the head and the run together, and it sees them before anything is
simulated. The CLI is not the only reader - a mod or a later tool that opens a bundle gets the same guarantee
without repeating the checks - and the attack the adversary ran left every chunk byte identical, so nothing
downstream of the head could have caught it. Playback still carries a second bound (below), but a check there
alone would mean every future caller of `ReplayedRun` re-deriving what a valid head looks like.

### Decision: where to bound a forged failing tick (T10, 2026-12-15)

**Options:**
- **A, cross-check the head at read.** Costs nothing: both numbers are already parsed. Keeps replay-format
  knowledge out of the bundle reader. Catches the adversary's exact attack.
- **B, parse the whole replay at bundle read and check the head against it.** Would also catch a head that
  disagrees with the *chunks*, but copies the command log a second time on every bundle read and duplicates
  replay-format knowledge in the bundle reader. Strictly more work than A for the attack at hand.
- **C, bound playback inside `ReplayedRun`.** Defence in depth: whatever a caller asks for, a playback stops
  at the run the replay recorded. Does not catch a forged head on its own (a caller may never play).
**Sources:** measured in this session, not from memory. A run that fails at tick 3 with the default checkpoint
interval of 100 checkpoints only tick 0, so "ticks run must not exceed the ticks the carried replay recorded"
(T10's acceptance wording) refuses *valid* bundles; and a bundle written by `econ run` of a scenario whose
rule breaks at tick 3 reads back `tick=3 ticksRun=3`, not `ticksRun - 1` (also visible in `Bundles.cs`:
`BrokenRule.Tick` 2, `TicksRun` 2). Both of T10's numeric claims were wrong; the rules above are what the
writer actually guarantees.
**Chosen:** A and C. A is the refusal the goal asks for and costs nothing; C makes it impossible for any
future caller to play past the recording even if a head slips through. B buys nothing A does not.

`ReplayedRun.PlayUpTo` now throws `ArgumentOutOfRangeException` past
`_checkpoints[^1].Tick + _checkpointInterval` (`TicksTheRecordingHolds`). The bound is the last checkpoint
plus the interval, not `Ticks - 1`, because `PlayTicks`' whole purpose is to re-simulate the failing tick,
which was never hashed - with interval 1 the needed bound is exactly one tick past the last checkpoint.

### Evidence

- `fix: refuse a failure bundle whose head disagrees with its run` (63ea76bb): five tests in
  `FailureBundleRefusalTests` - a negative failure tick, a negative ticks run, a failure past the ticks the run
  ran, a run that carried on past a broken rule and past an engine error (`[TestCase]` each), and a claim on an
  earlier tick still reading back. `Bundles.BytesOf` gained an overload taking the failure and ticks run so a
  test writes a disagreeing head without patching bytes.
- `fix: stop a playback at the ticks its replay recorded` (47af60fc): `PlayTicks` past the recording refuses
  without playing a tick; `PlayTicks` to exactly the recording's bound still plays, which is the failing tick
  a bundle replay must re-simulate.
- `test: refuse a forged failing tick in a real bundle at once` (9c945baa): the adversary's probe as a test.
  A bundle `econ run` wrote, with only the head's failing tick rewritten (200,000, and `long.MaxValue - 1`),
  is refused with exit 2 in 139 ms for both cases, output empty, never `differed`, bounded at 10 s in the test.
- `test: fuzz the numbers in a bundle's head, not only its bytes` (82b6b9f7): 1,000 generated heads (every
  kind, both numbers drawn half from around the run and half from the whole `long` range). Measured
  83-100 reads against 900-917 refusals over three runs, so both sides are real; each read bounded at 1 s and
  at 8 KiB allocated. Those bounds are measured, not guessed: after one warm-up read, every case allocated
  2,064-2,448 bytes (the first read of a process pays 134,080 for the read path itself) and the whole sample
  runs in 134 ms.
- Fast check GREEN in 54.3 s; the four "Notes for review" are the pre-existing ones with reasons above.

### Looked at it through the CLI

`econ run tmp/t10/claim.json` (a `diag:load` scenario with a hash claim failing at tick 3) wrote a bundle;
`econ replay` of it as written printed `matched:true ... ticks:4` and exit 0. With byte 59 rewritten - the
head's failing tick, where the documented layout puts it - the same bundle gave:

```
Cannot read '...forged-200k.ebun': The failure bundle's failure tick is 200000, and it says the run ran
6 ticks, so the run never reached that tick.                                           exit=2
Cannot read '...forged-max.ebun': The failure bundle's failure tick is 9223372036854775806, and it says the
run ran 6 ticks, so the run never reached that tick.                                   exit=2
```

No simulation, no `differed`, no `ticks` count out of a forged number. (The wall time of those commands is
`dotnet run`'s own startup; the refusal itself is the 139 ms the in-process test measures.)

### A bug the playback bound introduced, caught by reading the diff

The first bound refused a replay with no checkpoints outright, and a run whose *very first* tick failed has
exactly that: a checkpoint is written as a tick closes (`ScenarioRun.AdvanceTick` returns before
`RecordTheHash` on either failure path), so the run that broke its rule in tick 0 hashed nothing at all. Its
bundle still asks for tick 0 to be played, so the bound turned a legitimate bug report into an
`ArgumentOutOfRangeException` out of `econ replay`. The bound now reads the empty trail as a last checkpoint
of -1, which leaves exactly the unhashed ticks after it playable, the same slack it gives any other run.
Two tests, both red before the fix: `PlayTicks_OnAReplayOfARunThatFailedInItsFirstTick_PlaysThatTick`
(Persistence) and `Replay_OfABundleOfARunThatFailedInItsFirstTick_MeetsTheSameFailure` (CLI, a workshop with
no room at all, which breaks on its first widget: `matched:true`, tick 0, 0 checkpoints, exit 1 - reverting
the bound gives `matched:false` and a difference).

`check.ps1 -Full` on the finished task: GREEN in 729.0 s (build 37.6 s, tests (all) 682.1 s, guard scan
9.3 s), with the same four notes for review the branch already carries and no new ones. Every red of the fast check
seen on this branch was contention, not a defect: unrelated fast tests ran over the 3 s limit while the full
gate had the machine (three sim tests once, `Draw_AFontAModReplaces_...` twice at 4.0-4.2 s), and each time
the same check was green on a quiet machine (52.6 s, then 32.9 s). That font fixture runs in 118 ms on its
own, so nothing about it is near the budget; it is a fast test that loses the CPU, which is what the owner's
3 s limit over a 1 s target already allows for.

### Follow-ups noticed

- `ReplayCommand.Bundle.cs:83-88` still derives its ticks from the head; it is now safe because the head is
  checked at read, but a comment there pointing at the reader's rules would save the next reader the trip.

## Adversary round 2 (2026-12-15)

**Verdict: FIX FIRST.** Round 2 confirmed round 1's fix against the attack round 1 ran, and found that the
fix is incomplete one step further out. The fast check was green in the adversary's worktree (32.9 s, the four
pre-existing notes, one unrelated timing flake on the first run: `NoTestFileButTheSampleDataPacksOwn_NamesOne`
at 3.3 s against the 3 s limit, green on the re-run). This was the second round, so by the finish-goal rule no
task is added: the finding goes to the owner with the summary.

### What round 2 confirmed (round 1's fix holds where round 1 attacked)

- Reverting the `RefuseAHeadAtOddsWithItself` call turns 6 persistence tests red plus both CLI cases of
  `Replay_OfABundleWhoseFailingTickWasForged_IsRefusedAtOnceNamingTheField`.
- Neutering the playback bound turns `PlayTicks_PastTheTicksTheRecordingHolds_RefusesWithoutPlayingATick` red.
- Restoring the pre-fix empty-trail expression (as in `bc254fca`) turns both first-tick regression tests red,
  so the bound did not re-break a run that fails in its very first tick.
- Round 1's own probe shape - a real `econ run` bundle with only the head's failing tick rewritten to 200,000
  and to `long.MaxValue - 1` - is refused with exit 2 naming the field, empty output, 148 ms for three cases,
  no `differed`.
- Forged claim bundles (tick and ticks run both 5, 50, 101 on a failed-claim run) give no false `matched:true`.
- The departure from T10's literal wording is sound and evidenced: the writer really does produce
  `failure tick == ticks run` for a non-claim kind (`ScenarioRun.cs:103`), and the literal bound against the
  replay's checkpoints would refuse valid bundles.

### The remaining finding: a head whose *both* numbers are forged together (for the owner)

`RefuseAHeadAtOddsWithItself` (`FailureBundle.Reading.cs:79`) checks the head's two numbers against each
other and never against the run the bundle carries. A bundle whose `failure tick` **and** `ticks run` are
rewritten to the same large value satisfies every rule (both non-negative, `tick <= ticksRun`, equality for a
non-claim kind) and is read. `ReplayedRun.PlayTicks` then stops the playback at the ticks the recording holds,
so the denial of service round 1 found is genuinely gone (10 ms, not 56 s), but its
`ArgumentOutOfRangeException` is caught by `TheFailureMet`'s `catch (Exception failure)`
(`ReplayCommand.Bundle.cs:74-80`) and reported as the *replayed run's* engine error: `econ replay` prints
`"kind":"error"` with the engine's internal message (`... (Parameter 'last')`) in the user-facing `message`
field, a `differed` line, and exits 1 instead of the 2 a damaged bundle gets. Measured at HEAD (`8b5fac71`)
with a real bundle of the workshop scenario, every chunk byte identical, both numbers rewritten to 200,000 and
2,000,000: exit 1 in 10 ms each.

The goal's *Untrusted input* line asks that a fuzzed bundle be "refused with a clear error and the documented
exit code"; this class is neither refused nor given exit 2. The head fuzzer generates exactly this class
(`ANumberInAHead` draws tick and ticks run independently) and passes it, because the fuzz test only reads a
bundle and never plays one.

Either of two fixes would close it, both small: cross-check the head against the carried replay in
`ReplayCommand.TheBundledRun`, where both are in hand, and throw `ByteFormatException` (that path already
exits 2); or narrow `TheFailureMet`'s blanket catch so a bound from `ReplayedRun` reaches the damaged-bundle
path instead of being reported as the run's own failure. The second is the smaller change and also covers
every bound added to `ReplayedRun` later. Round 2's probe test belongs with it.

### Round 2's non-blocking notes

- `TicksTheRecordingHolds` grants up to one checkpoint interval of slack (101 ticks by default), so a modest
  consistent forgery is still simulated past the recording. Harmless here - any later tick re-breaks the run's
  rule - but a reader-side cross-check would not need the slack.
- The playback bound is derived from the replay's own checkpoint interval, itself untrusted and allowed up to
  16,777,216, so a bundle whose *chunk* bytes are also edited could widen the bound. Nothing in the repo
  reaches it; it is where this hardening would go next.
- `TheFailureMet`'s blanket `catch (Exception)` turns any engine-side argument error during playback into a
  reported engine error of the run. The finding above is one instance of it.
