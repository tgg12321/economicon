# Questions for the owner

## A1 (plan, 2026-12-06): The build server runs the older speed test program, not the newer command
**Question:** Outcomes 4 and 5 say "the `diag-load` benchmark". Two programs now run that scenario: the
benchmark program (`benchmarks/Economicon.Benchmarks`, one pass of 10,000 ticks after 100 warm-up ticks,
printing median, 99th percentile, maximum and bytes) and the verb `econ bench engine` added in
`m1-measurement`. Which one is published with NativeAOT and run in CI?
**Options:** (a) The benchmark program. It prints exactly the four numbers outcome 4 asks for, needs nothing
stored about the machine it runs on, and already fails on an allocated byte. (b) `econ bench engine`. It
looks up a baseline per machine, so on a CI runner it would exit 1 for a missing baseline before measuring
anything, and `benchmarks/baselines.jsonl` would have to gain a runner's entry; it also judges the time, which
outcome 5 says CI must not.
**Chosen:** (a), in T1, T6 and T7. T1 confirms it with the publish and one run before T6 writes the CI step.
**To change it later:** The CI step and T7's recorded runs; no engine code depends on the choice.

## A2 (plan, 2026-12-06): On the build server the speed test fails on crashes or memory use, not time
**Question:** Outcome 5 wants the CI step to fail on the binary's exit code, where the exit code covers a
crash and zero allocation but no time. The benchmark program's `Main` today returns 1 unless
`DiagLoadCost.IsWithinBudget`, which is the three time budgets and the zero-byte rule together, so running it
unchanged on a shared runner would fail the job on a noisy tick. How is that resolved?
**Options:** (a) The program gains an explicit way to be run where only a crash and an allocated byte decide
the exit code; the default run is untouched and still judges the time, and the new way is used by the CI step
alone (T6). Nothing existing is loosened: the owner's PC keeps the full budget check. (b) Loosen
`IsWithinBudget` or the budget for everyone: that weakens a check and is the owner's decision, not an agent's.
(c) Let the CI step ignore the exit code and grep the output: then a crash passes the job, which is the
opposite of what outcome 5 asks for.
**Chosen:** (a), in T6, with fast-tier tests for both ways of running it.
**To change it later:** One flag and its tests, plus the CI step's command.

## A3 (plan, 2026-12-06): The test game always builds against the engine version being tested
**Question:** Outcome 1 asks the fixture game to reference `Economicon.Core` by path "the way
`tradegame-game` does", and that the test also pass the engine location in from outside. `tradegame-game`'s
default walks up for a folder holding `economicon/Economicon.slnx`, which from anywhere under this worktree
finds the sibling `economicon` main checkout and not this worktree (the same trap `m0-build-guarantees` hit
with package versions). What does the fixture do?
**Options:** (a) The fixture's own `Directory.Build.props` defaults the engine root to this worktree's path,
written in when the fixture is created, and the test's second case overrides it with a command-line property,
the way engine goals build `tradegame-game`. Both cases then build the engine under test, and the difference
the test covers is the one that matters for the configuration: a reference from a project in a solution that
does not hold it, with the root set in the file or given as a global property. (b) Keep the literal walk-up:
the test would measure the sibling checkout's props, so it would stay red after the fix and prove nothing
about this branch.
**Chosen:** (a), in T2 and T3; the reason is recorded in progress.md as the acceptance asks.
**To change it later:** One line of the fixture's props and one test case.

## Q1 (T1, 2026-12-06): Install Windows build tools to measure the shipping engine natively?
**Decision:** Should we install Microsoft's C++ tools so the shipping version of the engine can be measured on Windows?
**Why it matters:** The version games will ship as cannot be built on this PC without those tools. Without them it can only be measured in a Linux container, so its Windows behaviour stays unmeasured.
**Choices:**
- **Measure in a Linux container on your PC** (recommended): Nothing to install and your own processor, but Windows behaviour stays unmeasured until a game ships.
- **Install the C++ tools**: Several GB and an installer run; numbers closest to how games ship, and shipping builds work on Windows from then on.
- **Use GitHub's shared machines**: Noisy machines that are not yours; only worth it if both other choices are rejected.
**Recommendation:** No install, the same processor as your games use, and far steadier numbers than GitHub's shared machines.
**Question:** The Windows NativeAOT toolchain is not on this PC, so no AOT binary can be built for Windows
here. T7's three AOT runs will be measured in the official `mcr.microsoft.com/dotnet/sdk:10.0-noble-aot`
container on this PC (Linux, your own CPU), with the three JIT runs taken the same way so the comparison is
fair. Is that the evidence you want for outcome 4, or do you want Windows-native numbers as well - which means
installing Visual Studio's "Desktop development with C++" workload on this machine?
**Context:** `dotnet publish benchmarks/Economicon.Benchmarks -c Release -r win-x64 -p:PublishAot=true` fails
with "Platform linker not found" from `Microsoft.NETCore.Native.Windows.targets(142,5)`. VS 2022 Community is
installed without the C++ tools: `vswhere -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64` prints
nothing and there is no `VC/Tools/MSVC` folder. Not even the managed ILC compile runs without it (`IlcCompile`
depends on the target that checks for the linker), and the docs do not support publishing a `linux-x64` AOT
binary from Windows. The container route is proven: published in 16.3 s, and one run of the native binary gave
median 50.4 us, 99th percentile 78.9 us, maximum 791.4 us, 0 B allocated, exit 0 - inside the 2 ms budget. All
of it is in progress.md under T1.
**Options:**
- **(a) The container numbers, as T7 will take them (recommended).** Your own CPU, both sides on one OS and
  one SDK, `diag-load` is pure CPU with its log going to `Stream.Null`, and it costs nothing to install. It is
  strictly better than goal.md's fallback of a shared CI runner. The gap it leaves: the shipping path for a PC
  game is Windows, and this measures the Linux AOT binary, so Windows-specific AOT behaviour stays unmeasured
  until a game is actually published.
- **(b) Also install the "Desktop development with C++" workload** (several GB, a VS installer run) and
  measure Windows-native AOT against Windows-native JIT. Closest to the shipping path, but it is your machine
  and your decision; it would also make the AOT publish runnable from the gate on Windows later.
- **(c) goal.md's written fallback: measure in a CI job's output,** labelled as a shared runner. Worse than
  (a) on every count - noisy hardware, not your PC - and it is only needed if you reject the container.
**Answer:** (b), by the owner on 2026-12-06: "I dont want to deal with containers, WSL or anything else, lets just do it all native windows for now." Visual Studio's "Desktop development with C++" workload is being installed on this PC (started 2026-12-06 by the orchestrating session). Every measurement in this goal is native Windows: the NativeAOT `win-x64` binary against the JIT build, both run inside the agent job (`scripts/agent-job.ps1`). Do not use a container, Docker or WSL for any step; the container numbers already in progress.md stay as history only. If the toolchain is still missing when T7 starts, keep T7 blocked on this question and work on other tasks. Update the same day: the workload is installed (MSVC 14.44). A `win-x64` NativeAOT publish also needs the Visual Studio installer folder on PATH, because vcvarsall.bat calls `vswhere.exe` by name: prepend `${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer` to `$env:Path` in the command that publishes (`scripts/agent-job.ps1` on `main` now does this for new runs). The orchestrating session confirmed the publish works that way inside the agent job: `Economicon.Benchmarks.exe` 3.1 MB.

## A4 (T4, 2026-12-06): A now-unused speed setting was left in place and noted for later removal
**Question:** T4 chose `TieredCompilation=false` as the development JIT setting. Dynamic profile-guided
optimisation instruments tier-0 code, so with no tiering `TieredPGO=true` has nothing to instrument and does
nothing. `TieredPGO=true` is set today in `src/Economicon.Cli/Economicon.Cli.csproj:8` and
`benchmarks/Economicon.Benchmarks/Economicon.Benchmarks.csproj:9`. Is it removed?
**Options:** (a) Leave it where it is. T5's notes put `TieredPGO` and the collector settings out of this
goal's scope, and the property is not wrong - only without effect in a program that also disables tiering. It
keeps its effect in any program built with the engine's settings that sets `TieredCompilation` back to true,
and leaving it costs nothing at run time. (b) Remove both lines now. Tidier, but it is a change to two
projects that no *Done when* item needs, and it would make the two settings' interaction harder to see later
than one line in progress.md does. (c) Keep it and set it false. Worse than both: it says something untrue
about intent.
**Chosen:** (a). The interaction is written down instead (progress.md, T4, variant D: with PGO off and
tiering on, the median is 58.8 to 59.6 µs, matching the no-tiering median, so the 3 µs T4 paid is *consistent
with* the PGO loss - that 3 µs is itself a 4.9 % gap, inside this PC's 6.2 % median noise, so it is a reading
and not a measured effect). Removing the two lines is listed as a follow-up.
**To change it later:** Two deleted lines and a check that `tests/Economicon.Cli.Tests/RuntimeSettingsTests.cs`
does not assert `System.Runtime.TieredPGO`.
