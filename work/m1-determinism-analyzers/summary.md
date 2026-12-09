# Build checks for same-everywhere code

## For the owner
**What changed for you:**
- The build now rejects code that could differ between PCs
- Six known causes are checked, in the engine and in mods alike
- Log messages are written for you and take no memory while playing

**Before you merge:**
- Needs you: the Windows build server fails about two runs in three, on its own slowness
- Please re-run that one job, or approve a follow-up that takes the slowness out
- Only you can edit the written rules agents follow; they still say these six are checked by eye

## Details

**What was built.** A new `Economicon.Analyzers` project carries the six determinism rules, three refusals of its
source generator - all nine are build errors - and the generator itself,
and `quality/Economicon.props` hands it to every project that sets a tier, in this repo and in any repo that
imports the shared settings.

| ID | Rule | Tiers |
|----|------|-------|
| `ECON0100` | `float`/`double`/`Half` in state or arithmetic, including floating point held inside another type | L only |
| `ECON0101` | enumeration of `Dictionary`/`HashSet` and their concurrent, immutable and frozen families | L and A |
| `ECON0102` | mutable static state | L and A |
| `ECON0103` | `async` in sim code | L and A |
| `ECON0104` | `GetHashCode()` of a string or an object in logic | L and A |
| `ECON0105` | culture-dependent parsing, formatting and text comparison | L and A |
| `ECON0110` | a log method's value is of a type a log line cannot hold | wherever `[LogMessage]` is used |
| `ECON0111` | a log method's declaration is not one the build can write | wherever `[LogMessage]` is used |
| `ECON0112` | a log method's template does not match its values | wherever `[LogMessage]` is used |

`[LogMessage]` on a partial static method makes the build write the body as a call to
`JsonLinesLogger.Write(LogLevel, string, params ReadOnlySpan<LogValue>)`, so a log line with values allocates
nothing. Every log method in `src/` and in `testmods/TestMod` now goes through it; no `[LoggerMessage]` method
remains.

**How to see it working.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full` — the whole gate, including the slow tests that build real
  fixture projects through the shared settings and read the IDs out of the build output.
- `dotnet test tests/Economicon.Analyzers.Tests` — 267 fast tests: each rule's breaking source and the same
  intent written the allowed way, per tier.
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine` — `engine:diag-load` against its
  stored baseline.
- `dotnet build testmods/TestMod -p:EmitCompilerGeneratedFiles=true` then read
  `obj/.../TestMod.Workshop.LogMessages.g.cs` — the body the build wrote for a mod.
- `dotnet run -c Release --project src/Economicon.Cli -- diag --runs tmp/x` — the generated line in a real run.

**Adversary verdict: SHIP (round 2), with nothing disagreed with.** Round 1 was FIX FIRST with two blocking
findings, which became T8 (`ECON0100` could not see floating point held inside `Vector3` and its kind) and T9
(a log method inside a non-partial type made the generator write a broken file). Round 2 re-checked both with
real builds and found them fixed, planted four mutations that the test project caught, and found no
suppression, loosened budget, re-recorded baseline or removed test anywhere in the two fixes. Its own
`check.ps1 -Full` was green. Its one correction to the records (what a compiler-emitted reference assembly
really strips) is applied in progress.md.

**Assumptions made (A entries in questions.md) — any of these can be reversed.**
- A1: proof that needs the owner's PC, the build server or the game repo is recorded as output in progress.md.
- A2: the rules are tested by compiling source in memory, plus real builds in the slow tier.
- A3: `ECON0100` covers `float`, `double` and `Half`, and leaves `decimal` alone (exact, and not used here).
- A4: a log method is a static partial method whose first parameter is the logger to write to.
- A5: a `char` reaches a line as its code point, which is what the typed call already writes.
- A6: floating point hidden inside another type is rejected too, as far as the build can see inside it.

**Decision records in progress.md, one line each.**
- T1: the analyzer project builds as `netstandard2.0` (what editors and the compiler load) under the shared settings.
- T1: `quality/Economicon.props` hands the analyzers over as a `ProjectReference` with an `EconomiconAnalyzersAssembly` hook for the built-file form.
- T1: a rule learns the project's tier from a build property made visible to the compiler, not from the tier stamp.
- T1: the IDs for all six rules, none reusing `ECON0001`.
- T1: fast tests compile in memory, with a warm-up that keeps the compiler's one-time cost off them.
- T2: what `ECON0100` catches and its presentation boundary, designed against `Fixed64.Display.cs`.
- T2: how a new rule's first run is kept off the fast tests.
- T3: what the `GetHashCode()` rule catches and its boundary.
- T3: what the culture rule catches and its boundary.
- T3: operation actions for a call-site rule, against T2's one pass per document.
- T4: what counts as enumeration of `Dictionary`/`HashSet`, and what is in and out.
- T4: one rule over nine operation kinds, against a syntax walk.
- T5: what counts as mutable static state, and what stays allowed.
- T5: `DMath`'s five lookup tables become `ImmutableArray`, rather than the rule allowing a private array.
- T6: our own `[LogMessage]` attribute rather than `[LoggerMessage]`, whose package ships its own generator.
- T6: the shape of the generated code.
- T6: the generated source, the guard, and whether the compiler analyses generated source as hand-written.
- T7: the engine's own `[LoggerMessage]` methods move to the generator.
- T8: how `ECON0100` sees floating point a type holds without naming it (a field walk, with the framework's hidden float-bearing value types named), measured against four alternatives.

**Measured numbers.**
- `econ bench engine` on the owner's PC (Ryzen 9 9950X3D, Release, the agent job's 16 cores): exit 0,
  5 of 5 scenarios passed, no baseline re-recorded. `engine:diag-load` median 58,400 ns (1.7 % faster than
  the baseline the old method recorded), 99th percentile 73,000 ns, maximum 188,300 ns, 0 hitches, 0 bytes,
  against a budget of 200 µs / 400 µs / 2 ms.
- Zero bytes proved from both sides: `TypedLogMessageTests` (every value type the call accepts) and
  `WorkshopTests.RunTick_AfterWarmUp_AllocatesNothing` (a mod's generated call, 1,000 ticks after 100).
- The gates' cost, before the goal against after: fast 6.1s → 10.0s, `-Full` 78.8s → 94.6s. Most of it is
  this goal's own tests, not the rules' cost to a build; seconds, not minutes.
- `../tradegame-game`'s own gate forwarded to this worktree: `GREEN in 6.1s`, exit 0, with no file changed in
  that repo. That the analyzers really reached the game's compiler was read off its Release compiler command
  line (`/analyzer:...artifacts\Economicon.Analyzers.dll`).

**Notes for review in the `-Full` output (23), with their reasons.**
- `quality/Economicon.props:56,68` — `IsAotCompatible` turned off for the analyzer project alone, because a
  compiler extension targets `netstandard2.0` where ahead-of-time analysis does not apply (`RS1041`). The
  owner approved these exact three lines, Q2.
- `quality/Packages.props:21` — `Microsoft.CodeAnalysis.CSharp` 5.0.0, the compiler package the analyzer
  project needs. `quality/Packages.props` is an owner file this goal grants.
- Fourteen `ConfigureGeneratedCodeAnalysis` / `// <auto-generated/>` lines across the six analyzers, the
  generator and three tests — the guard reads these as "switches off analysis", but they turn checking *on*
  for tool-written code, which is the opposite. Q1: the owner loosened the guards for every goal instead of
  granting an exception, so these are listed, not failures.
- `quality/Economicon.props`, `quality/Packages.props` changed (quality settings) and
  `src/Economicon.Core/PublicAPI.Unshipped.txt` changed (the declared public API) — the three owner files
  goal.md grants, and nothing else.

**No question is parked.** Q1 and Q2 were both answered by the owner on 2026-12-09.

**Follow-ups this goal leaves.**
- `.claude/rules/determinism.md` still presents the six as review-only, and names `ConcurrentDictionary`
  beside `Dictionary`/`HashSet` where the design does not. Only the owner can edit that file.
- `JsonLinesLogger.Write`'s XML doc still points a reader to "a log method the logging package generates".
- A `char` reaches a line as its code point (A5); a later goal that wants `{Letter}` adds a `LogValue`
  conversion from `char`, which goal.md *Out* forbids here.
- The generated file is one per declaring type, so a goal with hundreds of log methods would split the pipeline.
- `dict.Keys.CopyTo(array, 0)` is outside `ECON0101`'s boundary and is also the only way to get the keys out,
  so an author who then forgets to sort reintroduces hash order with a clean build.
- Culture calls past `ECON0105`'s edge and silent: `Array.Sort(string[])`, `List<string>.Sort()`,
  `string.Join` over numbers, `StringBuilder.Append(long)`. `InvariantGlobalization` in the shared settings is
  what makes these safe at run time; a game that turns it off loses the cover with no build error.
- `ECON0102` reports any `static readonly` of a class it has no immutability promise for; a narrower
  structural check is the recorded alternative.
- `Economicon.Analyzers` has one output path per checkout shared by Debug and Release, so the two
  configurations overwrite one another's copy and re-link on every flip.
- Integer SIMD (`Vector128<long>`) is not reported; design §5 leaves it to review and tests, and goal.md *Out*.
- Tier L state that reaches floating point only through a *reference* compiled in a tier-less assembly is not
  reported, by the walk's recorded boundary; any tier L read of that float is caught.
- A float-bearing value type from a hand-authored reference assembly that the named list does not hold passes
  silently, with no way for the rule to tell it from a clean struct.
- A member whose declared type holds floating point reports twice (the declaration and the return).
- A seventh rule has to be added in three places, which the release-notes file's comment already says.
- Shipping the rules to mods as a package is M6; a C# mod gets them today by importing the shared settings.
- The slow fixture-build tests each spawn `dotnet build`, which on a two-core hosted Windows runner can keep
  the next test host from connecting inside vstest's 90 s limit (three times across the branch's runs).
  Running those tests in one project, or serialising the suite's test hosts, would take the flake out of CI.

**Status: needs owner, on CI alone.** `pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch, on the
owner's PC: `GREEN in 167.9s` (build 16.8s, tests (all) 149.4s, guard scan 1.7s), exit 0, with the 23 notes
above; the adversary's own `-Full` in its own worktree was green too. On CI at the branch head
(`8b28ad9`, run `48297856428`; the only commits after it are this summary and the status lines) `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` are green and
`check (windows-latest)` fails. Every Windows failure on this branch — four of the six runs since T9, the
other two green on the same code — is the same `vstest.console process failed to connect to testhost process
after 90 seconds` under runner slowness, with no assertion, no `error ECON` and no `error CS` anywhere in the
log: the slow fixture-build tests each spawn `dotnet build`, which starves the next test host on a two-core
hosted runner. The goal's last *Done when* item asks for all four jobs green, so that item is unmet and the
goal comes to the owner as **needs owner** on it alone. Round 2 may add no tasks and `gh run rerun` is outside
the commands an agent may run, so the choice is the owner's: re-run the Windows job, or approve a follow-up
that raises `VSTEST_CONNECTION_TIMEOUT` for the CI step, gathers the fixture-build tests into one project, or
serialises the suite's test hosts.
