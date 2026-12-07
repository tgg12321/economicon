# T12's raw data

Measured 2026-12-07 by `tmp/t12/run.ps1` (git-ignored) on the owner's PC inside the agent job, answering
`work/m1-measurement/questions.md` Q1. Every figure in `work/bench-ab/progress.md`'s T12 entry and in Q1's
answer section is computed from these files.

| file | what it holds |
|---|---|
| `run-01.json` .. `run-10.json` | each `econ bench engine --against eba39b2 --json` run's whole report |
| `runs.csv` | each verb run's exit code, wall clock and the moment it **finished** |
| `verb-runs-summary.csv` | the ten runs' seeds, medians, ratios, intervals and verdicts in one table |
| `pairs.csv` | the 12 hand-driven pairs: both builds' median, 99th percentile, maximum, hitches, bytes |
| `pairs-seed.txt` | the seed the pairs' order was drawn from |
| `jit-setting-experiment.csv` | the head build as shipped against the head build with `eba39b2`'s JIT setting put back (`DOTNET_TieredCompilation=1`, `DOTNET_TC_QuickJitForLoops=0`), five interleaved rounds |
| `jit-setting-experiment-wrong-knob.csv` | the discarded first attempt at that experiment, which used `DOTNET_TieredCompilationQuickJitForLoops=0` - a name the runtime ignores, so its `envOverride` columns are tiering with quick JIT for loops **on** (build-modes T4's variant A) and not `eba39b2`'s setting |
| `base-econ.runtimeconfig.json`, `head-econ.runtimeconfig.json` | the two builds' runtime settings, which is where the whole difference lives |
| `plain-bench.json` | `econ bench engine --json` with no `--against`, on this machine today |
| `text-report.txt` | one `--against` run in text mode, verbatim, with its exit code |
| `busy-samples.csv` | the machine-wide busy share every ~2 s through the whole window |
| `cpu-before.csv`, `cpu-after.csv` | every process over 5 CPU seconds at the two ends of the window |
| `processes-after.csv` | the same processes with priority, affinity mask and window title |

Medians quoted of these columns are by nearest rank, the rule every percentile in a report is taken by
(`src/Economicon.Cli/ScenarioMeasurement.cs`, `AtPercent`).
