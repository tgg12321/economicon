# Mods that add, change and remove content

## For the owner
**What changed for you:**
- Mods can add, replace, change or remove any content
- Content can build on other content and change only what differs
- Every value says which mod, file and line it came from

**Before you merge:**
- Thirteen choices were made for you; reverse any you dislike
- A shared check times out on GitHub's Windows machine, on this work and on the main line
- Only you can start that check again; everything else passed here and on GitHub

## Details

### What was built

A mod now reaches content another pack brought. An entry in a def file carries its `type` and `id` and then one
of four operations: `add` (a whole new def, refused if the ID is already declared), `replace` (the def that was
there is dropped and this one takes its place), `patch` (a field-level merge over the def's position tree) and
`remove`. Operations apply across packs in load order; a later pack may bring back a def an earlier one removed.
A def may also name another def of its own type in `parent`, and resolves to its parent's resolved fields with
its own written over them, through chains up to 20 deep; inheritance resolves after every pack has had its say,
so patching a parent reaches all of its children. The merge rules are RFC 7386's minus `null` deletion: a value
is written over, a record both sides wrote merges field by field, a list is replaced whole, and a record written
over something that is not a record is refused with both places named.

Every merged field keeps the pack, file, line and column its value came from, so a resolved def's provenance is
per field, not per def. The resolving stage (c) reports `missing-parent`, `parent-cycle`,
`parent-chain-too-long`, `operation-on-missing-def` and `def-id-already-declared`, and now reports in the same
run as the reference stage's `missing-reference`, so one load lists every stage-(c) kind. The resolved def binds
through `m3-defs-binding`'s existing `DefBinder` with no new binding code; a def with a parent is judged
complete on its resolved form, a def without one on its own fields, and neither is told twice. `DefSet.cs` was
split into a reading partial (`DefSet.Reading.cs`) to stay inside the file-length limit; no behaviour moved.

Shipped with it: a sample base pack and a sample data mod (`samples/SampleBasePack/pack`,
`samples/SampleDataMod/pack`) that exercise every operation and inheritance through real files, fuzz over parent
graphs and operations, and a `engine:patched-content-load` benchmark scenario with its baseline.

### How to see it working

- The whole gate: `pwsh -NoProfile -File scripts/check.ps1 -Full`
- The pack set loading and its order: `dotnet run --project src/Economicon.Cli -- content validate --json
  samples/SampleBasePack/pack samples/SampleDataMod/pack`. It reports `defsChecked:false`: until the mod loader
  lands (M6) nothing hands the verb the sample def types, so from the command line the verb checks packs but not
  defs. Every def-level behaviour below is therefore driven through the verb in-process by its tests, which
  print the verb's own JSON:
  - `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentValidateResolvingTests"`
  - `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentDefCommandTests"` (per-field
    provenance of a resolved def, as `econ content def --id ... --json` prints it)
  - `dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~DefOperationTests"`
- The benchmark: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`;
  `engine:patched-content-load` median 289.7 ms against its 600 ms budget.

### Status: needs owner (one CI job, not this goal's)

CI on the branch head (`91c721f`, run 48941215847) is red and nothing here can clear it. Three of the four
gate jobs pass (`ubuntu-latest`, `macos-latest`, `native-aot`); `windows-latest` fails in `tests (all)` on a
process timeout inside `Economicon.Quality.Tests`
(`Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`, `check.ps1`
stopped after 5 minutes), and `compare-trails` then fails downstream because that job never wrote its hash
trail. That test spawns `check.ps1` over a scratch repo and touches nothing this goal changed; the identical
timeout is red on `main`'s own head (run 48920359056) and a sibling of it failed run 48892920936, so it is the
hosted Windows runner being too slow for those timeouts (`tests (all)` 1,303s there against 457s on the
owner's PC). No task was added: no *Done when* item depends on it and it is red without this branch.
`gh run rerun` is outside the allowed `gh` set, so re-running the failed jobs needs the owner. Follow-up
below.

### Final review

Two rounds. Round 1: FIX FIRST, two blocking findings, both accepted and built as T10 and T11 (stage (c) needed
two runs to list every kind; a field written beside an operation was silently dropped). Round 2: **SHIP**, no
findings - both fixes hold, including under a 3,000-case fuzz of the whole load, mutation probes that restore
each bug (all killed by the committed tests) and byte-identical fault ordering under a second run and a `tr-TR`
culture. No disagreements with either round: every round-1 finding was accepted, and round 1's non-blocking
notes and risks are the follow-ups listed below.

### Assumptions made (reverse any)

- A1: how a mod writes a change - a def-shaped body under the name of the change (`"patch": { ... }`).
- A2: `add` refuses an ID that is already declared, rather than overwriting it.
- A3: a value is written over, a record merges field by field, a list is replaced whole.
- A4: inheritance is resolved after every pack's operations, not before.
- A5: a record written over something that is not a record is refused, naming both places.
- A6: a def inherits only from a def of its own type.
- A7: a def with a parent is judged complete on its resolved form, a def without one on its own fields.
- A8: there are no template-only defs; a parent is a def like any other and loads itself.
- A9: what a def is and what it builds on (`type`, `id`, `parent`) are written on the entry, never inside a change.
- A10: one pack mentions a def by name once.
- A11: a def is judged complete where it is declared, so a change cannot fill a gap it left.
- A12: a pack may bring back a def an earlier pack removed.
- A13: everything wrong with a load's parents, operations and references is reported in one run, and no fault
  is reported as a follow-on of another on the same def.

### Decisions recorded

- T1: how a pack writes a patch, a replace and a remove; what `add` means; how two trees merge; and that
  inheritance runs after the operations (measured against RFC 7386, Kubernetes strategic merge and RimWorld).
- T2: where resolving sits among the loading stages, and where a required field is judged.
- T2: how deep a parent chain may be (20) and that it is walked iteratively, never recursively.
- T3: where a replaced def sits in the result, and how many times a def is bound.
- T4: what order the resolving stage reports its faults in.
- T5: how a resolved def's provenance is stored.
- T6: how the sample mod's files reach a test.
- T7: the per-case fuzz timeout for a busy PC.
- T7: whether wide inheritance and many operations on one def want limits of their own (they do not).
- T9: how the one new benchmark baseline gets written; the tail of the scenario's budget; and what the 2,000
  patches, 1,000 replaces and 500 removes land on.
- T10: the merged fault list is ordered by place (pack read order, file, line, column) rather than lane by lane.
- T11: a field written beside an operation is refused under the existing `unknown-field` kind, not a new one.

### Notes for review from the full gate (four, each with its reason)

- Test renamed: `Bind_ADefAssembledFromTwoFiles_GivesEachFieldTheFileItCameFrom` ->
  `Bind_ADefMergedFromTwoFiles_...`, rewritten to merge through the new `MergedFields.Of` instead of
  hand-assembling the field list, which was `m3-defs-binding`'s placeholder for this goal's merge (T1).
- Test rewritten: `Bind_ADefWithAFieldUnderAReservedName_SaysSoNamingTheName` ->
  `Bind_ADefWithAFieldUnderANameTheLoaderReads_PassesOverItAndBindsTheDef`, which is this goal's first
  *Done when* item: the five names are read by the loader now instead of refused. A second test keeps the old
  fault's remaining sense (a reserved name inside a nested record is still a stray field) (T2).
- Test rewritten: `Of_TheSameDefIdInTwoPacks_IsNoFaultAtAll` -> `..._LeavesOnlyTheLaterPacksDef`. It asserted
  the old boundary (both defs load); it now asserts the replacement the goal asks for (T3).
- `src/Economicon.Content/PublicAPI.Unshipped.txt` changed: declares `ContentStage.Resolving` and the five new
  fault kinds, and renumbers `ContentStage.Rules` so the enum reads in stage order (T2, T3).

Also noted earlier in the goal and already reasoned in progress.md: `tests/Economicon.Content.Tests.csproj`
gained `PredefinedCulturesOnly=false` so the operations' culture test can make a `tr-TR` culture (T3).

### Questions still parked

None. Every question this goal raised was an implementation choice and is recorded as an assumption above.

### Follow-ups

- Finer list operations than whole replacement (goal.md puts them *Out*).
- Clearing a field by writing `null` - refused today with a located error; a real "clear this" operation would
  be a design choice.
- `"patch": {}` changes nothing and is no fault; a warning channel, which the loader has none of, is where
  saying so would belong.
- `ContentErrorKind.ReservedFieldName` now has no reporter and never will; removing a value from a public enum
  is the owner's call.
- A small type to hold what one load collects, instead of filling `DefOperations.Defs` after the constructor.
- A test case with two stray fields beside one operation: only the first is locked down today (round 2).
- Fuzz `ContentLoad.Of` as well as `DefSet.Of`, so the combined stage-(c) path is fuzzed too (round 2).
- The benchmark fixture's sizes are `const`s, so the scenario cannot be scaled without a code edit (round 1).
- `DefResolvingFuzzTests` finds the sample packs by enumerating the folders beside it, so a later child
  shipping a faulty-by-design pack would break it quietly (round 1).
- `MergedFields.CannotBeMerged` looks unreachable through `DefSet.Of` (round 1).
- `Program.Main` still hands the verbs no `DefTypeRegistry`, so the def-level checks are reachable in-process
  only until M6 (round 1).
- Give `Economicon.Quality.Tests`' spawned-process timeouts headroom on the hosted Windows runner, or scale
  them by a CI environment variable the way the entity count already is (the CI failure above).
- `errors.skipped` reads 0 when faults are cut to the 50 shown, because `skipped` means "passed over by
  `--skip`". Pre-existing, untouched by this goal (round 2).

### The check

CI on the branch head: red on `windows-latest` only, on the pre-existing timeout described under *Status*.

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/m3-inheritance-patching`: **GREEN in 490.7s**
(build 30.8s, tests (all) 457.4s, guard scan 2.5s), four notes for review, all listed above.
