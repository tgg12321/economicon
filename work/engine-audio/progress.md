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

## 2026-12-23: Planned 10 tasks

Read goal.md, CLAUDE.md, `docs/agents/workflow.md`, design sections 3, 10 and 11, and the code the goal touches:
`src/Economicon.Render/PackArt.cs` and `ArtFile.cs` (how a pack's binary content is found over the load order),
`src/Economicon.Platform/Economicon.Platform.csproj` (SDL3 lives here; `Economicon.Render` reaches its device
through `InternalsVisibleTo`), `src/Economicon.Host/GameHost.cs` and `GameHost.Events.cs` (the frame, and
`OutboundEvents` as presentation's only path to published sim events), `src/Economicon.Cli/ContentCommand.cs`
(`econ content validate` and its fault reporting), `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`
and `PresentationAssembly.cs` (the presentation project list a new project must join), and
`tests/Economicon.Cli.WithoutSdl.Tests/WithoutSdlTests.cs` (the pattern for proving an assembly is not loaded).

**Ten tasks, not eight.** goal.md has ten *Done when* items, and three of them are each a slice of their own that
no other task can carry: streaming a compressed track (T5, T6), the device and its absence (T7), and the mod and
sample proofs (T9). goal.md also requires the owner's-PC timings as a held last task (T10), which is small but
cannot be folded into T8. The remaining items pair up: the JSON view and `econ content validate` share the
visibility task (T4), and the state hash, the headless proof and the allocation budget share T8.

**Risks planned early.** The decoder is the goal's named risk (ARM64, NativeAOT): T5 is its own task, with the
decision record as its first criterion and the publish and ARM64 proofs as its last, so a decoder that cannot
ship is found before T6 builds streaming on it. ARM64 needs no new machine: CI already runs `ubuntu-24.04-arm`
and `macos-latest`, both ARM64 (`.github/ci-machines.ps1`). The "never open the owner's device" risk is T7's
first criterion, with a test that fails if the hold on the dummy driver is removed; every task before T7 renders
the mix to memory and opens nothing.

**Files outside `src/` and `tests/` the plan expects an agent to change, each with a one-line reason when it
happens:** `Economicon.slnx` and `.github/*.slnf` plus the presentation list in `PresentationArchitectureTests`
(T1), `quality/Packages.props` and the shipped-package tests if a decoder package is adopted (T5), the CI or gate
files that set the audio driver for the device tests (T7), and `PublicAPI.Unshipped.txt` wherever public API is
declared. No process file is needed by any task.

**Routine choices taken while planning** (one line each, per *Decide with evidence*): a pack's sound files are
found through the layered lookup under a path carrying the ID's own pack, because that is exactly what `PackArt`
already does for textures and it gives mods the same override rule for free; the host's part of playing sounds
goes in files of its own in `Economicon.Host`, because other goals are changing that project right now
(orchestrator note above).
