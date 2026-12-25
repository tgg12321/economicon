# Crash reports

## For the owner
**What changed for you:**
- A crash leaves a folder with what went wrong, the recent log and versions
- Starting again offers the report and the save from before the crash
- Reports stay on your PC, with no name, folder path or machine in them

**Before you merge:**
- Crash the sample on purpose with its new switch, open the folder, then start it again

## Details

**T10 is done (2026-12-25): measured on the quiet PC, inside every budget; the numbers are the last entry of progress.md. What this
summary says below about T10 being open is from before that.**

### What was built

A new `src/Economicon.Reports` project (outside the simulation assemblies, and readable without graphics)
holds the crash guard, the report writer, the unclean-exit marker, the privacy filter and the clean-up.
`CrashGuard.Install` takes everything a report needs while the process is healthy - paths, buffers, version and
pack text, a preallocated manifest buffer and a bounded recent-log ring - so a dying process allocates nothing
to report. An unhandled error on the frame thread, the simulation thread, a job worker or a background task
ends the process with a non-zero exit code and one self-contained report folder (`crash.json`, `log.jsonl`, the
command log where the run was recording). A run writes a marker when it starts and removes it on a normal exit,
so a kill, a native crash or a power cut is reported by the next start from what is on disk. The host tells a
game on start that the last run ended badly, with the report folder and the last good save; a faulted world is
never saved as a good one. `econ report list|read --json` reads reports without graphics, a damaged one
included. Mods are named from the assemblies in the error's stack, and a mod can add its own bounded lines
through `IModule.WriteCrashReportLines`. `econ run` and `econ serve` install the same guard.

### How to see it working

- The sample, crashed on purpose and started again:
  `dotnet run --project samples/SampleScene.Run -- --window --reports <folder> --crash simulation`
  (kinds: `frame`, `simulation`, `job-worker`), then the same command without `--crash`: it prints that
  the last run crashed, the report's folder and the last good save.
- The report, read as JSON: `dotnet run --project src/Economicon.Cli -- report list --reports <folder> --json`
  and `... report read <id> --reports <folder> --json`.
- `econ`'s own guard: `dotnet run --project src/Economicon.Cli -- run scenarios/diag-load.json --reports <folder> --crash`,
  then `report list` on the same folder.
- The crash tests end to end:
  `dotnet test tests/Economicon.Quality.Tests -c Release --filter "EconCrashProcessTests|SampleSceneCrashTests|CrashSmokeTests"`.
- The format: `docs/formats/crash-report-file.md`.

### The final review

**Adversary round 2 (2026-12-25): SHIP, no findings.** Round 1 (2026-12-24, at `bd18c855`) said FIX FIRST with
five findings and a surviving mutation; they became tasks T11-T15 and all are fixed. Round 2 probed each
defect again and, for each fix, reverted it and showed one of this goal's own tests going red: the privacy
case fold (6 cases red), the refused marker write (both share modes plus the killed-run test), the sample's
log in its report, `econ`'s guard, and the thread a report names. The flaky marker test ran 20 of 20 green.
No disagreements with either round.

**Still open: T10, the timings on this PC**, deliberately not run (goal.md, *Performance*: the goal merges
without them). What is left to measure, with its budget:
- a report is complete or given up within 5 seconds for each kind of thread, measured on this PC - the crash
  test command above reports each run's time;
- the marker and the installed guard cost nothing measurable per frame: `econ bench presentation` on an idle
  PC before and after the guard, both numbers recorded. The allocation tests already prove 0 bytes per warmed
  frame and per tick, including the sample's frame path with the guard and the ring installed.

### Assumptions (reversible; A entries in questions.md)

- A1 (T1): a failure in work nobody is waiting on is reported by the work itself.
- A2 (T2): the manifest is written by hand, not by a generated serializer.
- A3 (T5): a killed run is noticed by a small file it leaves, not by a lock it holds.
- A4 (T5): the report of a killed run holds the last 256 KiB of that run's log.
- A5 (T6): a report names folders by a name of their own, so it can be moved and still read.
- A6 (T6): a name of fewer than three characters is left in a report.
- A7 (T6): a folder keeps twenty reports and removes the oldest on the next start.
- A8 (T6, **Owner review**): the runtime's own crash dumps stay off, and are documented.
- A9 (T7): the mod an error came from is found by the assembly each frame was built from.
- A10 (T7): a mod gets 4,096 characters and one second of a report between them.
- A11 (T9): a run that crashed leaves a note naming its report, which the next start reads.
- A12 (T9): the sample saves a real game before it fails, so a crash has a way back to offer.
- A13 (T9): a failure the sample answers itself is told from a crash by the thread it came from.
- A14 (T11): private text is matched whatever case it was written in, a secret exactly.
- A15 (T11): the copied log matches a letter of the alphabet in either case, nothing beyond it.
- A16 (T14, **Owner review**): `econ` keeps a crash guard only when it is told where reports go.
- A17 (T14, **Owner review**): `econ` can be asked on its command line to fail on purpose.

Nothing is parked: questions.md holds no unanswered `Q`.

### Decision records (progress.md)

- T1: where the crash code lives and how an error on each kind of thread is caught - a new non-simulation
  project, plus the process-wide handler, a wrapper on each engine-started thread, the unobserved-task handler
  and the scheduler's rethrow.
- T3: how the report gets the run's recent log - a bounded in-memory ring beside the existing writer, over
  re-reading the written file.
- T4: how a report is kept inside its time limit - the whole limit on the reporting thread, with a share per
  step, so one stuck step cannot hold the process.
- T5: how a start tells whether a marker's run is still alive - the id with the start time and a fingerprint of
  the machine beside it, over a second file.
- T5: how the marker is kept up to date without the frame thread ever waiting - a thread of its own.
- T6: how a report is kept free of private text - replace the known private text everywhere, with folders named
  rather than cut.
- T7: how a mod is found from an error - the assembly behind each frame, innermost first and through inner
  errors, over a registry of module types.
- T8: how much of a manifest `econ report read` takes apart - pass it on, since the engine writes and documents
  that file.
- T9: how a start learns that the run before it crashed - the marker, which already answers that question.
- T12: the delete-pending window is what both the dropped marker write and the flaky test came from; the write
  is now kept and retried, and the test's helper answers none for the refusal Windows gives.
- T13: the sample logs a handful of lines at its own milestones, not one per tick, so its frame path keeps its
  budget.

### Notes for review from check.ps1, with their reasons

- `src/Economicon.Reports/ModsInTheStack.cs:70`, IL2026 suppressed on `StackFrame.GetMethod()`: the method
  behind a frame is the only way to the assembly it was built from, and a trimmed build loads no pack code, so
  it has no mods to name.
- `tests/Economicon.Reports.Tests/Economicon.Reports.Tests.csproj:11`, `IsAotCompatible` cleared: the mod tests
  load a mod's assembly from a file and reach a type by name, which the trim and AOT analysers refuse. The
  loader the engine ships stays under the analysis.
- The four `.github/*.slnf` files: the new project added so CI builds and tests it.
- Six `PublicAPI.*.txt` files: the declared surfaces this goal adds - `IModule.WriteCrashReportLines`,
  `ModInTheRun` and `CrashGuard.ModsInTheRun`, the host's start-up answer, the reports API, and
  `ControlServer.Token` (T14, so `econ serve` can keep its token out of a report).
- Not printed by the guard scan, raised by round 1 so the owner sees it:
  `tests/Economicon.Quality.Tests/AssemblyLoadingStaysInTheLoaderTests.cs:24` narrowed the ban on
  `AppDomain.CurrentDomain` to `.Load` and `.ExecuteAssembly`, so the guard can subscribe to the
  unhandled-error event. Nothing in `src` used the rest of the token.

### Follow-ups (not tasks: the goal's own use does not reach them)

- The manifest's preallocated 64 KiB buffer is outgrown at roughly 250 mods (measured: 54,063 bytes for 200
  mods with a 20,000-line ring and an 8-deep error chain), which would allocate in a dying process.
- A command-log copy abandoned for taking too long goes on writing `commands.ecmd` into the report folder, so a
  reader can find a file the manifest does not name.
- `econ report read` passes a manifest through with no size bound (the listing is bounded at 160 characters).
- `CrashGuard.ModsInTheRun`, `CommandLog`, `LogFile` and `KeepOutOfReports` have no caller in the engine or the
  sample beyond `econ serve`'s token, so in this repo no real report names a mod or carries a command log; they
  wait for a game.
- `src/DrivenHost/HostControl.cs:46` starts a control listener for the sample and the smoke program and hands
  its token to no guard.
- `ReportTimeLimit` is internal and the report's other numbers are consts: a game or mod can tune none of them.
- A hold that also refuses deletion keeps the marker from being removed, so a run that ended properly could be
  reported as a crash by a later start (pre-existing; round 2 verified it behaves the same before T12).
- While a hold lasts, the marker thread retries about ten times a second, rewriting its `.writing` file each
  time - bounded, but noisier than its entry reads.
- `econ`'s own reports carry `"recentLog": null`: `econ` gives its guard no ring, as the sample now does.
- The stack trace in a report still holds the path the build came from.
- `ReportPrivacyTests`'s case-differing cases are gated on the same flag the production path reads, so a wrong
  value for that flag would neutralise them rather than fail them.
- The fast tier carries several timing tests from `main` whose waits are too tight for a PC the owner is gaming
  on; three were seen red under load during this goal and each passed on its own. Worth a goal of its own.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `e2deb64b`: **GREEN in 1,035.1s** (build 82.2s, all tests
941.6s, guard scan 11.3s), first run, no flakes. The full check ran locally because this goal changed what the
graphics card draws (the host and the sample).
