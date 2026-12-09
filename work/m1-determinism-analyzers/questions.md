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
