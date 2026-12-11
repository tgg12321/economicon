# Progress

## 2026-12-11 — Planned 10 tasks

`plan.json` holds the goal's nine *Done when* items as its outcomes, copied verbatim, and 10 tasks whose
acceptance criteria trace back to them.

**Why 10 and not 6 to 8.** The goal carries nine *Done when* items, three of which are mechanisms of their own
(layout, the atlas, font loading) and two of which only exist once another lane lands. Two items alone could
not be one session each: item 2 builds a new project, a public interface, a generated rasterizer, the
architecture test and the `econ info` listing; item 4 has ten sub-bullets covering packing, the cache, the
per-frame limit, off-thread rasterizing, the refill, the too-many-glyphs error, font loading and statistics.
Item 4 is therefore split into three tasks along the seams the goal itself draws (the static atlas, the
per-frame update, fonts by ID), and item 7's CPU half rides with the task that first has layout, the cache and
the per-frame update together. The goal's own *Risks* asks for this ("Context size. Plan the day-one research,
the packer measurement and each later piece as separate tasks").

**Where the recurring pieces went.** The packer measurement is inside T4, the first task that uses its answer,
rather than a spike of its own; the `text-load` CPU timing and the CPU allocation test are inside T6; the
scene's first baseline is inside T10 with the scene it measures. No task only re-runs a gate: `finish-goal`
confirms `check.ps1 -Full` and CI once at the end (outcome 9).

**Which waits are already clear, checked against `origin/main` at 4ecb488.**

- The shared PNG writer is on `main` as `Economicon.Core.PngEncoder`
  (`src/Economicon.Core/PublicAPI.Unshipped.txt:294`), so the atlas picture is not blocked and sits in T4; only
  its paths in the frame report wait for the renderer, in T9.
- `m3-content-packs` is on `main`: `ContentLookup.Find`, `LayeredFileResult` and `PackFileResult` are declared
  public (`src/Economicon.Content/PublicAPI.Unshipped.txt:272`), so fonts from packs and the data mod (T8) are
  not blocked.
- `m4-gpu-spike` is on `main`: `Economicon.Platform` and `Economicon.Render` are in `Economicon.slnx`, and
  `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` is the architecture test T2 extends.
- `m4-render-core` is **not** on `main`: `src/Economicon.Render/PublicAPI.Unshipped.txt` carries only the spike's
  surface (`OffscreenTarget`, `TexturedQuad`, `CompiledShader`, `FrameStamps`) — no renderer, passes, batching,
  staged uploads or frame report. T9 and T10 are blocked "waits on `m4-render-core` reaching main".
- `m4-platform-input` is **not** on `main`, so T2 adds the presentation listing in `econ info` rather than
  extending one, and T10 creates the presentation bench suite unless that goal has landed by then.
- T7 carries `blocked_by` `Q1` from the start, as goal.md requires; T1 parks that question.

**Files outside `src/` and `tests/` the plan expects to change, each an agent's with a reason at the time:**
`Economicon.slnx` and the new `PublicAPI.*.txt` files (T2), `quality/Packages.props` for the package set the
owner's answer allows and `.github/workflows/ci.yml` for the NativeAOT publish (T7), `benchmarks/baselines.jsonl`
for the new scenarios' first baselines (T10). No process file is needed by any task.
