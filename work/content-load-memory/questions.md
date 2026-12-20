# Questions for the owner

## A1 (plan, 2026-12-19): The memory aim stands at 30 MB until the measurement sets the real number

**Question:** What numeric peak live-memory target do the tasks accept against, before any profile exists?

**Options:** (a) set a number now from the read-only investigation's estimates, which goal.md itself calls
unprofiled hypotheses, so it would be a number nobody measured; (b) carry the goal's own aim of about 30 MB of
loader-attributable peak live memory as the planning-time target and have the second task replace it with the
profiled number and the boundary it is read against; (c) leave the target open until that task, which would
leave the three cutting tasks nothing to accept against.

**Chosen:** (b). goal.md puts the target under *Agents decide*, "based on profiling and aiming for about
30 MB", and *Done when* item 2 says what gets recorded is the actual before-and-after peak. T2 records the
real target, with the measurement boundary that says what counts as loader memory rather than the result the
running world keeps.

**To change it later:** Nothing while T2 is open. After T2 the recorded number is what T3 to T6 accept
against, and a target weaker than the goal's aim of about 30 MB is recorded as its own `Owner review:`
assumption with the measurements behind it, not adjusted quietly.

## A2 (plan, 2026-12-19): The memory profile is measured by the repository, not by a new tool

**Question:** Should the memory profile come from a heap-profiling tool or from measurement built into the
repository's own measuring code?

**Options:** (a) install a heap profiler on the machine and read its dumps: gives retained-object graphs
directly, but goal.md approves no new package, the machine has no such tool installed and no local tool
manifest, and a dump read by hand is neither repeatable by a later session nor holdable by a test;
(b) measure live bytes at each stage boundary with what the runtime itself reports, and attribute roots by
releasing one stage's references at a time and re-measuring: repeatable from a recorded command, readable as
JSON, and able to carry a ceiling test that keeps the cut cut; (c) both.

**Chosen:** (b) as the plan's expectation, with the method itself decided on evidence in T1's decision record.
The goal asks for peak live memory, roots by stage and collection pauses separately, and for the cut to stay
cut; a measurement the repository owns gives all of that plus the regression test.

**To change it later:** Little. If T1's evidence shows the roots cannot be attributed this way, a
diagnostic-only tool installed on the machine that nothing in the repository references gets recorded as an
`Owner review:` assumption with the reason, and the repository's own measurement still carries the ceiling
test.

## A3 (T1, 2026-12-20): Compare memory at the end of each stage

**Question:** Which figure should detect a regression between builds?

**Options:** A load allocated 227.7 MB over its lifetime, while the largest live sample
was 108.73 MB. Allocations include memory already freed. Sampling after collection gives
a repeatable measurement, though a temporary spike between samples can be higher.

**Chosen:** Guard the largest of seven live samples at 110 MB decimal for now. Both Release
runs agreed to the byte. The next task examines what each stage retains before setting
the reduction target.

**To change it later:** Add samples where temporary data overlaps and repeat the same
measurement on the original and optimized versions.

## A4 (T2, 2026-12-20): Owner review: Aim for 36 MB including the records being built

**Question:** How much live memory should the load be allowed to hold at a stage end?

**Options:** The measured peak is 108.73 MB. Even the completed result holds 43.37 MB.
Keeping references as they are, the planning aim of 30 MB leaves just 1.15 MB for
field positions at the end of resolution. At 36 MB they have 7.15 MB.

**Chosen:** Replace A1 with 36,000,000 bytes, roughly two thirds below today's peak.
Use T1's largest of seven stage-end live increases after full collection against the
pre-open baseline on the patched fixture. Include output under construction, exclude
the running world and spikes between samples. The T2 experiment in progress.md
shows what each group retains. This target changes no timing limit.

**To change it later:** Revisit the storage budget for exact positions and references,
then repeat the comparison and set the regression ceiling against the agreed target.

## A5 (T3, 2026-12-20): Keep original file bytes and reopen only records needed for merging

**Question:** How can a load avoid holding all parsed files while keeping edits
made during the load out of its result?

**Options:** Keeping the trees cost 46.8 MB beyond the bytes of each file.
Rebuilding selected records from those bytes saves 45.84 MB at stage ends
but allocated 14 MB more in total in the T3 comparison.

**Chosen:** Keep original bytes and exact record positions, and reuse the
result of opening a shared parent. A test checks that neither file in a
two-file inheritance example can be read again. T6 checks loading speed.

**To change it later:** Replace how records are stored and opened for merging,
then repeat the profile, content tests and speed comparisons.

## A6 (T4, 2026-12-20): Share checked records and names between stages

**Question:** Should each step keep a separate copy of a checked definition?

**Options:** Copies keep the data together in each list. Sharing it cuts the
measured peak by 18.12 MB, though the separate pause sample got longer.

**Chosen:** Share records and names, releasing the lookup tables after use.
Check speed and tick pauses in T6 and T7.

**To change it later:** Rework how entries point to checked records and names,
then repeat the memory, ordering and performance checks.

## A7 (T5, 2026-12-20): Store short field positions when every value fits

**Question:** How can a load keep exact source positions without keeping a full location per field?
**Options:** The old arrays put binding at 44.77 MB. Sharing consecutive field names
in order and using offsets within a file brings it to 33.30 MB. The first request for
all fields of a record has to expand and retain its full array.
**Chosen:** Use offsets only when every field fits. Keep full positions for other
records. Looking up a single field requires no expansion. Keep references unchanged
because the position savings alone exceed the 11 MB share.
**To change it later:** Replace the storage behind BoundDef and rerun the profile
and source-position tests. No public signature or saved data would change.

## A8 (T6, 2026-12-20): Keep routine character counting quick when reading patches twice

**Question:** How should we recover the time added by reading patches a second time?
**Options:** Keeping all character handling together took 338.14 ms per patched
load versus 328.56 before the memory cuts. Moving line breaks and other control
characters to a helper took 304.20 ms.
**Chosen:** Use the helper so the runtime can inline the common path. Keep all
the same checks and source positions.
**To change it later:** Fold the helper into Step and repeat the paired measurements.

## A9 (T7, 2026-12-20): Owner review: Keep the temporary reload limit while investigating pauses

**Question:** Can we restore the normal 13.9 ms maximum after reducing memory?
**Options:** The normal limit would fail four of ten runs, then two of ten
on repeat. The temporary 100 ms limit passed all runs. Maximum ticks in ms,
in order for each series:
- A: 4.1483, 12.7797, 3.3745, 40.1597, 19.4925, 8.4273, 51.6156, 16.4372, 3.6105, 3.4409.
- B: 3.5527, 20.5768, 4.1005, 5.9294, 11.9289, 3.4167, 3.5323, 15.9488, 4.6631, 3.856.

**Chosen:** Keep the existing allowance and baseline. The longest tick
exceeded all measured collection pauses in that run combined. Next, trace
when the tick thread waits, when it gets CPU time and when collection
stops it, so we can target the remaining delay.
**To change it later:** After the follow-up, repeat ten uninstrumented
Release passes. If all stay below 13.9 ms, restore the normal maximum,
update its test and re-record only this scenario's baseline.
