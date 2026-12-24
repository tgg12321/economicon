# Progress: engine-audio

## Orchestrator note (2026-12-23): how to work here
- Nothing here waits on another goal. Other goals are changing `src/Economicon.Host` and `src/Economicon.UI` right now, so
  keep the change to the host small and in files of its own.
- **Never open the real sound device in a test or a check:** the owner uses this PC. Use SDL's dummy driver or render to
  memory. The sample makes sound only when its own switch asks for it, and only the owner runs that.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- A new package (a decoder) needs an AGPL-compatible licence and an "Owner review:" entry with the evidence.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges".
- Deleting files: only what you made, by absolute path, after listing it.
