# Questions for the owner

Nothing is parked. The choices this goal leaves open are the agents' under the 2026-12-09 delegation (goal.md,
*Agents decide / owner decides*); T1 records them here as assumptions, with what it would cost to change each
one later, and the owner reads the list at the end and may reverse any of them.

## A1 (T1, 2026-12-10): A mod writes a change as a def-shaped body under the name of the change

**Question:** How does a pack write a patch, a replace and a remove, with the five reserved field names this
goal owns?

**Options:** A def-shaped body named by a reserved field, as RFC 7386's JSON Merge Patch has a patch mimic the
document it changes; a list of operations with string paths, as RFC 6902's JSON Patch does with JSON Pointer;
element addressing over the parsed tree, as RimWorld's `PatchOperation` does with xpath. The evidence is in
progress.md's decision record for T1, with the sources.

**Chosen:** An entry of a def file carries `type` and `id` as every def does, plus one of `patch`, `replace`,
`remove` or `add` holding a record of the fields the change is about; a patch body is the shape of the def with
only the fields it changes in it. A string path is something no def type can check, and both RFC 6902 and
RimWorld pay for the extra reach with mistakes a modder only meets at run time; a def-shaped body is checked
against its def type in stage (b) exactly as a def's own fields are, which is what this goal's *Precise
errors* item asks for, and the reader needs no new grammar for it.

**To change it later:** Every def file that writes an operation, the stage that reads them (T3) and the errors
that name them (T4). No mod exists yet, so today the cost is this goal's own test packs and the sample data
mod; once packs exist it is every pack that changes another's content.

## A2 (T1, 2026-12-10): `add` refuses an ID that is already there

**Question:** Does the reserved `add` mean a strict add that is an error on an existing ID, or is the name
released?

**Options:** Strict, so `add` says "bring this in new" and fails if something already has the ID; lenient, so
`add` and a bare repeated ID mean the same thing (RFC 6902's `add` replaces an existing member silently);
released, so a def type could declare a field called `add`.

**Chosen:** Strict. A lenient `add` would leave two spellings for one act with no way for a modder to say the
ID is meant to be new, and RFC 6902's silent replacement is the kind of quiet the goal's *Precise errors* item
is against. A repeated ID still replaces the earlier def whole, as the epic decided.

**To change it later:** Releasing the name would be a reserved-name change, which is the owner's. Making it
lenient is the error in T4 and its test, and any pack that relied on the refusal.

## A3 (T1, 2026-12-10): A value is written over, a record merges field by field, a list is replaced whole

**Question:** What are the merge rules for a value, a nested record and a list?

**Options:** RFC 7386's rules (records merge recursively, arrays replace whole, `null` deletes); per-field
strategies as Kubernetes' strategic merge patch has, where a list can merge on a key; whole-value replacement
only, as Minecraft data packs do with files.

**Chosen:** RFC 7386's rules without its `null` deletion: a value is written over, a record both trees wrote
merges field by field, a list is replaced whole. Kubernetes is the measured warning against going finer -
replacement is its default for a list too, and buying anything finer cost it five in-body directives,
per-field metadata, and its own doc saying the result is obsolete and that unknown directives are silently
ignored. Clearing a field with `null` has no spelling: a patch that writes one is refused at its own line,
which is a located error rather than a silence, and a name for clearing would be an eighth reserved name and
so the owner's.

**To change it later:** Finer list rules are additive - a list is replaced whole today, so a rule that said
otherwise would have to be asked for explicitly - but every pack written against whole replacement would need
reading again if the default changed.

## A4 (T1, 2026-12-10): Inheritance is resolved after every pack has had its say

**Question:** Do a pack's operations apply to defs that already have their parents resolved, or does
inheritance resolve once every pack's operations are done?

**Options:** Operations first, then inheritance over the result; inheritance per pack, then the next pack's
operations over the resolved defs.

**Chosen:** Operations first, then inheritance. RimWorld does the same and its own documentation says what it
buys: patching happens before def inheritance, so altering a parent means all of its children inherit the
patched value - which is exactly the epic's **Data mod** item. The other order would stop a patched parent from
reaching its children at all. The consequence accepted with it: a patch writes a field on the def it names, so
a field a def only has through its parent is changed by patching the parent.

**To change it later:** The order the stage runs in (T3) and most of this goal's tests, because almost every
one of them turns on which of the two runs first.

## A5 (T1, 2026-12-10): A record written over something that is not one is refused

**Question:** What happens when one tree writes a record for a field and the other writes something else?

**Options:** Refuse the pair, naming both places; let the overriding tree's value win whole; let the record
win.

**Chosen:** Refuse it, with the pack, file, line and column of both places, under the existing
`wrong-field-type` kind so this goal adds no fault kind for it. Merging field by field is impossible, and
replacing whole would quietly throw away everything the other tree holds inside the record - the kind of
silence RFC 7386 leaves undefined for duplicate member names and Kubernetes leaves for unrecognised
directives. One ambiguity those sources leave does not arise here: this engine's reader already refuses a
member name written twice in one record, so neither tree can hold one by the time it is merged.

**To change it later:** One branch of the merge and its two tests. Anything that relied on being refused would
start loading instead, which is why it is refused rather than guessed at.

## A6 (T2, 2026-12-10): A def inherits only from a def of its own type

**Question:** May a def name a def of another def type as its parent?

**Options:** Same type only, so what is inherited is always a field the child could have written itself;
any type, with the fields that happen to match taken over and the rest ignored; any type, with a mismatch
reported field by field as the child is bound.

**Chosen:** Same type only, refused at the line the child names it on and naming the line of the def it
named, so a modder who mistyped an ID sees both places. The fields of another def type mean nothing in this
one, and the other two options would either swallow a mistyped ID silently or report one mistake as half a
dozen field faults. It is a boundary error under the existing `wrong-field-type` kind, so this adds no fault
kind.

**To change it later:** The one check and its test. Packs written against it would keep loading, since
everything it allows stays allowed.

## A7 (T2, 2026-12-10): A def with a parent is judged complete on its resolved form, a def without one on its own

**Question:** Where is a missing required field judged for a def that names a parent?

**Options:** On its resolved form, after what it inherits is written under it; on its own fields, as a def
with no parent is judged; on both, and reported once by remembering which fields the ancestors gave.

**Chosen:** On its resolved form, in the resolving stage. The second option would make inheritance useless -
a child would have to write every required field its parent already gives, which is the whole point of
naming a parent - and the third says one thing twice. A def with no parent keeps the check exactly where
`m3-defs-binding` put it, on its own fields in the binding stage, and a test asserts that stage by name so
the two cannot drift. A def that could not be resolved at all is not judged on fields it never had the
chance to inherit.

**To change it later:** Where the check runs is one flag on one walk, but every pack whose children leave
required fields to their parents - which is every pack that uses inheritance - would stop loading.

## A8 (T2, 2026-12-10): There are no template-only defs; a parent is a def like any other

**Question:** May a def be a parent without being content of its own - an abstract def that exists only to
be inherited from?

**Options:** No abstract defs, so every parent is a def the game loads like any other; an eighth reserved
field marking a def abstract; a naming convention for abstract defs.

**Chosen:** No abstract defs. A new reserved field name is the owner's call (goal.md, *Owner decides*), and a
naming convention is a rule a modder cannot see in a file. A pack that wants a parent to carry no meaning of
its own gives it values nothing uses, which costs one def in the loaded set.

**To change it later:** A reserved name the owner approves, the resolving stage leaving such defs out of the
loaded set, and every reference check learning that a def can be inherited from and not referred to.

## A9 (T3, 2026-12-10): What a def is and what it builds on are written on the entry, never inside a change

**Question:** Where does an entry that patches, replaces or removes a def write the def's type, its ID and
the def it inherits from?

**Options:** On the entry itself, with the change holding the def's own fields alone; inside the change, so a
patch could also move a def to another parent or call it another type; on the entry, with a patch allowed to
name a parent as well.

**Chosen:** On the entry. A change holds the def's own fields and nothing else, and any of the seven names the
loader reads is refused inside one at its own line. A def that brings a whole def - a plain def, an add or a
replace - may name what it inherits from, because it is declaring that def; a patch and a remove may not,
since a patch says which values change and a remove takes the whole def away. A mod that wants a def to build
on something else replaces it. The reason for the refusal rather than silence: the loader passes those names
over on a def, so a type written inside a change would have been ignored without a word, which is the quiet
this goal's errors are against.

**To change it later:** Letting a patch move a def to another parent is additive - a pack that does not write
one keeps loading - and is one branch of the entry reader with its test. Letting a change carry its own type
would need the whole of the type matching to be reconsidered.

## A10 (T3, 2026-12-10): One pack mentions a def by name once

**Question:** May a pack operate on a def of its own, and may two of its entries operate on one def?

**Options:** Neither, so one pack mentions an ID once however it mentions it; both, with the pack's own files
read in path order deciding; operating on one's own defs but not twice on one.

**Chosen:** Neither. A pack writes its own defs as it means them, so a second entry about one of them is two
minds about one def in one place, and which was meant is not knowable - the same reason a def ID written
twice in one pack was already a fault. Both lines are named. A pack that wants two changes to one def of
another pack writes them as one entry.

**To change it later:** Allowing it is one entry in the claim dictionary and its tests, but it would make the
order a pack's own files are read in decide what its defs are, which is a thing a modder cannot see in any
one file.

## A11 (T3, 2026-12-10): A def is judged complete where it is declared, so a change cannot fill a gap

**Question:** Is a def with no parent that leaves a required field out still a fault when a later pack's
patch writes that field?

**Options:** Yes, judged where it is declared, as it was before this goal; no, judged once every pack has had
its say, so a patch could complete a def that is a field short.

**Chosen:** Yes. A def that names no parent and leaves a required field out is a fault of the pack that wrote
it, and a mod that happens to write that field does not make it sound - a modder reading the base pack would
see a def that cannot stand on its own. It also keeps the check exactly where it was for every def that
inherits nothing, which this goal promised. A def that names a parent is still judged on its resolved form
(A7), and a def a later pack replaces whole is judged on the replacing def's own fields.

**To change it later:** Moving the check for every def to after the operations, which would also mean that a
fault of a pack's own def could only be told once every other pack had been read.

## A12 (T3, 2026-12-10): A pack may bring back a def an earlier pack removed

**Question:** May a later pack declare a def under an ID an earlier pack removed?

**Options:** Yes, since the ID is free again; no, so a removed ID stays removed for the rest of the load.

**Chosen:** Yes. Each pack acts on the defs as they stand after every earlier pack, and after a remove there
is no def of that name, so declaring one is an addition like any other - including through the strict `add`,
which is how a pack says the name is meant to be new. The pack that removed it is still named when something
tries to change or inherit from a def that is gone and nothing brought back.

**To change it later:** One lookup in the applier and its test. A pack that relied on bringing a def back
would stop loading, so it is the harder direction to take.

## A13 (T10, 2026-12-12): Everything wrong with a load's parents, operations and references is reported in one run

**Question:** Should a broken reference be reported in the same run as a fault of the parents and operations
stage, so one run lists every stage-(c) kind at once?

**Options:** Report them together, by letting the reference check run over whatever the other check managed
to resolve; or keep one stage per run, where a stage runs only once every earlier stage found nothing
(`docs/design/2026-12-04-engine-design.md`, section 7), so the broken reference waits for the next run.

**Chosen:** Report them together. Section 7 makes resolving and references the two lanes of one stage (c), so
running them as two stages was reading the design more strictly than it asks, and it cost a modder whose mod
broke both an extra load to see the second half. The no-follow-on rule is kept where it actually bites, per
def rather than per stage: a def that did not resolve has no resolved form, so it is reported once by the
lane that refused it, is in no slot, and `DefSet.Unresolved` tells the reference lane to leave every
reference that names it alone - the only reason that name answers nothing is the fault already told. Reading
and binding still gate stage (c) as a whole, since a def whose own fields could not be read is in no state to
be inherited from or referred to, and the rules are still compiled only over a def set that resolved whole.
Both lanes report into one builder and the whole of it is ordered pack by pack in load order, file by file
and down each file, so one run of the seeded pack set lists all six kinds, each once, at its own line
(`ContentValidateResolvingTests.ContentValidate_EveryResolvingFaultBesideAReferenceToARemovedDef_ReportsEveryStageCKind`,
`..._AMissingParentBesideAReferenceAModRemoved_ReportsBothAtTheirOwnLines`), while a def whose parent and
reference are both missing still reports only the missing parent
(`..._ADefWhoseParentAndReferenceAreBothMissing_ReportsOnlyTheMissingParent`,
`..._AReferenceToADefThatNeverResolved_ReportsOnlyThatDefsResolvingFault`).

**To change it later:** `ContentLoad.Of` would gate on `DefSet`'s faults again and `DefReferences` would
drop its `unresolved` parameter; the tests that assert the six kinds in one run would go back to asserting
five and then one. Nothing outside the load's own fault list depends on it, so either direction is a small
change - but going back makes a modder load twice to see what one load can tell him.
