# Questions for the owner

Nothing is parked. The assumption below can be reversed.

## A1 (T1, 2026-12-26): The replay player sits with the save and replay code, not with the tools
**Question:** Which assembly holds the mechanism that plays a recording back and jumps it to a tick, given
that it needs the recording reader (`src/Economicon.Persistence/ReplayedRun.cs:29`, the same runner
`econ replay` uses) and is driven, later in this goal, from a game host?
**Options:**
- `Economicon.Persistence`, beside `ReplayedRun` and `RunDivergence`, which is where re-simulating a recording
  already lives. The tools reach it through a seam the game's own program wires, which is how presentation
  reaches the simulation everywhere else in this engine (`CommandSubmission`, for commands).
- `Economicon.DevTools`, where the other tools live. This was the planning assumption, on the epic's proposal
  that the tools may reference the headless stack
  (`work/m5-game-ui-tools/goal.md`, *Owner decides*). It turns out not to be buildable without the owner:
  `PresentationArchitectureTests.PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState`
  (`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:264-271`, list at `:90-91`, with
  `src/Economicon.DevTools` named at `:42`) holds every engine presentation project to reaching none of
  `Economicon.Sim`, `Economicon.Session`, `Economicon.Net` or `Economicon.Persistence`. Taking this option
  means loosening that test, which goal.md reserves for the owner.
- A new `Economicon.Replay` project of its own. Rejected as cost without benefit: its own declared public API,
  CI solution-filter entries and architecture-test list entries, for one type that belongs beside the two that
  already re-simulate recordings.
**Chosen:** `Economicon.Persistence`. It needs no part of presentation, it crosses no rule, and it leaves the
architecture test the owner already has standing exactly as it is. This replaces the planning assumption, which
said `Economicon.DevTools`; that entry's own note said this research might overturn it, and it did.
**To change it later:** the scrub and its tests move to another assembly and the declared public API files of
both change. Nothing of the recording reader, the host's session port or the tools' screens changes, so it is
a day's work, not a redesign.

## A2 (T1, 2026-12-26): A playback gets fresh host services every time its world is rebuilt
**Question:** A jump backward rebuilds the world from the recording. Can the rebuilt playback be given the same
host services the one before it had?
**Options:** Reuse one `ReplayWorldHost`, which is what the scrub did first and what fails: a world registers
its metric series into the sampler it is given, and a sampler refuses a second world's
(`src/Economicon.Core/MetricSampler.cs:296`). Or give each playback its own, which is already what a bisect of
two runs does (`RunDivergence`, and `BisectCountTests` builds a host for each).
**Chosen:** each playback gets its own. The scrub therefore takes a `Func<Replay, ReplayedRun>` rather than the
modules and the host themselves, so the caller composes a playback however it wants and owns the services'
lifetime, as every other caller of a playback already does.
**To change it later:** it would take a way to tell a metric sampler to forget one world's series, which
nothing in the engine has today. Until then the consequence to watch is that the plots panel re-binds after a
backward jump, which T5 will meet.
