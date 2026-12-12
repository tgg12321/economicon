# Progress

## 2026-12-12: Planned 8 tasks

`work/m3-fingerprint/goal.md` is approved and everything it needs but `m3-world-content` is on `main`:
`src/Economicon.Content` holds the packs, the binder, the def database and the inheritance and patching stages
(`PackSet.Open`, `ContentLoad.Of`, `DefDatabase`), `src/Economicon.Sim` holds the xxHash3 helper
(`StateHash.Of`) and `ModuleVersion`, `src/Economicon.Cli` holds `econ content validate`, the module catalog
and the bench suite with `engine:patched-content-load`, and `samples/SampleBasePack`, `samples/SampleDataMod`
and `testmods/TestMod` are the pack, the data mod and the mod the goal builds on. Eight tasks, one per
*Approach* step, which is what the goal estimates; T1 to T7 can run back to back and T8 waits.

What the reading of the code settled before the tasks were written:

- **The writer belongs in `Economicon.Content`, the fingerprint value in `Economicon.Sim`.**
  `Economicon.Content.csproj` references only `Economicon.Core` and has no `System.IO.Hashing`;
  `Economicon.Sim.csproj` references `Economicon.Content` and `System.IO.Hashing`. So Content produces the
  canonical bytes and Sim combines them with the module list through `StateHash` - no new package and no new
  project reference, which is what goal.md's *Risks* item about the helper asks for.
- **Order comes from the slot array, never from a dictionary.** `DefDatabase` keeps `_idBySlot` and `_bySlot`
  in pack load order and, inside a pack, by the def's own ID, with a `FrozenDictionary` only for lookup. The
  writer and the hash walk the slots; the frozen dictionary has no content-decided order (determinism rule,
  no unordered iteration).
- **Field order already exists.** `DefPrinter.FieldsOf` walks a def type's properties in declaration order
  and skips the ones a file left out, which is the traversal the canonical form needs; `DefFieldKind` lists
  the kinds a field can be, including Rule, Modifier and Effect, with `Unsupported` for the rest - that enum
  is the boundary T2's refusal is built on.
- **A rule is already text.** `WrittenRule.Text` holds the rule as its file wrote it with the JSON escapes
  resolved, so a rule field is written back verbatim and its `RuleColumns` (a file position) stay out of the
  form and out of the hash. The sample base pack has a rule field today (`things.json`, `output`), so T2
  cannot defer rules.
- **The module list is reachable from the CLI.** `ModuleCatalog` sits in the Cli project, `VerbHost` defaults
  it to `ModuleCatalog.OfTheEngine`, and `CatalogedModule` already prints `<id> <version>` - so
  `econ content validate` can print the module part and a test can hand in a catalog carrying TestMod (T5).
- **The CI comparison needs no new script.** `.github/compare-trails.ps1` holds no list of files or sections:
  it compares whatever artifacts arrive against a named reference with an expected count, so T6 adds a second
  artifact family (`fingerprint-*`) and reuses the script. `nightly.yml` runs the whole `bench engine` suite,
  so T7's scenario joins the nightly job by being registered in the suite.

Order and what each task de-risks:

- **T1** settles the form with evidence and writes it down beside the content format, then writes a loaded
  database out. First because every later task depends on the bytes it fixes, and because the number-text
  risk (goal.md, *Risks*) is proved here by the two-cultures and two-directories tests rather than waiting for
  CI in T6.
- **T2** covers the remaining field kinds, draws the boundary for a kind the writer cannot write, and puts the
  writer behind an `econ` verb, so the form can be looked at without a test harness (visibility rule).
- **T3** is the round trip itself, in the slow tier, for the three cases the goal names.
- **T4** is the fingerprint and its parts, with the change and no-change tests, and takes the budget
  measurement the goal asks for "early (with task 4)".
- **T5** puts the value and its parts in `econ content validate`, text and `--json`, with goldens.
- **T6** is the cross-machine check, which can only be green once a machine-independent value exists.
- **T7** is the bench scenario, its first baseline and the cross-repo gate in `../tradegame-game`.
- **T8** waits on `m3-world-content` reaching `main` and is planned last (goal.md, *Approach* step 0).

Open files these tasks must change, each as narrowly as the work needs (reasons repeated at the commit):
`src/Economicon.Content/PublicAPI.Unshipped.txt` (T1, the writer), `src/Economicon.Sim/PublicAPI.Unshipped.txt`
(T4, the fingerprint value), `.verified.*` goldens (T1, T2, T5), `.github/workflows/ci.yml` (T6) and
`benchmarks/baselines.jsonl` (T7, the first baseline of the new scenario only). No task needs a process file.

The choices the goal leaves to agents are logged as assumptions A1 to A5 in questions.md; nothing is parked
for the owner.
