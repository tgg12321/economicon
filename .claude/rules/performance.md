---
paths:
  - "src/**/*.cs"
  - "tests/**"
---

# Performance: fast and smooth is part of done

Games on this engine must stay responsive: 144 fps at 2560×1440 (a 6.9 ms frame), no frame over twice that
during play, and no stalls while the sim does heavy work (design doc, section 9). Performance is tested with
the feature, by whoever builds it, not tuned afterwards.

**Design for it**
- **The frame never waits.** Nothing on the frame path blocks: no file or network I/O, no waiting on the sim,
  no locks the sim can hold for long. Presentation reads the buffers the sim published, never live sim state.
- **Nothing allocates per tick or per frame** in steady state. A garbage collection is a hitch. Reuse buffers;
  keep allocation in setup and loading.
- **Heavy work goes to the background or is spread out.** One-off work (generation, loading, saving, large
  pathfinding batches) runs as background jobs with progress. Periodic work (month end) is an interval system,
  staggered so it never lands in one tick.
- **Know the cost in the size that matters.** Say how the work grows with entities, provinces or cells. Nothing
  quadratic or worse over a collection that grows with the world.
- **Lay data out for the loop that reads it**: struct-of-arrays and contiguous arrays in hot paths, IDs over
  references, no virtual call or delegate per element in an inner loop.
- Past that, clarity wins (code-quality rule). Don't micro-optimize without a measurement that shows the need,
  and write the measurement down next to the optimization.

**Prove it**
- Every per-tick or per-frame path gets an **allocation test**: run it repeatedly after warm-up and assert zero
  bytes allocated. These are exact and belong in the fast tier.
- Every new hot path gets a **benchmark scenario** at the world size the goal names, reporting median, 99th
  percentile and maximum time. Compare against the stored baseline; a regression beyond the budget is a
  failure, not a note. (Until `econ bench` exists, use a BenchmarkDotNet benchmark or a `[Category("Slow")]`
  timing test, and say which.)
- Watch the maximum, not just the average: a path whose worst tick or frame is many times its median has a
  hitch, even if the average looks fine.
- Record the numbers in `progress.md` with the machine and the scenario. A performance claim without a number
  is not evidence.
- Never loosen a budget or re-record a baseline to get green. A slower baseline is the owner's decision.
