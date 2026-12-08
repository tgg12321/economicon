# Questions for the owner

## A1 (plan, 2026-12-05): A repeatable test proves the check catches changes to what games and mods can use
**Question:** How is "check.ps1 exits 1 and names the difference" proven for an added, removed and changed
public member, when a test must not edit the worktree it runs in?
**Options:** (a) A slow-tier test copies the repo to a scratch folder, edits `Economicon.Core` there and runs
the real `scripts/check.ps1` on the copy. Proves the whole chain (golden test, fast tier, gate output) and
stays repeatable; costs several gate runs in the slow tier. (b) Do the edit by hand once and paste the output
into progress.md. Cheap, but nothing re-proves it later. (c) Only unit-test the listing. Fast, but would pass
even if the golden test were not wired into the gate, which is what goal.md's *Approach* rejects.
**Chosen:** (a), as task T7, with fast unit tests of the listing in T6. It must fit the 90 s slow-tier budget
together with the banned-call builds; if it cannot, that becomes a question for the owner, not a looser budget.
**To change it later:** Replace T7's test with a recorded manual run; nothing else depends on it.

## A2 (plan, 2026-12-05): Proof that can't be a test is recorded as commands and their output, for you to repeat
**Question:** Three *Done when* items cannot be proven by a test in the suite: `tradegame-game` builds (a
sibling repo that CI does not have), CI green on the goal branch (GitHub), and the 6 s fast gate on the
owner's PC. What counts as proof?
**Options:** (a) Run the exact commands from goal.md and record their output and the CI run URL in
progress.md (T1, T8, T9). (b) Add tests that reach into the sibling repo or call GitHub: they would fail on
CI runners and for anyone without that checkout.
**Chosen:** (a). The owner can repeat every one of them from *How the owner will check it*.
**To change it later:** Nothing to redo; a later goal could add a CI job that checks out `tradegame-game`.

## A3 (T1, 2026-12-05): Each engine part's strictness label comes from a fixed list, so a typo fails the build
**Question:** What type is the tier in `[SimAssembly]`: a string or an enum, and what are the enum members
called?
**Options:** (a) A string, `[SimAssembly("L")]`: simplest to generate, but any text builds and every reader
must validate it. (b) A public enum `SimTier { L, A }` emitted as a literal: an unknown tier fails the compile
(measured: `error CS0117: 'SimTier' does not contain a definition for 'X'`), and the member names have to equal
the `<EconomiconSimTier>` values. (c) An enum with longer names (`Lockstep`, `Authority`): needs a mapping in
`quality/Economicon.props` from the property value to the member name.
**Chosen:** (b). Full record in progress.md (T1). `SimTier` and `SimAssemblyAttribute` are new public API of
`Economicon.Core`.
**To change it later:** Rename the members or switch to a string in `SimTier.cs`, `SimAssemblyAttribute.cs` and
the one item in `quality/Economicon.props`; update the two stamp tests, whatever `econ info --json` prints
(T2) and the API golden file (T6).

## A4 (T2, 2026-12-05): The engine describes itself in one compact line, the same shape for every part
**Question:** What does `econ info --json` look like beyond the fields goal.md lists, and how does it show an
assembly with no tier?
**Options:** (a) One compact line, camelCase names, `assemblies` an array of `{name, tier}` in a fixed order,
`"tier": null` for no tier: every entry has the same two keys, so a reader never has to test for a missing
one. (b) Leave `tier` out when there is none: shorter, but two entry shapes. (c) An object keyed by assembly
name: no fixed order to rely on once it is parsed. (d) Indented output: easier on the eye, but the visibility
rule asks for compact output by default.
**Chosen:** (a): `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`.
**To change it later:** Rename or reshape the two records in `src/Economicon.Cli` (`EngineDescription`,
`EngineAssembly`) and the expected line in `InfoCommandTests`. The NativeAOT job compares two outputs with
each other, not with a stored copy, so it needs no change.

## A5 (T2, 2026-12-05): The engine's info command rejects options it doesn't know instead of ignoring them
**Question:** What should `econ info` do with an argument it does not know (`econ info --jsno`, `econ info
--json extra`)? Before this task every extra argument was ignored and it exited 0.
**Options:** (a) Exit 2 with a usage line on stderr and nothing on stdout: design section 9 calls 2 "usage
error", and a script that mistypes `--json` finds out at once instead of parsing human text. (b) Keep ignoring
them: no behaviour change, but a typo silently changes the output format.
**Chosen:** (a). `econ` with no arguments still prints the `info` text and exits 0, as before.
**To change it later:** One `case` in `Program.Run` and one test with two cases.

## A6 (T3, 2026-12-05): The shipping version is switched on only when publishing, so everyday builds stay simple
**Question:** Is NativeAOT switched on in `Economicon.Cli.csproj` or only on the publish command, and where
does the spike run when Windows has no C++ build tools?
**Options:** (a) `-p:PublishAot=true` on the command line: no project change, a plain build downloads no
native compiler, and `dotnet publish` without the flag stays a regular-runtime publish. (b)
`<PublishAot>true</PublishAot>` in the project, which the Microsoft docs prefer because it also switches on
build-time analysis: measured, every plain build then restores the ILCompiler packages and every publish of
`econ` is NativeAOT. For the place: a Linux container on the owner's PC (Docker is installed), or a CI runner
through a job added to `.github/workflows/ci.yml` one task early.
**Chosen:** (a), because `econ` already has the build-time analysis through `IsAotCompatible` and design
section 12 says releases ship on the regular runtime, with NativeAOT only a CI check. The spike ran in the
`mcr.microsoft.com/dotnet/sdk:10.0-aot` container, which proves Linux x64 only. Full record in progress.md (T3).
**To change it later:** Add the one property to `Economicon.Cli.csproj` and drop the flag from T8's CI job.
Installing the "Desktop development with C++" workload would let the same command run on Windows itself.

## A7 (T4, 2026-12-05): Tests that run real builds get their own project and build inside the repo
**Question:** Where do the tests that run builds live, and where do they build?
**Options:** For the tests: (a) a new project `tests/Economicon.Quality.Tests`, named for what it tests
(`quality/`, later the gate), costing about 0.4 s on the fast gate (3.2 s before, 3.5 to 4.0 s after, budget
6 s) although it runs no fast test; (b) inside `Economicon.Core.Tests`, no new project, but Core's tests would
own a build harness used for things that are not Core. For the builds: (c) projects written under the repo's
git-ignored `tmp/quality-tests/`, so they get the repo's real settings with no wiring of their own, at the
price of builds writing inside the worktree; (d) the OS temp folder with a written `Directory.Build.props`,
which keeps the worktree untouched but has the test write the wiring it should prove and loses `global.json`.
**Chosen:** (a) and (c). Full record in progress.md (T4).
**To change it later:** Move the eight files into another test project and drop one line from
`Economicon.slnx`; or change the one path in `ScratchFolder.Create` and write the two import files there.

## A8 (T4, 2026-12-05): The slow tests may use two standard tools on Linux and Mac to stop stuck builds
**Question:** May the slow tier need `perl` (Linux and macOS only) and `pwsh` to run?
**Options:** (a) Yes. On Unix a build is started through `perl` so that it leads its own process group, and a
timed-out build is stopped by killing that group; the timeout test's fixture runs a `pwsh` script. Both are on
GitHub's Linux and macOS runners, `pwsh` already runs the gate, and nothing changes on Windows. (b) Only .NET:
`Process.Kill(entireProcessTree: true)` on every platform. That is what hung the macOS CI job (progress.md,
T4, *The macOS hang*). (c) Kill only the `dotnet` process: needs nothing, leaves the build's children running.
**Chosen:** (a). A machine without `perl` fails the three build tests with "cannot start perl", not silently.
**To change it later:** Two places in `DotnetBuild` (`StartInfoFor`, `StopWithItsChildren`). When the engine
moves to a .NET version whose tree kill is safe on macOS, both can go back to the one-line tree kill; the
timeout test already proves the result on all three OSes.

## Q1 (T6, 2026-12-05): A test tool now needs a paid licence or a yearly exemption: what do we do?
**Decision:** Use an older free version, declare an exemption, or drop the tool?
**Why it matters:** The tool started failing every build until the project declares a paid sponsorship or a free exemption renewed yearly.
**Choices:**
- **Use the last free version** (recommended): No fee and no renewal date; the tool gets no updates until this is revisited.
- **Declare an exemption or sponsor**: Stays current, but it's a claim about income only you can make, renewed yearly or every build fails.
- **Skip the tool**: A small hand-written comparison instead; departs from the goal's plan and the testing rules.
**Recommendation:** It changes no rules and has no date on which every build suddenly breaks.
**Question:** `Verify.NUnit` 33.8.0 (the version in `quality/Packages.props`) fails every build that references
it with `SponsorCheck error SC021: No license specified` until the repo declares a sponsorship or an exemption.
Which declaration applies to Economicon, or should the golden test not use that version?
**Context:** Adding `<PackageReference Include="Verify.NUnit" />` to
`tests/Economicon.Core.Tests/Economicon.Core.Tests.csproj` gave SC021 from
`~/.nuget/packages/verify/33.8.0/buildTransitive/Verify.targets(188,5)`; the reference was reverted. Verify's
`docs/maintenance-fee.md` (opened this session): "Every version released after 1 September 2026 is covered";
organisations using it "in revenue-generating activities, with an annual gross revenue of at least US$10,000"
pay (US$5 a month under 40 employees); exempt are individuals, "Open source projects that do not generate
revenue" and organisations under US$10,000. "A build that references a Verify package needs exactly one of the
declarations below; without one it fails with SC021." An exemption carries an end month at most 12 months
out, and "Once the month has passed, the build fails until the claim is renewed." The page tells a repo to set
the property once in its own `Directory.Build.props`; it does not say an engine's declaration covers a game
repo, so each game repo would declare for itself, and a game that is sold is revenue. The package itself is
still MIT. On NuGet the last stable release before the fee is `Verify.NUnit` 32.0.1 (33.0.0-beta.3 was
published 2026-08-31, beta.4 on 2026-09-02). Not tried: 32.0.1 under .NET 10 and NUnit 5.0.0 (the guard hook
refused the scratch `Directory.Build.props` a probe needs, and I did not work around it). What is already in
place and needs none of this: the lister and its 22 fast tests (`PublicApiListing`, commit `66d478e`).
**Options:**
1. *Recommended: pin `Verify.NUnit` to 32.0.1 in `quality/Packages.props`* (one changed line in an owner file
   this goal does not grant). Keeps goal.md's decision and the tests rule as written, makes no claim about
   revenue, and has no date on which every repo's gate turns red. Cost: no Verify updates until this is
   revisited, and it has to be shown to work with NUnit 5 and .NET 10.
2. *Declare what applies*, for example `<Verify_SponsorshipExemption>OpenSource</Verify_SponsorshipExemption>`
   with `<Verify_SponsorshipExemptionUntil>2027-11</Verify_SponsorshipExemptionUntil>`, or a sponsor account,
   in `Directory.Build.props` or `quality/Economicon.props` (owner files, not granted). Stays on current
   Verify. Cost: it is a statement about the project's revenue only you can make, it must be renewed at least
   yearly or the build fails, and each game repo needs its own.
3. *Do not use Verify for this golden file*: the test compares the listing with the committed
   `.verified.txt` itself and writes a `.received.txt` on a mismatch (about 30 lines, no package). The file
   stays a guarded golden file. Cost: departs from goal.md (*Decisions already made*) and
   `.claude/rules/tests.md`, and the question returns with the first serialized-format golden test.
I did not use `Verify_SponsorshipLicenseIgnored`: it builds, but its own message says the build is then in
breach of the package licence.
**Answer:** Option 1, decided on 2026-12-05 by the orchestrating Claude session under the owner's delegation of that day, not by the owner himself (he asked that work not halt on a question; he can reverse it). `quality/Packages.props` on `main` now pins `Verify.NUnit` 32.0.1 (commit `06add30`, merged into this branch). Evidence, from a scratch project outside the repo with NUnit 5.0.0, NUnit3TestAdapter 6.4.0 and Microsoft.NET.Test.Sdk 18.12.0 on net10.0: 33.8.0 fails the build with SC021; 32.0.1 builds, a `Verifier.Verify` test fails with no `.verified.txt`, and passes once the received file is accepted; both 32.0.1 nuspecs declare `MIT` and its build files contain no sponsor check. Option 2 was not taken because it is a statement about revenue only the owner can make. Use Verify as goal.md says; do not edit `quality/Packages.props` on this branch.

## A9 (T6, 2026-12-05): Accepted three side effects of the chosen test tool (the tool was later removed)
**Question:** Referencing `Verify.NUnit` 32.0.1 changes three build settings of the test project that
references it, through the package's own build files. Accept them, or undo them in the project file?
**Options:** What the package does, read from `~/.nuget/packages/verify/32.0.1/build/Verify.props` and
`verify.nunit/32.0.1/build/Verify.NUnit.props` and measured with `dotnet msbuild -getProperty` on
`tests/Economicon.Core.Tests` (against `tests/Economicon.Cli.Tests`, which has no Verify): (1) `Deterministic`
is `false` (`true` elsewhere) and `DeterministicSourcePaths` is `false`; (2) `NoWarn` gains `CA2255` (module
initializer in a library); (3) `NUnit.Framework`, `NUnit`, `VerifyNUnit`, `VerifyTests` and static
`VerifyNUnit.Verifier` become global usings, which made the `using NUnit.Framework;` in every test file an
IDE0005 build error. (a) Accept 1 and 2, undo only the one using that breaks the build. (b) Also set
`Deterministic` back to `true` in the project file: one line, but the package's files do not say why it is switched off,
and nothing here needs a reproducible test binary. (c) Also take `CA2255` back out of `NoWarn`:
needs a line naming `NoWarn` in a project file, which the guard scan reserves for the owner.
**Chosen:** (a). `Economicon.Core.Tests.csproj` has `<Using Remove="NUnit.Framework" />`, so test files keep
naming their usings as the other two test projects do. Settings 1 and 2 reach only the test assembly of a
project that references Verify; no source project and no sim assembly is touched, and the test project has no
module initializer for CA2255 to miss. They come with the package the goal chose; flagged here because a
package is loosening a rule and the guard scan cannot see it.
**To change it later:** For 1, add `<Deterministic>true</Deterministic>` to each test project that references
Verify and re-run its golden tests. For 2, the owner removes `CA2255` from `NoWarn` in such a project (or in
`quality/Economicon.Tests.props`, after the package import). For 3, delete the `Using Remove` line and the
`using NUnit.Framework;` lines in that project.

## A10 (T7, 2026-12-05): The feature-list check is tried with an addition, a removal and a change, each undone
**Question:** Which public members does the gate test add, remove and change in its scratch copy, and how
often does it run the gate?
**Options:** For the members: (a) add a constant to `EngineInfo` (the task names it), and remove or change
whatever compiles: only `SimTier.A` is used by no compiled code today (`EngineInfo.Name`,
`ContractVersion`, the attribute's constructor and `Tier`, and `SimTier.L` are all used by `econ`, the tier
stamp or a test), so removing anything else fails the copy's build and the gate would be red without the
golden test ever running; (b) first add a probe member to the source and to the golden file in the copy, then
remove or change that: independent of what `Economicon.Core` holds, but the test would edit the golden file
it is meant to leave untouched and need two more gate runs. For the runs: (c) every case runs the gate with
its change and again after putting it back, six runs, about 39.5 s; (d) only the first case checks the revert,
four runs, about 26 s, and the other two would rely on test order for their "it was green before".
**Chosen:** (a) and (c). `SimTier.A` is removed in one case and given the value 2 in another (a constant's
value is part of what a caller compiles against, and the listing shows it). Each case requires the golden
test's name in the gate's output, so a red run from a broken build cannot pass.
**To change it later:** The three `[TestCase]` lines and the four text constants above them in
`PublicApiGateTests`. Dropping to four runs is the same method without its second `CheckAsync` for two cases.

## Q3 (T13, 2026-12-05): Should a wrongly set-up project fail with a clear message, not a confusing one?
**Decision:** Add a clear error for projects that ask for the engine's strict rules without linking to the engine?
**Why it matters:** Such a project already fails, but with a confusing message. A clear one helps game makers and modders; it means a check in the settings every game shares.
**Choices:**
- **Add the clear error now** (recommended): One small check in the shared settings; modders get a message that says what to fix.
- **Wait for a later goal**: Costs nothing now; the confusing message stays until someone outside the engine meets it.
- **Leave it**: The build still fails, just with a confusing message.
**Recommendation:** It only adds a check, and costs about two seconds of extra test time.
**Question:** May `quality/Economicon.props` gain a target that fails the build with a clear message when a
project sets `<EconomiconSimTier>` and does not reference `Economicon.Core`?
**Context:** Found by the adversary (progress.md, *Adversary round 1*, finding 4), which built such a project
under the repo's real settings: it fails with
`obj\Debug\net10.0\Fixture.AssemblyInfo.cs(13,12): error CS0246: The type or namespace name 'Economicon' could not be found`
and `(13,49): error CS0103: The name 'Economicon' does not exist in the current context`. The build does fail,
so no untiered or unstamped sim assembly can result; the message names neither the property nor the missing
reference and points at a generated file. The stamp is the `AssemblyAttribute` item at
`quality/Economicon.props:40-43`. goal.md grants that file to "generate the `[SimAssembly]` stamp from
`<EconomiconSimTier>`"; a target that reports an error is more than generating the stamp, and the file is
shared with every game repo, so I did not add it. No project hits this today (`Economicon.Core` is the only
tiered assembly); the first to meet it will be a game or C# mod author (M6).
**Options:**
1. *Recommended: allow it in this goal.* A target in the same file, run before compile when the tier is set,
   with an `<Error>` naming `EconomiconSimTier` and `Economicon.Core` unless the project is `Economicon.Core`
   or references it; one slow-tier fixture test beside `UnknownSimTierTests` (about 2 s). Task T13 holds the
   acceptance.
2. *Leave it for the goal that brings the first tiered assembly outside Core* (M1, or M6 for mods). Costs
   nothing now; the confusing message stays until then.
3. *Leave it as it is.* The build already fails; the comment above the item says a sim assembly must reference
   `Economicon.Core`.
**Answer:** Option 1, decided on 2026-12-05 by the orchestrating Claude session under the owner's delegation of that day, not by the owner himself (he asked that work not halt on a question; he can reverse it). It is a technical choice inside a file this goal already grants, and it adds a check without removing one. Conditions: decide "references `Economicon.Core`" from the references the build has resolved (so a project reference, a package reference and a plain assembly reference all count), not from the `ProjectReference` items; the target must not run for a project with no tier; add only lines to `quality/Economicon.props`; and repeat the `tradegame-game` build and test proof afterwards, since that repo shares the file.

## A11 (T11, 2026-12-05): The engine's command tool is tested where the other build tests live
**Question:** Where does the test that starts the built `econ` live, and does it start `econ.dll` through
`dotnet` or the launcher (`econ.exe`, `econ`) the build puts beside it?
**Options:** For the place: (a) `tests/Economicon.Quality.Tests`, beside the process harness, which now
references `Economicon.Cli` so the build copies `econ` into the test output folder; (b)
`tests/Economicon.Cli.Tests`, where the layout rule would put a CLI test, but the harness (timeout, process
group on Unix) would have to be compiled into a second project, moved to a third, or written twice. For the
start: (c) `dotnet econ.dll`, which needs only the `dotnet` the suite already runs and is how CI's NativeAOT
job starts the JIT build; (d) the launcher, which the .NET docs recommend for users and which finds the
runtime through a global install or `DOTNET_ROOT`, not through the path.
**Chosen:** (a) and (c). Both starts print the same and take the same time on this PC (66 to 85 ms). Full
record in progress.md (T11).
**To change it later:** For the place, move `EconProcessTests.cs` and share the harness (three files). For the
start, one line in `EconProcessTests.RunEconAsync`: the launcher is already in the same folder.

## Q4 (T12, 2026-12-05): Is the 90-second limit on slow tests for your PC only, or GitHub's machines too?
**Decision:** Is the 90-second limit on slow tests for your PC only, or for GitHub's machines too?
**Why it matters:** On your PC they take about 25 seconds. On GitHub's shared machines the same code swings between about 45 and 100 seconds.
**Choices:**
- **Your PC only** (recommended): Like the 6-second limit; met with room; nothing limits how long GitHub's run takes.
- **Run fewer checks in one test**: Saves about 7 seconds by dropping two "back to normal" checks, weakening that test a little.
- **A larger limit for GitHub's machines**: About 120 seconds; one more number to keep, on machines we don't control.
**Recommendation:** GitHub's machine speed isn't ours to hold, the limit is met on your PC, and nothing needs to change.
**Question:** Does the 90 s the build-running tests may add to `check.ps1 -Full` (goal.md, *Performance*) hold
on GitHub's hosted runners too, or on your PC only, as the 6 s does?
**Context:** goal.md:74-77 says "The budget is the developer loop", names "the owner's PC" for the 6 s and no
machine for the 90 s. T12 cut the cost without removing or loosening anything: the tests' builds now use the
compiler server (`tests/Economicon.Quality.Tests/Command.cs:76-82`, commit `70c6b2d`). On your PC the
build-running tests add about 25 s (`tests (all)` 26.0 to 27.4 s; about 49 s before). On the hosted runners,
`tests (all)` of `check.ps1 -Full`, of which the fast tier is about 2 to 3 s (`main` before this goal: 2.0 to
3.1 s):

| Runner | Before, six runs (`626eb5c` to `d79b721`) | After, five runs (`70c6b2d` to `6f81a58`) |
|--------|-------------------------------------------|----------------------------------------|
| ubuntu-latest | 72.9 to 145.2 s | 45.2 to 71.1 s |
| windows-latest | 128.8 to 169.7 s | 50.4 to 99.4 s |
| macos-latest | 45.7 to 156.1 s | 53.5 to 101.2 s |

So ubuntu was inside 90 s in every run after the change, Windows was over it in two of the five (99.4, 51.3,
94.6, 50.4, 80.5 s) and macOS in one (53.5, 85.2, 82.5, 88.0, 101.2 s). The same commit swings by tens of seconds from run to run on every runner
(the per-run table with run URLs is in progress.md, T12), so no single run settles it. What is left is the
gate itself: `PublicApiGateTests` runs `check.ps1` six times on a copy of the repo, one after another
(`tests/Economicon.Quality.Tests/PublicApiGateTests.cs:42-54`), and that is the whole wall time; the other
fixtures finish beside it. Three more ways to cut it were measured and not taken because they save nothing on
a runner or put a test at risk (progress.md, T12, second decision). The task is parked with nothing loosened.
**Options:**
1. *Recommended: the 90 s is the developer loop on your PC, like the 6 s.* It is what the sentence in goal.md
   calls it, it is met with room (about 25 s), and a hosted runner is not a place a fixed number can be held:
   the same code gave 99.4 s and 51.3 s on Windows half an hour apart. Nothing changes in the code; T12 passes as
   it is and summary.md states the runner figures. Cost: no limit at all on how long the CI job takes.
2. *`PublicApiGateTests` drops from six gate runs to four* (A10, option d): only the first case checks that
   the gate is green again once the change is put back. On your PC that saves two gate runs of 3.8 s each,
   about 7.5 s of the 25 s. On the runners I could not measure it; by the same share it would be about three
   tenths, which would put the Windows and macOS runs seen so far at roughly 35 to 70 s. What it removes: the assertion
   `reverted.ExitCode` is zero for the removed-member and the changed-member case, which would then rely on
   the order the cases run in for their "the gate was green before this change".
3. *A separate, larger budget for hosted runners.* The worst run after the change is 101.2 s and the worst
   before it was 169.7 s; a budget that the present code keeps with the swings seen today would be about
   120 s (the build-running tests' share of `tests (all)`). Cost: a second number to maintain, on machines
   whose speed is not ours.
**Answer:** Option 1, decided on 2026-12-05 by the orchestrating Claude session under the owner's delegation of that day, not by the owner himself (he asked that work not halt on a question; he can reverse it). The 90 s was written by the same delegated session that wrote goal.md, and it meant the developer loop on the owner's PC, like the 6 s; goal.md names no machine for it by omission. Nothing is loosened: T12 passes as it is. State the hosted-runner figures in summary.md, and list "no limit on how long the CI job takes" there as a follow-up for the owner.

## A12 (T13, 2026-12-05): The engine's own build error gets a code you can search for
**Question:** Does the engine's own build error carry a code, and which?
**Options:** (a) `Code="ECON0001"` on the `<Error>`: the line reads `error ECON0001: ...`, in MSBuild's
"Origin : Category Code : Text" form, so it can be searched for and a test can require that it is the only
error (the build harness reads errors by their code). (b) No code: the line reads `error : ...`; the harness's
error pattern does not match it, so the test would have to match on text alone or the harness would change.
**Chosen:** (a). It is the engine's first build error of its own, so there is no scheme to follow; the design
doc names none. `ECON` plus four digits leaves the numbering to whoever adds the second. The custom analyzers
planned for M1 will need diagnostic IDs too and may want this prefix or a different one.
**To change it later:** The `Code` attribute in `quality/Economicon.props` and one constant in
`tests/Economicon.Quality.Tests/SimTierReferenceTests.cs`.

## Q5 (finish, 2026-12-05): Must the 6-second quick check also hold on the first run after a pause?
**Decision:** Does the 6-second limit on the quick check also apply to the first run after a pause?
**Why it matters:** Repeated runs take about 4 seconds, but the first run after a code change or a long pause takes about 6, right at the limit.
**Choices:**
- **Repeated runs only** (recommended): Nothing changes; the slower first run is a quirk of the build tools.
- **First runs too**: About half a second has to be cut later, partly from the check script you own.
- **A second limit for first runs**: For example 8 seconds, so a slowdown there is still caught.
**Recommendation:** The first-run delay comes from the build tools, not from this project.
**Question:** Is the 6 s fast-gate budget (goal.md, *Performance* and the last *Done when* item) a number for
the warm developer loop, or must the first run after a code change or an idle pause hold it too?
**Context:** Found by the adversary in round 2 (progress.md, *Adversary round 2*, finding 1). The *Done when*
item is met as written: T9 records three consecutive runs at 3.9 to 4.0 s, and says the build servers were
warm. With a cold compiler server the gate is at the limit. T12 saw `GREEN in 6.1s` twice on your PC (the
first build after a code change, and after a pause of over ten minutes). The adversary measured it on the same
PC with a private compiler server per run and every `.cs` file touched:

| | build | tests (fast) | guard scan | total |
|---|---|---|---|---|
| this branch (`4427d9d`), three runs | 3.5 s | 1.6 s | 0.8 to 0.9 s | 6.0, 6.0, 5.9 s |
| `main` (`43acaab`), three runs | 2.9 to 3.5 s | 1.4 to 1.5 s | 0.2 s | 5.1, 4.6, 4.6 s |

So this goal added about 1.3 s to a cold run (about 0.5 s of build, 0.6 s of guard scan, 0.1 s of tests) and
left no headroom; warm, it is 3.4 to 4.0 s. The cost is spread over the new sources, two new test projects, the
Verify reference and the guard scan reading the goal's grants (`scripts/check.ps1`, not mine to change);
taking `Economicon.Quality.Tests` out of the solution saved only 0.1 to 0.2 s. Step 3 of *How the owner will
check it* (add a constant, run the gate) is a cold-recompile run. Nothing was loosened and no task is blocked.
**Options:**
1. *Recommended: the 6 s is the warm loop*, the run after the first, as T9 measured it. A cold compiler start
   is a property of the SDK, about 2.5 s on your PC whatever the repo holds. Nothing changes; the cold figure
   is stated here and in summary.md.
2. *The 6 s holds cold too.* Then about 0.5 s or more has to come out of the cold run in a later goal: the
   guard scan's 0.6 s is in `scripts/check.ps1` (yours), the rest is compile time of test projects.
3. *A second, larger number for a cold run* (for example 8 s), so that a regression there is still caught.
**Answer:** Option 1, by the owner on 2026-12-05: "The cold time seems fine to me. We dont have to obsess over that level of time, im worried about things that cost us minutes not seconds, unless its regarding framerate." The 6 s is the warm loop; a cold first run is not held to it. Do not park questions or add tasks over a second or two of gate or build time.

## A13 (T15, 2026-12-05): Five sorting differences that can't happen in practice are noted, not tested (removed)
**Question:** The mutation sweep of `PublicApiListing` leaves five mutations alive: `StringComparer.Ordinal`
swapped for `StringComparer.InvariantCulture` in each of its four sorts (types, members, a header's
interfaces, a member's attributes) and in the lookup of attributes that are listed another way. Do they need
a test?
**Options:** (a) List them as not reachable, with the reason: every project built with
`quality/Economicon.props` runs with `InvariantGlobalization`, where a culture comparer compares ordinally
(measured: `InvariantCulture: -29  Ordinal: -29` on two listing lines that give `1` and `-29` with ICU), so no
test in this repo can tell the two apart. (b) Give the test project its own setting that switches
`InvariantGlobalization` off so that a test can: a build setting in a project file that makes the tests run
unlike everything else, for a difference the shipped configuration cannot show.
**Chosen:** (a). Each sort is still protected against being dropped (four mutations, all killed), and so is
each of the five attribute names the lookup holds. Full record in progress.md (T15).
**To change it later:** If `InvariantGlobalization` is ever switched off, add fixture names that differ in
case at their first difference for types, interfaces and attributes; the member sort already has such a test.

## A14 (T16, 2026-12-05): The feature list shows three more kinds of type rule (this code was later removed)
**Question:** How does the listing write `unmanaged`, `notnull` and `class?` on a type parameter, and does it
tell a type parameter compiled without nullable annotations from one compiled with them?
**Options:** (a) Add only what the line lacks today: `notnull` or `class?` as the first entry of the
parameter's constraints (`TUnit : notnull`, `TUnit (ReferenceTypeConstraint) : class?`), and the parameter's
attributes at the end of its entry, which is where the compiler writes `unmanaged`
(`... : System.ValueType [System.Runtime.CompilerServices.IsUnmanagedAttribute()]`). Every line that was
correct before stays as it was. (b) Write the nullable value on every type parameter (for example `TUnit?`
for one that may be null): uniform, but every generic line changes (an unconstrained `T` in annotated code
may be null), and it reads unlike C#. (c) Write `unmanaged` as a word and hide the attribute: a special case
and another hidden attribute, where the listing already shows `in`, `params` and `readonly struct` as the
compiler's attributes.
**Chosen:** (a). Full record in progress.md (T16). Two consequences. Any attribute on a type parameter is now
listed, not only the compiler's. And a type parameter compiled with nullable annotations off (value 0) lists
like `class` or an unconstrained one in annotated code, which is what the listing already does for member
types: it writes `?` for a nullable type and nothing for the other two states. No fixture can be compiled
that way (`Nullable` is enabled for every project and the guard scan refuses `#nullable disable`,
`scripts/check.ps1:139`), so the one test of it builds a type at run time with no nullable metadata at all.
**To change it later:** The switch in `PublicApiListing.NullabilityConstraint` and the expected strings of
the six cases that name `notnull`, `class?` or `IsUnmanagedAttribute` in `PublicApiListingTests`, and of
`Of_ATypeWithNoNullableMetadata_WritesNoNullabilityConstraint` if the unannotated case is to read differently. The golden
file changes only once `Economicon.Core` has a generic type or method with such a constraint.

## A15 (T17, 2026-12-05): The feature list marks values that may be empty (this code was later removed)
**Question:** How does the listing write a nullable annotation inside a constraint type, a base type or an
interface, and what may it read them with?
**Options:** For the writing: (a) a `?` in the type's name, as member types already have
(`TUnit : System.IDisposable?`, `: ...+IPriced`1<System.String?>`); every line with no such annotation stays
as it was. (b) The compiler's bytes as they are (`System.IEquatable`1<System.String> {0, 2}`): no rule of the
compiler's to follow, but every generic base type and interface in the listing would carry them, and the
reader of a golden diff would have to know the encoding. For the reading: (c) `MetadataReader` over
`Assembly.TryGetRawMetadata`: in the shared framework (no package), no file, no handle to dispose; needs one
`unsafe` method, which the test project already allows. (d) `MetadataReader` over a `PEReader` on
`Assembly.Location`: the same bytes (measured: 13268 in both, the same output for every probed shape), but a
file read and a reader to keep open and dispose. (e) Reflection alone: sees the base type's annotation and
neither of the other two.
**Chosen:** (a) and (c). Full record in progress.md (T17). Three consequences. A type built at run time has no
metadata tables, so its base type, interfaces and constraints list with no `?`
(`Of_ATypeWithNoNullableMetadata_WritesNoNullabilityConstraint` runs that path). The rule for which types have
a byte is written down in one method (`TypeName(Type, IEnumerator<byte>)`), from Roslyn's page and, where the
page is silent, from what a probe compiled (a pointer has a byte; so does a type parameter that a constraint
makes a value type, which the reviewer found). A shape nobody probed, or a compiler that wrote the bytes
differently, would list a `?` in the wrong place or lose it. And the listing now reads the test
assembly's and `Economicon.Core`'s raw metadata, which `AssemblyExtensions.TryGetRawMetadata` documents as
not available "for some assemblies, such as AssemblyBuilder and AOT images": the golden test runs on the
regular runtime only, as it did before.
**To change it later:** For the writing, `PublicApiListing.TypeName(Type, IEnumerator<byte>)` and the twelve
expected strings that hold a `?` inside angle brackets or after a constraint in `PublicApiListingTests`. For
the reading, the one method `PublicApiListing.Metadata`. The golden file changes only once `Economicon.Core`
has a constraint type, base type or interface with a nullable annotation in it.

## A16 (T17, 2026-12-05): Types inside other types are listed with their outer type's rules (later removed)
**Question:** A type nested in a generic type has its own copy of each of the outer type's type parameters.
What does the listing write for a copy?
**Options:** (a) What the copy's own metadata says, read like any other type parameter. Measured wrong: the
compiler leaves a copy's nullability (its own and its constraints') out where it equals the context of the
type that declares the parameter, not the nested type's, so `OuterNullable<T> where T : IDisposable?` with a
nested class of another context listed `Inner<T : System.IDisposable>`, and `OuterBare<T>.Inner` listed
`Inner<T : notnull>` (T16's words were wrong there before this task). (b) The entry of the parameter of the
type that declares it: name, flags, constraints and attributes. In C# they are one type parameter, and the
declaring type's is the one the compiler annotates consistently. (c) Nothing for a copy, only the nested
type's own parameters: shorter headers, but every nested header in a generic type would change, and the
header would no longer show the arity its metadata name carries (`Outer`1+Inner<...>`).
**Chosen:** (b), in `PublicApiListing.AsDeclared`. Twenty-five nested headers of a probe and about sixty more
shapes the reviewers compiled read as declared with it. No existing expected string changed: no fixture
before this task had a type inside a generic type, and `Economicon.Core` has none.
**To change it later:** `AsDeclared` and its one call in `GenericParameters`; the six header cases on `IDepot`,
`IYard` and `IPort` in `PublicApiListingTests`.

## A17 (T18, 2026-12-05): Names inside paired values are listed next to their type (this code was later removed)
**Question:** How does the listing write the names of a tuple's elements inside an interface or a constraint
type, and where do the names inside a base type go?
**Options:** For the writing: (a) the compiler's attribute after the type it belongs to, in the text
reflection gives the same attribute on a member
(`...+IPriced`1<System.ValueTuple`2<System.Int32, System.Int32>> [System.Runtime.CompilerServices.TupleElementNamesAttribute(new String[2] { "Low", "High" })]`);
no rule of the compiler's to follow, and it is how a field, a parameter and a return value already show
their names. (b) The names inside the tuple (`System.ValueTuple`2<System.Int32 Low, System.Int32 High>`):
reads more like C#, but needs the rule for where each tuple's names are in the array, which no page gives
for a tuple of more than seven elements (measured: a plain walk puts the eighth name on the `Rest` tuple),
and a member would still show the attribute. For the base type, whose names are an attribute on the type
itself and were listed at the end of the header: (c) leave them there; then
`class RangeStock : Stock<(int Low, int High)>, IPriced<(int, int)>` and
`class PairStock : Stock<(int, int)>, IPriced<(int Low, int High)>` list the same line but for the name,
and moving names from one to the other would pass the golden test. (d) Write them after the base type,
like an interface's, and leave that attribute out of the type's own at the end.
**Chosen:** (a) and (d). Full record in progress.md (T18). Two consequences. The header of a type with tuple
names in its base type and an interface after it reads differently than before this task (the names come
before the interface); no fixture and nothing in `Economicon.Core` had one, so no expected string and no
golden file changed for it. And a type built at run time, which has no metadata tables, lists no names for
its base type, as it lists no `?` since A15.
**To change it later:** For the writing, `PublicApiListing.TupleElementNames` and the eleven expected
strings that hold `TupleElementNamesAttribute` in `PublicApiListingTests` (through its `NamesOf` constant).
For the base type, the filter in `PublicApiListing.Header` and the `RangeStock` case. The golden file
changes only once `Economicon.Core` has an interface, a constraint type or a base type with a named tuple.

## A18 (T19, 2026-12-05): Whether a value may be empty is read from the compiler's own notes (later removed)
**Question:** What does the listing read the nullable annotations of a member's type from: a field, a
property, an event, a parameter, a return value?
**Options:** (a) The runtime's `NullabilityInfoContext`, as before, with the one fix the task names: walk
`Nullable<T>` as its `T`, where the runtime keeps the struct's type arguments. Three lines. Measured right
for `KeyValuePair<string, string?>?` on all four kinds of member, and wrong on eight other shapes a probe
compiled: a `?` after a struct type parameter or after a pointer is lost (the runtime takes no byte for
either, the compiler writes one); `[MaybeNull] string` lists `System.String?` and `[NotNull] ref string?`
lists `System.String`, the same as `[NotNull] ref string`; a parameter `T plain` lists `T?`; an indexer's
`string?` parameters list `System.String` where the compiler wrote their annotation once on the accessor.
(b) The compiler's own bytes: the `NullableAttribute` on the member or, where there is none, the
`NullableContextAttribute` of the method and the types around it, named with the walk that constraint types,
base types and interfaces already use (A15). Measured right on every shape of the probe (about sixty
members).
**Chosen:** (b). Full record in progress.md (T19). Three consequences. A type under `[MaybeNull]`,
`[NotNull]` or `[MaybeNullWhen]` now lists as it is declared, with the attribute after it as before, where
it used to list as the attribute made it; and a type parameter lists `T` unless the source says `T?`. No
existing expected string and no line of the golden file had either, so nothing changed for them. The rule
for which types have a byte (A15) now decides every type name in the listing, members included: a shape
nobody probed would list a `?` in the wrong place or lose it; a function pointer is known to list wrongly,
as it did before (task T21). And the listing no longer says whether a value can be null, only what the
source says.
**To change it later:** `PublicApiListing.TypeName(Type, IEnumerable<CustomAttributeData>, MemberInfo)` and
its four callers; in `PublicApiListingTests`, the first, third and fifth case of
`MembersOf_AType_ShowsEachNullableAnnotationAsDeclared` and the first two cases of
`MembersOf_ATypeWithAnIndexer_ShowsTheNullableAnnotationsOfItsParameters` would read as the runtime reports
them again. The golden file changes only once `Economicon.Core` has a member of one of those shapes.

## A19 (T20, 2026-12-05): Each type lists every capability it declares itself (this code was later removed)
**Question:** Which of the interfaces its base type already brings does a type's header write?
**Options:** (a) Every one the type has a row of its own for, with the names and the `?` of that row; the
rest stay left to the base type, as since T6. No rule to compare with: the compiler writes a row for each
interface in the type's own list and for each interface those bring, and none for what only the base type
brings (measured on the 38 types of a probe). (b) Only a row whose names or annotations differ from the base type's.
Leaves `class MarkedPlainAgain : MarkedPlain, IMarked<string>` as it lists today, but needs the base type's
row to compare with: measured, it is not found for a generic base type without substituting its type
arguments (`MarkedAgainOf<T> : MarkedOf<T>, IMarked<T>` came out as differing), and for a base type in
another assembly (`Names : List<string>, IEnumerable<string?>`) it is in metadata the listing does not read.
**Chosen:** (a). Full record in progress.md (T20). Three consequences. A type that lists an interface again
exactly as its base type has it now shows it (`: MarkedPlain, IMarked<System.String>`), where it showed only
the base type: that is a change to the header of a type that does list the interface again, and it is what
keeps the rule free of a comparison. A type that gets the interface again through another interface it
lists (`class MarkedThrough : MarkedPlain, IMarkedOptionally`, with `IMarkedOptionally : IMarked<string?>`)
has a row for it too and now shows it (`: MarkedPlain, IMarked<System.String?>, IMarkedOptionally`), as a
type with no base class always has; the task's note says to park if the header of "a type that does not
list an interface again" changes, and I read a row of the type's own as listing it again, since neither
the metadata nor reflection can tell the two apart. Listing an interface again so also lists every
interface it brings: the reviewer's `class LedgerAgain : Collection<string>, IList<string>` now reads
`: Collection`1<String>, ICollection`1<String>, IEnumerable`1<String>, IList`1<String>, Collections.IEnumerable`,
three interfaces its own list does not name. No fixture, and nothing in `Economicon.Core`, had
either shape: no expected string and no golden line changed. And a type built at run time has no rows, so
its header is as before (every interface reflection shows on it and not on its base type).
**To change it later:** The one filter in `PublicApiListing.Header` (`leftToTheBaseType`); the
`MarkedRenamed` and `MarkedOptional` cases of `Of_AType_StartsWithItsKindNameBaseAndInterfaces`. Option (b)
would add a search for the base type's row with its type arguments substituted, across assemblies. The
golden file changes only once a type in `Economicon.Core` lists again an interface its base type brings.

## A20 (T21, 2026-12-05): Low-level function references are listed as the compiled code records them (removed)
**Question:** How does the listing write a function pointer type, and which type does it read it from?
**Options:** For the reading: (a) the member's *modified type* (`FieldInfo.GetModifiedFieldType`,
`PropertyInfo.GetModifiedPropertyType`, `ParameterInfo.GetModifiedParameterType`), walked like any other
type: measured right on every shape of a probe (about fifty members). (b) The member's plain type
(`FieldType` and the like): measured, it says managed or unmanaged and nothing else of how the pointer is
called, and `in`, `out` and `ref readonly` are all `ref` (the docs: the calling conventions are "an empty
array ... if the current function pointer Type is not a modified Type"). (c) The signature blob through the
metadata reader: holds everything, also where no modified type can be asked for, but names types from the
tables, so the whole type-name walk would be written a second time on it. For the writing: (d) as the
metadata has it: `delegate*`, `unmanaged` and the calling conventions by their type names in brackets, the
parameters, the return type last, `ref` before a type passed by reference and each custom modifier after
its type (`ref System.Int32 modreq(System.Runtime.InteropServices.InAttribute)`); no rule of the compiler's
to follow. (e) As C# writes it (`in`, `out`, `ref readonly`, `unmanaged[Cdecl]`): reads better, and needs
the compiler's rules for which modifier means what where (`InAttribute` is `in` on a parameter and
`ref readonly` on a return type; a `ref readonly` parameter is an optional `RequiresLocationAttribute`).
(f) The runtime's own text (`System.String(System.String)`): no calling convention, no modifier, no `?`.
**Chosen:** (a) and (d). Full record in progress.md (T21). Four consequences. Every member's type is now
read from its modified type, not only a function pointer's; the runtime has none for a constant, which
keeps its plain type. An event's type is read from the handler its add accessor takes, since an event has
no modified type of its own. The calling conventions and the modifiers are written in the order the
metadata has them (`unmanaged[Cdecl, SuppressGCTransition]` lists `CallConvSuppressGCTransition,
CallConvCdecl`): the order is part of the signature a caller binds to. And a function pointer where no
modified type can be asked for (inside a base type, an interface, a constraint type or a constant's type,
which it can reach as the element of an array) now lists its return type, its parameters and their `?`,
but still no calling convention beyond `unmanaged` and no `in` or `out`: task T23.
**To change it later:** For the writing, `PublicApiListing.FunctionPointer` and `Modifiers`, and the
expected strings of `MembersOf_AType_ShowsEachPartOfAFunctionPointer`. For the reading, the four callers of
`TypeName(Type, IEnumerable<CustomAttributeData>, MemberInfo)`. The golden file changes only once
`Economicon.Core` has a member whose type holds a function pointer.

## A21 (T22, 2026-12-05): Values passed by reference are marked as such (this code was later removed)
**Question:** How does the listing write a property and a field that are by reference, and what is the
field's fixture when the build refuses a visible instance field?
**Options:** For the writing: (a) `ref ` before the type, as a parameter and a return value already have
(`ref System.String Name { public abstract get; }`, `public readonly ref System.Int32 End`), with
`ref readonly` left as the compiler's `IsReadOnlyAttribute` after the member, where it already was. (b) A
word among the accessors (`{ public abstract ref get; }`): a second spelling of what a method writes before
its type. (c) The runtime's name (`System.String&`). (d) As C# writes it (`ref readonly System.String
Title`), which needs `IsReadOnlyAttribute` left out, here only or everywhere; the second changes existing
expected strings. For the fixture: (e) a public ref struct in `ApiFixtures.cs`. Measured: it does not
build. `public ref struct Counter` with `public ref int Running;` gives `error CA1051: Do not declare
visible instance fields` on every field; a field by reference cannot be static, and a struct has no
protected members. (f) The same struct, internal: it builds (the reviewer measured it), and
`PublicApiListing.MembersOf` lists a type's public members whoever can see the type; only
`PublicApiListing.Of` leaves a type out. (g) A struct built at run time with `System.Reflection.Emit`: my
first choice, before (f) was tried; it proves the listing against metadata the test wrote, and has no
`ref readonly` field without the compiler's attribute put on by hand. (h) Ask the owner to exempt the
rule: a suppression.
**Chosen:** (a) and (f). Full record in progress.md (T22). One consequence: CA1051 holds in
`Economicon.Core` too, so a field by reference that other assemblies can see cannot be written there
without an exemption from the owner. The field half of the task guards a change only the owner can make
possible; a property by reference can be written today.
**To change it later:** For the writing, `PublicApiListing.ByReference` and its three callers; the five
cases of `MembersOf_AType_ShowsWhatIsByReference` that hold `ref`. The golden file changes only once
`Economicon.Core` has a property or a field by reference.

## A22 (T26, 2026-12-05): The engine's feature list is marked as not yet released
**Question:** Which of the two declared API files holds `Economicon.Core`'s public API before the engine has
had a release?
**Options:** (a) All of it in `PublicAPI.Unshipped.txt`; `PublicAPI.Shipped.txt` holds only
`#nullable enable`. It reads as it is: nothing has shipped, and the day there is a release the lines move to
the shipped file. The analyzer checks the two files together (measured: the build is clean with the nine
symbols in the unshipped file alone), and its own text for RS0017 treats the unshipped file as the place
changes go ("put that entry in PublicAPI.Unshipped.txt with '\*REMOVED\*' prefix"). (b) All of it in
`PublicAPI.Shipped.txt`: one file to read today, but it says the API has shipped, and a later removal would
then need a `*REMOVED*` line where today the line can simply be deleted. The package's help page does not
say what belongs in which file, so the file names and that rule text are the evidence.
**Chosen:** (a). Both files are owner-controlled (`quality/protected-paths.txt`): a later goal that adds or
changes public API needs them granted, as this one has.
**To change it later:** Move the nine lines to the other file; nothing else reads them. When and how lines
move at a release is not decided here.

## Q6 (finish, 2026-12-05): Should every project be checked for code that breaks the shipping version?
**Decision:** Turn on the shipping-version safety check for every project, in the settings every game shares?
**Why it matters:** It catches code that won't work in the version games ship as. Two projects had it as one line each, deletable without anything noticing until GitHub's run.
**Choices:**
- **Switch it on in the shared settings** (recommended): Every engine, game and mod project gets it and it can't be quietly removed; a few mod techniques won't compile.
- **Add a slow test instead**: No change to the shared settings; a project's own line could still be deleted unnoticed.
- **Leave it**: GitHub's run catches problems on each push; the quick check on your PC doesn't.
**Recommendation:** It matches the engine's design and protects games and mods the same way as the engine.
**Question:** Where should the build-time AOT and trim analysis (`IsAotCompatible`) be switched on, so that
removing it cannot pass the local gate?
**Context:** Found by the adversary in round 3 (progress.md, *Adversary round 3*, finding 2). Today it is one
line, `<IsAotCompatible>true</IsAotCompatible>` in `src/Economicon.Cli/Economicon.Cli.csproj:6`. With it, a
reflection-based `JsonSerializer.Serialize(new { probe = 1 })` in `Program.Run` fails the build with IL2026
and IL3050. With the line deleted and the same call added, `check.ps1` is `GREEN in 3.7s`: no test reads the
property, the guard scan does not look for it, and a `.csproj` under `src/` is not owner-controlled. CI's
`native-aot` job still publishes with warnings as errors, so the gap is the local gate, not the pull request.
No *Done when* item fails today. Design section 12 says "`IsAotCompatible` on every library";
`Economicon.Core.csproj:4` sets it too, by the same kind of unguarded line, and the test projects do not.
This was the third adversary round, so nothing was built.
**Options:**
1. *Recommended: set it in `quality/Economicon.props`*, beside `<Deterministic>true</Deterministic>`, where
   the guard scan holds it. It matches design section 12. The adversary measured it in its own worktree:
   `dotnet build Economicon.slnx` and `dotnet build TradeGame.Game.slnx -p:EngineRoot=<that worktree>/` both
   `0 Error(s)`. Cost: every project built with the engine's settings, game repos and test projects included,
   gets the trim and AOT analyzers as build errors; goal.md grants that file for the stamp and the analyzer
   wiring only, so it needs your word.
2. *A slow-tier test*: a fixture project with a reflection-based serializer built under `econ`'s settings must
   fail with IL2026 and IL3050 (about 2 s, beside `BannedCallTests`). No owner file changes. Cost: it proves
   the analysis for a fixture, and `econ`'s own line could still be deleted unless the test reads it.
3. *Leave it*: the `native-aot` job catches a reflection-based call on every push; the local gate does not.
**Answer:** Option 1, decided on 2026-12-05 by the orchestrating Claude session under the owner's delegation, not by the owner himself (he can reverse it). Design principle 8 says every assembly is `IsAotCompatible`, so `quality/Economicon.props` on `main` now sets it for every project (commit `bcbd4a6`, merged here), and the gate's guard scan treats a project line that mentions it as a change to analysis settings. Checked on `main`: `check.ps1 -Full` green, `tradegame-game` builds with 0 warnings and its test passes, and `dotnet msbuild -getProperty` shows `IsAotCompatible` and `EnableTrimAnalyzer` true for a test project. `econ`'s own line was removed on this branch as redundant.

## Q7 (finish, 2026-12-05): Keep the clear build error that went beyond what the goal allowed?
**Decision:** Keep the clear set-up error in the settings every game shares, or remove it?
**Why it matters:** The goal only allowed that settings file to change for other reasons, and the error was approved on your behalf, not by you.
**Choices:**
- **Keep it** (recommended): Nothing changes; game makers and modders get a clear message for a set-up mistake.
- **Remove it**: The build still fails for that mistake, with a confusing message, and its test goes too.
**Recommendation:** It only adds a check, and the reviewer found it works correctly.
**Question:** Do you ratify the ECON0001 target in `quality/Economicon.props` (Q3's delegated answer), or
should it be reverted before the merge?
**Context:** Found by the adversary in round 4 (progress.md, *Adversary round 4*, finding 2). goal.md grants
`quality/Economicon.props` to "generate the `[SimAssembly]` stamp" and to "wire the public API analyzer".
The `EconomiconSimTierNeedsCore` target (`quality/Economicon.props:49-59`, 9 of the 19 added lines) is
neither: it is a new build error, `ECON0001`, in a file every game repo imports. It was built in T13 on
Q3's answer, which the orchestrating Claude session gave under your delegation, not you. No *Done when* item
asks for it. The adversary probed it and found it correct: a tier L project that reaches `Economicon.Core`
by a plain `<Reference>`, a `ProjectReference`, or a `ProjectReference` through an untiered project builds
and is stamped; a tier with no `Economicon.Core` fails with ECON0001; `tradegame-game` builds with 0
warnings.
**Options:**
1. *Recommended: ratify.* Nothing changes on the branch. The target only adds a check, and without it the
   same mistake fails with CS0246 and CS0103 pointing at a generated file (Q3). To make the record match,
   goal.md's grant line would name the target; that edit is yours.
2. *Revert.* Remove the target and T13's fixture test (a deleted test, so it needs your word). The build
   still fails for such a project, with the compiler's message. A12 (the code `ECON0001`) goes with it.
**Answer:** Option 1, ratify, by the owner on 2026-12-05 ("Go ahead with your recommendations"). goal.md's grant line on `main` now names the target (commit `19c143e`, merged here). In the same reply he confirmed Q6's answer as it stands (AOT and trim analysis is a build error for every game and C# mod; mods are not exempt) and accepted the analyzer's type-level gap for now, to be closed at M6 with the SDK's package compatibility check, which is untested.
