# Progress

## 2026-12-07 - Planned 14 tasks

`work/bench-ab/plan.json` holds the seven *Done when* items of `goal.md` as outcomes and fourteen tasks.

Order and why:

- **T1** first, as goal.md's *Approach* asks: the spread of the paired ratio under game load is unmeasured
  (goal.md, *Risks and unknowns*), and the statistic, the pair count and the tolerance all follow from it. It
  measures unchanged code and a deliberately slowed build side by side, so T2 chooses against two
  distributions and not one.
- **T2**, **T3**, **T4** and **T5** are the four pieces of outcome 1, each small enough to be built and tested
  alone and each useless to break further: the statistic (no processes, no git, fast tier), the pairing and the
  randomized order from a seed (fake seams, fast tier), one pass as a child process with its parsing boundary
  (a fixture `econ` the test builds), and the base commit's build in a throwaway worktree cached per commit.
  T4 and T5 depend on nothing, so they can be worked in any order among themselves.
- **T6** joins the four into the verb and its exit codes, driven end to end by two fixture builds as outcome 1
  requires. **T7** then adds outcome 3: the head build's own budget and the exact zero-byte rule, which are a
  second judgement beside the ratio and must be told apart in the report.
- **T8** is outcome 4 on its own, after the report has settled, so the one task that is allowed to stop a
  check from failing a run touches `ScenarioJudgement` once and says so in its commit message.
- **T9** is outcome 6: the decision between widening the machine identity and printing the processors the run
  was allowed, with the run inside the agent job as evidence.
- **T10**, **T11** and **T12** are the measurements on the owner's PC (outcomes 2 and 5). They come after the
  verb works and are proven by recorded runs, not by tests (questions.md, A1).
- **T13** is goal.md's *Moddability* clause, and **T14** closes the gates (outcome 7).

Two numbers that shape the plan: one `econ bench engine` process measures 10,100 ticks of `diag-load`, about
two seconds on the numbers in `work/m1-measurement/questions.md`, so ten pairs are about forty seconds of
measurement and the 5-minute budget is mostly the base build (T5 measures it, T10 records it). And the stored
99th-percentile baseline reads about 15 % high on this PC today (that goal's Q1), which is the misfire this
goal replaces with the A/B comparison and answers in T12.

Follow-ups noticed while planning, for the summary and not for this goal:

- A6 in `work/m1-measurement/questions.md` (the machine-wide busy share printed beside every run) is still the
  follow-up that would turn "was this run trustworthy?" into a number. The A/B comparison makes it less
  urgent, not wrong.
- `EconJsonContext` only serializes today. T4 adds reading for `BenchReport`; the other shapes `econ` prints
  are still write-only, so a future verb that reads one will want the same treatment.
