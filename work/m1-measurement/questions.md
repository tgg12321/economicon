# Questions for the owner

## A1 (plan, 2026-12-06): A hitch is a tick slower than the scenario's own worst-case limit
**Question:** The design defines a hitch for frames only (a frame over twice the frame budget). goal.md asks
`econ bench` to print a hitch count for a sim scenario. What is a hitch there?
**Options:** (a) A measured tick longer than the scenario's own maximum budget, as goal.md's *Performance*
proposes. It needs no new number, and a count above zero always comes with a failed maximum, so it says how
often the budget was broken and not only that it was. (b) A tick over twice the scenario's median budget, by
analogy with frames: a second limit nobody approved, which for `diag-load` (400 µs) would count ticks the
approved maximum (2 ms) allows. (c) A tick over the 13.9 ms frame limit: no scenario of this goal comes near
it, so the count would say nothing.
**Chosen:** (a), in T9 (the count) and T12 (the judgement). goal.md itself calls this an assumption to log.
**To change it later:** One comparison where the count is taken, and its tests; the report's field stays.

## A2 (plan, 2026-12-06): Proof that needs your PC or the build server is recorded run output, not a test
**Question:** Several things in *Done when* cannot be proven by a test in the suite: `diag-load`'s numbers,
its committed baseline, the 20 runs and the comparison with the old benchmark on the owner's PC; the 60
fast-tier runs; `tradegame-game`'s gate (a sibling repo CI does not have); CI green on the goal branch. What
counts as proof?
**Options:** (a) Run the commands and record their output, the machine and the CI run URL in progress.md
(T1, T3, T19, T20), as both M0 goals did (their A2). (b) Tests that reach into the sibling repo, call GitHub
or assert a real time: they fail on CI runners and for anyone without that checkout, and goal.md says CI
never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A3 (plan, 2026-12-06): Research experiments keep their notes and numbers; the throwaway code is not kept
**Question:** goal.md asks for each research spike and its implementation as separate tasks. What does a
spike leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed, as in M0 (its A3). (b) Commit the prototypes: code nobody asked
for, kept green from then on, and replaced within a few tasks by the helper's and the verb's own tests.
**Chosen:** (a), for T1, T2, T7 and T8.
**To change it later:** Nothing to redo; a prototype can be re-created from its record.

## A4 (plan, 2026-12-06): The speed check's own tests use a fake clock, so they behave the same on any machine
**Question:** *Done when* asks for tests that run the verb for each exit code, against a baseline whose
stored median is half the measured one (exit 1) and "against the real baseline" (exit 0). The suite runs in
a Debug build in the fast gate, in Release in the full gate, and on three CI runners, and goal.md says CI
never judges a time on a shared runner. Which clock, machine and baseline do those tests use?
**Options:** (a) The tests hand the verb a fake clock, a machine of their own and a baseline file in a
temporary folder, the way `Program.Run` is handed a clock today. Every tick then has an exact time on every
machine, "half the measured median" is exact, and "the real baseline" is the one the test wrote with the
measured numbers. The committed baseline for the owner's PC, the real clock and the real machine identity
are proven by the recorded runs on that PC (T19) and by the owner's own steps. (b) The tests run against the
committed baseline with the real clock: green only on the owner's PC, red on every CI runner (no entry for
that machine, or a time that is not the PC's). (c) Real clock with very wide budgets in the tests: still a
time judged on a shared runner, and the 10 % rule cannot be tested exactly.
**Chosen:** (a), in T9 and T12 to T18.
**To change it later:** A slow-tier test that runs the built `econ` against the committed file could be
added for the owner's PC only; it would need a way to skip elsewhere, which is the owner's to allow.

## A5 (T1, 2026-12-06): Reference numbers are the middle of 5 quiet runs; the 10% and 25% limits stay
**Question:** How is a baseline taken from runs that differ, and do the provisional tolerances (median 10 %
over the baseline, 99th percentile 25 % over) hold?
**Options:** One run; the median of several runs' numbers; the lowest of several. Replayed over 150 quiet
runs of the old benchmark on your PC, none of them fails any quiet run at 10 % and 25 %. One run and the
lowest are the widest and the most fragile; the median of 5 is steady and costs five runs once (20 runs
would catch a 12.4 % slowdown for certain where 5 catch 15.5 %). The tolerances could be as tight as about
6 % and 12 % on today's runs, measured in one sitting only (progress.md, *T1*).
**Chosen:** A baseline is the median of 5 runs, each number on its own, recorded on a quiet PC. The
tolerances stay at 10 % and 25 %. So a slowdown is certain to be caught only from about 15 % on the median
and 32 % on the 99th percentile.
**To change it later:** Two constants (the tolerances) and one (the number of runs); a tighter tolerance
wants spread measured across days first. Committed baselines stay valid.

## A6 (T1, 2026-12-06): The report does not yet say when other work on the PC disturbed a run
**Question:** goal.md asks that the report say when a run was disturbed "if that can be known". Can it,
and does this goal build it?
**Options:** (a) Report nothing. (b) Report the tick thread's or process's processor time against elapsed
time: measured, it misses 7 of 8 failing runs beside the full gate, because on 32 processors a build
rarely takes the tick's processor away. (c) Report how often the tick thread changed processor: it flagged
97 of 108 disturbed runs and 1 of 150 quiet ones, but the count does not follow the harm (a saturated PC
moved the thread less than a rebuild did) and one quiet run moved more than any saturated one. (d) Report
the machine-wide busy share during the measured ticks: it flagged all 108 disturbed runs and 1 of 150
quiet ones, but needs a separate read per OS, no *Done when* item asks for it, and it can only inform,
never excuse a failure.
**Chosen:** (a) for this goal; (d) is written down as the follow-up worth building. A run that fails on a
busy PC is run again on a quiet one.
**To change it later:** One per-OS read beside the machine identity (T10's boundary), one field in the
text and JSON reports.

## A7 (T2, 2026-12-06): The memory checker refuses to run where its count could be wrong, and says why
**Question:** The byte counter the helper reads can rise with no allocation in two ways: a background
collection ending (up to 8 KB), and a table the runtime shares between threads, charged to whichever thread
is calling when it grows (12,360 B). goal.md asks the helper to fail in a host that collects in the
background. What does it do about the second, and does `Economicon.Testing` depend on NUnit?
**Options:** (a) Two checks before anything runs. The collector's latency mode must be `Batch` (measured:
75 to 114 of 2,000 passes read wrong with background collection on, 0 in 20 of 20 processes with it off).
And NUnit must not be running the test on a worker that serves parallel fixtures (measured: the fault
appeared in 21 of 140 processes beside other threads and 0 of 140 apart, and once in 123 runs of a test
host, in the fixture without the attribute; the worker told the two apart in 387 of 387 tests). Each fails
with a message naming the remedy. The second needs `Economicon.Testing` to reference NUnit, an approved
package every test project already has. (b) The first check only, and the rule "mark the fixture
`[NonParallelizable]`" left to a documentation comment, as in M0: no NUnit reference, and a forgotten
attribute shows up as a red run in a few hundred. (c) Detect the table growing by reflection into the
runtime, or fill it beforehand: both rest on the runtime's private parts. The evidence is in progress.md
(*T2*).
**Chosen:** (a). The helper returns a number and asserts nothing; the tests keep `[NonParallelizable]`,
their project setting and their own exact-zero assertion. Used from a test NUnit does not run, the second
check has nothing to read and the helper measures without it.
**To change it later:** Remove one check and the NUnit reference from `Economicon.Testing` (T4) and its
test; nothing in the five moved tests changes.

## A8 (T7, 2026-12-06): A suite's speed tests run in one program, one after another, in a fixed order
**Question:** Does each scenario of a suite run in a process of its own, or all of them in one?
**Options:** (a) A process per scenario, started by the verb: every scenario is measured cold. A child
cannot be handed a scenario that was handed to the parent in-process, which until the mod loader (M6) is
every mod's scenario and every test of the verb, so a second path would be needed and a mod's scenario
would be measured differently from the engine's. (b) One process, the suite's scenarios in a fixed order,
each made new with its own warm-up. Measured: the median does not move; the 99th percentile and the maximum
of a scenario whose code already ran in the process are up to 59 % lower than cold (`diag-load`: 57 to 65 µs
against 137 to 152 µs). (c) One process with an unmeasured pass of each scenario first: does not settle a
short scenario, and would change what `diag-load`'s numbers are. The evidence is in progress.md (*T7*).
**Chosen:** (b). One `econ bench` is one new process and one pass over the suite; `diag-load` is first in
its suite, so it is measured exactly as in M0. A baseline therefore belongs to a scenario at its place in
its suite: new scenarios go at the end, and moving or removing one that runs before others can make the
later ones read as slower, which needs you to re-record them. A baseline's five runs are five processes.
**To change it later:** When a child process can load a mod itself (M6), the verb can start one per
scenario. Every baseline except the first scenario's in each suite would then be re-recorded.

## A9 (T7, 2026-12-06): The first speed test keeps its short warm-up, so start-up shows in its slowest ticks
**Question:** `diag-load` is measured in a new process after 100 warm-up ticks (its M0 definition). There
the first 2,550 to 2,770 of the 10,000 measured ticks run in code the JIT has not finished, so the 90th and
99th percentiles (105 and 140 µs) and most of the maximum are the JIT's slow start, not the tick. A slower
steady tick would not show in the 99th percentile until it passed 140 µs. Keep that?
**Options:** (a) Keep the definition: the numbers are M0's, the budget was approved against them, and a
game's first seconds do run that code. (b) A warm-up of about 3,000 ticks for `diag-load`: its 99th
percentile would be the tick's (57 to 65 µs), far tighter under the same budget. That changes the
scenario's definition, which goal.md fixes.
**Chosen:** (a); (b) is yours. Each scenario states its own warm-up (T9), so later scenarios can choose
theirs.
**To change it later:** One number where `diag-load` is declared (T14), and its baseline re-recorded.

## A10 (T7, 2026-12-06): Reference numbers are taken the way the program normally starts, protection on
**Question:** The same build measures 11 % apart depending on how it is started: `econ.exe` (what
`dotnet run` starts) 55 µs a tick, `dotnet econ.dll` 49 µs. Since .NET 9 the executable is marked for
hardware shadow stacks (a Windows protection against one class of exploit) and `dotnet.exe` behaves as
unmarked; an executable built with `<CETCompat>false</CETCompat>` also reads 49 µs. Which one do baselines
mean?
**Options:** (a) The executable, shadow stacks on: goal.md's own command, what M0's and T1's numbers were
taken with, and what a shipped game's host does by default. (b) `dotnet econ.dll`: faster, but not how
anything is normally started, and not available to a NativeAOT binary.
**Chosen:** (a). Baselines are recorded and checked through `dotnet run -c Release --project
src/Economicon.Cli -- bench ...` or `econ.exe`. A baseline recorded the other way would fail every normal
run on the median.
**To change it later:** Nothing to redo while the command stays the same. Turning shadow stacks off in
`econ` and in a game's host (one project property each) would make a tick about 11 % faster at the price of
that protection: a decision for you, not taken here. Every baseline would be re-recorded after it.

## A11 (T7, 2026-12-06): The speed check spots an unoptimised build from a mark the compiler leaves
**Question:** goal.md's default is that `econ bench` in a build that is not optimised says so, measures
nothing and exits 2. How does it know, and how far does that reach?
**Options:** (a) A constant compiled into `econ`: wrong when `econ` is Release and `Economicon.Core` is
Debug (the mix M0 saw in `tradegame-game`), and no test in the fast gate's Debug build could then reach
exit codes 0 and 1. (b) The mark the compiler leaves on each assembly (`DebuggableAttribute`), read for
`econ`, `Economicon.Core` and each scenario's assembly where the program starts, and handed to the verb
like the clock; tests hand in their own. NativeAOT strips the mark, so every NativeAOT binary counts as
optimised. (c) The configuration's name: says "Debug" about code a Release NativeAOT publish compiled
again at full speed. The evidence is in progress.md (*T7*).
**Chosen:** (b). Not covered: a NativeAOT publish made with `-c Debug` (nothing in the repo makes one; its
`diag-load` reads 516 µs and fails the budget, so it is not silent there).
**To change it later:** One more fact read where the program starts (T15), with its test.

## A12 (T8, 2026-12-06): A machine is its processor model, system type and the number of cores it may use
**Question:** A baseline is stored per machine, and a machine is identified by hardware and system facts
only. Which facts, and is your PC under Windows and under Linux one machine or two?
**Options:** (a) The CPU model alone: a virtual machine given 4 processors of a CPU shares the whole CPU's
baseline, and so would this PC under Linux. Measured, the same build's median is 5 to 12 % higher under
Windows than in a Linux container here, so a shared baseline is wrong in both directions. (b) The CPU
model, the process's architecture and the OS family: Windows and Linux are two machines. (c) Those with the
number of logical processors the process may use: also separates a slice of a CPU from the whole. It
follows an affinity mask, a container's CPU limit and `DOTNET_PROCESSOR_COUNT` (measured on this PC: 32
with none of them, 4 under a mask or a limit of four, 8 with the variable set to 8), so a run under one of those says "baseline missing" and shows the count. `diag-load` does not
need that (its median does not move with the count); a scenario with worker threads will, and adding a
fact later orphans every committed baseline. (d) Memory size or OS version as well: memory read 33.3, 12.5
and 3.2 GB on this one PC depending on the container, and an OS version changes with every update. The
evidence is in progress.md (*T8*).
**Chosen:** (c). Your PC is `AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors`,
written out like that in the baseline file and the report. Under Linux it is another machine with its own
baseline. Two PCs with the same CPU, OS family and processor count share an entry. The CPU model comes from
the processor itself on x86 (CPUID) and from `sysctl` on an ARM64 Mac; where it cannot be read (Linux or
Windows on ARM64) `econ bench` exits 3 and says so, measuring nothing. macOS has not been run yet: T10's CI
run is the first real reading there.
**To change it later:** Removing or adding a fact is a few lines where the identity is read and compared
(T10), and every committed baseline is recorded again under the new identity.

## A13 (T17, 2026-12-06): Recording fills in missing reference numbers; it is an error only if none are missing
**Question:** *Done when* outcome 4 says "asked to record, it writes a baseline only where none exists" and
"asked to record over an existing one, it changes no file and exits 2 naming the entry". `econ bench --record`
is asked for a suite, not for one scenario, so when is a recording run a usage error?
**Options:** (a) Only when *no* scenario of the suite has anything left to record: the scenarios that have no
baseline are recorded and the ones that have one are compared with it, as they are in a plain run. A suite
that gains a scenario stays recordable without naming it, and a first recording of a two-scenario suite is
one command, not two. (b) Any existing entry among the scenarios asked for is a usage error: then a suite can
never be recorded again after its first scenario is done, so `engine` would need a `--record <scenario>` form
as soon as it holds a second scenario (T18's `testmod:workshop` is already a second suite, and T19's own
suite will grow in every later M1 child). (c) Both: record the missing ones and also exit 2. The exit code
would then say "usage error" about a run that recorded exactly what was asked of it.
**Chosen:** (a), with plan.json's T17 note asking for the reading to be logged. The first sentence of outcome
4 is read as the rule for each scenario of the suite ("only where none exists") and the second as the case
where that leaves nothing to do, which for a one-scenario suite — `engine` today, and the owner's check
steps — is exactly the sentence's words.
**To change it later:** One check in `Program.MeasureOnTheHost` (it already collects the scenarios that have
a baseline) and its two tests; a `--record <scenario>` form would be a new task.

## A14 (T21, 2026-12-06): Any memory use seen is confirmed by a second run before it fails the check
**Question:** The byte count the verb reads is not only the ticks' own: the runtime charges the thread that
happens to be casting when a table it shares between threads grows (12,336 to 98,352 bytes, measured in 19 of
160 processes), and a background collection leaves up to 8 KB behind (measured in 319 to 346 passes of 3,000
beside eight hard-allocating threads). The rule for those bytes is exact zero with no tolerance, which is
yours. What does the verb do with a reading it cannot stand behind?
**Options:** (a) Confirm a reading above zero by running the pass again and report the second pass's count
beside the first pass's times. Zero is already proof of zero — a thread's counter only rises — so nothing
changes for a scenario that keeps to its budget. Both charges are races that catch a pass now and then, while
a per-tick allocation is charged on every pass with certainty, so two passes tell them apart, and the way they
can still go wrong is a false failure of a run and never a quiet zero on a scenario that allocates. Measured:
19 of 160 processes read bytes nobody allocated before it, 0 of 160 after; 20 Release runs of
`econ bench engine` unchanged, all exit 0 with `bytes 0`. (b) Fill the runtime's tables before measuring:
4,096 type pairs and a private growth rule, and no help against a collection. (c) Recognise the ladder's six
values and excuse them: a tolerance for six numbers, which is the exact-zero rule weakened and yours to
weaken. (d) Turn background collection off in `econ`: it changes what `diag-load` measures, so every committed
baseline would be re-recorded, and it does nothing about the cast cache. The evidence is in progress.md
(*T21*).
**Chosen:** (a). It excuses one thing a reader should know about: a scenario that allocates only the first
time its ticks ever run in a process reads zero. That is one-off work a warm-up is meant to cover, and a
scenario that allocates per tick — what the rule is for — is reported as it always was.
**To change it later:** Six lines in `ScenarioMeasurement.Of` and the two tests named in progress.md; no
baseline and no stored number depends on it.

## A15 (T20, 2026-12-06): The 25% limit on the slowest ticks stays, though a busy PC can trip it
**Question:** The 99th percentile's regression tolerance is 25 % over the stored baseline (provisional,
yours to reverse). Measured again at the end of the goal, 11 of 35 Release runs of `econ bench engine` on
unchanged code exited 1 on that check alone — because the PC was not quiet: the owner was playing a game
using 4.7 of its 32 processors. goal.md's criterion for a tolerance is "20 runs in a row on unchanged code
exit 0". Does the 25 % stand, or is the criterion read as covering a PC with other heavy work on it?
**Options:** (a) Keep 25 % and read the criterion as a quiet PC, which is how every baseline is recorded and
what the verb's own missing-baseline message asks for. Evidence: 0 of 21,170 judgements failed in T1's replay
over 150 quiet runs, 20 of 20 runs clean in T19, and 20 of 20 clean in T21 on exactly the code that ships.
The cost is that a run on a busy PC can report a regression that is the machine; the old M0 benchmark
program's own 99th percentile rose with it in the same ten pairs (152.2 to 174.9 µs against 140.7 to 151.5 µs
quiet), so the verb is reading the machine correctly and cannot say so. (b) Widen to about 40 %, the tightest
round value that would have passed all 35 of today's runs. By T1's replay arithmetic the slowdown a run is
sure to be caught at moves from 32.2 % to about 48 % on the one number that already catches the least.
(c) Report the machine's busy share and let a reader judge: that is A6, which this goal does not build.
**Chosen:** (a). `econ bench` is never part of the gate, so a false alarm on a busy PC costs a re-run on a
quiet one (A6's own rule) and never a blocked developer loop, while (b) would spend half the check's
remaining sensitivity to keep the tool quiet beside a game. The evidence is in progress.md (*T20, second
attempt*, section 6 and its decision record).
**To change it later:** One number in the regression check and its test; no stored baseline and no measured
number changes. Building A6's reading instead would add one per-OS read and one field in both reports.

## Q1 (adversary round 1, 2026-12-06): Should the engine's stored speed numbers be recorded again?
**Decision:** Should the engine's stored speed numbers be recorded again on your PC, now that they are out of date?
**Why it matters:** The false alarms came from your busy PC, not slower code. The stored numbers also describe an older engine setting, so the everyday speed check can't use them as they are.
**Choices:**
- **Record them again** (recommended): The everyday speed check gets numbers that match today's engine. It takes five recording runs, started the way agents run.
- **Leave them as they are**: Nothing to do now. Agents' everyday speed check keeps failing for missing numbers; side-by-side checks still work.
- **Loosen the limit**: Fewer warnings, but real slowdowns could hide; the measurements show it isn't needed.
**Recommendation:** The code did not get slower, so loosening would be a mistake. Recording again makes the numbers mean something; side-by-side checks already work without them.
**Question:** `econ bench engine`'s 99th-percentile check fires on your PC in the state it is normally in, and
the stored baseline may simply be stale. Which is it, and what do you want done?

The stored p99 baseline for your PC is **119,500 ns**. Two independent sets of twenty Release runs on unchanged
code, taken while you had a game running, read:

| set | p99 range | runs that exited 1 | on which check |
|-----|-----------|--------------------|----------------|
| T19, quiet PC, mid-goal | 108,200 – 127,700 ns | 0 of 20 | — |
| T20, 2026-12-06 | — | 11 of 35 | 99th percentile alone |
| adversary round 1, 20 runs on `67f13d6` | 135,600 – 157,200 ns | 3 of 20 | 99th percentile alone |
| adversary round 2, 12 runs on `d8ccf7d` | 143,100 – 182,800 ns | 6 of 12 | 99th percentile alone |
| adversary round 3, 60 runs on `e4e8d2a` | 105,200 – 157,600 ns | 3 of 60 | 2 on the 99th percentile, 1 on the maximum |

In the adversary's twenty, the **lowest** p99 was 13.5 % over the stored baseline, so no run came near it and
only 11.5 of the nominal 25 points of tolerance were left. The medians were within 1 % of baseline in all
twenty and every run read `bytes 0`: it is the tail alone that moved. T20's evidence that this is the machine
and not the code is that the old M0 benchmark program's own 99th percentile rose in the same ten back-to-back
pairs (152.2–174.9 µs against 140.7–151.5 µs quiet) — two separate processes measuring the same unchanged
scenario, both reading the tail higher.

**Why we cannot settle it.** Separating load from drift needs twenty runs on a quiet PC, and the PC has not
been quiet: sampled 2026-12-06 while writing this, `\Processor(_Total)\% Processor Time` read 20.2, 17.8 and
19.0 % with `eldenring` resident at 1.6 GB, two `steamwebhelper`, Docker Desktop and a second game. And the
remedy the evidence may point to — replacing the stored p99 — is yours alone (goal.md, *Owner decides*).

**Options:**
(a) **Leave both as they are** (what ships today, A15). 25 % stands and the stored baseline stands. A run on a
busy PC can report a regression that is the machine; `econ bench` is never part of the gate, so that costs a
re-run on a quiet PC and never a blocked developer loop. Keeps the check's full sensitivity: a slowdown is
certain to be caught from about 32 % on the p99.
(b) **Widen the p99 tolerance to 40 %** (the adversary's fix, A15 option (b)): the tightest round value that
would have passed all 35 of T20's runs and all 20 of the adversary's. It makes the *Done when* item literally
true on a busy PC, at the price of moving the sure-catch threshold from 32.2 % to about 48 % on the number that
already catches the least — and if the 15 % shift turns out to be drift, it hides that drift permanently.
(c) **Re-record `engine:diag-load`'s baseline on a quiet PC** (`econ bench engine --record` five times after
removing the entry), and keep 25 %. Right if the shift is drift; wrong, and a quiet 15 % slower than before, if
it is load and you record while anything heavy is resident.
(d) **Build A6's reading first** (the machine-wide busy share, one per-OS read and one field in both reports),
then decide with the share printed beside every run. It is the follow-up T1 named and round 1 named again; it
would turn "was this run trustworthy?" from a guess into a number.

**Recommendation at the time:** run step 2 of goal.md's *How the owner will check it* twenty times on a genuinely quiet PC
and look at the p99 range. In T19's 108–128 µs band it is load: take (a). Clustered near today's 136–157 µs it
is drift: take (c). Either way we would not take (b) first — widening before knowing which spends half the
check's remaining sensitivity on a question it does not answer.

**Note (adversary round 3, 2026-12-06): a quieter PC, and a second way a run fails.** Sixty Release runs on
`e4e8d2a` with the PC at 10.2–14.3 % processor time (RuneLite and Discord resident, lighter than rounds 1 and
2's 18–24 %): **57 of 60 exited 0**, with clean streaks of 21 and 24 in a row, so *Done when*'s "20 runs in a
row on unchanged code all exit 0" holds on this set. Medians 53,700–55,900 ns were all **below** the stored
56,400, and `bytes 0` in all sixty. The p99 failure rate fell to 2 of 60 (157,600 and 149,500 ns) as the
machine got quieter — 2/60 against round 2's 6/12 and round 1's 3/20, which is the clearest evidence yet for
option (a): the tail follows the load. That makes (c) (re-recording) look less likely to be right and (a)
look more likely, but it is still not twenty runs on a *genuinely* quiet PC, so the recommendation stands
unchanged.

The new fact for your answer is the third failure: run 8 read `median 54200, p99 140800, max 4195300,
hitches 1, bytes 0` and **exited 1 on the maximum**, against the 2 ms you approved. The other 59 maxima were
562,200–1,453,200 ns, so it is one ~3× outlier and not a shift, and the verb reported a tick that really took
4.2 ms. But every option above is about the 99th percentile: **option (b) would not cover this run.** If you
want `econ bench engine` to come up clean twenty times on a PC in its normal state, the maximum needs an
answer of its own — leave it (a re-run on a quiet PC, as (a) prescribes), widen it, or report the machine's
busy share so a reader can tell (d). Nothing else in this question changes.

**Note (adversary round 2, 2026-12-06):** a third set, twelve Release runs on `d8ccf7d`, is in the table
above: six exited 1, all on the 99th percentile, the *lowest* p99 19.8 % over the stored baseline, the
medians within 1 % and `bytes 0` in all twelve. The PC was again loaded (18.8–24.5 % processor time,
`eldenring` resident at 2.3 GB), so it agrees with the two sets above without separating load from drift.
Nothing in this question changes; the recommendation stands.

**Answer with the A/B method (`bench-ab` T12, 2026-12-07): the 15 % is load. The stored 99th percentile is
obsolete anyway, for a reason this question could not have seen.**

`bench-ab` built the method this question was waiting for: `econ bench engine --against <commit>` builds a
commit in a throwaway worktree and runs the two builds' scenarios alternately in one session, so load hits both
alike. Run against **`eba39b2`** - the commit that recorded `engine:diag-load`'s baseline, this file's subject -
from `bench-ab`'s head `1456dc0`, **10 times** on your PC inside the agent job while *GT: New Horizons* was
running (0.55 of a core continuously, machine-wide busy share median 6.3 %, max 24.7 %), plus one hand-driven
set of 12 interleaved pairs that keeps both builds' whole measurement, because the comparison report carries
medians and this question is about the tail. Every figure and the raw JSON:
`work/bench-ab/progress.md` (2026-12-07, T12) and `work/bench-ab/t12/`.

**1. Load, not drift.** `eba39b2`'s own code, rebuilt and measured today beside the head build, reads

| | `eba39b2` (the code that recorded the baseline) | the stored baseline |
|---|---|---|
| median | 48,100 - 51,400 ns | 56,400 ns |
| **99th percentile** | **98,400 - 125,400 ns** (median 102,700) | **119,500 ns** |
| maximum | 544,900 - 816,600 ns | 600,300 ns |

**below its own stored 99th percentile in 11 of 12 passes**, median 14.1 % below - the same code that read
135,600-157,200 ns in adversary round 1's twenty unconfined runs. The tail follows the machine, which is what
round 3 suspected when the failure rate fell from 6 of 12 to 2 of 60 as the PC quietened. **Option (a) is the
one the evidence supports, and option (c) is ruled out on its own terms: the code did not drift.**

**2. But the setting under the baseline changed.** The head build reads a 99th percentile of **54,000 to
76,700 ns - 0.48 to 0.63 of `eba39b2`'s, in every one of the 12 pairs** - and a maximum of 77,800 to
182,700 ns. The two builds' `runtimeconfig.json` differ in exactly one property: `eba39b2` carries
`System.Runtime.TieredCompilation.QuickJitForLoops: false`, the head carries
`System.Runtime.TieredCompilation: false`, which is `build-modes` T4's chosen JIT setting of 2026-12-06. Put
the old setting back into the head binary through the runtime's own knobs (`DOTNET_TieredCompilation=1`,
`DOTNET_TC_QuickJitForLoops=0`) and it lands inside `eba39b2`'s range on the median, the 99th percentile and
the maximum alike, five rounds out of five - so the whole difference is that setting and **no engine code
change since 2026-12-06 moved this scenario by anything this measurement can resolve** - the resolution being
the base build's own 48,100-51,400 ns spread at the median, so a code change worth a per-cent or two would
hide inside it and the 5.8 % reported below would not. The cost side of the same decision shows in the median:
the head build is **5.8 % slower** there (median ratio 1.0556-1.0617 over the ten runs, interval 1.0489 to
1.0702, judged by the median pair ratio with a distribution-free interval from order statistics at 961 per
mille; 9 of 10 runs exited 1 against the 5 % tolerance), which is the trade T4 measured and you approved.

**3. A third fact, from the same runs: the stored entry is already unreachable for an agent.** A baseline is
stored under four facts, one of them `Environment.ProcessorCount`. The committed entry says
`"logicalProcessors":32`; inside the agent job the runtime reports **16**, because the count follows the
process's affinity. So `econ bench engine` in an agent's worktree says *"the baseline for this machine is
missing"* and has done since `scripts/agent-job.ps1` landed - with or without `bench-ab`'s T8, which stops a
*difference* failing a run and leaves a *missing* baseline failing it.

**What follows for the stored baseline (a recommendation; re-recording is yours - `.claude/rules/performance.md`).**
- Nothing in this question needs the 25 % tolerance widened. **Option (b) would now be a mistake**: the tail it
  was meant to accommodate is gone, and 40 % of ~55,000 ns would hide the whole 2.2x the new JIT setting bought.
- The stored `engine:diag-load` entry now describes a JIT setting the engine no longer ships, under a processor
  count no agent run reports. If you want it to mean something again, re-record it after `bench-ab` merges;
  on this PC inside the agent job expect median ~51,500 ns, 99th percentile ~55,000 ns, maximum
  ~100,000-180,000 ns. If instead a confined run and an unconfined one should be different machines,
  `work/bench-ab/progress.md` (T9's decision record) says what moving the affinity mask into the identity costs.
- The unexplained **maximum** from round 3's run 8 (4.2 ms against the 2 ms budget) is not reproduced here and
  is much less likely on the shipped setting: the head build's 12 passes read 77,800 to 182,700 ns, where the
  old setting's 12 read 544,900 to 816,600 and T4's variant A read 5.5 ms.
- Judging a slowdown no longer needs this file: `--against` compares two builds in one session and reads no
  stored baseline at all.

**Answer:**
