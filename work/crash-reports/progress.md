# Progress: crash-reports

## Orchestrator note (2026-12-24): how to work here
- `m4-control-screenshots` changes `src/Economicon.Host` (the run-control session port and the frame loop) and reaches
  `main` soon. Plan and build the parts outside the host first (child processes that crash on purpose, the report
  writer, privacy, the `econ` commands); merge `origin/main` before the first task that changes the host, and keep that
  change small and in files of its own.
- Tests that crash on purpose must raise no Windows error window, make no sound and leave no process behind: the
  owner uses this PC. Stop only processes the test itself started, by their process id.
- A test for a full disk or for running out of memory must fake the failure (a stream or allocator that throws, a job
  limit on the child). Never fill the owner's disk or the PC's memory.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges".
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.
