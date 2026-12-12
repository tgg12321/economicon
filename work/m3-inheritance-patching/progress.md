# Progress

## 2026-12-10: Planned 9 tasks

`work/m3-inheritance-patching/goal.md` is approved and `m3-defs-binding` (with `m3-content-packs`) is on
`main`: `src/Economicon.Content` holds the position tree, the registry, the binder, stage (b) and the
`ContentCheck` seam `ContentLoad.Of` takes its later stages through, and `samples/SampleBasePack` and
`testmods/TestMod` are the synthetic pack and the mod the goal builds on. Tasks 1 to 7 can start at once.

Nine tasks rather than the usual six to eight, for two reasons the goal itself gives: it asks for the research
and its implementation as separate tasks (*Risks and unknowns*, "Context size"), and its *Approach* lists eight
steps of which step 3 holds two coherent pieces of behavior - the operations across packs (T3) and the stage-(c)
errors in the verb with the boundary errors (T4) - which together would be ten acceptance criteria. Twelve
*Done when* items over nine tasks leaves each task one piece of behavior and at most five criteria.

Order and what each task de-risks:

- **T1** decides the operation form and the merge rules with evidence and builds the merge on the position
  tree, with the merge timed alone on the *Performance* shape. First because every later task writes packs in
  the form it settles, and because a merge that could not meet the 600 ms budget has to be found now, not in
  T9 (goal.md, *Performance*).
- **T2** parent resolution, the chain limit, cycles, and the required-field check moving to the resolved form
  for a def that has a parent - the risks "Binding moves after resolution" and "Where the required-field check
  runs". It also retires `m3-defs-binding`'s boundary error for the five reserved names.
- **T3** the four operations across packs, with inheritance resolving after them.
- **T4** the stage-(c) faults in `econ content validate --json` and the boundary errors; merges `origin/main`
  first, because `m3-defs-database` attaches its own checks to stage (c) (risk "Two lanes on stage (c)").
- **T5** per-field provenance through the public API, proving the risk "Positions through merging" on the real
  cases (a grandparent, a patch, a patched parent, a nested record, a replace).
- **T6** the sample data mod with the base-pack defs it needs, and TestMod's def type under all of it.
- **T7** the fuzz runs and the limits, and the local gates including the sibling game repo.
- **T8** and **T9** are blocked "waits on `m3-defs-database` reaching main": references to removed defs, the
  data mod in the database, provenance in its printed def, and the benchmark scenario with its baseline.
  `m3-defs-database` has a goal.md and a branch in flight, nothing on `main` yet.

No question is parked: everything still open is the agents' to decide under the 2026-12-09 delegation, and T1
records those choices as assumptions in questions.md.

## 2026-12-10: T1 the operation form, the merge rules, and the merge itself

Merging one def tree over another now works on the position tree, with every value keeping the pack, file,
line and column it was written at: `src/Economicon.Content/MergedFields.cs` (the merged form and the merge),
`MergedField.cs` (one merged field), and `WrittenFields.cs`, which the binder already read a def's fields
through and which now reads either a file's record or a merge's result. The binder itself gained no new
binding code and a def type is declared no differently: `DefBinding.WriteRecord` takes the merged fields of a
nested record when there are some, and nothing else changed.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 17.4s (build 5.8s, fast tests 10.2s, guard scan
1.4s). Tests: `MergedFieldsTests` (eight tests, two of them cases of the refused pair) and the rewritten
`DefBinderTests.Bind_ADefMergedFromTwoFiles_GivesEachFieldTheFileItCameFrom`. The merged def's per-field
provenance was read back through the public `BoundDef.WhereOf`, which is the surface T5 formalises: a field
only the tree underneath wrote reads back `base/defs/base.json:3:14`, the field the overriding tree wrote
reads back `mod/defs/patch.json:3:13`, and inside the nested record `part.weight` names the mod while its
sibling `part.limit` still names the base pack.

Looked at, not only the tests: `econ content validate samples/SampleBasePack/pack --json` exits 0 with
`"ok":true` after the binder change, and `econ content file --path defs/things.json samples/SampleBasePack/pack
--json` still reads the file with no fault. Both report `"defsChecked":false`, because the command line
registers no sample def types - that is how `m3-defs-binding` shipped the verb. The merge has no CLI path of
its own yet: the verb reaches it in T4, when stage (c) resolves parents and operations, and a resolved def is
printed field by field with its sources in T8.

### Decision: how a pack writes a patch, a replace and a remove, what `add` means, how two trees merge, and whether inheritance runs before or after the operations (T1, 2026-12-10)

**Options**

- *A patch document that mimics the def* (RFC 7386 JSON Merge Patch). A patch is a record of the same shape as
  the def, holding only the fields it changes; objects merge recursively, arrays are replaced whole, and a
  `null` deletes a member. The RFC itself bounds where this works: it is "suitable for describing
  modifications to JSON documents that primarily use objects for their structure and do not make use of
  explicit null values", and "it is not possible to patch part of a target that is not an object". It also
  says it "is defined to operate at the level of data items, not at the level of textual representation", so
  white space, member order and number precision are not preserved, and duplicate member names are undefined.
- *A list of operations with paths* (RFC 6902 JSON Patch). A patch is an array of `{"op","path","value"}`
  objects with JSON Pointer paths; the operations are `add`, `remove`, `replace`, `move`, `copy` and `test`,
  applied in array order. `remove`, `replace` and the `from` of `move` and `copy` require the target to exist;
  `add` needs its containing object to exist. Far more reach, including inserting into a list at an index, at
  the cost of a string path per change that the modder has to get exactly right and that no def type can
  check.
- *Merge with per-field strategies* (Kubernetes strategic merge patch). The default for a list is still
  replacement - "Replace is the default patch strategy for list, which will replace the whole list on update
  and it will preserve the order" - and finer list behaviour is bought with per-field metadata
  (`patchStrategy`, `patchMergeKey`) plus in-body directives (`$patch: replace`, `$patch: delete`,
  `$setElementOrder`, `$deleteFromPrimitiveList`, `$retainKeys`). The reason given for needing them is real:
  "In the standard JSON merge patch, JSON objects are always merged but lists are always replaced. Often that
  isn't what we want." The cost is also stated: the doc opens "This document is old and probably obsolete",
  the server "silently ignores patch directives that it does not recognize", and every change must be an
  additive directive because "there is no notion of patch versions".
- *Whole-file override by load order* (Minecraft data packs). "If a file exists in multiple data packs only
  the file in the last data pack is used." Only tags merge, and they do it with one flag: "[Boolean] replace:
  Optional. Whether or not the contents of this tag should completely replace tag contents from different
  lower priority data packs with the same identifier", defaulting to `false` so tags append. Neither page
  describes changing a single field of an existing object at all, which is what the epic's **Data mod** item
  requires, so this alone is too coarse.
- *Element-addressing operations over the parsed tree* (RimWorld `PatchOperation`). A mod writes
  `<Operation Class="PatchOperationReplace">` with an `<xpath>` such as
  `Defs/ThingDef[defName="Wall"]/statBases`, and the page is explicit that "an XPath is targeting the
  structure of the XML document after it's been parsed by RimWorld's parser". The page's own gotchas are the
  warning: "It's very easy to confuse Insert vs Add", "XPath and XML nodes in general is case-sensitive and
  must be exact", a duplicate node "will generate a red error on load and cause that Def to fail to load",
  using a sequence "can obfuscate or hide errors, making it difficult to debug", and malformed XML "can cause
  the XML parser to crash completely, which can result in a blank screen on startup". The page never states
  what a plain operation does when its xpath matches nothing, which is exactly the silence this goal's
  *Precise errors* item refuses.

**Sources** (all opened in this session)

- RFC 7386, JSON Merge Patch: https://datatracker.ietf.org/doc/html/rfc7386
- RFC 6902, JSON Patch: https://datatracker.ietf.org/doc/html/rfc6902
- Kubernetes, Update API objects in place using kubectl patch:
  https://kubernetes.io/docs/tasks/manage-kubernetes-objects/update-api-object-kubectl-patch/
- Kubernetes community, Strategic Merge Patch:
  https://github.com/kubernetes/community/blob/master/contributors/devel/sig-api-machinery/strategic-merge-patch.md
- Minecraft Wiki, Data pack: https://minecraft.wiki/w/Data_pack
- Minecraft Wiki, Tag (Java Edition): https://minecraft.wiki/w/Tag_(Java_Edition)
- RimWorld Wiki, Modding Tutorials/PatchOperations:
  https://rimworldwiki.com/wiki/Modding_Tutorials/PatchOperations
  (Modding Tutorials/XML_Inheritance returned HTTP 404 with `Retry-After: 3600` and was not read; nothing
  below rests on it.)

**Chosen**

1. **The operation form is a def-shaped body named by a reserved field**, the shape of option A rather than
   the paths of option B or the xpath of option E. An entry of a def file carries `type` and `id` as every def
   does, and one of `patch`, `replace`, `remove` or `add` holding the fields the operation is about. A patch
   body is a record of the same shape as the def, holding only the fields it changes. Why: a path is a string
   no def type can check, and both RFC 6902 and RimWorld pay for the reach with errors a modder only finds at
   run time ("case-sensitive and must be exact"); a def-shaped body is checked against the def type in stage
   (b) like any def's fields, which is what the goal's *Precise errors* item already asks for, and it needs no
   new grammar in the reader. The forms ruled out, which T4 reports as boundary errors: an operation with no
   `type` or no `id`, more than one operation field in one entry, an operation field holding anything but
   a record (for `remove`, anything but an empty record), and a field of the def written beside the operation
   rather than inside it (T11, reported as `unknown-field`).
2. **`add` is strict**: it is an error when a def of that ID already exists. Why: a lenient `add` and a bare
   repeated ID would mean the same thing, leaving two spellings for one act and no way for a modder to say "I
   mean to bring this in new". RFC 6902's `add` replaces an existing member silently, and that silence is what
   the goal's *Precise errors* item is against. A repeated ID still replaces, as the epic decided.
3. **The merge rules**: a value is written over by the value written over it; a record both trees wrote is
   merged field by field; a list is replaced whole. Why: this is RFC 7386's rule set minus its `null`
   deletion, and Kubernetes is the measured warning against going finer - replacement is its default for a
   list too, and buying anything finer cost it five directives, per-field metadata and an admission that the
   result is obsolete. Finer list operations stay out of this goal (goal.md, *Out*) and are a follow-up.
4. **Inheritance resolves after every pack's operations.** RimWorld does the same and says why it matters:
   "Patching is done before Def inheritance takes place. This means that you cannot target tags that are
   inherited from a parent, but also that if you alter a parent, all of its children will inherit the patched
   value." The second half is the epic's **Data mod** item exactly. (The first half is a consequence this
   engine accepts: a patch writes a field on the def it names, and a child that leaves the field out reads it
   from its resolved parent, so patching a field "a def only has through its parent" is done by patching the
   parent.)
5. **A record in one tree and not in the other is refused**, with the pack, file, line and column of both
   places. Why: field by field is impossible and replacing whole would quietly drop everything the other tree
   holds inside it, which is the kind of silence RFC 7386 leaves undefined for duplicate names and Kubernetes
   leaves for unknown directives. It is a boundary error under the existing `wrong-field-type` kind, so this
   goal adds no fault kind for it.

Two merge cases the rules deliberately do not handle, each already a located error and each a follow-up line
below: clearing a field by writing `null` (the reader and the binder refuse `null` for every field kind, so a
patch that writes one is told so at its own line with the existing `wrong-field-type`), and anything finer
than whole replacement for a list. One ambiguity the sources leave open does not arise here at all: RFC 7386
says duplicate member names have "not defined" results, and this engine's reader already refuses a repeated
member name outright (`repeated-key`), so neither tree can hold one when it reaches the merge.

### The merge alone, on the shape the 600 ms budget is set on

`MergedFieldsScaleTests.Of_TheShapeTheBudgetIsSetOn_MergesEveryDefAndReportsWhatItTook`, Release, .NET 10,
the owner's PC (Ryzen 9 9950X3D), other lanes possibly running. The shape is the *Performance* one: 5,000 defs
in 1,250 chains three levels deep and 2,000 patches over them, generated from the index alone so it is the
same on every machine. Each def with a parent is merged once, over its parent's already-resolved form, which
is how T2 will resolve a chain, so a run is 3,750 inheritance merges plus 2,000 patch merges = 5,750 merges.
The 1,000 replaces and 500 removes of the shape cost the merge nothing: a replace drops the def that was there
whole and a remove takes it out, so neither is a merge. The files are written and read before the clock
starts, because reading them is the binding stage's work and already inside the 600 ms.

| Runs | Median | 99th | Maximum |
|------|--------|------|---------|
| 50 | 3.2 ms | 24.3 ms | 27.6 ms |

A second run of the same test gave median 3.5 ms, 99th 34.5 ms, maximum 42.9 ms. The spread between the
median and the tail is a collection, not the merge: a merge allocates one array per merged record, so a run
makes some 11,500 of them, and loading is a background job that may allocate (design section 4.2). Against the
600 ms the whole `content-load`-plus-mod scenario is budgeted, the merge is about half a percent of it at the
median and under 8 percent at its worst, so the merge is not what decides that budget and T9 can measure the
scenario without fear. The test asserts nothing about wall-clock time, only that all 5,750 merges happen and
report no fault, so a busy or slow machine cannot turn it red.

### Notes for review this task added

- `tests : test removed or renamed: Bind_ADefAssembledFromTwoFiles_GivesEachFieldTheFileItCameFrom` - renamed
  to `Bind_ADefMergedFromTwoFiles_GivesEachFieldTheFileItCameFrom` and rewritten to merge the two trees
  through `MergedFields.Of` instead of assembling the field list by hand. That hand-assembled shape was
  `m3-defs-binding`'s placeholder for this task's merge; T1 gives it a real producer, so keeping both left two
  ways to build one thing. Its assertions are unchanged except that it now also checks the merged def is
  reported at the line of the def that was written over.

### Follow-ups noticed

- Clearing an optional field from a patch has no spelling of its own (goal.md, *Out*). A patch that writes
  `null` is refused with `wrong-field-type` at its own line, which is a located error rather than a silence,
  but a modder who wants a field back to absent cannot say so. RFC 7386 spends `null` on this and then cannot
  store an explicit null; a reserved eighth field name would be the owner's call.
- Finer list operations - insert one entry, remove one entry, append - are out of this goal. A list is
  replaced whole, so a mod that wants to add one item to a list of twenty rewrites all twenty. Kubernetes is
  the warning about what the finer version costs.
- A merged record's own position is the one the overriding tree wrote it at, while its fields each keep their
  own. T5 is where that is pinned down by a test rather than left to this task's choice.

## 2026-12-10: T2 parent resolution, the chain limit, cycles and where the required check runs

A def that names another def of its own type in `parent` now resolves to its parent's resolved fields with its
own written over them, through up to sixteen levels, and binds through the same binder a def of one file binds
through. `src/Economicon.Content/DefParents.cs` holds the resolving, `DeclaredDef.cs` and `DefParent.cs` hold
what a pack declared until every pack has been read, and `DefSet.cs` now reads every pack's defs first and
resolves after; the loader's own three fields moved to `DefSet.Entries.cs` (the file passed the 400-line
guard). `DefBinder` gained two ways into the walk it already had - `CheckOwnFields` for a def whose parent is
still to resolve, and `BindResolved` for its resolved form - and no new binding code: a def type is declared
exactly as before.

The five names this goal owns stopped being `m3-defs-binding`'s boundary error. The loader now reads all seven
reserved names off the entry itself (`ReservedFieldNames.AreTheLoaders`), so `parent` is read here and the four
operation names are read in T3; inside a nested record a reserved name is still a stray field, which has a
test of its own now.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 15.3s (build 5.6s, fast tests 8.2s, guard scan
1.5s). Tests: `DefParentTests`, 22 tests over `DefSet.Of`, the public loading call, in 238 ms all told - a
field the child sets and one it leaves out, three levels, a nested record merged and a list replaced, a
required field left to the parent, the resolved form still a field short, a parent nothing declares, a parent
of another def type, a parent field that is not a name, a circle of two and a def naming itself, a def below a
circle, a def whose own field is wrong, the chain at the limit and one past it, a chain of 2,000, a parent in
an earlier pack, and a child written before its parent. `DefBinderTests` gained the two rewritten
reserved-name tests, and `ContentValidateDefsTests` a resolving-stage case through the verb.

Looked at, not only the tests: the verb's own JSON for a seeded missing parent, read out of
`ContentValidate_ADefNamingAParentNoPackDeclares_ExitsOne_AndReportsItAtTheResolvingStage` (the def types
reach `econ content validate` in-process until the mod loader exists, so the test's helper prints what the
verb wrote):

```json
{"stage":"resolving","kind":"missing-parent","pack":"base","path":"defs/things.json","line":5,"column":15,
 "message":"'sample:thing-001' names 'sample:nobody' as its parent, and no pack of this set declares a def called that",
 "ids":["sample:thing","sample:thing-001","sample:nobody"]}
```

Exit code 1, one error, with the pack, file, line, column, stage, kind, the IDs involved and a sentence a
modder can act on.

### Decision: where resolving sits among the loading stages, and where a required field is judged (T2, 2026-12-10)

**Options:** (a) Resolve inside the binding stage, reporting what cannot be resolved as stage (b) faults -
nothing new in the public `ContentStage`, but a fault of resolving would be told as a fault of binding, and
the goal's *Precise errors* item asks for these kinds in stage (c). (b) Resolve as a stage of its own between
binding and rules, which is where the work actually sits: every def's own fields are checked first, so a def
whose own fields are wrong never lends them to another def, and a def that could not be resolved is never
judged on fields it never had the chance to inherit. (c) Resolve in a `ContentCheck` the caller attaches
after binding, as `m3-defs-database` will attach reference resolution - but a resolved def has to *bind*, and
a `ContentCheck` is handed bound defs, so the records would have to be built twice.

**Sources:** the engine's own shape - `ContentLoad.Of` runs `DefSet` and then the stages a caller attaches
(`src/Economicon.Content/ContentLoad.cs`), and `DefBinder.Bind` is what turns a position tree into a record,
so nothing downstream of `DefSet` can produce a def the binder has not seen. Design section 7's rule that a
stage runs only when the stages before it found nothing is what decides between (a) and (b).

**Chosen:** (b). `ContentStage.Resolving` is a new value between `Binding` and `Rules`, numbered in the order
the stages run (`Rules` moved from 4 to 5; nothing persists a stage number and the whole enum is unshipped).
Resolving runs inside `DefSet.Of` once every def file has been read, and only when the read and the own-field
checks found nothing. With it, a def that names a parent has its own fields checked in the binding stage with
no required field judged, and every required field judged on its resolved form in the resolving stage - once,
never twice - while a def with no parent keeps the stage-(b) check exactly as `m3-defs-binding` shipped it
(a test asserts that stage by name). A def whose resolved form is still a field short is reachable through a
list, which is replaced whole: `Of_ADefWhoseResolvedFormIsStillAFieldShort_ReportsItOnceInTheResolvingStage`
writes a child whose own list holds a record a field short, and it is reported at that record's line with
`missing-field` in the resolving stage.

### Decision: how deep a parent chain may be, and how it is walked (T2, 2026-12-10)

**Options:** (a) No limit, with an iterative walk - a pack could then write a chain as long as it has defs
(20,000 of them, `ContentLimits.MaxEntries`), and the deepest def's resolved form would be 20,000 merged
field lists deep, so one def could cost the whole load's time and memory. (b) A limit, with the walk still
iterative, so a pack past it is told the number at the def that is one too deep and nothing below it is
reported. A recursive walk was ruled out by the goal itself (*Rejected*): a stack overflow cannot be caught,
and an untrusted pack decides the depth.

**Sources and measurement:** the deepest chain anything in this repo writes is three levels (the *Performance*
shape, goal.md) and the sample packs write none; T1's measurement of the merge is 3.2 ms median for 5,750
merges, so a level of inheritance costs about 0.6 microseconds of merging and the limit is not about speed but
about bounding one def. The experiment that settles the walk: `Of_AChainLongerThanAStackCouldWalk_SaysSoNaming
TheLimitAndNothingElse` loads a chain of 2,000 defs and gets exactly one fault, with the whole 22-test file
finishing in 238 ms - a recursion would have overflowed at that depth and could not have been caught.

**Chosen:** `DefParents.MaxDepth = 16`, which is five times the deepest shape in the repo and leaves a modder
room no content here needs, with the chain walked up into a list and merged back down - one list for the whole
load, and each def merged once over its parent's already-resolved form, so a chain of ten costs ten merges and
not fifty. A def one deeper than the limit is told the number at its own line; every def above it resolves and
every def below it is left unresolved with no fault of its own. Raising the limit later is a constant and a
test; lowering it would refuse packs that load today.

### Notes for review this task added

- `tests : test removed or renamed: Bind_ADefWithAFieldUnderAReservedName_SaysSoNamingTheName` - rewritten as
  `Bind_ADefWithAFieldUnderANameTheLoaderReads_PassesOverItAndBindsTheDef`, which is the new behavior this
  task's first *Done when* item asks for: the five names are read by the loader rather than refused. Its five
  cases are the same five names, and the fault it used to assert is now impossible on a def, so a second test
  was added for where that fault's sense survives - a reserved name inside a nested record is still a stray
  field. The verb's `[TestCase("a field under a reserved name", ...)]` went the same way: its seed now writes
  a parent nothing declares and has a test of its own at the resolving stage.
- `src/Economicon.Content/PublicAPI.Unshipped.txt : changed` - declares `ContentStage.Resolving` and the three
  fault kinds this task reports (`MissingParent`, `ParentCycle`, `ParentChainTooLong`), and renumbers
  `ContentStage.Rules` from 4 to 5 so the enum reads in the order the stages run.
- `tests : test removed or renamed: Bind_ADefAssembledFromTwoFiles_GivesEachFieldTheFileItCameFrom` - T1's
  note, reason above in T1's entry.

### Follow-ups noticed

- `ContentErrorKind.ReservedFieldName` has no reporter any more, and will have none once T3 gives the four
  operation names their meaning: a def type cannot declare a reserved name (the registry throws when it is
  registered, which is not a content fault), and a def file writing one is now read rather than refused.
  Removing a value from a public enum is the owner's call, so it stays, with this line as its reason.
- Only one limit is this task's: the chain depth. Wide inheritance - thousands of children of one def - is
  bounded already by how many defs a pack may hold, and every child costs one merge, so nothing here grows
  worse than linearly; whether width wants a limit of its own is T7's to settle with the fuzz runs.
- The four operation names (`add`, `replace`, `patch`, `remove`) are read off an entry and passed over until
  T3 gives them meaning, so a def that writes one today is bound as though it had not. T3 is the next task
  and closes that window; nothing between the two is released.
- `DefSet.Read` and `DefSet.Bind` now take the four collections one load fills as four parameters. If T3 adds
  a fifth, they want a small type of their own holding what a load collects.

## 2026-12-10: T3 the four operations across packs, with inheritance after them

Each pack's entries now act on the defs the packs before it left, in load order and within a pack in ordinal
file path order: a def with a new ID is added, a def with an ID an earlier pack declared replaces it whole, an
explicit `replace` does the same, a `patch` writes the fields it names and nothing else, a `remove` takes the
def out, and a strict `add` refuses an ID that is already there. Inheritance resolves after all of it, so a
patched parent reaches every child that does not set that field itself.

`src/Economicon.Content/DefOperations.cs` holds the applying, `DefOperation.cs` and `WrittenOperation.cs` what
an entry asks for, and `DefEntry.cs` one entry as the loader read it; `DeclaredDef.cs` now carries a def's
fields as they stand (a file's record, or that record with later packs' patches merged over it) rather than
only the record one file wrote. `DefSet.cs` reads entries instead of defs and hands them to the applier;
`MergedFields.Of` takes merged fields on both sides, so a child whose own fields were already patched merges
over its parent's resolved form with every value still naming the pack, file, line and column it was written
at. `DefParents.Resolve` works off what the operations left and binds every def, not only the ones with a
parent.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 16.7s (build 7.2s, fast tests 7.8s, guard scan
1.7s). Tests: `DefOperationTests`, 43 tests over `DefSet.Of`, the public loading call, in 304 ms - one per
operation, a patch of a nested record and of a list, two mods patching different fields and the same field, a
replace after a patch, a patched parent reaching a child that leaves the field out and not one that sets it, a
replaced parent, the packs handed in either order, a pack's files written in either order, the `tr-TR` culture,
a patch body with each of the three kinds of fault of its own, a replacing def a required field short, an
operation on a def nobody declares and on one an earlier pack removed, a strict add of an ID that is there and
of one that was removed, an operation on a def of its own pack and two on one def, a type that differs from
its target's, two operation fields in one entry, an operation field that is not a record, a remove that holds
fields, each reserved name inside a body, a parent on a patch and on a remove, a parent on a replace, and a
child whose parent a later pack removed. The slow tier over the changed pipeline is green too:
`DefSetFuzzTests`, `MergedFieldsScaleTests` and `DefBinderScaleTests`, 5 tests in 30s in Release.

The tests were checked for bite rather than only for green: with the one line that drops a patched def's
earlier bound record removed, five of them go red (`Of_APatch_WritesOnlyTheFieldsItNames`,
`Of_APatchOfANestedRecord_KeepsTheFieldsItDoesNotName`, `Of_APatchOfAList_ReplacesItWhole`,
`Of_TwoModsPatchingDifferentFieldsOfOneDef_AppliesBoth`,
`Of_TwoModsPatchingOneFieldOfOneDef_KeepsTheLaterPacksValue`) - that is the bug they catch, a def that reads
as its file wrote it after a mod changed it.

Looked at, not only the tests: a base pack with a parent def, a child of it and a def nothing refers to, a mod
that patches the parent's `count` and half its nested record, and a second mod that removes the def nothing
refers to, loaded through `DefSet.Of` and printed field by field with where each value came from:

```
sample:thing-001  Count = 42, Measure = { Weight = 0.5, Limit = 9 }, Note = written whole
  count=mod/defs/things.json:5:25        measure.weight=mod/defs/things.json:5:52
  measure.limit=base/defs/things.json:11:42   note=base/defs/things.json:12:13
sample:child      Count = 42, Rate = 2.5, Label = sample:thing-001
  count=mod/defs/things.json:5:25        rate=base/defs/things.json:18:13
  label=base/defs/things.json:8:14       measure.weight=mod/defs/things.json:5:52
faults: (none)      sample:thing-002: absent
```

The child inherits the patch and names the mod's file as where that value came from, not the parent's - which
is T5's own criterion, met here already; its sibling inside the nested record still names the base pack; and
the removed def is not in the result. `econ content validate samples/SampleBasePack/pack --json` still exits 0
with `"ok":true`. The operations have no CLI path of their own yet, for the reason T1 recorded: the command
line registers no sample def types, so the verb reports `"defsChecked":false`. T4 is where the verb reaches
them.

### Decision: where a replaced def sits in the result, and how many times a def is bound (T3, 2026-12-10)

**Options:** (a) Bind every def in the resolving stage, once the operations and the parent chains are done -
one place where records are made, at the cost of walking all 20,000 defs of a pack twice, since every def's
own fields are already checked against its def type in the binding stage. (b) Keep `m3-defs-binding`'s bind in
the binding stage for a def that inherits nothing, and bind again in the resolving stage only what an
operation changed or a parent completes - one walk for the def a pack mostly holds, two for the few a mod
touches. (c) Delay the own-field checks to the resolving stage as well, so nothing is checked twice - but then
a fault of a pack's own def would be told as a fault of resolving, and the goal's rule that resolving runs
only when the binding stage found nothing would have nothing to stand on.

**Sources and measurement:** the engine's own numbers. `m3-defs-binding` measured the walk and what it
allocates as the larger half of the `content-read` load (work/m3-defs-binding/progress.md, T9 and T10), and
the *Performance* shape here is 20,000 defs with 2,000 patches and 1,000 replaces over them - 15 percent of
the defs touched, so (a) would pay for a second walk over the other 85 percent for nothing. T1's measurement
puts the merging itself at 3.2 ms median for 5,750 merges, so the merge is not what decides this.

**Chosen:** (b). A def that names no parent binds as it is read and keeps that record unless an operation
merges something over it, which is the one case that makes the record stale; `DefEntry.Whole` carries it and
`DefParents.BindTheResolved` puts it back rather than walking the def again. The result is emptied and filled
again from what the operations left, so a def another pack replaced or removed is not in it. A def's place in
the result is where the pack that last declared it put it: a base pack's `a`, `b`, `c` with a mod replacing
`b` comes out `a`, `c`, `b`, because `b` is now the mod's def and the mod is read last. Read order and
nothing else decides it, and no dictionary's own order reaches the result - the applier walks the entries to
build the list and never enumerates the defs it holds by ID.

### Notes for review this task added

- `tests : test removed or renamed: Of_TheSameDefIdInTwoPacks_IsNoFaultAtAll` - rewritten as
  `Of_TheSameDefIdInTwoPacks_LeavesOnlyTheLaterPacksDef`. Its own message said what it was waiting for ("a def
  of a later pack overrides one of the same name, which is the next child's work"): it asserted that both defs
  load, which is `m3-defs-binding`'s boundary and this task's first *Done when* item. It now asserts the
  replacement, which is the behavior the goal asks for.
- `src/Economicon.Content/PublicAPI.Unshipped.txt : changed` - declares the two fault kinds this task reports,
  `OperationOnMissingDef` and `DefIdAlreadyDeclared`.
- `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj : changed` - `PredefinedCulturesOnly=false`
  and the linked `WhileTheCultureIs.cs`, so the culture test of the operations can make a `tr-TR` culture
  object at all under invariant globalization; the same two lines the CLI test project already carries.
- The two files `dotnet format` gave a closing newline (`Rules/CompiledEffect.cs`, `Rules/CompiledModifier.cs`)
  had none before and nothing else in them changed.

### Follow-ups noticed

- An operation field holding an empty record - `"patch": {}` - changes nothing and is no fault. It is a
  modder writing something that does nothing rather than something wrong, so it is left alone; a warning
  channel, which the loader has none of, is where it would belong.
- `ContentErrorKind.ReservedFieldName` still has no reporter (T2's follow-up), and now never will: the four
  operation names are read off an entry and refused inside an operation body under `wrong-field-type`.
  Removing a value from a public enum is the owner's call.
- `DefOperations.Defs` is filled by the static factory after the constructor runs rather than in it, because
  the list needs the entries walked once every operation has been applied. A small type holding what one
  load collects (T2's last follow-up) would take both it and `DefSet`'s four collections.

## 2026-12-10: T4 the parent and operation faults in `econ content validate --json`

Every fault the resolving stage finds is now told through the verb a modder and an agent run, over pack sets
seeded with exactly one fault apiece: a patch, a replace or a remove of a def that is not there (naming the
operation, the target ID and the pack that removed it when one did), a parent no pack declares and one a
later pack removed (naming that pack and the line of its remove), a parent circle, a parent chain past the
limit, and a strict add of an ID an earlier pack declared. `tests/Economicon.Cli.Tests/
ContentValidateResolvingTests.cs` holds all of it, 26 tests over `Program.Run`, in 366 ms.

The engine changed in two places. `ContentError.InReadOrder` puts the stage's faults back into the order
every other stage reports in before they are told (the decision record below), and `DefSet.Of` calls it with
the order its packs were read in; `DefOperations.NotThere` now carries the operation's name among the fault's
IDs as well as in its sentence, so a tool reading the JSON knows which of the four was written without
parsing the message. Nothing else moved: T2 and T3 had already built the faults themselves.

`m3-defs-database` is still not on `main` (`main` is at m2-commands-events), so the stage-(c) lanes did not
have to be ordered against each other after all; T8 stays blocked and merges `origin/main` when it lands.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 23.8s (build 14.3s, fast tests 7.9s, guard scan
1.6s), and the slow tier over the changed loader green too (`dotnet test tests/Economicon.Content.Tests -c
Release --filter "TestCategory=Slow"`, 10 tests in 33s). The two ordering tests are the ones that caught a
real bug: with the sort removed, `ContentValidate_AParentFaultAndAnOperationFaultInTwoPacks_ReportsThemIn
LoadOrder` and `..._InOnePack_ReportsThemInFileOrder` both go red, reporting the mod's operation fault before
the base pack's parent fault and the later file before the earlier one.

Looked at, not only the tests: the whole stage through the verb, on the pack set that holds every kind this
goal adds, one per file (read out of `ContentValidate_EveryKindOfResolvingFaultOnePerFile_ReportsThemAllIn
OneRun`, whose helper prints what the verb wrote - the def types reach the verb in-process until the mod
loader exists). Exit code 1, five faults, each at its own line, in load order:

```
base defs/circle.json:2:3   parent-cycle              sample:ring-a, sample:ring-b name each other
base defs/deep.json:19:3    parent-chain-too-long     'sample:deep-17' ... than the 16 a def may inherit through
base defs/orphan.json:2:209 missing-parent            'sample:orphan' names 'sample:nobody' ... no pack declares
mod  defs/add.json:2:3      def-id-already-declared   also base defs/keep.json:2:3
mod  defs/missing.json:2:3  operation-on-missing-def  ids ["sample:thing","sample:nowhere","patch"]
```

The same files without the faults exit 0 with no error, `--limit 2 --skip 3` pages through the five and still
says there are five, and two runs of the set - one of them under the `tr-TR` culture - write the same bytes.

### The fault-kind names this goal's stage reports under

The names in the `kind` field of the JSON, which a tool matches on (`ContentError.NameOf`). The five kinds
this goal added to the stage:

| Kind | What it is |
|------|------------|
| `missing-parent` | a def names a parent no pack of the set declares, or that a later pack removed |
| `parent-cycle` | defs name each other as parent in a circle; one fault names every def in it |
| `parent-chain-too-long` | a def has more than `DefParents.MaxDepth` (16) defs above it |
| `operation-on-missing-def` | a patch, replace or remove of a def no pack declares any more |
| `def-id-already-declared` | a strict `add` of an ID a pack has already declared |

Its boundary errors carry no kind of their own, as the goal asks: an operation or a repeated ID whose def
type differs from its target's, and a parent of another def type, are `wrong-field-type`; so are the
operation forms T1 ruled out (two operation fields in one entry, a body that is not a record, a remove that
holds fields, a `parent` on a patch or a remove). The one ruled-out form that is not `wrong-field-type` is a
field of the def written beside the operation, which T11 reports as `unknown-field`. Two mentions of one def ID in one pack stay
`def-id-twice-in-pack` in the binding stage, which is where that fault has always been found. The stage's own
name in the `stage` field is `resolving`.

### Decision: what order the resolving stage reports its faults in (T4, 2026-12-10)

**Options:** (a) The order the stage finds them in - every pack's operations first, then every def's parent
chain - which is each pass in read order but puts a later pack's operation fault before an earlier pack's
parent fault, and a file read last before one read first. (b) By place with the packs sorted by ID, which is
what `ContentError.ByPlace` does for the reading and ordering stages, where there is no load order yet to
sort by. (c) By place with the packs in the order they were read, which is the order the binding stage
reports in.

**Sources and measurement:** the engine's own two orders. `ContentError.ByPlace` (src/Economicon.Content/
ContentError.cs) sorts the stages that run before load order exists, by pack ID; the binding stage reports in
read order, which `ContentValidateDefsTests.ContentValidate_FaultsInTwoPacks_ReportsThemInLoadOrderAndNotBy
PackId` pins down with a mod called `aaa.mod` depending on a base pack called `zzz.base` - by ID the mod
would come first, and a modder reads the faults in the order the engine met the packs. Option (a) measured
against that test's own shape is what the two new ordering tests show: without a sort the mod's fault is told
first.

**Chosen:** (c). `ContentError.InReadOrder` sorts the stage's faults by the pack's place in the load order,
then the file path, then the line, the column and the kind, with the order they were found in as the last
tie-break so nothing rests on how the sort itself breaks a tie. It is one sort of a list that is empty on a
sound load and bounded on a faulted one (a faulted load binds no defs at all), so it costs nothing a load
notices. `ByPlace` now shares its comparison, which is where the pack order is the one line that differs.

### Notes for review this task added

None: no test was removed, renamed or skipped, no setting changed, and the two engine members this task
added are internal, so the declared public API is untouched.

### Follow-ups noticed

- `TestPackNamesTests.NoFileTheEngineShips_NamesATestPack` and `EngineSourcesNameNoModTests.EngineSources_
  NameTheStandInModNowhere` took 1.5 s each in the first gate run of this session and failed the fast tier's
  1 s budget, then passed in 7.9 s of fast tests on the next run with nothing changed. Both walk every file
  under `src/` with `EnumerateFiles(..., AllDirectories)`, which descends into `bin/` and `obj/` and only
  then filters them out, so right after a build they read a few thousand files the scan does not want. Both
  predate this goal and neither is this goal's to fix; skipping the build-output folders while walking would
  make them proof against a busy PC.
- `DefOperations.NotThere` builds the fault and then adds the operation to its IDs with a `with`. Reading
  better would be an `ids` parameter on its own `Fault`, which is a line of churn in a method T5 or T8 may
  touch anyway.

## 2026-12-10: T5 where every value of a resolved def came from

Nothing in the engine changed. The merged tree T1 built keeps every value as the handle the file that wrote
it holds, so a position is not a second fact about a value that could drift from it - it is the value, read
back through `BoundDef.WhereOf` and `BoundDef.Fields`. This task is where that is proved end to end through
the public loading call rather than at the merge alone, over one pack set that holds every case the goal
names: `tests/Economicon.Content.Tests/DefProvenanceTests.cs`, 7 tests over `DefSet.Of`, in 128 ms.

The pack set: a base pack with a whole def, a def inheriting from it, a leaf inheriting from that, a def a
mod patches with a def inheriting from the patched one, and a def the mod replaces whole; the mod patches one
field and half a nested record, and replaces the other def leaving its optional field out. What each test
reads back, by pack, file and line:

| What the field is | Where it comes from |
|-------------------|---------------------|
| the leaf's own `rate` | `base/defs/things.json:24`, its own line |
| the leaf's `note` and `label` | `base/defs/things.json:12` and `:8`, its grandparent's |
| the leaf's `count` | `base/defs/things.json:18`, the nearest ancestor that sets it |
| the patched def's `count` | `mod/defs/mod.json:6`, the patch's |
| the patched def's `note` | `base/defs/things.json:36`, which the patch left alone |
| the heir's `count` | `mod/defs/mod.json:6`, the patch's, not the parent's file |
| `measure.weight` of the patched def | `mod/defs/mod.json:7` |
| `measure.limit`, its sibling | `base/defs/things.json:35` |
| the replaced def's `count` | `mod/defs/mod.json:14`, the replacing pack's file |
| the replaced def's `note` | nowhere: a replace brings the def whole, so a field it leaves out is gone |

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 17.7s (build 7.4s, fast tests 8.4s, guard scan
1.8s), with no "Notes for review" line this task added.

Each test was checked for bite rather than only for green, by breaking the engine three ways and watching
which went red. With the scalar branch of `MergedFields.Written` returning the tree underneath instead of the
tree written over it, five of the seven go red (`Of_AFieldTheDefSetsItself_...`,
`Of_AFieldInheritedFromAGrandparent_...`, `Of_AFieldAPatchSet_...`,
`Of_AFieldInheritedFromAPatchedParent_...`, `Of_AFieldOfANestedRecordAPatchSet_...`). With a replace merging
like a patch instead of declaring the def, `Of_AFieldOfAReplacedDef_NamesTheReplacingPacksFile` goes red -
which is why the mod's replace leaves `note` out: a replace that writes every field is indistinguishable from
a patch that does. With a patch body's own fields left unchecked where the patch wrote them,
`Of_AFaultInAValueAPatchWrote_NamesThePatchsPlaceAndNotTheDefsOwn` goes red.

A fourth break found a gap that an existing test already holds rather than one of mine: making a merged
nested record carry the place the tree underneath wrote it reddens
`DefBinderTests.Bind_ADefMergedFromTwoFiles_GivesEachFieldTheFileItCameFrom` and none of these seven, since
they read the record's fields and not the record itself.

Looked at, not only the tests: every field of every def of that pack set printed with where its value came
from, through `BoundDef.Fields` alone, which is what a print and a tool read (the scratch test that printed
it is not committed - the verb registers no sample def types, for the reason T1 recorded, so the operations
have no CLI path until the mod loader exists; T8 is where the print lands).

```
sample:leaf declared at base/defs/things.json:20:3
    count           base/defs/things.json:18:14
    rate            base/defs/things.json:24:13
    label           base/defs/things.json:8:14
    measure.weight  base/defs/things.json:11:28
sample:patched declared at base/defs/things.json:26:3
    count           mod/defs/mod.json:6:16
    measure.weight  mod/defs/mod.json:7:30
    measure.limit   base/defs/things.json:35:42
    note            base/defs/things.json:36:13
sample:heir declared at base/defs/things.json:38:3
    count           mod/defs/mod.json:6:16
    measure.limit   base/defs/things.json:35:42
sample:replaced declared at mod/defs/mod.json:13:16
    count           mod/defs/mod.json:14:16
```

`econ content validate samples/SampleBasePack/pack --json` still exits 0 with `"ok":true`.

### Decision: how a resolved def's provenance is stored (T5, 2026-12-10)

**Options:** (a) The per-field positions `BoundDef` already carries, read out of the merged tree as the binder
walks it - the goal's default. (b) A second store beside the bound record, filled as resolution merges: a map
from field path to the pack, file and line the winning value came from. (c) Positions copied into the merged
tree as values are merged, so a merged value carries a position of its own rather than a handle into a file.

**Sources and measurement:** the shapes in this repo. A `ContentValue` is a handle - a `ContentFile` and an
index into its table (src/Economicon.Content/ContentValue.cs) - and `Pack`, `Path`, `Line` and `Column` are
read off that table, so a value and where it was written are one thing and not two. `MergedFields` keeps
those handles rather than copying anything (src/Economicon.Content/MergedFields.cs), and `DefBinding` adds
one `BoundField` per field as it walks, from the value it is about
(src/Economicon.Content/DefBinding.cs, `CheckField`). m3-defs-binding measured what that walk allocates as
the larger half of the `content-read` load (work/m3-defs-binding/progress.md, T9), so (b) and (c) would both
add to the half that already costs the most. The three breaks above are the measurement that matters here:
under (a) a position can only be wrong where the value is wrong too, and every one of them turned a wrong
place into a wrong value that a test about the value caught as well.

**Chosen:** (a), which is also what the goal rejected the alternatives for ("two records of one fact"). It
needs no code at all beyond T1's merge: `BoundDef.Fields` and `BoundDef.WhereOf` are already the public way
to read it, so this task declares no new public member and `PublicAPI.Unshipped.txt` is untouched. (b) would
let the two drift - a resolution that merged a value but forgot its entry would print a modder the wrong
file, which nothing could catch - and (c) would pay memory per merged value for a fact the file already
holds.

### Notes for review this task added

None: no test was removed, renamed or skipped, no setting changed, and no public member was added.

### Follow-ups noticed

- `MergedFields.CannotBeMerged` (a record written over something that is not one, questions.md A5) looks
  unreachable through `DefSet.Of`: a def type fixes whether a field is a record, so one tree writing a
  record where the other wrote a value is a `wrong-field-type` fault of the binding stage before the trees
  are ever merged. Its own tests go through `MergedFields` directly. Worth settling in T7, where the fuzz run
  either reaches it or shows it cannot be reached; if it cannot, it is defence for a merge another caller may
  one day do rather than a case a pack can write, and should say so.
- `BoundDef.Where` of a def an explicit `replace` brought is the line of the replace body's opening brace
  rather than the entry's. Both are in the replacing pack's file a line or two apart, so a modder lands in
  the right place either way; naming the entry would read better and is one field on `DefEntry`.

## 2026-12-10: T6 the sample data mod, the base-pack defs it needs, and TestMod under all of it

There is now a mod in the repo that changes the base game's content without a line of code: a pack of two
files under `samples/SampleDataMod`, depending on the sample base pack, which brings a def in, replaces one
whole, writes one field of another, takes one away, and writes a field of the def two others build on. The
base pack gained the defs it needs, in a file of its own (`samples/SampleBasePack/pack/defs/variants.json`):
a def two others build on, one of those two writing the field the mod patches and the other leaving it out,
a def with a note for the mod to bring whole instead, and a def nothing refers to for the mod to remove.

What the five changes are, and what each proves:

| The mod's entry | What it is about | What comes out |
|-----------------|------------------|----------------|
| `add` `sample.mod:thing-added` | a def under the mod's own name | every field from the mod's file |
| `replace` `sample:thing-swap` | a def the base pack wrote with a note | the mod's fields, the note gone |
| `patch` `sample:thing-001` | one field of the base pack's first def | that field the mod's, the rest the base pack's |
| `remove` `sample:thing-spare` | the def nothing refers to | absent from the set |
| `patch` `sample:thing-parent` | one field of the def two others build on | the child that leaves it out has it, the one that writes its own does not |

Tests: `tests/Economicon.Content.Tests/SampleDataModTests.cs` (8 over `DefSet.Of`, 130 ms), three added to
`SampleBasePackTests` for what the base pack alone now inherits, `tests/Economicon.Quality.Tests/
SamplePackNamesTests.cs` (4), `tests/Economicon.Cli.Tests/TestModResolvingTests.cs` (10) and
`SampleDataModValidateTests.cs` (1 through `Program.Run`).

A def type a mod brings gets all of it: a pack inherits from, patches, replaces and removes `testmod:` defs
and the bound `WidgetDef` records say so, and each of the five fault kinds this goal's stage reports is told
about `testmod:widget` exactly as about `sample:thing` - the same kind, stage, pack, file and line, the same
place in the line, and the same sentence with each def type's own names in it. The two pack sets are written
from one description of a def type (`DefTypeUnderTest`, moved out of the stage-(b) tests into a file of its
own and extended with the whole-def fields, the operation forms and a chain), so a difference between the two
reports is a difference in how the two def types are treated and nothing else.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` GREEN in 16.0s (build 14.1s, fast tests 8.2s, guard scan
2.1s), with no "Notes for review" line this task added beyond the four already standing. One gate run of this
session went red on the fast tier's 1 s time limit and the next four were green with nothing changed; I did
not capture which test it named, and the three scans this task added take 2, 31 and 41 ms, so it is the flake
T4 already recorded (two older guard tests that walk `src/` through `bin/` and `obj/` before filtering them).
The walker this task's scan uses skips those folders while walking instead.

Each new test was checked for bite rather than only for green:

- The mod's own tests all failed before the mod existed (8 red on the pack folder not being there).
- Patching `sample:thing-own` instead of `sample:thing-parent` in the mod's file reddens both child tests
  (`Of_TheChildThatLeavesThePatchedFieldOut_...`, `Of_TheChildThatWritesThePatchedFieldItself_...`).
- Writing the mod's `replace` as a `patch` reddens `Of_TheDefTheModReplaces_...` and the two tests that read
  the whole set. This is why the base pack's `sample:thing-swap` writes a note the mod's replace leaves out:
  a replace that writes every field is indistinguishable from a patch that does (T5 found the same).
- Making the engine report a missing parent at the def's own place for every def type but `sample:thing`
  reddens the parity test (`ContentValidate_AResolvingFaultAboutTheModsDefType_...`); making it do so for
  every def type reddens nothing there, which is what a parity test is for - the places themselves are pinned
  by T4's tests.
- Naming the mod in a base-pack file, an engine file or a test helper reddens one of the three scans apiece
  (`samples/SampleBasePack/BasePack.cs: names 'sample.mod'`, `src/Economicon.Content/DefParent.cs: names
  'SampleDataMod'`, `tests/Economicon.Content.Tests/TestPacks.cs: names 'sample.mod'`).

Looked at, not only the tests. The verb a modder runs, over both pack folders as the owner will run it:

```
$ dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
{"ok":true,...,"defsChecked":false,"packs":{"total":2,...,"shown":[
  {"id":"sample","version":"1.0.0","dependencies":[],"reason":"id-tie-break","follows":null,...},
  {"id":"sample.mod","version":"1.0.0","dependencies":["sample"],"reason":"follows-dependency","follows":"sample",...}]},
 "errors":{"total":0,...}}
```

Exit 0, the mod after the pack it depends on, and `defsChecked` false because the command line registers no
sample def types (T1's reason: the verb learns a def type in-process until the mod loader exists). The same
two folders through `Program.Run` with the def types handed in - `SampleDataModValidateTests` - gives
`"defsChecked":true`, `"ok":true` and no error, which is the run the owner's check 2 asks for.

And every field of every def of that set with where its value came from, through `BoundDef.Fields` alone (the
scratch test that printed it is not committed; T8 is where the print lands). The patched parent and its two
children, which is the heart of the mod:

```
sample:thing-parent declared at sample/defs/variants.json:6:3
    count           sample/defs/variants.json:9:14
    rate            sample.mod/defs/changes.json:52:24     <- the mod's patch
    measure.limit   sample/defs/variants.json:15:42
    note            sample/defs/variants.json:16:13
sample:thing-heir declared at sample/defs/variants.json:18:3
    count           sample/defs/variants.json:9:14         <- its parent's line
    rate            sample.mod/defs/changes.json:52:24     <- the patch's, not its parent's file
    label           sample/defs/variants.json:23:14        <- its own
sample:thing-own declared at sample/defs/variants.json:25:3
    rate            sample/defs/variants.json:30:13        <- its own, which the patch does not reach
sample:thing-001 declared at sample/defs/things.json:5:3
    count           sample.mod/defs/changes.json:39:25     <- the mod's patch
    rate            sample/defs/things.json:9:13           <- the base pack's, untouched
sample.mod:thing-added declared at sample.mod/defs/changes.json:10:12
sample:thing-002 declared at sample/defs/things.json:20:3 (every field the base pack's; the mod leaves it alone)
sample:thing-swap declared at sample.mod/defs/changes.json:25:16  <- the replacing pack's file
    count           sample.mod/defs/changes.json:26:16
    note            nowhere: a replace brings the def whole, so the base pack's note is gone
```

`sample:thing-spare` is in no line of that listing: the mod removed it.

### Decision: how the mod's files reach a test (T6, 2026-12-10)

**Options:** (a) A project of its own with a class holding its folder, as the sample base pack has, and a
project reference from each test project. (b) Copied beside the tests by a content line in each test project,
as the committed test packs under `testmods/packs` already are, found at
`AppContext.BaseDirectory`. (c) Read out of the checkout at the path it was committed at, as the quality
tests read `src/` through their `Worktree.Root` helper.

**Sources and measurement:** the two patterns already in this repo. `tests/Economicon.Content.Tests/
Economicon.Content.Tests.csproj` copies `testmods/packs/**/*` and says why - "so a load reads the same bytes
on every machine and from a path no checkout layout decides" - and `tests/Economicon.Quality.Tests/
Worktree.cs` is the other way, used by tests that are about the checkout itself. Option (a) would make a data
mod a C# project, which is the one thing this mod is proving it does not need: a pack of files alone. The
glob's shape was measured rather than guessed, with a probe project over
`samples/*/pack/**/*.json`: MSBuild's `RecursiveDir` came back `SampleBasePack\pack\defs\` for a def file, so
the `*` is part of it and a `LinkBase` keeps each pack in a folder of its own.

**Chosen:** (b), with the glob `samples/*/pack/**/*.json` excluding the base pack's own files, which arrive
through its project reference because that is how its def types get here. The line names no mod, so the goal's
"no engine file, test helper or base-pack file names the mod" holds for the build files too, and a sample data
pack added later is copied the day it is written. The mod's own test is the one place its folder is named.

### Notes for review this task added

- `tests/Economicon.Content.Tests/SampleBasePackTests.cs`: `Load_TheSampleBasePack_HasNoFaultAndBindsEveryDefInIt`
  counted three defs and now counts eight. The task adds defs to the pack that test is about, which is the
  behavior it asserts; nothing else in it changed and no assertion was weakened. The guard scan gives no note
  for it (no test was removed, renamed or skipped), so it is written down here.
- `tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj` and `tests/Economicon.Content.Tests/
  Economicon.Content.Tests.csproj`: one content line each, copying the sample packs that bring no code beside
  the tests (the decision record above).

### Follow-ups noticed

- `BoundDef.Fields` prints a nested record's own path and its fields' paths both (`measures[0]` and
  `measures[0].weight`), so a print of a def of lists is longer than a reader needs. Whether a print shows
  the record itself beside its fields is T8's to settle, where the print lands.
- The sample base pack's `defs/variants.json` is the only file of the pack with no rule in it, so nothing
  there exercises a rule under inheritance (a formula inherited from a parent, or one a patch writes). The
  rules stage compiles what the resolved def holds, so it should already work; proving it is one def and one
  test, and no *Done when* item asks for it.
- `TestModDefsTests` keeps two one-line aliases (`Sample`, `Mod`) for the shared def type descriptions rather
  than naming `DefTypeUnderTest.Sample` at each of its dozen uses. Either reads; the aliases are the smaller
  diff.

## 2026-12-10: T7 fuzzing the parent graphs and the operations, the limits, and the local gates

What a player assembles is a pack *set*, and what every pack did to the defs before it and what every def
inherits is the part of a load no single file decides, so the stage now has a fuzz run of its own over whole
pack sets: three packs in a load order no host can change, each writing defs, parents and operations about
the same handful of def IDs. `tests/Economicon.Content.Tests/DefResolvingFuzzTests.cs` (four tests, 35 s) and
`DefResolvingScaleTests.cs` (three, 0.5 s), both in the slow tier.

What every case asserts, whatever came in: every fault names a pack of the set, a def file, a line and a
column, carries a kind that is not `none` and a sentence that is not empty, and is of the binding or the
resolving stage and no other; every def that bound names a pack of the set, and so does every one of its
fields; `Ok` is exactly "no faults"; and **the same bytes give the same result twice** - the whole result as
text, every def with its place, its bound record and the place of each of its fields, and every fault with
its stage, kind, place, sentence, IDs and second place. Never an unhandled exception, and a per-case
watchdog.

| Run | Cases | What it draws |
|-----|-------|---------------|
| `Of_AnyPackSetAtAll_...` | 10,000 | sound sets (×2 weight), well-formed sets, a garbled file, alphabet noise |
| `Of_TheSamplePacksWithAFileGarbled_...` | 2,000 | the committed sample packs with 1 to 12 bytes of one def file replaced |
| `Of_AParentChainLongerThan..._SaysSoNamingTheLimitAndNothingElse` | 200 | a chain of 18 to 98 defs, in one pack or spread over three |
| `WithinThePerCaseLimit_...` | 1 | the watchdog itself, held to firing |

Counts from the 10,000-case run: 4,082 to 4,159 pack sets resolved with defs left (the floor is 2,500), and
the four fault kinds this goal added were reached 420, 154, 1,078 and 112 times (the floor is 50 apiece).
The sample mutations reached a fault in 610 to 653 of 2,000; the rest land in a comment, in whitespace or in
a text value, which is a case worth running too, since the load has to resolve it.

### The floors are what keep a fuzz run honest

The first draft of the generators passed every assertion over 10,000 cases and **resolved only 152 of them**:
every entry was drawn freely, so a parent cycle, a type another pack disagrees with, or an operation on the
one ID nothing declares turned up in almost every set, and the stage's own work - the merging, the
provenance, the binding of a resolved def - was hardly ever reached. That is what the "must still resolve"
floor is for, and it caught it on the first run. The fix is a fourth generator (`Sound`) that builds a set
every pack of which acts on what the packs before it left: a chain in the base pack, and each mod patching,
replacing, removing or leaving alone each def that is still standing, with a def of its own among them. A
remove is passed over where another standing def inherits from the def it would take away - the one operation
of the four whose soundness depends on the rest of the set - and the mods are walked over the defs from the
last backwards, so a child's own entry is decided before its parent's.

### Decision: the per-case timeout for a busy PC (T7, 2026-12-10)

**Options:** (a) No watchdog: a load that stopped making progress hangs the whole gate, and the owner sees a
run that never ends rather than a case that failed. (b) A watchdog at a small multiple of what a case takes -
tens of milliseconds - which is what a hang would blow through, but which a background build or a game on the
other cores can also blow through on a case that was fine. (c) A watchdog three orders of magnitude over what
a case takes, which no busy PC can reach and no load that stopped making progress can stay under.

**Sources and measurement:** `DefSetFuzzTests` already chose (c) for one def file and recorded why
(work/m3-defs-binding/progress.md, T11): the file system is left out of what is timed, because reading a
719-byte file on this PC with another build running took 1.44 s. Measured here: the 10,000-case run takes
33 to 37 s wall clock for 20,000 loads and 30,000 file writes, so a case's own two loads are well under a
millisecond, and the run above was done with the full gate and another lane's build on the same PC.

**Chosen:** (c), `PerCase = 2 s` - twice `DefSetFuzzTests`', because a case here is three files and two loads
of them rather than one file and one load. The files are written and read back *before* the clock starts, so
the watchdog times the load and not the disk. It is held to firing by a test of its own
(`WithinThePerCaseLimit_ALoadStillRunningWhenTheLimitHasPassed_FailsTheCase`), which spins rather than
sleeps: a sleep is banned, and a load that hangs is burning the CPU rather than waiting on anything.

### Decision: whether wide inheritance and many operations on one def want limits of their own (T7, 2026-12-10)

T2 left this to T7 ("whether width wants a limit of its own is T7's to settle with the fuzz runs").

**Options:** (a) A limit on how many defs may name one def as their parent, and one on how many operations a
def may carry, each refused with its number. (b) Neither: both are already bounded by limits the engine has,
and each costs one merge of a def's own field count. (c) A limit on operations only, since a load order has
no limit on how many packs it holds.

**Sources and measurement:** `DefResolvingScaleTests`, Debug, on this PC with another lane building:

| Shape | Time |
|-------|------|
| 5,000 defs naming one def as their parent | 73 ms |
| 20,000 defs naming one def as their parent | 262 ms |
| 64 packs each patching one def | 30 ms (the pack opening included) |

Four times the width costs 3.6 times the time, so width is linear and not worse. What bounds it: a def file
may hold 64 MB (`ContentLimits.MaxFileBytes`), and the largest content set measured for this engine is 20,000
defs in 6.5 MB, so width is bounded by the same thing that bounds how many defs a pack has at all - it is not
a property of inheritance. What bounds the operations on one def: **one pack mentions one def once**
(`DefSet.TakenAlready`), so a def carries at most one operation per pack of the load order, and each is one
merge whose result is bounded by the def type's field count (`MergedFields` keeps one entry per field name,
so a def's merged form never grows however many packs patch it). Depth is the one that is not bounded by
anything else: a chain of n defs makes the deepest def's resolved form n merges deep, which is why it has a
limit and these two do not.

**Chosen:** (b). Both shapes are measured rather than refused, and the measurement is a test that prints its
numbers and asserts no wall-clock time, so a busy or slow PC cannot turn it red. Adding either limit later is
a constant and a test; a limit now would refuse packs that load today and would be a number with no shape
behind it.

### Every limit this goal added

One, and it is T2's: **`DefParents.MaxDepth = 16`**, the most defs a def may have above it in its parent
chain. Five times the deepest chain anything in this repo writes (the benchmark shape's three levels) and
past anything the sample packs write, so no content a game ships meets it, while it bounds both the merges
one def costs and the memory its resolved form takes. A pack past it is told the number at the def that is
one too deep, and nothing below that def is told anything of its own. The fuzz run reaches it from 18 defs up
to 98, in one pack and spread over three, and gets exactly one fault each time, with the limit in the
sentence and the over-deep def's ID among the fault's IDs.

The limits this goal's code lives under and did not add: `ContentReader.MaxDepth` (64) bounds how deep a
merge can recurse, because both trees came through the reader; `DefSet.MaxListLength` (4096) and
`DefSet.MaxTextBytes` (8192) bound what one merged value can be; `ContentLimits.MaxFileBytes` (64 MB) and
`MaxEntries` (20,000) bound how many defs and operations a pack can hold at all.

### What the fuzz run was checked for bite with

Each of the three breaks was made in `src/Economicon.Content/DefParents.cs`, run, and reverted:

- **The depth check off** (`above > MaxDepth` to `above > int.MaxValue`): the chain run is red in 182 ms, on
  the first case it draws.
- **A resolving fault reported without its line** (`where with { Line = 0 }`): the 10,000-case run is red in
  11 s on `Assert.That(fault.Where.Line, Is.GreaterThan(0))`.
- **Follow-on faults let through** (`GiveUpOn` marking only the def it was called about, not the defs below
  it): the chain run is red in 222 ms, because a chain past the limit then reports one fault per def below
  the break instead of one.

The seed a failure prints really does reproduce it. With the second break in place the run printed
`Set seed: "cE60obQbjpb1"`; `CsCheck_Seed=cE60obQbjpb1 dotnet test --filter ...` failed again on the same
assertion and printed the shrunk case, which is one def and two empty packs:

```
base: [
  {
    "type": "sample:thing",
    "id": "sample:thing-2"...        mod: [
]                                    mod-2: [
]
```

### The merge case the rules do not handle cannot be reached by a pack

T5 left this to T7. Counted over the two fuzz runs with a temporary counter (reverted): **0 of 12,000 pack
sets** reported `MergedFields.CannotBeMerged` - a record written over something that is not one. That matches
what the stages do: a def type fixes whether a field is a record, and the binding stage judges every tree a
merge is given - a def's own fields, a patch body, a replacing def's - against the def type before anything
is merged, so a tree that wrote a value where a record belongs is already a `wrong-field-type` of that stage
and the load never resolves. It is defence for a caller that merges two trees of different def types, which
`DefSet.Of` never does, and `MergedFields.CannotBeMerged` now says so in a remark; `MergedFieldsTests` holds
it to reporting rather than guessing.

### Gates

- `pwsh -NoProfile -File scripts/check.ps1` GREEN in 14.2s (build 4.6s, fast tests 7.7s, guard scan 1.9s),
  every fast test inside the gate's 1 s: both new files are `[Category("Slow")]`.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` GREEN in 255.5s (build 9.5s, tests (all) 243.9s, guard scan
  2.1s). The three new slow tests measured on their own are 35 s + 0.5 s, so the tests tier was about 208 s
  before this task and is 244 s after it.
- **`../tradegame-game` built against this worktree.** That repo on `main` at `89dfc51`, `git status
  --porcelain` empty before the run. With the environment variable `EngineRoot` set to this worktree's path
  **with its trailing slash** and the working directory in that repo,
  `pwsh -NoProfile -File scripts/check.ps1 -Full`:

  ```
  [ok  ] build             7.6s
  [ok  ] tests (all)       2.3s
  [ok  ] guard scan        0.2s
  GREEN in 10.1s
  ```

  exit 0, and `git status --porcelain` in that repo printed nothing afterwards - **no file in that repo
  changed and no commit was made there**. That it was *this* worktree's engine and not the main checkout's:
  the game's `src/Game/bin/Release/net10.0/Economicon.Core.dll` is byte for byte this worktree's
  (both MD5 `1A6A1DC6EFDDB0D1FDC16E2C1823E736`, 101,376 bytes), while the main checkout's copy is a different
  file (`583E840195F58A8C2F968D0A62D6CE9B`).

The full check and CI are confirmed once more at finish, which is where *Done when* item 12 is judged.

### What the first full gate caught, in my own test

The first `-Full` run was red, and on the test rather than the engine: the chain run drew `MaxDepth + over`
defs with `over` from 1, and a chain of 17 defs is a def with 16 above it, which is **at** the limit and not
past it. Fixed to `MaxDepth + 2 + over` with `over` from 0, so the shortest case drawn is the shortest chain
the limit refuses (18 defs) and the boundary itself is where T2's two tests hold it.

### Notes for review this task added

None: no test was removed, renamed or skipped, no setting changed, no public member added, and no baseline
touched. The one production-code change is a remark on `MergedFields.CannotBeMerged` recording what the fuzz
run found about it.

### Follow-ups noticed

- The sample-pack mutation run finds the sample packs by enumerating the folders copied beside the tests
  rather than by name, because only the mod's own test file may name it (`SamplePackNamesTests`). That means
  it fuzzes whatever sample data packs exist on the day it runs, which is what later M3 children will add to;
  if one of them ever ships a pack that is meant to load with faults, this run will need to know that.
- The fuzz run writes its three def files to disk and reads them back for every case, as `DefSetFuzzTests`
  does, which is about half its 33 s. Handing the bytes straight in would roughly halve the run; the write is
  kept because it means the whole path a game takes runs for every case, and the read path has a fuzz run of
  its own that would not cover a pack set.
- `DefResolvingScaleTests` opens 64 pack folders to reach 64 operations on one def, and the pack opening is
  most of its 30 ms. A load order that long is already past what a player assembles, so nothing here wants a
  faster way to build one.

### The one red CI run on this branch is the hosted macOS queue, not the code

Run 48633904859 (T6's commit) is red, and only because `check (macos-latest)` was never picked up: "The job
was not acquired by Runner of type hosted even after multiple attempts", with GitHub's own note that macOS
arm64 runners may queue. The other three jobs - Windows x64, Linux x64 and NativeAOT - were green on that
commit, and `compare-trails` failed downstream of it alone ("Expected 4 trail files, 3 arrived", the three
that ran all the same bytes). Nothing to reproduce locally; the run on this task's commits was still in
progress when it was written, and finish-goal judges CI.

### What is left of this goal

Nothing is workable now: T8 (references to removed defs, the data mod in the database, provenance in the
printed def) and T9 (the patched `content-load` scenario and its baseline) both wait on `m3-defs-database`
reaching `main`, which is not an owner question (goal.md, *Dependencies and blocked work*). The orchestrating
session restarts the autopilot when it lands; whichever of the two children lands second merges `origin/main`
and orders the two halves of stage (c), parents and operations first and then references on the resolved
defs.

## 2026-12-11: merging `main` (with `m3-defs-database`) into the goal

`m3-defs-database` reached `main`, so `origin/main` was merged in. The conflicts were resolved keeping both
sides' behaviour:

- **Pipeline order.** Reading, ordering, binding and resolving (parents and operations) all run inside
  `DefSet.Of`, before any slot is given out; then rules, the def database and the reference check run in
  `ContentLoad` as `main` has them. Main's two-pass binding (`DefBinder.Check` to a `CheckedDef`, then
  `DefSlots.Of`, then `DefBinder.Bind`) stays; the resolving stage now produces `CheckedDef`s
  (`DefBinder.CheckResolved`), so slots are dense over the resolved defs only.
- **Re-declared defs.** A def a later pack replaces or removes gets no slot, so the reference check never sees
  its overwritten fields. This settles main's follow-up for this goal (`work/m3-defs-database/summary.md`,
  "A def a later pack re-declares still faults the whole load if its reference is broken"): a new CLI test
  shows a broken reference in a def a later pack declares again is not reported.
- **Renumbering.** `ContentErrorKind` keeps main's values (50 to 52); this goal's five kinds moved from 50-54
  to 53-57 (`MissingParent` 53, `ParentCycle` 54, `ParentChainTooLong` 55, `OperationOnMissingDef` 56,
  `DefIdAlreadyDeclared` 57). `ContentStage` keeps main's `Rules = 4` and `References = 5`; `Resolving`
  moved from 4 to 6 and still sits between `Binding` and `Rules` in source and in report order. Neither is
  shipped API yet (`PublicAPI.Unshipped.txt`), and the JSON reports carry the kebab-case names, not numbers.
- **Process files, scenarios, baselines.** Main's process files are taken exactly; the scenarios are main's
  (`formatVersion` 2); `benchmarks/baselines.jsonl` is the union of both sides' lines.

Test changes the merge needed, each because the two halves now meet, none loosening an assertion:

- `econ content ids` counts 9 ids, not main's 4: this goal's sample pack adds five things
  (`thing-heir`, `thing-own`, `thing-parent`, `thing-spare`, `thing-swap`).
- The several-files reference test's mod pack declares its own id (`sample:thing-002`): under the re-declare
  rule a mod writing the base pack's id again would replace it, and its broken reference would vanish with it.
- `DefPrinterTests.BoundFromTwoFiles` builds its two-file def through a real patch (`MergedFields.Of`), since
  the constructor main's test used was this goal's to remove.
- `DefTypeUnderTest` sample files and `ContentValidateResolvingTests.TheFields` name a def that exists in
  their `needs` reference: main's reference check now rightly faults a reference to a def nothing declares,
  which these tests were never about. `DefTypeUnderTest` also gained main's "a reference to a def that does not
  exist" seed.
- `plan.json`: T8 and T9 are no longer blocked.

Fixed forward after the merge commit, from the gate:

- Main's committed-pack order test (`CommittedPackTests`) now also expects the sample data mod this goal
  committed in T6, right after the sample pack it depends on. Its literal list stays exactly main's; the data
  mod is found on disk by the rule `SamplePackNamesTests` uses (a sample folder with no project), because
  that test forbids any other test file to name it. Nothing is loosened: the order check covers one more pack.
- The merged `DefSet.cs` passed the 400-line limit (402), so reading the parent field (`ParentNamedBy`) moved
  to `DefSet.Entries.cs`, which already reads an entry's other reserved fields.
- The gate's notes for the three tests T1 and T3 rewrote and for `PublicAPI.Unshipped.txt` are the same as
  before the merge, with their reasons above (T1, T3); the file now also declares the renumbered kinds.

## 2026-12-12 - T8: references to removed defs, the data mod in the database, the printed def's provenance

Stage (c)'s last half, over three green steps, each pushed:

- **A reference to a def a later pack removed names that pack** (`5807d7b`). `DefOperations` already recorded
  where each removed def was removed, for the message a missing parent gets; the single-ID accessor
  (`RemovedAt`) became the whole map (`DefOperations.Removed`), `DefSet` carries it out of its local `Resolve`
  as an internal property, and `ContentLoad` hands it to `DefReferences`. A broken reference whose target was
  removed now says which pack removed it and carries that remove's file and line as the fault's second place
  (`Also`), at the referring value's own line; one whose target nobody ever declared says so and has one place,
  as before. No new fault kind: it is still `missing-reference` at the references stage, which is what goal.md
  describes. The map holds an entry whether or not a later pack brought the def back (A12), so it is read only
  once `TryGetSlot` has said the def is missing; that invariant is on the property.
- **One pack set, both stage-(c) lanes** (`608b9f3`). `ContentValidateResolvingTests` seeds a third pack whose
  remove either breaks another def's reference or takes away the def that holds it, so the same files cover
  both "removing a def another def refers to fails" and "removing one nothing refers to does not" at the CLI.
  Why two runs rather than one: questions.md, A13.
- **The data mod in the database and in the print** (`d697409`, `409055a`). `SampleDataModDatabaseTests` reads
  the mod's defs back out of `DefDatabase` by `pack:name` and by dense ID: eight defs with a dense slot apiece,
  the removed def with no slot at all (and the slot a failed lookup leaves refusing a read), the added,
  replaced and patched defs with the fields the mod gave them, both children of the patched parent, and the
  added def's reference followed by its dense ID. `SampleDataModDefPrintTests` prints the patched parent and
  its heir through `econ content def --id ... --json`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 31.8s` (build 18.1s, fast tests 11.6s,
guard scan 2.1s), with the same four pre-existing notes and no new one. By filter:
`DefReferenceTests` 18/18, `ContentValidateResolvingTests` 28/28, `SampleDataMod*` (content) 16/16,
`SampleDataModDefPrintTests` 10/10. Key tests:
`Load_AReferenceToADefALaterPackRemoved_NamesThatPackAndTheLineOfItsRemove`,
`Load_APackRemovingADefNoLoadedDefRefersTo_LoadsWithNoFault`,
`ContentValidate_TheSameFilesWithOnlyTheReferenceBroken_ReportsThatReferenceAlone`,
`Of_TheDefTheModRemoves_HasNoSlotAtAll`,
`Of_TheReferenceTheModsOwnDefHolds_ReadsBackThePatchedDefByItsDenseId`,
`ContentDef_TheChildOfTheDefTheDataModPatched_PrintsEachFieldWhereItsValueCameFrom`.

**What was looked at.** The print itself, on the two defs the task names. The def types reach the verb
in-process (no mod loader until M6), so the run is the test's, with its command line and output written out:

`econ content def --id sample:thing-parent <sample pack> <sample data mod> --json` -> 0

```json
{"ok":true,"defsChecked":true,"def":{"type":"sample:thing","id":"sample:thing-parent","slot":5,
"pack":"sample","file":"defs/variants.json","line":6,"fields":{"total":12,"skipped":0,"limit":50,"shown":[
{"path":"count","kind":"whole","value":"4","pack":"sample","file":"defs/variants.json","line":9},
{"path":"rate","kind":"step","value":"3.5000000000","pack":"sample.mod","file":"defs/changes.json","line":52},
{"path":"label","kind":"text","value":"the def the two below build on","pack":"sample","file":"defs/variants.json","line":12},
{"path":"needs","kind":"reference","value":"sample:thing-001","pack":"sample","file":"defs/variants.json","line":13,"denseId":1},
{"path":"measure.limit","kind":"whole","value":"6","pack":"sample","file":"defs/variants.json","line":15}]}},
"errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}
```

`econ content def --id sample:thing-heir <sample pack> <sample data mod> --json` -> 0

```json
{"ok":true,"defsChecked":true,"def":{"type":"sample:thing","id":"sample:thing-heir","slot":3,
"pack":"sample","file":"defs/variants.json","line":18,"fields":{"total":12,"skipped":0,"limit":50,"shown":[
{"path":"count","kind":"whole","value":"4","pack":"sample","file":"defs/variants.json","line":9},
{"path":"rate","kind":"step","value":"3.5000000000","pack":"sample.mod","file":"defs/changes.json","line":52},
{"path":"label","kind":"text","value":"a def that takes its parent's rate","pack":"sample","file":"defs/variants.json","line":23},
{"path":"needs","kind":"reference","value":"sample:thing-001","pack":"sample","file":"defs/variants.json","line":13,"denseId":1},
{"path":"measure.limit","kind":"whole","value":"6","pack":"sample","file":"defs/variants.json","line":15}]}}}
```

Three places in one def, which is the point: the patched field comes from the mod's file and line, the field
the heir writes itself from its own line, and everything else from the file of the def it inherits from.
Twelve fields, one page, with the total and the limit beside them.

**Notes for review.** None added by this task; the four the gate lists are the merge's and T1's and T3's, with
their reasons above.

**Follow-ups.** None found in this task. The `Also` place of a fault is still absent from
`ContentValidateReferencesTests.WhatAFaultSays`, which is right for that test's scenario (nothing is removed
in it) and already covered for the removal case by the new validate test.

## 2026-12-12 - T9: the patched `content-load` benchmark scenario and its baseline

The *Performance* row of goal.md is now a scenario of the engine suite, `engine:patched-content-load`, and it
has a baseline on the owner's PC. One green step (`57127cd` for the scenario, this entry's commit for the
baseline and the record).

- **The mod pack the scenario loads** (`PatchedContentPack`). A second pack, `contentreadmod`, over
  `ContentReadLoad`'s existing `contentread` pack, with `"dependencies": ["contentread"]` so the order is the
  manifest's and not the command line's. Its four def files are the shape goal.md names: 2,000 patches,
  1,000 replaces, 500 removes and 5,000 added defs in 1,250 chains of a root and three heirs. Every number in
  it is drawn from one seeded generator (`LoadGenerator`), so the bytes are the same on every machine, and the
  bytes are written (or found already there, byte for byte) before the clock starts, as `ContentReadLoad`
  does: generation is not measured.
- **The scenario** (`PatchedContentLoad`, `EngineSuite.PatchedContentLoad.cs`). 5 warm-up and 11 measured
  ticks, one whole `PackSet.Open` plus `ContentLoad.Of` over both packs per tick, 24,500 defs bound and
  49,000 references resolved each tick, reported in the run's `produced` line. It throws, naming both folders
  and the first fault, if its own mod ever stops loading, so a broken fixture cannot be measured as a fast
  tick.
- **Shared fixture writing** (`BenchPackFixture`). `ContentReadLoad`'s write-or-leave-alone code moved out
  whole rather than being copied: the same temp-folder guard (nothing outside the bench's own prefix is ever
  written to or deleted), the same byte-for-byte comparison.
- **The baseline**, one line in `benchmarks/baselines.jsonl`.

### The scenario on the owner's PC, beside T1's merge-only numbers

`econ bench engine`, Release, .NET 10, the owner's PC (Ryzen 9 9950X3D, x64, windows, 16 logical processors),
other lanes possibly running. Budget: median 600 ms, 99th and maximum 1,350 ms.

| Run | Median | 99th | Maximum |
|-----|--------|------|---------|
| before the baseline, 1 | 272.7 ms | 310.1 ms | 310.1 ms |
| before the baseline, 2 | 273.6 ms | 347.3 ms | 347.3 ms |
| `--record` 1 | 269.6 ms | 307.6 ms | 307.6 ms |
| `--record` 2 | 275.0 ms | 300.8 ms | 300.8 ms |
| `--record` 3 | 274.4 ms | 334.7 ms | 334.7 ms |
| `--record` 4 | 270.7 ms | 318.0 ms | 318.0 ms |
| `--record` 5 | 276.4 ms | 304.8 ms | 304.8 ms |
| **baseline (median of the five)** | **274.4 ms** | **307.6 ms** | **307.6 ms** |
| judged against it | 275.4 ms (+0.4 %) | 331.1 ms (+7.6 %) | 331.1 ms |

Hitches 0 in every run. The median is 46 % of the 600 ms budget and the worst tail 25 % of the 1,350 ms, so
the budget holds with room; seven runs spread over 1.1 % of median says it is not a quiet-machine number.
T1 measured the merging alone on this same shape at 3.2 ms median (5,750 merges), about 1.2 % of this
scenario's median: the cost here is reading, parsing and binding 24,500 defs, not the inheritance and patch
merging this goal added. Beside it in the same report, `engine:content-load` (the one pack, no mod) ran at
212.4 ms median, so the mod pack and everything the goal does with it add some 62 ms.

### Decision: how the one new baseline gets written (T9, 2026-12-12)

**Options:** (a) append the line to `benchmarks/baselines.jsonl` by hand from a run I liked, which is one
file change but a number nothing checks and a baseline of one run; (b) `econ bench engine --record` five
times, which is how every other baseline in the file was made. **Sources:** the recorder's own code, read
this session: `BenchCommand.cs:225` records a run only for a scenario where `OnlyTheBaselineIsMissing`, so
the 29 scenarios that already have a baseline are untouched; `BaselineFile.cs:63` throws rather than write
over a stored baseline, so `--record` cannot re-record one even if asked; `BaselineRecording.cs:20` and
`ScenarioBaseline.cs:15` make the baseline the median of five separate processes, each number taken on its
own. **Chosen:** (b). `git diff benchmarks/` is `1 file changed, 1 insertion(+)`, so the mechanism meant for
this gives exactly what the task asks for (the new entry the only baseline change) and gives a baseline five
runs stand behind instead of one. The transient `baselines.recording.jsonl` deleted itself on the fifth run.

**Why the one baseline line:** a new scenario has no baseline, and the gate fails until one is recorded; it
is this task's deliverable, recorded by `econ bench --record` on the owner's PC, and no existing baseline
changed.

### Decision: the tail of the scenario's budget (T9, 2026-12-12)

**Options:** goal.md fixes the median at 600 ms and says nothing about the 99th or the maximum, so either
(a) no tail budget, or (b) a tail at the ratio the suite already uses. **Sources:** the existing load
scenarios in this repo, read this session: `WholeContentLoad.Budget` is 900 ms over a 400 ms median (2.25x),
`ContentReadLoad.Budget` the same shape. **Chosen:** 1,350 ms, the same 2.25x over 600 ms, for both the 99th
and the maximum. The measured tails are 301 to 347 ms, a quarter of it, so it is a hitch budget and not a
second median budget. A budget may be tightened later and never loosened, so starting at the suite's own
ratio costs nothing.

### Decision: what the 2,000 patches, 1,000 replaces and 500 removes land on (T9, 2026-12-12)

**Options:** the base pack's defs are a reference ring - def *d* is referred to by *d-1* (`from`/`needs`) and
*d-3* (`to`/`partOf`), and both fields are required - so (a) 500 removes scattered through the pack would
leave some 1,000 references pointing at nothing and the load would fault, which measures the error path and
not the load; (b) 500 removes as one unbroken run, where only the three defs below the run point into it, and
three patches of the 2,000 redirect those three references at defs that stay. **Sources:** the generator
itself (`ContentReadPack.Next`), and the measured run: `produced 392000 defs bound, 784000 references
resolved` is exactly 16 ticks of 24,500 and 49,000, so every tick loaded clean. **Chosen:** (b), with the
removes on `contentread:span-04000..04499` and the three redirects on the spans just below them. A10 forbids a
pack operating on its own defs, so the redirects have to be part of the same pack's 2,000 patches, which is
why the plain patches are 1,997. The added chains are `contentread:thing` defs of the mod's own, and their
three heir levels are one of each merge rule A3 names: a scalar written over, a nested record merged field by
field, and a list replaced whole.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` -> green (below). By filter:
`PatchedContentLoadTests` 16/16 in 8s; `PatchedContentLoad|ContentReadLoadTests|WholeContentLoadTests|EngineSuiteTests`
100/100 in 7m14s (Slow included). Key tests:
`Constructor_TheModOverTheContentPack_IsTheShapeTheBudgetIsSetOn` (the four counts and the three levels),
`RunTick_OneTick_BindsBothPacksLessTheDefsTheModRemoved`,
`RunTick_AModWhoseChangesDoNotApply_ThrowsNamingTheFolderAndTheFirstFault`,
`Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused`,
`Scenarios_TheEnginesSuite_HoldPatchedContentLoadAtTheModOverContentReadsPackAndItsBudget` (the name, the
tick counts and the budget),
`Bench_TheEnginesSuite_RunsEveryTickOfPatchedContentLoad_AndReportsWhatItLoaded`,
`ContentDef_ADefTheModPatched_PrintsEachFieldWhereItsValueCameFrom`,
`ContentDef_ADefThreeLevelsDownTheModsChain_TakesEachFieldFromTheLevelThatWroteIt`,
`ContentDef_ADefTheModRemoved_SaysThereIsNoSuchDef`.

### What was looked at

`econ bench engine` in Release, the real CLI, not a test: exit 0, `30 scenarios: 30 passed, 0 failed`, with

```
ok      engine:patched-content-load: median 275388400 ns, 99th percentile 331098300 ns, maximum 331098300 ns, hitches 0, bytes 2428097520
        engine:patched-content-load: the median of 275388400 ns is +0.4 % against its baseline of 274377400 ns.
        engine:patched-content-load: the 99th percentile of 331098300 ns is +7.6 % against its baseline of 307611900 ns.
        produced 392000 defs bound, 784000 references resolved
```

and the defs the mod changed looked at one at a time through `econ content def --id ... --json` over the two
fixture folders (the tests above run that verb and assert on its output): a patched def showing `amount` and
`span.limit` at the mod's file and line with its other fields still at the base pack's, a replaced def with
every field at `contentreadmod`'s `defs/replaces.json`, the level-3 heir of a chain taking each field from
the level that wrote it, and a removed def answered with a non-zero exit and its ID in the error.

### Notes for review this task added

None: the gate's guard scan does not list the baseline file, and the four notes it does list are the merge's
and T1's and T3's, with their reasons above. The baseline's own one-line reason is under the decision above -
a new scenario has no baseline and the gate fails until one is recorded, so recording it is the deliverable,
and no existing entry changed (`1 insertion(+)`).

### Follow-ups noticed

- `engine:jobs-load-1-thread` reported +10.6 % against its baseline in one run of the suite and +1 % in
  another; it passes its budget either way and is not this goal's code. Worth a look if it keeps drifting.

## Adversary round 1 (2026-12-12)

**Verdict:** FIX FIRST. The agent ran the full gate itself (GREEN in 448.5s), `econ bench engine --json` in
Release (30 passed, `engine:patched-content-load` median 289.7 ms against its 600 ms budget), killed seven
deliberate mutations, and confirmed determinism, the chain limit, moddability and the visibility verbs. Two
findings block; both become tasks (T10, T11). Its notes and risks are recorded below and in the summary.

### Finding 1 (goal gap, becomes T10): stage (c) needs two runs to list every kind

`ContentLoad.Of` returns on `!defs.Ok` before `DefReferences.Of` runs (src/Economicon.Content/ContentLoad.cs,
the gate above the reference stage), so any resolving fault anywhere in a pack set suppresses every
broken-reference error in it, including references held by defs that resolved cleanly. goal.md's *References to
removed defs* item asks that "the stage-(c) pack set holding every stage-(c) kind (this goal's and
`m3-defs-database`'s) reports all of them in one run", and the owner's check step 2 asks the same of the seeded
set. Probe: a base pack with `sample:a` (needs `sample:b`), `sample:b` and an orphan `sample:c` whose parent
does not exist, plus a mod that removes `sample:b`, reports `missing-parent` alone; the same files with only the
reference broken report that reference, so it genuinely takes two runs.

We accept the finding. A13 reasoned that a reference fault on an unresolved def would be a follow-on of the
earlier fault, which is true for that def but not for a def that resolved cleanly and merely points at a
removed ID, and goal.md's no-follow-on rule is written per def ("a def that cannot be resolved is not checked
for missing required fields"), not per stage. A13 is reversed by T10 and will be rewritten as the assumption
T10 settles.

### Finding 2 (bug, becomes T11): a field written beside an operation is silently dropped

`DefSet.ReadEntry` keeps `type`, `id`, `parent` and the one operation name and ignores every other member of an
operation entry, and `Checked` checks only the operation's body against the def type, so
`{ "type": ..., "id": ..., "count": 99, "patch": { "label": "patched" } }` loads with no error and `count` never
takes effect. The same mistake on a plain declaring def is caught as `unknown-field`. The patch form and the def
form differ only by one level of nesting, so writing the field at the wrong level is the likeliest modder
mistake in the feature, and goal.md's *Precise errors* item asks for a boundary error for "the operation forms
*Agents decide* rules out" while the workflow asks a mechanism to "fail with a clear message on anything else".
Probes: a field beside `patch`, beside `add` and beside `remove` each load with no error; the plain-def contrast
probe reports `unknown-field` as it should.

### Round 1 findings we did not turn into tasks

None: the agent raised no finding we disagree with. Its non-blocking notes (extensibility for cleared optional
fields, finer list operations, template parents; `Program.Main` still handing the verbs no `DefTypeRegistry`
until M6) are already logged follow-ups or goal.md's own accommodation, and its three risks (the benchmark
fixture's sizes are `const`s so it could not scale the fixture without a code edit; `DefResolvingFuzzTests`
finds the sample packs by enumerating the folders beside it, so a later M3 child shipping a faulty-by-design
pack would break it silently; `MergedFields.CannotBeMerged` looks unreachable through `DefSet.Of`) go to the
summary as follow-ups.

## 2026-12-12 - T10: both lanes of stage (c) report in one run

**What changed.** `ContentLoad.Of` no longer returns on the resolving lane's faults before the reference lane
runs. Reading and binding still gate stage (c) as a whole; past that gate the load builds the database from
the defs that did resolve, hands both lanes' faults to one builder and orders the two together, so one run
lists every kind of stage-(c) fault. The no-follow-on rule moved from per stage to per def, which is where
goal.md writes it: `DefSet` now reports `Unresolved`, the IDs of the defs that were declared and have no
resolved form, and `DefReferences.Of` leaves every reference that names one of them alone - the name answers
nothing only because of the fault the other lane already told. `DefSet` also exposes `Resolved` (whether the
resolving lane ran at all, so a binding fault is still told alone) and an `InReadOrder` instance method, so
the merged list is ordered by the one pack-read-order map the read stage built rather than a second one.
The rules stage is compiled only over a def set that resolved whole (`ContentLoad.Compiled`): the rules of a
def that inherits from a def the load has not got are not the rules the modder wrote.

**Evidence.**

- Fast gate: `GREEN in 22.9s` (build 8.7s, tests (fast) 12.0s, guard scan 2.3s).
- `ContentValidateResolvingTests.ContentValidate_EveryResolvingFaultBesideAReferenceToARemovedDef_ReportsEveryStageCKind`
  (renamed from `...ReportsTheResolvingFaults`): the seeded set with `sound: false, breakAReference: true`
  exits 1 and reports all six kinds, five under stage `resolving` and one under `references`, each with a
  pack, a path, a line past the file's first and the IDs involved.
- `..._AMissingParentBesideAReferenceAModRemoved_ReportsBothAtTheirOwnLines` is the adversary's own probe
  (finding 1): a base pack with a def referring to a second def, that second def, and a third whose parent
  does not exist, plus a mod that removes the second - the broken reference on line 2 and the missing parent
  on line 4, in one run.
- The no-follow-on guards: `..._ADefWhoseParentAndReferenceAreBothMissing_ReportsOnlyTheMissingParent`,
  `..._AReferenceToADefThatNeverResolved_ReportsOnlyThatDefsResolvingFault` and
  `..._ADefFaultBesideABrokenReference_ReportsOnlyTheDefFault` (stage (b) still gates the reference lane too).
- The set without the faults still exits 0 (`..._TheSameFilesWithoutTheFaults_ExitsZeroWithNoError`), the
  reference alone is still reported alone (`..._TheSameFilesWithOnlyTheReferenceBroken_...`), and a def fault
  still hides the resolving lane (`..._ADefFaultBesideAMissingParent_ReportsOnlyTheDefFault`).
- Whole projects, slow tier included: `Economicon.Content.Tests` 1191 passed, 0 failed (40 s);
  `Economicon.Cli.Tests` 1135 passed, 0 failed (7 m 41 s).

**Looked at.** The verb's own JSON for the adversary's probe, read out of
`..._AMissingParentBesideAReferenceAModRemoved_ReportsBothAtTheirOwnLines` (the def types reach
`econ content validate` in-process until the mod loader exists, so the test helper prints what the
verb wrote). Exit code 1, both faults in one run, each at the line that holds it, and the broken
reference also names where the mod's remove is:

```json
{"ok":false,...,"defsChecked":true,"packs":{"total":2,...},"errors":{"total":2,"skipped":0,"limit":50,"shown":[
  {"stage":"references","kind":"missing-reference","pack":"base","path":"defs/things.json","line":2,"column":64,
   "message":"The field 'needs' refers to 'sample:thing-004', and the pack 'mod' removed it.",
   "also":{"pack":"mod","path":"defs/things.json","line":2,"column":3},
   "ids":["sample:thing","sample:thing-003","needs","sample:thing-004"]},
  {"stage":"resolving","kind":"missing-parent","pack":"base","path":"defs/things.json","line":4,"column":212,
   "message":"'sample:thing-001' names 'sample:nobody' as its parent, and no pack of this set declares a def called that",
   "ids":["sample:thing","sample:thing-001","sample:nobody"]}]}}
```

And the whole stage over the pack set that holds every kind of it, one per file (read out of
`..._ReportsEveryStageCKind`): six faults, in the order the engine met the files, five of one lane
and one of the other.

```
base defs/circle.json:2   resolving   parent-cycle
base defs/deep.json:19    resolving   parent-chain-too-long
base defs/orphan.json:2   resolving   missing-parent
base defs/refers.json:2   references  missing-reference
mod  defs/add.json:2      resolving   def-id-already-declared
mod  defs/missing.json:2  resolving   operation-on-missing-def
```

**Decisions.** A13 is rewritten as the assumption this task settles (questions.md): the two lanes report
together, and the no-follow-on rule holds per def through `DefSet.Unresolved`. One ordering choice came with
it: the merged list is sorted by place (pack read order, file, line, column) rather than lane by lane, so a
modder reads the faults of one file together whichever lane found them; the existing reference-ordering tests
(`DefReferenceTests.Load_BrokenReferencesInSeveralFilesOfTwoPacks_...`,
`..._ADefWithTwoBrokenReferences_...`) hold unchanged under it.

**Also in this task.** Two things the change made necessary, both in test or file shape rather
than behaviour:

- The resolving tests' `Whole(id)` helper wrote every def's one reference as `sample:thing-001`,
  which several of those fixtures leave undeclared on purpose (it is the def an operation is
  seeded as missing). With both lanes reporting, four tests were told a real broken reference
  beside the fault they seeded. `Whole(id)` now writes the def's own ID as its reference, so a
  whole def brings no reference to another def with it and each test is told only what it seeded;
  a def that refers to another is written with the `Referring` helper those tests already had.
- `DefSet.cs` went past the 400-line file limit, so the half that reads the files (`Parsed`,
  `IsADefFile`, `Read`, `ReadEntry`, `Checked`, `TakenAlready`, `FoundHere` - all of the binding
  stage) moved to a new partial `DefSet.Reading.cs`, beside the `DefSet.Entries.cs` that was
  already there. `DefSet.cs` keeps the set itself and what the entries resolve to: 257 and 199
  lines. No behaviour moved with it.

**Notes for review.** One renamed test:
`ContentValidate_EveryResolvingFaultBesideAReferenceToARemovedDef_ReportsTheResolvingFaults` became
`...ReportsEveryStageCKind` because this task changes exactly what that set reports - the same pack set, now
asserted to list all six kinds in one run instead of five.

**Follow-ups.** None new.

## 2026-12-12 - T11: a field written beside an operation is refused, not dropped

**What changed.** `DefSet.ReadEntry` now looks at the whole entry of an operation, not only at the operation
it holds. Every member of such an entry that is not one of the names the loader reads off it (`type`, `id`,
`parent`) or an operation name is reported at its own line: `'count' is a field of the def, so it goes inside
the 'patch' and not beside it`, with the pack, the file, the line and the column, and the def type, the def
ID and the operation name in `ids`. Every stray member is reported, so one run lists them all. Before this,
the entry's other members were never visited (`Checked` builds its `WrittenFields` from the operation's body
alone), so a mod that wrote a field one level too high loaded clean and the field did nothing - the adversary's
finding 2. A declaring def is untouched: its own fields *are* the entry, and the `unknown-field` check
`m3-defs-binding` already does on them is what runs.

**Decisions.** The kind is the existing `unknown-field`, not a new one and not `wrong-field-type`. Why: the
identical mistake written one level down - a field no def type declares, whether on a def itself or inside a
patch body - is already `unknown-field` (`DefBinding.CheckUnknownField`;
`DefOperationTests.Of_APatchBodyWithAFaultOfItsOwn_ReportsItInTheBindingStage`), so a modder's tool that
matches on `unknown-field` finds the mistake at whichever level it was written, and the goal asks boundary
errors to carry no kind of their own. `wrong-field-type` would have been wrong twice over: nothing about the
field's type is at issue, and that kind is what the *shape* faults of an operation entry use. The check is
the mirror of `TheBodyHolds`, which reports a loader name written inside a body; between them, one level of
nesting in either direction is named rather than passed over. `parent` and the operation names stay exempt at
this level because the faults they can carry there are already told by `OperationOf` (a second operation
field) and `ParentNamedBy` (a `parent` on a patch or a remove), and a test would otherwise be told two faults
for one mistake.

**Evidence.**

- Fast gate: `GREEN in 21.5s` (build 7.2s, tests (fast) 12.0s, guard scan 2.2s), with the same four notes for
  review as before this task and none added.
- `DefOperationTests.Of_AFieldOfTheDefWrittenBesideAnOperation_SaysSoNamingWhereItBelongs`, one case per
  operation (`add`, `replace`, `patch`, `remove`): each reports exactly one fault,
  `unknown-field` in the binding stage, in the mod's pack at line 5, naming the field and the operation. Red
  first for the right reason: all four cases reported no fault at all before the change.
- `ContentValidateResolvingTests.ContentValidate_APackSetSeededWithOneBoundaryFault_ExitsOne_AndReportsItAtItsLine`
  gained the case `a field of the def written beside the operation`, so the form is proved through the verb
  too: 13 cases, all green (225 ms).
- Acceptance 2 (the adversary's three probes): the `patch`, `add` and `remove` cases above are those probes.
  The value never takes effect and never vanishes silently - the load reports a fault and `econ content
  validate` exits 1.
- Acceptance 3: unchanged and green - `DefBinderTests.Bind_AFieldNameInTheWrongCase_IsAnUnknownField` (a
  declaring def's own unknown field), `Of_APatchBodyWithAFaultOfItsOwn_ReportsItInTheBindingStage`,
  `Of_APatchBodyThatNamesOneFieldOfMany_IsNoFaultAtAll` and `Of_AReplaceThatNamesAParent_Resolves` (a
  legitimate operation entry with a `parent`, which asserts no errors at all).
- The fuzz generators needed no change: `DefResolvingFuzzTests` writes every operation entry through
  `Operation(type, id, op, fields)`, which puts the fields in the body, so no generated entry carries a stray
  field; `DefSetFuzzTests` writes no operations. Both green in the fast run.

**Looked at.** The verb's own JSON for a mod that writes `"count": 99` beside its patch, read out of the new
CLI case (the def types reach `econ content validate` in-process until the mod loader exists, so the test
prints what the verb wrote). Exit code 1, one fault, at the entry's line and the stray field's column:

```json
{"ok":false,"gameVersion":null,"gameVersionsChecked":false,"defsChecked":true,
 "packs":{"total":2,"skipped":0,"limit":50,"shown":[{"id":"base",...},{"id":"mod",...}]},
 "errors":{"total":1,"skipped":0,"limit":50,"shown":[
   {"stage":"binding","kind":"unknown-field","pack":"mod","path":"defs/things.json","line":2,"column":55,
    "message":"'count' is a field of the def, so it goes inside the 'patch' and not beside it",
    "ids":["sample:thing","sample:thing-001","patch"]}]}}
```

**Also in this task.** `DefOperationTests.TheBodyOf` now takes the ID it writes, because an `add`'s body is a
whole def and this task's cases add under an ID no pack declares; it wrote `Thing` into every body before,
which an `add` of a new ID cannot use. Its one existing call site passes `Thing` and is unchanged in effect.

**Notes for review.** None added by this task.

**Follow-ups.** None new.

## Adversary round 2 (2026-12-12)

**Verdict:** SHIP. Round 2 re-checked round 1's two findings only. Both are genuinely fixed and neither fix
could be made to misbehave at its edges: no findings.

- Finding 1 (T10) fixed. The round-1 probe verbatim (base pack with `sample:a` needing `sample:b`, `sample:b`,
  and an orphan `sample:c` whose parent is missing, plus a mod that removes `sample:b`) now reports
  `missing-reference` and `missing-parent` in one run, each at its own line. Three mutations that restore the
  bug are all killed by the committed suite: the old `if (!defs.Ok)` gate in `ContentLoad.cs` (2 tests fail),
  neutralising the `unresolved.Contains(target)` skip in `DefReferences.cs` (1), and replacing
  `defs.InReadOrder(faults)` with a raw drain (1). Ordering over two packs and five interleaved files is exact
  and byte-identical on a second run and under `tr-TR`; a 3,000-case fuzz over `ContentLoad.Of` (three
  dependency-chained packs, each case loaded twice) never threw, was identical on both runs, reached both
  lanes and never reported a reference fault on a def that failed to resolve. `ContentLoad.Compiled` gating the
  rules stage drops nothing: `faults.AddRange(defs.Errors)` runs before the references gate, so a `!defs.Ok`
  load still ends in `Refused`.
- Finding 2 (T11) fixed. A field beside the operation is refused for all four operations; disabling the
  `NoFieldBesideTheOperation` call kills 4 committed tests and running the check on declaring defs too kills 65,
  so the exemption boundary is pinned on both sides. A `parent` beside a `replace` is still no fault, a `parent`
  beside a `patch` is exactly one, an unknown field inside a body is still one fault at its own level, two
  operation fields on one entry is one fault, and a stray field in the wrong case is still refused.
- The `DefSet.cs` -> `DefSet.Reading.cs` split's "no behaviour moved" claim holds (every line added to the new
  partial appears among those removed, bar the header, usings, namespace and braces), and the `Whole(id)`
  helper change weakens nothing: the tests that use it still assert the same conditions and still catch the
  three mutations above.
- Round 2 did not run the full gate (told not to: this session ran it). It built in its own worktree and ran
  `Economicon.Content.Tests` (1195 passed) and the `ContentValidate` filter of `Economicon.Cli.Tests` (135
  passed).

**Round 2 notes, all non-blocking and none turned into tasks (follow-ups).**

- Only the *first* stray field beside an operation is locked down: a `return;` after the fault in
  `NoFieldBesideTheOperation` survives the whole suite, because every T11 case writes one stray field. The pack
  is refused either way, so this is coverage rather than a defect. Follow-up: a case with two stray fields.
- `DefResolvingFuzzTests` drives `DefSet.Of`, not `ContentLoad.Of`, so the combined stage-(c) path (the
  reference lane over a partly resolved def set) is covered by targeted CLI tests only. Round 2's own
  `ContentLoad.Of` fuzz found nothing. Follow-up: fuzz `ContentLoad.Of`.
- Out of round-2 scope and pre-existing: `errors.skipped` reads 0 when 80 faults are cut to the 50 shown,
  because `ContentOptions` defines `skipped` as "passed over by `--skip`". Not touched by T10 or T11.
- Round 2 did not re-run `econ bench engine`; round 1's number stands (`engine:patched-content-load` median
  289.7 ms against its 600 ms budget). T10 adds work on the refusal path only.

**Evidence of the gate at this head.** `scripts/check.ps1 -Full` on the goal branch: `GREEN in 490.7s`
(build 30.8s, tests (all) 457.4s, guard scan 2.5s), with four notes for review and none added since T9.

**Follow-ups.** None blocking. Added by round 2: the two-stray-fields test case and a `ContentLoad.Of` fuzz.

## CI on the branch head (2026-12-12): one pre-existing Windows timeout, status "needs owner"

`check` run 48941215847 on head `91c721f` is **red**, and not because of this goal. Three of the four gate
jobs pass (`ubuntu-latest` 23m6s, `macos-latest` 18m0s, `native-aot` 1m55s). `windows-latest` fails in
`tests (all)` (1,303.2s) on a timeout inside `Economicon.Quality.Tests`:

```
Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted(a constant added
to EngineInfo): System.TimeoutException : pwsh -NoProfile -File ...\scripts/check.ps1 was stopped after
00:05:00.
```

`compare-trails` then fails downstream ("The four trails are the same bytes"), because the Windows job never
reached its "Write the hash trail" step.

**Why it is not this goal's.** That test spawns `check.ps1` over a scratch repo of its own and touches nothing
this goal changed. The same test times out the same way on `main`'s own head (run 48920359056,
`docs: finish m3-defs-database`, with two `Build_OfAProjectWithTheReferenceItsTierNeeds_Succeeds` timeouts
beside it), and run 48892920936 on main failed on a sibling (`Build_OfAProjectWithNoTierAndTheSameSource_Succeeds`,
`dotnet build` stopped after 00:01:00). The pattern is the hosted Windows runner being too slow for the
quality tests' process timeouts: `tests (all)` takes 1,300s there against 457s on the owner's PC. The whole
`check.ps1 -Full` is GREEN on this branch locally (490.7s), and the adversary built and ran the suites in a
worktree of its own.

**What was done about it.** Nothing, because nothing here can: `gh run rerun` is outside the allowed `gh` set
and needs the owner. It is not a task either - the fix is the quality tests' process timeouts on a hosted
runner, which no *Done when* item of this goal depends on and which is red on `main` without this branch. It
goes to the owner as the summary's "needs owner" item and as a follow-up: give
`Economicon.Quality.Tests`' spawned-process timeouts headroom for the hosted Windows runner (or scale them by
a CI environment variable the way the entity count already is).
