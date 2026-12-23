# Questions for the owner

None parked at planning. Nothing in goal.md needs a creative or game-design choice, and no task has to weaken
a check, loosen a budget, replace an existing baseline or touch a process file to be done. Technical
decisions and their trade-offs are logged here as assumptions by the task that makes them, with an
`A<n> (<task>, <date>): Owner review:` heading where the trade-off would be costly to reverse.

## A1 (T1, 2026-12-23): Reports name the slowest frame of a run, not every frame

**Question:** which completed frames does a measuring pass report, now that each one's evidence is kept
until its completion is observed?

**Options:**
- *The slowest completed frame and the count of completions* (chosen). The report answers the question a
  reader of a frame benchmark has - which frame was the worst, what it drew, which published tick it showed
  and how its CPU time compares with its whole interval - in a fixed amount of memory, and the count proves
  every measured completion was consumed. The measured host row in progress.md shows the slowest frame's
  interval equal to the run's own maximum, so the two cannot drift apart unnoticed.
- *Every measured frame's evidence.* Would also give CPU statistics (median, 99th percentile, maximum of the
  CPU frame) and a full timeline, at about 400 KB a scene. Nothing in this goal reads it yet, and `econ bench`
  prints one object per scene rather than a per-frame table.

**Chosen:** the slowest frame and the count. The goal's timing item asks for the CPU frame reported
separately from the GPU-inclusive interval, which this does, and the visibility list asks for the tick each
measured frame showed, which the slowest frame and the last frame together cover for a reader.

**To change it later:** T9 needs CPU statistics against runner baselines. Adding them means sizing the pass's
records to the measured count and summarizing them the way tick times are summarized; the consumption rules
and their tests do not change.
