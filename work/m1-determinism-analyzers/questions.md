# Questions for the owner

## A1 (plan, 2026-12-08): Proof that needs your PC, the build server or the game repo is recorded output
**Question:** Three *Done when* items cannot be proven by a test in the suite: the `diag-load` numbers against
the baseline on the owner's PC, the gate in `../tradegame-game`, and CI green on the goal branch. What counts
as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1 for
the wiring, T7 for the finished branch), as both M0 goals, `m1-measurement` (its A2) and `m1-fixed-math` (its
A1) did. (b) Tests in the suite that shell out to another repo, to the owner's hardware or to the CI API:
they would fail or be skipped on any other machine, and a skipped test is a weakened check.
**Chosen:** (a). The recorded output names the machine, the command and the run, which is what the owner's own
check reads (goal.md *How the owner will check it*).
**To change it later:** nothing in the engine; the evidence would move from progress.md into a test project
that needs the owner's hardware.

## A2 (plan, 2026-12-08): The rules are tested by compiling source in memory, and by real builds in the slow tier
**Question:** The usual way to test a Roslyn analyzer is `Microsoft.CodeAnalysis.Testing`, which goal.md does
not grant (it grants `Microsoft.CodeAnalysis.CSharp` and `Microsoft.CodeAnalysis.Analyzers` only, and a
package is the owner's decision). How are the six rules and the generator tested?
**Options:** (a) Fast tests compile a source string in memory with the compiler package the goal grants and
read the diagnostics the analyzer reported, one test per construct; slow tests build a fixture project through
the shared build settings with `dotnet build` and read the error IDs out of the build output, which is what
*Done when* "In every tier build" asks for. The repo already has that slow machinery and uses it for the
banned-symbol lists (`tests/Economicon.Quality.Tests`: `FixtureProject`, `DotnetBuild`, `SimBannedCallTests`).
(b) Park a question for `Microsoft.CodeAnalysis.Testing` and wait: it would add a package for test convenience
alone, and still would not prove the rule reaches a real build.
**Chosen:** (a). It needs no package beyond the grant, keeps each construct's test in the fast tier (under 1 s,
`.claude/rules/tests.md`), and keeps one real build per rule as the proof that the shared settings carry it.
**To change it later:** the fast tests' harness would be replaced; the slow build tests would stand unchanged.

## Q1 (T1, 2026-12-08): May the build check stop treating one compiler instruction as a cheat?
**Decision:** Fix the one build check that mistakes "check tool-written code too" for "switch checking off"?
**Why it matters:** Until it is fixed, none of the six same-everywhere checks can be written at all, so this
goal cannot be built. The same check also blocks the part that writes your log messages for you.
**Choices:**
- **Narrow it to what it means** (recommended): one line in the gate script stops matching the two
  instructions that turn checking on, and still catches every real attempt to switch checking off.
- **Approve it case by case**: you approve each exact line as an exception. Works today, breaks the next time
  the line is reworded, and the part that writes log messages would need many more approvals.
- **Leave it as it is**: the six checks cannot be built, and this goal and the rest of this part of the
  roadmap stop here.
**Recommendation:** Narrowing it keeps the protection it was written for and unblocks both halves of the goal
in one go, instead of a growing list of hand-approved lines.
**Question:** The guard scan in `scripts/check.ps1` rejects any added `.cs` line matching
`<auto-?generated|GeneratedCode|#\s*nullable\s+disable` ("switches off analysis or nullability"). Every
Roslyn analyzer is required by `RS1025` to call `AnalysisContext.ConfigureGeneratedCodeAnalysis(...)`, whose
method name and flags enum both contain the literal `GeneratedCode`. How should the two be reconciled?
**Context:**
- `scripts/check.ps1:156` holds the pattern; `quality/approved-exceptions.txt` is the only way to exempt a
  line, and neither file can ever be granted to a goal (`quality/protected-paths.txt:6` for the exception
  list, `:14` for `scripts/`).
- `RS1025` is on by default and is an error here under `TreatWarningsAsErrors`. Measured this session: with
  `AsyncInSimCodeAnalyzer` present and no such call, `dotnet build src/Economicon.Analyzers` fails with
  `error RS1025: Configure generated code analysis` (at `AsyncInSimCodeAnalyzer.cs(44,53)`). Removing
  `<EnforceExtendedAnalyzerRules>` does not silence it; it only adds
  `error RS1036: ... should specify the property '<EnforceExtendedAnalyzerRules>true</EnforceExtendedAnalyzerRules>'`.
- With the call present, the build is clean and the rule works (a tier L fixture build fails with
  `error ECON0103`), but the guard scan reports two violations:
  `src/Economicon.Analyzers/AsyncInSimCodeAnalyzer.cs : switches off analysis or nullability:
  +context.ConfigureGeneratedCodeAnalysis(`.
- The call cannot be written without the literal: C# identifiers cannot be split across lines, and a `using`
  alias cannot rename a method. Spelling it with a Unicode escape would dodge the guard rather than satisfy
  it, so it was not done.
- The same guard will block T6: the log generator has to emit an `<auto-generated` header and
  `[GeneratedCode]` attribute, which live inside string literals in its own `.cs` source (goal.md *Risks*,
  "Generated code and the guard"). An exact-line exception per emitted line does not scale there.
- What the guard is for is still served by a narrower pattern: what makes the compiler skip analysis is the
  `[GeneratedCode]` attribute and an `<auto-generated` header on hand-written source, not an API name.
**Options:**
- (a) **Narrow the pattern** in `scripts/check.ps1:156` from `GeneratedCode` to `GeneratedCodeAttribute|\[GeneratedCode`,
  leaving `<auto-?generated` and the nullability clause as they are. `ConfigureGeneratedCodeAnalysis` and
  `GeneratedCodeAnalysisFlags` stop matching; `[GeneratedCode]` and `[GeneratedCodeAttribute]` still do. T6's
  emitted `<auto-generated` header inside a string literal would still be flagged, so that part of T6 needs
  either a second narrowing (for example requiring the header at the start of a line) or an exception.
- (b) **Approve the exact lines** in `quality/approved-exceptions.txt`. The call would be concentrated in one
  shared place so one entry covers all six rules, for example
  `src/Economicon.Analyzers/DeterminismRule.cs|+context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);`
  Exact-line matching means any rewording or reformatting of that line fails the gate again, and T6 needs
  more entries.
- (c) **Leave both as they are**: the six rules cannot be written, and T1 to T7 stay blocked.
**Answer:** Owner, 2026-12-09: the guards were loosened for every goal instead. Generated-code wording, settings lines and the like are now allowed with a one-line reason in progress.md; the gate lists them as notes for review, not failures. Write the call as the analyzer rules require, and the generator's header as it must be; no exception or guard change is needed.

## Q2 (T1, 2026-12-08): Should every build stop printing two warnings about the new checks project?
**Decision:** Let the shared build settings skip one setting for the checks project, to clear two warnings?
**Why it matters:** As soon as the checks project is part of the build, every build, yours and a game's,
prints two warnings saying a setting does not apply to it. Nothing fails and nothing is slower, but your
builds stop being warning-free. It is not happening on the branch today, because the first attempt at the
groundwork was taken back out; it will the moment it goes back in.
**Choices:**
- **Skip the setting for that one project** (recommended): three lines in the shared settings, and every
  build goes back to no warnings. The setting still applies to everything that ships in a game.
- **Leave the warnings**: nothing to change, and the two warnings stay in every build from now on.
**Recommendation:** The setting describes code that ships inside a game; the checks project runs inside the
build tool and never ships, so the warning has nothing to tell you and can only train you to ignore warnings.
**Question:** `quality/Economicon.props` sets `<IsAotCompatible>true</IsAotCompatible>` for every project
(design principle 8). `Economicon.Analyzers` must target netstandard2.0 (RS1041, T1's decision record), where
that setting is unsupported, so every build emits `warning NETSDK1210` twice. Should the shared settings not
set it for that project?
**Context:**
- Measured this session: the repo is at `0 Warning(s)` today. With the analyzer project in the build,
  `dotnet build Economicon.slnx` reported `2 Warning(s)`, both `NETSDK1210`, and so did `dotnet build` in
  `../tradegame-game` against this worktree. The attempt was reverted for an unrelated reason (progress.md,
  T1), so the warnings are gone with it and will return with the project.
- The warning is correct and has no effect: ahead-of-time analysis cannot run on netstandard2.0, and the
  analyzer assembly runs inside the compiler and never ships in a game.
- Everything that passes the build guards was tried and measured: multi-targeting `netstandard2.0;net10.0`
  leaves the warning (T1's decision record), and targeting net10.0 is a build error (RS1041).
- The exact fix, measured this session in `quality/Economicon.props` and then reverted, takes
  `dotnet build Economicon.slnx` to `0 Warning(s)` and the fixture build to zero `NETSDK1210` lines:

  ```xml
  <PropertyGroup Condition="'$(MSBuildProjectName)' == 'Economicon.Analyzers'">
    <IsAotCompatible></IsAotCompatible>
  </PropertyGroup>
  ```

- It is parked rather than done because the build guards reject any added line naming `IsAotCompatible` even
  in a granted file (`scripts/check.ps1:161`), and because it is outside what goal.md grants that file for
  (the analyzer reference). Nothing is blocked by it: the warnings never fail a gate.
**Options:**
- (a) Add the three lines above to `quality/Economicon.props`, with the exception recorded in
  `quality/approved-exceptions.txt` for the one added line that names the setting. Narrowest change, keeps
  the setting for every assembly that ships, and the condition names one project so nothing else can lose it.
- (b) Leave it. Two `NETSDK1210` warnings in every build of the engine and of every game built on it.
- (c) Set the property per target framework in the shared settings, as the warning itself suggests
  (`<IsAotCompatible Condition="$([MSBuild]::IsTargetFrameworkCompatible('$(TargetFramework)', 'net8.0'))">true</IsAotCompatible>`).
  Measured not to work from `Directory.Build.props`: `$(TargetFramework)` there is still the shared settings'
  own `net10.0`, because a project overrides it later, so the condition is true for the analyzer project too.
**Answer:** Owner, 2026-12-09: yes, option (a), without an exceptions entry: quality/ files are now open to agents (reason in progress.md, listed as a note for review). Add the three lines for the analyzer project only.

## A3 (T2, 2026-12-09): The inexact-fraction check covers three number kinds, and leaves the exact one alone
**Question:** Design section 5 names `float` and `double`. The framework has a third IEEE-754 binary
floating-point type, `System.Half`, and a fourth number type people often group with them, `decimal`. Which
does `ECON0100` cover?
**Options:** (a) `float`, `double` and `Half`, not `decimal`. `Half` is binary16 and rounds exactly as the
other two do, so leaving it out would be a hole the rule cannot see rather than a boundary it reports; one
line covers it. `decimal` is base-10 and its arithmetic is specified by the language rather than by the
hardware's floating-point unit, and `src/Economicon.Core/ChromeTrace.cs:54` already uses one on purpose, to
scale a tick count exactly without a float and without overflowing a `long`. (b) `float` and `double` only,
the design's exact words: `Half` would then pass silently. (c) Those three and `decimal`: `ChromeTrace` would
have to be rewritten, and banning the one exact fraction type in the framework would push code back towards
`long` arithmetic that overflows, which is what that file avoids. `decimal` is also not one of the six rules
(goal.md *Out*).
**Chosen:** (a), with a test for each: `Half` is reported, `decimal` is not.
**To change it later:** one line in `src/Economicon.Analyzers/FloatingPointType.cs` and its test. Adding
`decimal` would also mean rewriting `ChromeTrace`'s scaling and would be a seventh rule, which this goal's
scope excludes.

## A4 (T6, 2026-12-09): A log method is a static method whose first value is the log to write to
**Question:** The logging package's attribute finds its logger anywhere — a parameter in any position, a
field, a primary constructor parameter. What shape does a log method have here?
**Options:** (a) `static partial void Name(JsonLinesLogger logger, ...)`: the logger is the first parameter
and nothing else. One shape to learn, one shape to generate, and it is the shape the engine's existing calls
already have (`src/Economicon.Cli/DiagLoad.cs:106`). (b) The package's shape: a logger found by searching the
parameters, then the fields, then the primary constructor. Three places a reader has to check to know what a
method writes to, and three paths in the generator, for a convenience no code in the repo needs.
(c) Instance methods on a type holding a logger field, as well. Not refused on principle, just not built: no
code in the repo wants one, and a static method with the logger passed in is reachable from anywhere.
**Chosen:** (a), with a build error (`ECON0111`) naming what is wrong for every other shape: not static, not
partial, already implemented, not returning void, no logger, a logger that is not first, a value passed by
reference, a generic method, a method on a generic type, an extension method and a local function. Tests for
all of them.
**To change it later:** the generator would learn where else a logger can come from, and the refusals for the
shapes it then accepts would go. Nothing already written would have to change: today's shape stays valid.

## A5 (T6, 2026-12-09): A letter in a log line is written as its number, as the typed call already writes it
**Question:** A log line holds whatever converts to `LogValue` on its own, which the compiler is asked rather
than told. That makes `char` acceptable, and a `char` converts through `long`, so `'q'` is written as `113`.
Should the generator refuse a `char` instead?
**Options:** (a) Accept exactly what the typed call accepts, `char` included, and say so. The generator's job
is to write the call an author could have written by hand; refusing a value the hand-written call takes would
make the two disagree, and goal.md's *Out* forbids adding value types to the call. (b) Refuse `char` as a
special case: a rule the typed call does not have, in the generator alone, which an author would meet only by
hitting it.
**Chosen:** (a). The test that writes one value of every accepted type reads the `113` back out of the line,
so the behaviour is recorded rather than implied.
**To change it later:** a `LogValue` conversion from `char` that writes the letter, one line in
`src/Economicon.Core/LogValue.cs` and its test; every generated call would then write letters with no change
to the generator.

## A6 (T8, 2026-12-09): Fractions hidden inside another kind of value are rejected too, where the build can see them
**Question:** The check rejected a fraction only where the code wrote the word for one. A value that carries
fractions inside it without saying so (a position, a rotation, a game's own small bundle of numbers) went
through. How far should the check look inside a value, given that a build cannot always see inside one?
**Options:** (a) Look through a value's parts as deep as they go, and name the handful of the framework's own
fraction-carrying values the build is never shown the inside of. Measured this session: a build is shown the
public parts of a position or a rotation, and is shown nothing at all of the inside of a time span, a unique
id, or any of the engine's own values another part of the engine compiled. (b) Reject every value the build
cannot see inside. Measured: that is time spans, unique ids, dates and the engine's own prices and ids, so
the engine and the test mod would need the check switched off on nearly every line, which this work is not
allowed to do. (c) Keep a list of the framework values known to carry no fractions and reject the rest: the
list would never be finished, and a game that used one it missed would be stuck with an error it cannot
answer. (d) Judge a value the build cannot see inside by what it offers publicly: measured, that rejects
time spans and big whole numbers, which carry no fractions at all.
**Chosen:** (a), with a test for each kind: positions, rotations, matrices, a game's own bundle, a value that
inherits fractions, and one compiled in a part of the game the check does not run in. Where the check stops
looking, it says so and rejects the line instead of letting it through.
**To change it later:** the question lives in one file of the checks project with its own tests; (b) and (c)
would also mean deciding what the engine and a mod may still hold, which is what rules them out today.
