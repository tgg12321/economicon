# Questions for the owner

## A1 (plan, 2026-12-09): Your questions are written up in the first step, before anything is built
**Question:** goal.md wants the day-one questions in this file "on the goal's first day, before any other task
is worked", each citing sources opened in this goal. Are they parked while planning, or by the first task? And
how do the tasks that wait on an answer get marked before the question exists?
**Options:** (a) Park them while planning: the research (every compiler SDL_shadercross needs with its licence
and source on each system, the drivers each CI runner needs, the package's contents) is a session of its own,
and goal.md's risk *Context size* asks for research to be its own task. (b) The first task, T1, researches and
parks them, every other task depends on it, and the plan fixes their numbers in the goal's order (Q1 the
project references, Q2 the shader compilers, Q3 the CI drivers, Q4 the package's contents only if needed), so
the two tasks that wait on an answer carry `blocked_by` from the start: T9 (shader and quad) on Q2, T8
(applying the CI driver answer) on Q3.
**Chosen:** (b). Nothing else can start before T1, so the questions still reach the first review, and a later
session cannot pick up the quad or the CI change by mistake before its question is answered.
**To change it later:** Nothing to redo; `blocked_by` is cleared by the session that finds the answer.

## A2 (plan, 2026-12-09): Proof that needs your PC or the build servers is recorded run output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the clear and the quad through
Vulkan with the driver forced by name, the native `win-x64` binary's pixels against the JIT build's, the frame
given heavy GPU work measuring longer than its submit time, `quad-spike`'s numbers, each CI system's result,
and `tradegame-game`'s gate. What counts as proof?
**Options:** (a) Run the commands and record their output, the reports and the CI run links in progress.md
(T3, T4, T5, T7, T8, T9, T10), as the M0 and M1 goals did. The suite's own GPU tests take whichever backend
SDL picks on the system they run on. (b) Tests that force D3D12 or Vulkan by name, or assert a real time: a
forced backend fails on the systems that lack it, making the test conditional on the system is a weakened
check (goal.md *Rejected*), and no test may judge a time on a shared machine.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A3 (plan, 2026-12-09): Throwaway experiments and downloads are not committed
**Question:** T1 downloads the package to read what is inside it, and T6 may run a small GPU-priority
experiment and a timing prototype. Do those files go into the repo?
**Options:** (a) Keep them under the git-ignored `tmp/t<n>/`, each download in a new empty folder of its own,
and commit only the record with the commands and numbers. (b) Commit them under `work/m4-gpu-spike/`: more to
review and to keep building, for files nobody runs again.
**Chosen:** (a), as `m1-measurement` did (its A3). The spike program itself is not a throwaway: it is a
project in the solution, and T4 decides whether it is kept after the goal.
**To change it later:** Re-run the recorded commands.
