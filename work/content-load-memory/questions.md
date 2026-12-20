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
