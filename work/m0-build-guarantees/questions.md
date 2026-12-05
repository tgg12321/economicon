# Questions for the owner

## A1 (plan, 2026-12-05): assumed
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

## A2 (plan, 2026-12-05): assumed
**Question:** Three *Done when* items cannot be proven by a test in the suite: `tradegame-game` builds (a
sibling repo that CI does not have), CI green on the goal branch (GitHub), and the 6 s fast gate on the
owner's PC. What counts as proof?
**Options:** (a) Run the exact commands from goal.md and record their output and the CI run URL in
progress.md (T1, T8, T9). (b) Add tests that reach into the sibling repo or call GitHub: they would fail on
CI runners and for anyone without that checkout.
**Chosen:** (a). The owner can repeat every one of them from *How the owner will check it*.
**To change it later:** Nothing to redo; a later goal could add a CI job that checks out `tradegame-game`.

## A3 (T1, 2026-12-05): assumed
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

## A4 (T2, 2026-12-05): assumed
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

## A5 (T2, 2026-12-05): assumed
**Question:** What should `econ info` do with an argument it does not know (`econ info --jsno`, `econ info
--json extra`)? Before this task every extra argument was ignored and it exited 0.
**Options:** (a) Exit 2 with a usage line on stderr and nothing on stdout: design section 9 calls 2 "usage
error", and a script that mistypes `--json` finds out at once instead of parsing human text. (b) Keep ignoring
them: no behaviour change, but a typo silently changes the output format.
**Chosen:** (a). `econ` with no arguments still prints the `info` text and exits 0, as before.
**To change it later:** One `case` in `Program.Run` and one test with two cases.
