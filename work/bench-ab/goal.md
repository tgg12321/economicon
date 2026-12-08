# `econ bench` judges a slowdown on a busy PC: old and new code measured side by side

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-06 by Claude under the owner's direction that day ("My computer will be running games for
  the forseeable future, but i actually want agents to be able to do their tests with limited resources so i
  can be sure agents dont slow down my games while they work"), with the research summarised below
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Speed checks that work while you play
**Summary:** Your PC usually has games running, which made the speed check report slowdowns that were not real. Now it runs the old and new code side by side, taking turns, so background load hits both alike and only a real slowdown fails. Agents can check speed without your PC sitting idle.
**You'll get:**
- Speed checks that stay reliable while you game
- Real slowdowns still caught every time
- Older stored speed numbers shown for reference, no longer failing a run

## Why
`econ bench` (built in `m1-measurement`) judges a slowdown by comparing a run's median and 99th percentile with
a baseline stored from an earlier run on the same PC. On the owner's PC games are running most of the time, so
the 99th percentile reads about 15 % high and the check misfires (`work/m1-measurement/questions.md`, Q1). The
owner will not keep the PC idle, and agents now run confined to half the processors
(`scripts/agent-job.ps1`), which also changes what a stored baseline would mean.

Established practice for noisy machines is to measure the old and the new code in the same session, alternating,
so background load hits both alike, and to judge the difference statistically. Sources opened on 2026-12-06:
- dotnet/performance compares a base build with a diff build (ResultsComparer, threshold and noise filter).
- BenchmarkDotNet offers Welch and Mann-Whitney equivalence tests for two result sets.
- Laaber et al. measured that test and control on the same machine, in randomized order, detect slowdowns of
  10 % or less on noisy cloud machines.
Mozilla alerts at about 2 % per framework and confirms with re-runs. Instruction counting was rejected:
on Windows it needs admin rights, and it cannot see the cache contention that is the noise here.

## Done when
- [ ] **A/B by default.** `econ bench <suite> --against <git commit>` builds the given commit in a throwaway
      worktree (Release), then runs the two builds' scenarios alternately in separate processes, at least ten
      pairs, in an order that is not fixed (randomized per pair from a printed seed). For each scenario it
      reports the median ratio new/old with a confidence interval and the test used, and exits 1 when the
      interval shows the new code slower than the tolerance. A test drives this with two fixture builds.
- [ ] **It holds on a busy PC.** On the owner's PC, with whatever is running (recorded), `--against` the same
      commit as the head passes 20 of 20 times; a build with a deliberate slowdown in `diag-load` (for example
      a spin of 20 % of its median, on a throwaway branch) fails 20 of 20 times. Numbers in progress.md.
- [ ] **Absolute budgets stay.** Each scenario's own budget (median, 99th percentile, maximum) and the exact
      zero-allocation check are still applied to the new build's runs, as today.
- [ ] **The stored baseline becomes information.** Without `--against`, the report still shows the stored
      baseline and the difference, but a difference beyond the tolerance no longer fails the run by itself;
      the help text and the report say so. With `--record`, baselines are still recorded as today.
- [ ] **Q1 answered with the new method.** `--against` the commit that recorded `engine:diag-load`'s baseline,
      against this goal's head, on the owner's PC as it is: the ratio, the interval and what it says about the
      15 % (load or drift) recorded in progress.md and in Q1's answer in `work/m1-measurement/questions.md`.
- [ ] **Confined runs.** The bench runs inside the agent job (`scripts/agent-job.ps1`) like every agent command.
      The machine identity stored with a baseline (A12 in `work/m1-measurement/questions.md`) either includes the
      processors the run was allowed to use or the report says which processors it ran on; the decision record
      says which and why.
- [ ] `pwsh scripts/check.ps1 -Full` is green; `tradegame-game`'s full gate is green against this worktree with
      no file in that repo changed; CI on the goal branch is green.

## Scope
**In:** the `--against` mode, its statistics, the report and exit codes, the change to how the stored baseline
is used, the tests, the measurements above, the decision records.
**Out:** a dedicated benchmark machine; instruction counting; the nightly benchmark job (`m1-acceptance`);
running `econ bench` in CI for timing (shared runners stay excluded from timing).

## Decisions already made
- **A/B against a base commit is how a slowdown is judged; absolute budgets and exact zero allocation stay**
  (from the research above, under the owner's direction of 2026-12-06).
- Design §9's exit codes stand: 0 pass, 1 a scenario fails, 2 usage error, 3 engine error.
- Implementation choices are researched (workflow doc, *Decide with evidence*): the statistical test, the pair
  count, how the base commit is built and cached.

## Approach
Start with a spike: build the base and head `econ` by hand, run interleaved pairs of `diag-load` on the owner's
PC as it is, and look at the spread of the ratio before choosing the test and the default pair count.

## Performance
- The tolerance for `--against` is chosen from the spike so that the same-commit check passes 20 of 20 on a
  busy PC; it must still catch the deliberate 20 % slowdown 20 of 20. If no tolerance does both, park it as a
  question with the numbers.
- A default `--against` run of the `engine` suite finishes in at most 5 minutes on the owner's PC, base build
  included.

## Moddability
A mod's scenario (`testmod:workshop`) is compared the same way as the engine's; a test shows it.

## Agents decide / owner decides
**Agents decide:** the statistic and its parameters, the pair count, the report's shape beyond the listed
fields, where the base build is cached, the machine-identity choice.
**Owner decides (park in questions.md):** any budget; any package (a statistics package is a package);
anything that weakens a check.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare new public API, if any

## Risks and unknowns
- The spread of a ratio under game load is unmeasured; the spike comes first.
- Building the base commit takes time; cache it per commit so repeated runs reuse it.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench engine --against main~1` while a game runs:
   a ratio near 1.0 and exit 0.
3. progress.md: the 20-of-20 numbers and Q1's answer.
