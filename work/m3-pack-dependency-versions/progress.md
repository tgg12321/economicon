# Progress

## Planned 7 tasks (plan, 2026-12-10)

`plan.json` holds the plan: the 7 *Done when* items of goal.md as outcomes, and 7 tasks whose acceptance
criteria trace back to them.

**Why 7 and not the "about five" goal.md sketches**: the `plan-goal` skill asks for 6 to 8, and two of
goal.md's five steps are each two coherent pieces. Its step 1 (the decision record) is not a task of its own
under the skill's rule that a record goes with the behaviour it decides, so the record rides with the one
piece of behaviour that is already settled by the owner's own notation: the shared range reader and the
no-match fix (T1). Its step 4 bundles the tool's output, the mod-pack proof and the unchanged-packs checks,
which is three sessions of work and two different kinds of proof, so it becomes T4, T5 and T6. Steps 2, 3 and
5 are one task each. Nothing is a layer: every task leaves the repo green with behaviour a test can see.

Order and why:

1. **T1** takes the risk goal.md flags first: refusing a range no version could match tightens `gameVersions`,
   a field every committed pack already writes, so it lands alone with a test over every committed `pack.json`
   showing nothing breaks. It also fixes the `m3-content-packs` follow-up and settles the entry form on paper,
   which T2 then builds, so every later task reads one range reader.
2. **T2** is the manifest half of outcome 1: the new entry form, its reading faults and the fuzz target over
   both forms. It ends where the manifest's knowledge ends - a manifest cannot know another pack's version.
3. **T3** is outcome 2: the ordering fault, the no-follow-on cases and the range edges, in the one place the
   other pack's version is known (`PackOrder.PackFaults`).
4. **T4** proves it the way the moddability rule asks, through `PackSet.Open` alone with a committed test pack
   that names the versions it needs. It comes before the tool so the proof does not depend on the CLI.
5. **T5** is outcome 5 and the precise-errors tests of outcome 2: the dependency's range in the JSON and the
   text output, and the version fault in the seeded sets. This is the one change this goal makes to an
   existing expectation, which is why it is a task of its own and why its edits are named here.
6. **T6** is outcome 3, the regression guard: the committed packs load as they did, the six-pack set in all
   720 orders gives the same order with and without ranges, and every other existing test is unedited. It runs
   after T5 because "unedited apart from T5's" is only checkable once T5's are edited.
7. **T7** is outcome 6: the scenario against its budget and baseline, plus the one-off measurement of what the
   new form costs at 200 packs, which goal.md asks for instead of changing the scenario.

Outcome 7 (gates) is confirmed once by `finish-goal`: the full check and CI on the goal branch. T6 carries the
one part of it that belongs to a task, the gate in `../tradegame-game`, because that is where the public API
and the CLI output changes could break a repo this one cannot see.

**Risks and where each is met:** the `econ content` JSON shape (T5, with every edited expectation named); the
no-match fix tightening `gameVersions` (T1, with the run over every committed pack); a later optional or
incompatible declaration (T1's record checks the chosen form against it); the bench fixture race (T7's notes);
a busy PC (T7, re-measured quieter before a miss counts).

**Settings and owner files these tasks will change:** `src/Economicon.Content/PublicAPI.Unshipped.txt` in T1
(the range type's name and the dependency's range), T2 (the entry form's surface) and T3 (the new fault kind),
which goal.md grants under *Owner files this goal may change*. No other owner or process file is needed; if one
turns out to be, that is a question for the owner.

## T1 done: one range reader for both fields, and a range nothing can match is refused (2026-12-11)

**What changed.** `GameVersionRange` is now `PackVersionRange` (file, type, test class and the declared
public API), its doc comment says it is the one notation both a game-version field and a dependency write,
and its reader refuses a range no version at all could match. `TakeGameVersions` in
`src/Economicon.Content/PackManifest.cs` is the only caller and reads through the renamed type; nothing else
in `src/` or `tests/` named the old type.

**How the no-match check works now.** The reader used to keep the two written bounds and a flag each for the
brackets, and asked whether the bounds differed - which is not the same question, because a version's parts
are whole numbers. It now works each side out to the version it actually allows (an excluded low bound means
the next version there is; an excluded high bound the previous one; an open side the smallest or largest
version there is) and keeps those two. A range nothing fits is then one comparison: its smallest is above its
largest. `Allows` fell from seven fields and four branches to two fields and one comparison, and the check
now covers the one-sided cases the old one skipped (`(999999999.999999999.999999999,)` and `(,0.0.0)`).

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 43.0s (build, fast tests, guard scan). Red first: four cases
failed before the fix (`(1.0.0,1.0.1)`, `(1.0.999999999,1.1.0)`, `(999999999.999999999.999999999,)`,
`(,0.0.0)`), then `PackVersionRangeTests` 67 passed. Tests:
`TryRead_NotARangeOrARangeNoVersionCouldMatch_IsRefused` gained those four and `(2.0.0,1.0.0)`;
`Allows_AVersionInsideOrOutsideTheRange_SaysWhich` and `ToString_TheTextARangeWasReadFrom_PrintsThatTextAgain`
gained `[1.0.0,1.0.0]`, `(1.0.0,1.0.2)`, `(1.0.0,1.1.0)` and `(1.0.999999999,1.1.1)` (the range edges T1 asks
for; `[1.2.3]`, `[1.2.0,)`, `(,2.0.0]` and `(,)` were already there);
`PackManifestTests.Read_AMalformedGameVersionRange_IsMalformedGameVersionsAtItsLineNamingIt` gained
`(1.0.0,1.0.1)` as a case, so a manifest writing one is one `malformed-game-versions` fault at its line with
its pack, file and line - no existing case or assertion of that test changed.

**The run over every committed pack.** New `tests/Economicon.Quality.Tests/CommittedPackTests.cs` scans the
whole worktree for `pack.json` (build output aside) and reads each through `PackManifest.Read`: all four
(`samples/SampleBasePack/pack`, `testmods/packs/testpack-base-game`, `-mod-sorting-first`, `-mod-sorting-last`)
read with no fault, so the tightening breaks none of them. It is in the quality suite because it is a claim
about the repo's committed files, which is what that project's `Worktree.Root` tests are for, and it is found
by scanning so a pack committed later is read the day it is written. Proof that it bites: with
`testpack-base-game`'s `gameVersions` set to `(1.0.0,1.0.1)` by hand the test failed naming that file and
line, and the edit was reverted.

**Looked at it.** `econ content validate testmods/packs/testpack-base-game
testmods/packs/testpack-mod-sorting-first testmods/packs/testpack-mod-sorting-last --json`: exit 0,
`"ok":true`, the three packs in load order with reasons `id-tie-break`, `follows-dependency`, `id-tie-break` -
the same output as before this task, since T1 changes no output shape. A scratch pack declaring
`"gameVersions": "(1.0.0,1.0.1)"`: exit 1 and one fault, `{"stage":"reading","kind":"malformed-game-versions",
"pack":"emptyrange","path":"pack.json","line":4,"column":19,...,"ids":["(1.0.0,1.0.1)"]}`, and the text output
the same fault on one line. The scratch folder was removed.

**Notes for review.** `src/Economicon.Content/PublicAPI.Unshipped.txt : changed (the declared public API)` -
the range type's rename, which goal.md grants under *Owner files this goal may change*; the entries are the
same members under the new name, nothing added or removed.

### Decision: how does a dependency entry carry a version range? (T1, 2026-12-11)

**Options:**

- **(a) The entry is either a pack-ID string, as today, or an object with the ID and the range**
  (`{"id": "testpack.base", "versions": "[1.2.0,)"}`), goal.md's own default. The range is A18's bracket
  notation read by `PackVersionRange`. NuGet's documented table is a single interval with a lower and/or upper
  bound - `[1.0,2.0]`, `(1.0,2.0)`, `[1.0,2.0)`, `[1.0,)`, `(,1.0]`, `[1.0]`, with `(1.0)` listed invalid and
  a bare `1.0` meaning "Minimum version, inclusive" - which is exactly the shape A18 already adopted for
  `gameVersions`, so this option needs no second notation and no second reader.
- **(b) Factorio's dependency string**: the entry stays a string and carries the range inside it,
  `"<prefix> internal-mod-name <equality-operator> <version>"`, e.g. `"? some-other-mod >= 4.2.0"`. The page
  is explicit that an entry "consists of up to three parts", that the operators are `<, <=, =, >= or >`, and
  it gives no two-sided form at all: a range with both ends needs two entries, and the page does not say
  whether that is allowed. Its later declarations are prefix characters in the same string (`!`
  incompatibility, `?` optional, `+` recommended, `(?)` hidden optional, `~` no effect on load order), so
  adding one changes how the whole string parses.
- **(c) npm's map**: `dependencies` becomes an object from pack ID to range string. npm's own page says
  "Dependencies are specified in a simple object that maps a package name to a version range", and its ranges
  are space-separated comparators with `||` unions (`">=1.0.2 <2.1.2"`), not an interval. Telling is what npm
  had to do when a per-dependency flag was wanted: `peerDependenciesMeta` is a *separate* object keyed by
  package name ("it allows peer dependencies to be marked as optional"), because a string value has no room
  for a field.

**Sources** (all opened in this session): learn.microsoft.com/en-us/nuget/concepts/package-versioning, the
*Version ranges* table; lua-api.factorio.com/latest/auxiliary/mod-structure.html, the `dependencies` field and
its *Dependency* subsection; docs.npmjs.com/cli/v10/configuring-npm/package-json, `dependencies`,
`peerDependenciesMeta` and `optionalDependencies`. (wiki.factorio.com/Tutorial:Mod_structure, which
`m3-content-packs` cited, is now only a redirect notice to the lua-api page.)

**Chosen: (a).** Three reasons, in order of weight.

1. **A18's notation is already the engine's, and only (a) can carry it.** A dependency range has to be able to
   say "1.2.0 up to but not including 2.0.0", which is one interval; Factorio's single comparison cannot say it
   in one entry and npm's comparator strings say it in a grammar A18 did not adopt. (a) is the only option
   where `gameVersions` and a dependency's range are the same text through the same reader, which is what the
   goal's "one way of writing versions" is.
2. **Room for the later declarations, with nothing reinterpreted.** goal.md keeps optional dependencies,
   load-before rules and incompatible-with out of scope but requires that a later field not change what an
   entry written now means. On the object form, each is a new named field: an entry with `id` and `versions`
   keeps exactly those two values whatever is added beside them, and an unknown field in a manifest is already
   a reading fault today (`ContentErrorKind.UnknownField`), so no pack can be relying on another field meaning
   anything. The check against the rule, concretely: adding `"optional": true` later leaves
   `{"id": "x", "versions": "[1.0.0,)"}` a required dependency needing those versions, because absent means
   the default and the default is what it means today. Option (b) fails this check - a new prefix character
   changes how the whole string parses, and Factorio's own `!` already has to override the version part
   ("if incompatibility is used, version is ignored") - and (c) fails it too, as npm's own
   `peerDependenciesMeta` shows a flag has to go in a second parallel map.
3. **The range gets its own line and column.** Design §7 wants every content error at the line a modder
   edits. In the object form the range is its own JSON value with its own position, so a fault about the
   range points at the range and a fault about the ID points at the ID. A combined string has one position
   for both, and splitting it on spaces also makes a malformed ID and a malformed range harder to report as
   the two different faults they are.

The field is named `versions`, camelCase per A15, and it reads beside `gameVersions` the way it should: the
game's versions in the manifest's own field, the dependency's versions on the dependency.

**Rejected for (b) and (c) beyond the above:** (b) brings prefixes for declarations this goal puts out of
scope, so adopting its string form would invite them in by the back door; (c) replaces the dependency array
with a map, which would break every `pack.json` already written - the one thing this goal must not do.

## T2 done: a dependency can say which versions of that pack it needs (2026-12-11)

**What changed.** A dependency entry in `pack.json` may now be written either as today, a pack ID in quotes,
or as an object with the pack's ID and the versions of it this pack works with:
`{ "id": "testpack.base", "versions": "[1.2.0,2.0.0)" }` (A2's form, field names camelCase per A15). The
range is read by `PackVersionRange.TryRead`, the same reader `gameVersions` goes through, so the two fields
cannot drift. `PackDependency` grew `Versions` (null when the entry names the pack by ID alone, which means
any version of it, exactly as before) and `VersionsWhere` (the range's own line and column, so a fault about
the range points at the range and one about the ID at the ID). The new fault kind
`MalformedDependencyVersions` (50, `malformed-dependency-versions`, A4) is appended after `main`'s last kind.

**The reading faults**, each one fault at the line it is at, with the pack, the file, the line and the IDs:
a range that is not a range or that no version could match (`malformed-dependency-versions`); an entry of the
new form with no `id` (`missing-field`, naming `id`); with a field the entry does not have
(`unknown-field`, naming it - so a pack cannot write `optional` today and be left believing it was
understood); with `id` or `versions` of the wrong type (`wrong-field-type`, naming the field); a malformed
pack ID in the new form (`malformed-pack-id`, at the ID's line). An entry that is neither form (a number,
`null`, an array, a boolean) is one `wrong-field-type` naming `dependencies`, which is what `main` already
did for `[1]` - that existing test case passes unedited.

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 44.8s (build, fast tests, guard scan). Red first: the seven
new behaviours failed to compile or failed as written before the reader was changed. `PackManifestTests` 61
passed, with the new tests `Read_ADependencyWithARange_GivesItsIdAndTheRangeItNeeds`,
`Read_ADependencyNamedByIdAlone_CarriesNoRange`, `Read_ADependencyEntryNamingOnlyItsId_CarriesNoRange`,
`Read_BothFormsOfEntryInOneManifest_KeepsEachAsItWasWritten`,
`Read_ADependencyWrittenOverSeveralLines_GivesTheIdAndTheRangeTheirOwnLines`,
`Read_ADependencyRangeThatIsNotARange_IsMalformedDependencyVersionsAtItsLineNamingIt` (5 cases),
`Read_ADependencyEntryWithNoPackId_IsMissingFieldAtTheEntrysLineNamingTheIdField`,
`Read_ADependencyEntryWithAFieldItDoesNotHave_IsUnknownFieldAtItsLineNamingIt`,
`Read_ADependencyEntrysFieldOfTheWrongType_IsWrongFieldTypeNamingTheField` (4 cases),
`Read_AMalformedPackIdInADependencyEntry_IsMalformedPackIdAtTheIdsLineNamingIt` and
`Read_ADependencyEntryOfNeitherForm_IsWrongFieldTypeNamingDependencies` (4 cases). No existing
`PackManifest`, `PackVersion` or range test was edited.

**The fuzz target.** `PackManifestFuzzTests` draws dependency lists from `DependencyLists`, which now holds
both forms and the broken variants of the new one (a range that is not one, a no-match range, a range of the
wrong type, no `id`, an unknown field, a repeated key, `{}`, `null`, an array), and the valid manifest it
mutates carries one entry of each form. 10,000 cases in `check.ps1 -Full`, every one a manifest or one
content error and no other exception; 529 of 10,000 came back as manifests (350 on `main`, floor 100), and
each one's dependency ranges are readable by the same reader with every entry and range at a line above zero.

**Looked at it.** Three scratch packs (`t2base` 1.2.0, a mod depending on it as
`{ "id": "t2base", "versions": "[1.2.0,2.0.0)" }`, and one writing `"versions": "1.2.0"`), loaded through
`econ content validate`. The sound pair: exit 0, `"ok":true`, both packs in load order with reasons
`id-tie-break` and `follows-dependency`. The broken one: exit 1 and one fault,
`{"stage":"reading","kind":"malformed-dependency-versions","pack":"broken","path":"pack.json","line":6,`
`"column":35,...,"ids":["1.2.0"]}`, the message naming how a range is written and that `gameVersions` is
written the same way; the text output the same fault on one line. The range's own column (35) is the range's,
not the entry's, which is the point of keeping its place. The CLI does not yet list a dependency's range
beside its ID - that is T5. The scratch folder was removed.

**Why `PackManifest.cs` was split.** The reader grew past the 400-line file limit the guard enforces, so the
field-by-field reading moved to `PackManifest.Reading.cs`, a partial of the same class (the pattern
`PackOrder.Circles.cs` and `PackOrder.PlayerOrder.cs` already use): `PackManifest.cs` is now what a manifest
is and how one is obtained, the new file the one place an untrusted pack's declaration is interpreted. No
behaviour moved with it.

**Notes for review.** `src/Economicon.Content/PublicAPI.Unshipped.txt : changed (the declared public API)` -
`PackDependency`'s `Versions` and `VersionsWhere` and the new `MalformedDependencyVersions` kind, which
goal.md grants under *Owner files this goal may change*.

**Follow-up noticed.** A reading fault names the pack by the folder it was found in (`"pack":"broken"`
above), not by the ID the manifest declares, because `UnderTheIdItDeclares` runs after reading. That is
`main`'s behaviour for every reading fault and no *Done when* item asks for it to change, so it stays as it
is.

## T3 done: a pack a dependency needs, at a version it does not work with, is a fault (2026-12-11)

**What changed.** When packs are ordered, a dependency entry that asks for versions of a pack the set has
at a version outside them is one new fault, `DependencyVersionMismatch` (51,
`dependency-version-mismatch`), appended after `main`'s last kind and declared in the public API. It is a
stage (a) ordering fault at the range's own line and column, naming the pack, the manifest file, the
dependency's ID, the version found and the range wanted, with the pack and the dependency as its IDs - the
same two `MissingDependency` carries. A pack set holding one has no load order, as with every other ordering
fault.

The check lives in `PackOrder.PackFaults`, where the other pack's version is known, and `PackFaults`' one
walk over the packs in ID order was kept: the dependency half of it moved into `DependencyFaults`, a method
of its own, because the grown method passed the 50-line limit. `Ordered`, the player order and the reasons a
pack sits where it does were not touched, so a range adds a fault and never moves a pack. An entry naming a
pack by ID alone carries no range and is not checked at all.

**The no-follow-on rule.** The missing-dependency check now looks the dependency's place up instead of
asking whether it exists, and an entry whose pack the set has not stops there: it is one missing-dependency
fault and no version fault, because the missing pack is the one thing the modder must fix (and the version
check has no version to read). A pack depending on a pack that carries a version fault gets no fault of its
own, because the check only ever reads a pack's own entries. A version fault and a circle on one entry are
each reported, from two independent passes.

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 33.1s (build, fast tests, guard scan). Red first: the four
references to the new kind would not compile; then, with the kind in place and the fault block taken out
again, the 11 new behaviour tests failed, and with the fault block in but the missing-dependency `continue`
dropped, `Of_ADependencyWithARangeThePackSetHasNot_IsOnlyMissingAndNotAlsoOutsideItsRange` failed - so every
one of the 12 new behaviours bites. `PackOrderTests` 44 passed. New tests:
`Of_ADependencyPresentAtAVersionOutsideItsRange_NamesBothPacksTheVersionAndTheRange`,
`Of_APackSetWithAVersionFault_GivesNoLoadOrderAtAll`,
`Of_ADependencyWithARangeThePackSetHasNot_IsOnlyMissingAndNotAlsoOutsideItsRange`,
`Of_APackDependingOnAPackWithAVersionFault_GetsNoFaultOfItsOwnForThat`,
`Of_AVersionFaultAndACircleOnTheSameEntry_ReportsEachOfThem`,
`Of_ADependencyRangeAtItsEdges_FaultsOnlyWhenTheVersionFoundIsOutsideIt` (11 cases: the low and the high
bound included and excluded, above and below an open side, a pinned version found and not found, and
`(,)`), `Of_AnEntryWithARangeBesideOneWithNone_ChecksOnlyTheEntryThatAsksForVersions`,
`Of_OnePackNamedTwiceWithRangesItIsOutside_IsOneFaultPerEntryAtItsOwnLine` (A6: two faults, lines 6 and 7)
and `Of_OnePackNamedTwiceWithRangesItSatisfies_IsOrderedWithoutAFault`. No existing test's body or
expectation changed; the file's private manifest helpers took a version parameter and a dependency entry
written as `"<id> <range>"` now becomes the object form, so a test can state a pack's own version and a
dependency's range while every entry still sits on its own line.

**Looked at it.** Three scratch packs (`t3base` at 1.2.0, `t3mod` needing
`{ "id": "t3base", "versions": "[1.2.0,2.0.0)" }`, `t3modbad` needing `"[2.0.0,)"`), through
`econ content validate`. The pair that fits: exit 0, `"ok":true`, `t3base` then `t3mod` with reasons
`id-tie-break` and `follows-dependency`. The one that does not: exit 1, no pack in the load order and one
fault, `{"stage":"ordering","kind":"dependency-version-mismatch","pack":"t3modbad","path":"pack.json",`
`"line":6,"column":35,...,"ids":["t3modbad","t3base"]}`, its message "pack 't3modbad' needs pack 't3base' at
versions [2.0.0,) and the one being loaded is 1.2.0"; the text output the same fault on one line with
`t3modbad/pack.json:6:35`. Column 35 is the range's, not the entry's, so the modder is pointed at the text he
has to change. The CLI still lists a dependency as its ID alone, with no range - that is T5. The scratch
folder was removed.

**Notes for review.** `src/Economicon.Content/PublicAPI.Unshipped.txt : changed (the declared public API)` -
the new `DependencyVersionMismatch` kind, which goal.md grants under *Owner files this goal may change*.

**Follow-up noticed.** Nothing new. The CLI's dependency listing and the precise-errors sets are T5's, the
mod-pack proof through `PackSet.Open` alone is T4's, both already planned.

## T4 done: a mod pack that says which versions of the pack it needs it works with (2026-12-11)

**What changed.** Three test packs committed under `testmods/packs`, each a mod with no game meaning in a
folder named nothing like the ID it declares, and each differing from the other two in one thing only: how
it writes its single dependency on the base test pack (`testpack.base`, at 1.0.0).

- `testpack-mod-with-a-range-that-fits` (`testpack.asks-for-versions`): `{ "id": "testpack.base",
  "versions": "[1.0.0,2.0.0)" }`, a range the base pack's version is inside.
- `testpack-mod-with-a-range-that-misses` (`testpack.asks-for-a-later-base`): the same entry asking for
  `[2.0.0,)`, which the base pack is not at.
- `testpack-mod-with-no-range` (`testpack.asks-for-any-version`): `["testpack.base"]`, the entry every pack
  written before this goal writes.

All three IDs sort before `testpack.base` ordinally, so loading after it is the dependency winning over the
ID tie-break rather than the tie-break agreeing by chance. The three packs committed on `main` were not
edited and no `src/` file names any of the new packs.

**How the excluding-range case is seeded, and why.** As a second committed pack rather than a variant a test
writes. T9 of `m3-content-packs` chose committed test packs over generated ones, and the reason holds twice
over here: the fault is about bytes a modder wrote, so the bytes have to be in the repo where the owner (or
an agent) can point `econ content validate` at them by hand - which is how it was looked at below. A variant
written at test time would check a manifest the repo does not hold. The cost is one more folder of eleven
lines; what it buys is that all three forms of the same mod are side by side on disk and readable.

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 19.6s (build, fast tests, guard scan). Red first: with the
three tests written and the packs not yet committed, `ModPackTests` was 3 failed / 8 passed - `PackSet.Open`
on a folder that is not there, so each new behaviour bites on the pack it names. Green after the packs:
`ModPackTests` 11 passed. New tests:
`Open_AModAskingForVersionsOfTheBasePackThatIncludeTheOneItIsAt_LoadsItAfterTheBasePack`,
`Open_AModAskingForVersionsOfTheBasePackThatExcludeTheOneItIsAt_NamesBothPacksAndBothVersions` (the fault's
kind, its two IDs in order, the pack and file and a line above zero, and the message carrying both the range
wanted and the version found, with no load order and `Ok` false) and
`Open_AModNamingTheBasePackByIdAlone_LoadsItAfterTheBasePackAsItAlwaysHas` (and that the entry carries no
range at all). Each reaches the packs through `PackSet.Open` alone - no internal helper, no
`InternalsVisibleTo`, and the base pack is one source in the same call as the mod.

**The one test edited.** `tests/Economicon.Quality.Tests/TestPackNamesTests.cs`: the list of names the
`src/`-wide scan looks for gained the three folders and the three IDs. The list is the scan's own guard
against passing by finding nothing to look for, so a new test pack must be added to it; no test body or
expectation changed, and `NoFileTheEngineShips_NamesATestPack` passes unedited. `CommittedPackTests` reads
each committed manifest on its own, so the pack whose range nothing in its set satisfies is no fault there -
an unsatisfiable range is an ordering fault, not a reading one.

**Looked at it.** `econ content validate` on the committed packs, by hand:
- base + the fitting mod: exit 0, `"ok":true`, `testpack.base` then `testpack.asks-for-versions` with
  reasons `id-tie-break` and `follows-dependency`.
- base + the missing mod: exit 1, no pack in the load order, one fault
  `{"stage":"ordering","kind":"dependency-version-mismatch","pack":"testpack.asks-for-a-later-base",`
  `"path":"pack.json","line":8,"column":42,...,"ids":["testpack.asks-for-a-later-base","testpack.base"]}`,
  message "pack 'testpack.asks-for-a-later-base' needs pack 'testpack.base' at versions [2.0.0,) and the
  one being loaded is 1.0.0"; the text output the same fault on one line at `pack.json:8:42`, which is the
  range itself.
- base + the ID-alone mod: exit 0, two packs in load order, `needs:testpack.base`.

The listing still shows a dependency as its ID alone (`"dependencies":["testpack.base"]`) even for the mod
that carries a range - the range is read and checked but not yet shown, which is T5.

**Notes for review.** No new line in `check.ps1`'s notes; the one it still lists
(`src/Economicon.Content/PublicAPI.Unshipped.txt : changed`) is T1 to T3's, with its reason in their entries.

**Follow-up noticed.** Nothing new.

## T5 done: `econ content validate` shows the versions a dependency asks for (2026-12-11)

**What changed.** A dependency in the pack listing is no longer a bare pack ID: it is the ID and the range
the manifest asked for, in both outputs.

- `--json`: `"dependencies":[{"id":"testpack.base","versions":"[1.0.0,2.0.0)"}]`, and `"versions":null` for
  an entry that named a pack by ID alone (A7: any version of it). A new `DependencyListed` record carries
  the pair; `PackListed.Dependencies` holds those instead of strings. Both are internal to the CLI, so no
  declared public API changed.
- The text line: `needs:testpack.base@[1.0.0,2.0.0)`, and `needs:testpack.base` with no range.

Nothing else about the output moved: the totals, `limit`, `skipped` and paging for packs and for faults are
what they were (A32), the exit codes are 0, 1, 2, 3 as before, and the version fault is reported through
`ContentError`'s existing JSON form, which T3 already gave it - this task added no reporting path for it.

### Decision: the JSON and text shape of a dependency in `econ content` output (T5, 2026-12-11)
**Options:** (a) An object with `id` and `versions`, the two field names the manifest itself writes (A2), and
`versions` null when the entry carried none. What the tool prints then reads as what the modder wrote, so
there is one vocabulary for the file and for the output, and a later field on a dependency entry (an optional
or incompatible-with declaration, which goal.md leaves to a later goal) is a new field here too rather than a
reshaping. (b) Keep the array of ID strings and add a second, parallel array or object of ranges beside it
(what npm had to do for `peerDependenciesMeta`, read in T1 and recorded in A2): nothing in the output would
break, but a reader would have to join two lists by index to answer "which versions does this entry ask
for", and a third per-entry field would need a third list. (c) Keep a string and encode the range in it
(`"testpack.base@[1.0.0,2.0.0)"`): no new type, but every reader would have to parse it, which is what a
structured output exists to avoid (.claude/rules/visibility.md).
**Sources:** the repo in this session - `src/Economicon.Cli/ContentCommand.cs` and
`src/Economicon.Cli/PackListed.cs` for the shape on `main`, `src/Economicon.Content/PackDependency.cs` for
what a dependency now is, and A2's record of npm's parallel-object workaround. No external source decides a
shape of this repo's own output; the two runs below are the measurement.
**Chosen:** (a). It is the only option under which the output names a dependency's parts the way the manifest
names them, and it costs one 14-line internal record. The text line is for a person, so it stays one word
per dependency: `id@range`, where the `@` cannot be confused with the ID because a pack ID holds only
lowercase letters, digits, `_`, `-` and `.` (`NamespacedId.ReasonItIsNotAPackId`). Entries on that line are
still joined with `,` and a range writes a `,` inside its brackets, which a person reads without trouble and
a tool never has to: a tool reads `--json`.

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 23.3s (build, fast tests, guard scan). Red first:
`ContentValidate_ADependencyThatNamesVersions_ListsThePackIdAndTheRangeItNeeds`,
`ContentValidate_ADependencyNamedByIdAlone_ListsItWithNoRangeAtAll`,
`ContentValidate_WithoutJson_ShowsADependencysRangeBesideItsPackId` and the existing whole-pack-set listing
test all failed against the old shape (4 failed / 47 passed), so each new behaviour bites. Green after the
change: `ContentCommandTests` 51 passed. Also new:
`ContentValidate_ADependencyAtAVersionOutsideItsRange_NamesBothPacksTheVersionAndTheRange` (the fault's
kind, stage, pack, its two IDs in order, a line above zero and the message carrying both versions).

The precise-errors sets gained the two new kinds:
`ContentValidate_APackSetSeededWithOneFault_ExitsOne_AndReportsItExactlyOnce` has a case for
`malformed-dependency-versions` (a manifest whose dependency range is `"nope"`) and one for
`dependency-version-mismatch` (a base pack at 1.0.0 beside a mod asking for `[2.0.0,)`), each exiting 1 with
that fault once and nothing else, with pack, file, line, stage and kind;
`ContentValidate_EveryKindOfOrderingFaultOnePerManifest_ReportsThemAllInOneRun` gained a seventh pack
(`wants-later`, asking `before` for `[2.0.0,)`) and still reports every ordering kind exactly once in one
run; `ContentValidate_EveryKindOfReadingFaultOnePerPack_ReportsThemAllInOneRun` gained a pack with a
dependency range that is not one and still reports every reading kind once.
`ContentValidate_TheSamePacksWithoutTheirFaults_ExitsZeroWithNoFaults` now gives one of those packs a range
its dependency satisfies and still exits 0 with no faults.

**The tests edited, and why.** Two files, both in `tests/Economicon.Cli.Tests`:

- `ContentCommandTests.cs`, one expectation:
  `ContentValidate_AWholePackSet_ExitsZero_AndListsThePacksInLoadOrderWithTheReasonForEachPlace` read
  `dependencies[0]` as a string and now reads `dependencies[0].id`. It is the one test whose expected JSON
  this goal changes, and the change is exactly the shape the task was given to build.
- `PackFolder.cs`, the manifest helper: its `dependencies` argument now separates entries with `;` instead of
  `,`, because a version range writes a `,` inside its own brackets, and an entry may be written as
  `<id> <range>` to get the object form. Every call site passes a single dependency, so none changed. This is
  the same convention `PackOrderTests`' helper took in T3.

No other test's body or expectation changed, and no paging or exit-code test was touched.

**Looked at it.** `econ content validate` on the committed test packs, by hand:
- base + the fitting mod + the ID-alone mod, `--json`: exit 0, `"ok":true`,
  `{"id":"testpack.base","versions":"[1.0.0,2.0.0)"}` on `testpack.asks-for-versions`,
  `{"id":"testpack.base","versions":null}` on `testpack.asks-for-any-version`, and `"dependencies":[]` on the
  base pack; `"errors":{"total":0,...}` and the packs' `total`, `skipped` and `limit` as before.
- the same three as text: exit 0, `needs:testpack.base@[1.0.0,2.0.0)` on the mod that asks for versions and
  `needs:testpack.base` on the one that does not, `needs:-` on the base pack, then `no faults`.
- base + the mod whose range misses, `--json`: exit 1, `"packs":{"total":0,...}` (no load order) and one
  fault, `{"stage":"ordering","kind":"dependency-version-mismatch","pack":"testpack.asks-for-a-later-base",`
  `"path":"pack.json","line":8,"column":42,...,"ids":[...]}`, message "pack
  'testpack.asks-for-a-later-base' needs pack 'testpack.base' at versions [2.0.0,) and the one being loaded
  is 1.0.0".
- the same as text: exit 1, `0 packs in load order`, then
  `ordering testpack.asks-for-a-later-base/pack.json:8:42: dependency-version-mismatch: ...` on one line.

**Notes for review.** No new line. The one `check.ps1` still lists
(`src/Economicon.Content/PublicAPI.Unshipped.txt : changed`) is T1 to T3's, with its reason in their entries;
this task declared nothing public, because the listing types are internal to the CLI.

**Follow-up noticed.** Nothing new.

## T6 done: today's behaviour held - the committed packs, the 720 orders and every test unedited (2026-12-11)

**What changed.** Four tests and no production code. Nothing in `src/` was touched by this task, which is
the point of it: a range is a field a pack may now write, and a pack that writes none has to load exactly as
it did before the field existed.

- `CommittedPackTests` (`tests/Economicon.Quality.Tests`) now loads the committed packs through
  `PackSet.Open`, not only their manifests through the reader.
  `Open_EveryCommittedPackThatMeansToLoad_LoadsInTheOrderAndForTheReasonsItAlwaysHas` holds the load order
  and the reason for each place against a recorded list; a pack committed later belongs in that list, which
  the file says. `Open_EveryCommittedPackIncludingTheOneCommittedToFault_FaultsOnThatPackAndNoOther` adds
  the pack committed with a version fault on purpose and gets that one fault, on that pack, with no load
  order.
- `PackOrderTests` gained `Of_TheSixPacksWithASatisfiedRangeOnEveryEntryInAllOrders_GivesThatSameOneLoadOrder`
  (the 720-order determinism test's set with `[1.0.0,2.0.0)` on every dependency entry, which every pack of
  that set is inside) and
  `Of_AnEntryByIdAloneOnAPackAtAVersionNoRangeWouldHaveNamed_OrdersItWithNoFault`, which puts the depended-on
  pack at `0.0.0` and at `999999999.999999999.999999999` - the lowest and the highest version there is - and
  the entry by ID alone still loads it with no fault.
- The six-pack set is now written once, in `SixPacksNeeding(versions)`, which `TheSixPacks()` and
  `TheSixPacksWithRanges()` both call. The existing 720-order test's body is unchanged.

**The comparison with `main`, and how the `main` side was obtained.** A throwaway detached worktree of
`main` (`f39f275`) under the temp folder the engine's own base builds use, and in it
`dotnet run --project src/Economicon.Cli -- content validate <the four packs main has> --json`; the same
command in this worktree for this side; the worktree was removed afterwards. The four packs are
`samples/SampleBasePack/pack` and the three `testmods/packs` folders `main` has. `main`'s pack-loading code
and committed packs are byte for byte the merge base's
(`git diff d9b99b6 main -- src/Economicon.Content/Pack* src/Economicon.Content/GameVersion*
src/Economicon.Content/ContentError* testmods samples src/Economicon.Cli/ContentCommand.cs
src/Economicon.Cli/PackListed.cs` is empty), so `main` and the main this goal branched from give one answer.

| | `main` (f39f275) | this branch |
|---|---|---|
| `ok` | true | true |
| load order | sample, testpack.base, testpack.a-mod, testpack.z-mod | the same |
| reasons | id-tie-break, id-tie-break, follows-dependency (testpack.base), id-tie-break | the same |
| versions and `carriesCode` | 1.0.0, 1.0.0, 2.0.0, 0.3.1; only z-mod carries code | the same |
| faults | `"total":0` | `"total":0` |
| a dependency in the listing | `["testpack.base"]` | `[{"id":"testpack.base","versions":null}]` |

The last row is the one difference, and it is T5's intended change to that output (A9). Everything that
decides where a pack loads, why it loads there and whether it faults is identical. The test packs of
`tests/Economicon.Content.Tests` are those same committed `testmods/packs` folders, copied beside the tests
by `Economicon.Content.Tests.csproj:30`, so the comparison covers them.

The whole committed set in this worktree (the four above plus the three packs T4 committed) loads as
`sample, testpack.base, testpack.a-mod, testpack.asks-for-any-version, testpack.asks-for-versions,
testpack.z-mod` - `main`'s four in `main`'s order with the two new packs that mean to load in their ID
places - and adding the pack committed to fault gives one fault and no load order.

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 31.3s (build, fast tests, guard scan).

Red first, by mutating `src/Economicon.Content/PackOrder.cs:172` and reverting it (characterisation tests
pass the moment they are written, so each was made to fail for its own reason):

- Dropping the `!` from `!wanted.Allows(found)`, so a satisfied range faults: `PackOrderTests` 19 failed /
  28 passed, the new 720-with-ranges test among them, and `CommittedPackTests` 2 failed / 2 passed - the
  load-order test with `Ok` False and the fault test naming `testpack.asks-for-versions` instead of
  `testpack.asks-for-a-later-base`.
- Reading a missing range as the pinned range `[1.0.0]`, so an entry by ID alone is checked: `PackOrderTests`
  3 failed / 44 passed - both cases of the new ID-alone test and the existing
  `Of_AnEntryWithARangeBesideOneWithNone_ChecksOnlyTheEntryThatAsksForVersions`.

Green after reverting each: `PackOrderTests` 47 passed, `CommittedPackTests` 4 passed.

**Every existing test unedited.** No test method anywhere in `tests/` was removed or renamed since the merge
base: the sorted list of test method names at `d9b99b6` is a subset of the list at `HEAD`
(`git grep -E "public (void|async Task) ..."` over `tests/**/*.cs` at both, diffed - nothing only on the
base side), which is also why `check.ps1`'s guard scan lists no removed or renamed test. The existing test
code this goal touched at all, and why, all of it recorded in the task that did it:

- `tests/Economicon.Cli.Tests/ContentCommandTests.cs` - the one expected value this goal changes
  (`dependencies[0]` read as a string, now as `dependencies[0].id`), plus the two seeded-fault lists and the
  player order gaining the new kinds and the seventh pack (T5).
- `tests/Economicon.Cli.Tests/PackFolder.cs` and `PackOrderTests`' own `Written`/`Manifest` helpers - a
  dependency argument that can carry a range (T3, T5). Helpers, no expectation.
- `tests/Economicon.Content.Tests/PackManifestFuzzTests.cs` - the generator's corpus gained entries of the
  new form and the soundness check moved from `GameVersionRange` to `PackVersionRange` (T1, T2).
- `tests/Economicon.Content.Tests/PackVersionRangeTests.cs` - the file and type renamed from
  `GameVersionRangeTests`, every test method kept its name (T1, A3).
- `tests/Economicon.Quality.Tests/TestPackNamesTests.cs` - the scan's list of test pack names gained the
  three new packs (T4).

**The game repo.** `../tradegame-game` on `main` at `89dfc51`, `git status --porcelain` empty before the run.
With the environment variable `EngineRoot` set to this worktree's path with its trailing slash and the
working directory in that repo, `pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build             6.9s
[ok  ] tests (all)       3.1s
[ok  ] guard scan        0.1s
GREEN in 10.2s
```

exit 0, and `git status --porcelain` printed nothing afterwards: no file in that repo changed. It really
built against this worktree - the `Economicon.Core.dll` it shipped
(`src/Game/bin/Release/net10.0/Economicon.Core.dll`) is md5 `e8e6ec75...`, the same bytes and the same
timestamp as this worktree's Release build and not the `economicon` checkout's (`583e8401...`).

**Looked at it.** `econ content validate` on every committed pack that means to load, as text: six packs in
load order, `needs:testpack.base@[1.0.0,2.0.0)` on the mod that asks for versions, `needs:testpack.base` on
the three that name it by ID alone, `needs:-` on the two that depend on nothing, then `no faults`. The same
set as `--json` is the load order the test records. Adding the pack committed to fault: `ok:false`, no pack
in the load order, one `dependency-version-mismatch` at `pack.json:8:42`.

**Notes for review.** No new line. The one `check.ps1` still lists
(`src/Economicon.Content/PublicAPI.Unshipped.txt : changed`) is T1 to T3's, with its reason in their entries;
this task changed no production code at all.

**Follow-up noticed.** `CommittedPackTests`' recorded load order has to gain a line when a pack is committed
to this repo, and nothing tells its author that except the test failing. A scan that derives the expectation
would not hold anything; leaving it is the trade. One line here, not a task.

## T7 done: the scenario against its budget, and what a range on every entry costs (2026-12-11)

**What changed.** No code at all, in `src/` or in `tests/`: this task measures. The one file it wrote, a
scratch test that measured the new form, was deleted when its numbers were recorded, as `m3-content-packs`'
T1 did with `ScratchTimingTests` (questions.md, A1: proof that needs this PC is recorded output, not a test).

**The machine, and what else was running.** AMD Ryzen 9 9950X3D, 16 logical processors, x64, Windows 11,
Release build, `benchmarks/baselines.jsonl` as committed. No other lane was building or testing (no `dotnet`
process at the start of the task) and the owner was not playing; a `qemu-system-x86_64` VM, Steam, Docker
Desktop and browsers were resident but idle, with `Win32_Processor.LoadPercentage` sampled at 1 to 7 % before
each measurement.

**`engine:pack-order` against its budget and its baseline.** `dotnet run -c Release --project
src/Economicon.Cli -- bench engine --json`, three consecutive passes, each exit 0 with `20 scenarios: 20
passed, 0 failed`:

| Pass | Median | 99th percentile and maximum | Hitches | Bytes | Against the baseline (17.11 ms / 22.71 ms) |
|------|--------|-----------------------------|---------|-------|--------------------------------------------|
| a | 15.99 ms | 19.07 ms | 0 | 24,020,528 | median -6.5 %, 99th -16.0 % |
| b | 15.49 ms | 18.53 ms | 0 | 24,020,528 | median -9.4 % |
| c | 18.02 ms | 23.74 ms | 0 | 24,020,304 | median +5.3 % |

The budget is a median of 50 ms and a 99th percentile and maximum of 150 ms: every pass is a third of the
median budget and an eighth of the tail. The baseline's tolerance is 10 % on the median and 25 % on the 99th
percentile; the worst of the three is +5.3 % on the median, so all three are inside it, and no pass reported
a difference outside it. `produced` reads `5200 packs ordered` (26 ticks x 200 packs), so every tick of
every pass really read and ordered all 200.

**Which measurement counted, and why.** Six passes were run in all. One - the fourth, taken immediately
after three back-to-back passes of the whole suite had just read the 200-pack fixture about a hundred times -
came in at a median of 28.38 ms and a 99th percentile of 41.90 ms, inside the budget but +65.9 % and +84.5 %
against the baseline, and that pass exited 1 on a scenario other than `engine:pack-order` (`pack-order`
itself reported `passes: true` with no failure of its own). That is the re-measure rule of goal.md,
*Performance*: it was measured on a PC this task had just loaded itself, so it does not count. The three
passes above were run after it, consecutively, with the load sampled first, and they are the measurement.
No budget was loosened and no baseline was re-recorded; `git diff d9b99b6 HEAD --
benchmarks/baselines.jsonl src/Economicon.Cli/PackOrderLoad.cs src/Economicon.Cli/EngineSuite.PackOrder.cs`
is empty, so the scenario's 200 manifests, its budget and its baseline are all untouched by this goal.

**What a range on every dependency entry costs.** Measured once, in Release, through a scratch `[Explicit]`
test in `tests/Economicon.Cli.Tests` (deleted afterwards) that:

- built the scenario's own 200 packs in a folder of its own, named with the fixture's own prefix and a fresh
  id after it, in the machine's temporary folder (`new PackOrderLoad(that folder)`), so the fixture a
  measurement reads was never touched (A41);
- wrote a second copy of those same 200 manifests beside it with every dependency entry rewritten from
  `"packorder.p007"` to `{"id": "packorder.p007", "versions": "[1.0.0,2.0.0)"}` - the same IDs and the same
  dependency graph, every pack of the set at `1.0.0` and so inside every range, so the only difference is the
  form the entries are written in;
- measured each through `ScenarioMeasurement.Of` on a `BenchmarkScenario` with the scenario's own counts
  (5 warm-up, 21 measured ticks) whose tick is `PackSet.Open` over the 200 sources, bare then ranged and then
  both again, so an order effect would show; and removed its folders at the end.

Two runs of it, four pairs:

| | Bare, median | Ranged, median | Bare, maximum | Ranged, maximum |
|---|---|---|---|---|
| run 1, pair 1 | 15.09 ms | 14.29 ms | 18.65 ms | 15.93 ms |
| run 1, pair 2 | 14.40 ms | 15.35 ms | 17.52 ms | 18.13 ms |
| run 2, pair 1 | 14.45 ms | 14.66 ms | 19.12 ms | 15.38 ms |
| run 2, pair 2 | 16.94 ms | 14.24 ms | 22.95 ms | 15.70 ms |

Bare medians 14.40 to 16.94 ms, ranged medians 14.24 to 15.35 ms; the ranged form is the faster of the pair
in three of the four, which is run-to-run noise either way. Both sit beside the scenario's own 15.49 to
18.02 ms and both are a third of the 50 ms budget, so nothing here is parked for the owner. **Is the added
work the one comparison per entry the goal expects?** Yes, and it does not show above the noise of reading
200 files: the manifests grew from 29,894 to 51,872 bytes in total (73 % more JSON to read, for 600 entries
that each gained an object and a 13-character range), and even that did not move the median. The one thing
that did move is allocation: 24.79 MB to 31.09 MB over 21 ticks, about 300 KB more per load of 200 packs,
which is the ranges and the entry objects themselves. Loading runs as a background job and this is the one
scenario the zero-byte rule says nothing about (goal.md, *Performance*; `EngineSuite.PackOrder.cs`), so it
is a number to know rather than a budget missed - and `engine:pack-order`'s own bytes are unchanged at
24.02 MB, because the scenario's manifests still name bare IDs.

**The full gate's time here, before and after this goal.** Same PC, same conditions, nothing else building:

| | Build | Tests (all) | Guard scan | Total |
|---|---|---|---|---|
| before, the merge base `d9b99b6` in a throwaway detached worktree | 31.2s | 339.4s | 1.4s | **GREEN in 372.0s** |
| after, this worktree at `c8bdd61` | 19.0s | 386.9s | 1.6s | **GREEN in 407.5s** |

35.5s more, 9.5 %, all of it in the tests: the fuzz target now generates and mutates entries of both forms
over its 10,000 cases (T2), the 720-order determinism test runs a second time over the six packs with a
range on every entry (T6), and the new range, reading-fault, ordering-fault, CLI and committed-pack tests run
beside the old ones. Seconds, not minutes (workflow doc, *Keep the goal the size it was approved at*). The
build is faster in the after row only because the base worktree had to restore and build from nothing. The
worktree was removed afterwards.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 407.5s here (the row above).
`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 32.4s. `econ bench engine --json`: exit 0, 20 of 20
scenarios passed, three times.

**Looked at it.** The bench's own report for `engine:pack-order` (median, 99th percentile, maximum, hitches,
bytes, `produced`, and each line of `againstTheBaseline`), as JSON and as text; and the scratch test's four
pairs of numbers. Nothing was built to look at: this task measures what T1 to T6 built.

**Notes for review.** No new line. The one `check.ps1` still lists
(`src/Economicon.Content/PublicAPI.Unshipped.txt : changed`) is T1 to T3's, with its reason in their entries;
this task wrote no code.

**Follow-ups noticed.**

- `tests/Economicon.Sim.Tests/WorldAllocationTests.cs:564`,
  `Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`, failed once at the start of this session
  (`Expected: 0 But was: -240`, the tick with events to drop allocating 240 bytes *fewer* than the tick with
  none) and passed on the next three runs alone and in every gate run since, including both full gates. It is
  in `Economicon.Sim`, which this goal does not touch, and the sign says the difference the test takes is not
  always stable under whatever else the fast tier is running. One line here for whoever owns that test; not
  this goal's work.
- The bench fixture race goal.md names (`PackOrderLoad.WritePacks` deletes and rewrites the fixture folder
  non-atomically) was not hit: every pass this task ran reported `5200 packs ordered` and no pass had to
  write the packs. Still there, still not fixed here.

## Adversary round 1 (finish, 2026-12-11)

**Verdict: SHIP.** No blocking finding. The adversary ran `scripts/check.ps1 -Full` in its own detached
worktree at `5d016dc` (GREEN in 501.7s, the one `PublicAPI.Unshipped.txt` note) and confirmed CI at that head
green on macos, windows, ubuntu, native-aot and compare-trails. It could not break a *Done when* item, make
two runs diverge, break a budget, find something a mod cannot reach or an agent cannot see, or find a crossed
guardrail. Its own probes that held, for the record:

- `econ bench engine --against d9b99b6 --json` (Release, the merge base built fresh): `engine:pack-order`
  median ratio 1.0011 (base 13.91 ms, head 13.93 ms), interval 0.982 to 1.066, inside the 5 % tolerance,
  `withinItsOwnBudget: true`, `allocatedNothing: true`, 24,020,304 bytes - the goal adds no measurable cost
  and no allocation to the scenario. A plain `econ bench engine --json` on a quiet PC: exit 0, 20 of 20,
  `engine:pack-order` median 19.31 ms, 99th percentile and maximum 21.17 ms, 0 hitches.
- Scaling past the 200 packs this goal measured: 1000 and 2000 packs with 3 entries each, bare against
  ranged, through `econ content validate` (Release, 5 runs each) - ranged was never the slower side
  (2000 ranged 489 ms against 2000 bare 888 ms). 2000 packs each with an out-of-range dependency: 5,994
  faults, exit 1, output bounded (`total 5994, shown 50, limit 50`), 14.5 KB of JSON, 581 ms.
- Determinism: the same 2000-pack faulting set in sorted, shuffled and reversed source order gives a
  byte-identical fault list (one sha256 three times), and the ranged set one load order.
- Eight mutations of the new code, seven caught by the suite as it stood (dropping `|| smallest > largest`,
  `>=` to `>` in `Allows`, `TryAfter` off by one, replacing the missing-dependency `continue`, the CLI never
  showing a range, ignoring an unknown field in an entry, the object form dropping its range).
- Range edges and reading faults by hand through the CLI, a pack depending on itself getting both the cycle
  fault and the version fault, a mod zipped and its fault still naming `pack.json:6:39`, and a diff that
  touches only `src/`, `tests/`, `testmods/` and this goal folder. `ContentErrorKind` 50 and 51 are still
  free on `origin/main`, so the new kinds do not collide when this merges.

**The one note fixed in this session.** The eighth mutation survived: replacing `dependency.VersionsWhere`
with `dependency.Where` at `src/Economicon.Content/PackOrder.cs:172` left every test green, because the test
manifests write an entry on one line, so A8's "a fault about the range points at the range" was pinned only
where the manifest is read (`PackManifestTests`), never where the fault lands.
`PackOrderTests.Of_ADependencyWrittenOverSeveralLines_PointsAtTheRangeAndNotAtTheEntryItOpensWith` now writes
one entry over several lines, its range three lines below the brace, and holds the fault to the range's line;
re-applying the mutation fails it, and `scripts/check.ps1 -Full` is green with it (below).

**Notes kept as follow-ups, not tasks** (workflow doc, *Keep the goal the size it was approved at*: the
goal's own use reaches none of them):

- The text line joins dependencies with a comma and a range contains one, so
  `needs:probe.base@[1.0.0,2.0.0),probe.b2@[1.0.0,)` is ambiguous where the JSON is not
  (`src/Economicon.Cli/ContentCommand.cs:267`). An agent reads `--json`, which is unambiguous and is what the
  visibility rule asks for; a different separator would cost a changed expectation for no gain here.
- `tests/Economicon.Quality.Tests/CommittedPackTests.cs` scans the live worktree for `pack.json` rather than
  the committed files its name says, so scratch packs written in the worktree outside `obj/` can fail it (two
  of its four tests failed for the adversary until it moved its probe packs). It was written this goal (T6)
  and passes in every gate; scoping it to `git ls-files` is a follow-up.
- `PackManifestFuzzTests` does reach the new form but thinly: instrumented, three runs gave 10,000 cases,
  520 to 540 manifests read, 37 to 42 of them with a dependency range. Only a floor on accepted manifests
  guards it, so a later generator edit could drop the range cases to zero and stay green. A floor on ranged
  manifests would close it.
- `PackDependency` is a four-member positional record struct, so A2's own next step (an `optional` field and
  its place) rewrites its constructor, `Deconstruct` and the declared API even though the manifest field
  itself is additive, exactly as A2 claims. The record shape, not the entry form, is what a later field
  costs.
- `samples/SampleBasePack/pack/pack.json` still writes bare IDs, so a modder copying the sample never sees a
  range. Outcome 3 required the committed packs to be unchanged, so the sample could not gain one here.
- A JSON escape inside a range (`"versions": "[1.0.0,2.0.0)"`) is reported as malformed with the escape
  printed literally. Pre-existing in the shared value reader, identical for `gameVersions` on `main`.
- A manifest's `dependencies` array is unbounded (`ListTooLong` covers defs only) and each entry's JSON is
  now about three times the bytes, so one pack with an enormous dependency list prints in full inside the
  packs listing. Pre-existing; the goal asked for "the same bounded output as today", which it has.

**Its one risk worth repeating:** it did not re-run the `../tradegame-game` gate itself, because that would
write build output into a repo outside its worktree. T6's evidence stands (GREEN in 10.2s,
`git -C ../tradegame-game status --porcelain` empty, the shipped `Economicon.Core.dll` matching this
worktree's Release build by md5), but it is this goal's measurement, not an independent one.

**Nothing disagreed with.** Every note above is accepted as true; the difference is only task against
follow-up.

**The gate after the one fix.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: see the final line in
summary.md.

## Finish: the gates (finish, 2026-12-11)

**The full gate here, at the head `7d93735`.** `pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build            10.3s
[ok  ] tests (all)     370.5s
[ok  ] guard scan        1.8s
GREEN in 382.7s
```

The one note for review is `src/Economicon.Content/PublicAPI.Unshipped.txt : changed`, T1 to T3's, with its
reason in their entries.

**A red fast gate while the full gate ran, twice, and what it was.** The Stop hook's fast gate ran at the
same time as the background full gate and went red both times on the fast tier's one-second limit alone:
once on `Run_WithAGpuDriverSdlDoesNotHave_ExitsThree_AndTheReportAndStandardErrorHoldSdlsError` (1.3s) and
once on fourteen threading, logging and allocation tests at once (1.1s to 2.0s), every one of them in
`Economicon.Sim`, `Economicon.Core` and `Economicon.RenderSmoke`, none of them touched by this goal and none
of them a failed assertion. 101 `dotnet` processes were alive at that moment. The full gate was stopped and
re-run alone in the foreground, which is the GREEN above: the fast tier's budget is the thing a busy PC
breaks first (workflow doc, *The owner games on this PC while agents work*), and two gates must not run at
once on it.

**CI, run 48704804143 at the head `7d93735`.** windows-latest, macos-latest and native-aot green;
ubuntu-latest red on `Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`
(`tests/Economicon.Sim.Tests/WorldAllocationTests.cs:564`), `Expected: 0 But was: 240`; `compare-trails` red
only because the red ubuntu job skipped the three steps that write and upload its hash trail, so there was no
Linux trail to compare. This is the flake T7 already recorded: the same test failed once locally at the start
of T7 with `Expected: 0 But was: -240` - the opposite sign, the same 240 bytes - and has passed in every run
since, including all three full gates of this goal. It is in `Economicon.Sim`, which this goal does not touch;
the difference the test takes is not stable under whatever else the tier is running, and 240 bytes in either
direction says so. `gh run rerun` is outside the set an agent may run, so the finish commit's push re-runs
the whole workflow at the head; its result is the one the summary and the pull request carry.

**The previous head's CI.** Run 48700537206 at `5d016dc`, the same tree but for one test method and this
file, was green on all five jobs - which is the other reason the ubuntu red is read as the flake and not as
this goal's doing.

**CI green at the head.** Run 48707037965 at `81b59ef`, the finish commit: windows-latest, macos-latest,
ubuntu-latest, native-aot and compare-trails all success. The ubuntu red above was that test's own
flakiness, as the two opposite signs said. Pull request #24.
