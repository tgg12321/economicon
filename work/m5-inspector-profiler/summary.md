# Looking inside the running game

## For the owner
**What changed for you:**
- In the F1 tools you can browse everything the running game holds
- See which mod set each value, and chart any number over time
- See which part of the game or the picture takes the time

**Before you merge:**
- Run the sample with a window, press F1, open a table and add a chart
- The speed on your PC is measured in the next quiet window
- Decisions marked "Owner review" in questions.md are yours to reverse

## Details

### What was built
- **Old metric data takes fixed memory.** A series keeps its newest samples and three fixed levels of merged points with
  minimum, maximum and average, the same on every machine.
- **Inspector.** Stores of any size a page at a time, an entity's components, a def with the pack each field came from,
  and the views a module registers. Every answer is given by the simulation at a tick boundary, held or running; the
  frame never reads live state and never waits.
- **Plots.** Any registered metric, up to 32 at once, filling as the run ticks on.
- **Profiler.** Systems grouped by module, frame passes with their times, and the zones of a frame that went over its
  budget. A release build keeps the system timing and none of the zones.
- **Mods.** `TestMod`'s store, metric, systems and view appear with no engine file naming them, and
  `TestMod.Presentation` adds a panel of its own.

### How to see it working
```
dotnet run --project samples/SampleScene.Run -c Release -- --window --size 900x700   # then F1
pwsh -NoProfile -File scripts/check.ps1 -Full
```

### The adversary's verdict
Round 1: FIX FIRST. A click could be lost while a plot's answer was on its way (T11), a merged point's greatest value
had no test that could fail (T12), and the game repo's own check had not been run against the branch (T13). Round 2 at
`80ccb08e`: **SHIP, no findings**; each fix was reverted alone and exactly its own test failed.

After that verdict the orchestrator merged `origin/main` into the branch (T14) and ran the full check here twice. Both
were red, neither on this goal's own code: progress.md, "The full check of the merged branch", names every test and what
was done. The tests that failed have since passed here, every drawing test passed in the second run, and the pull request
runs the whole set online. The merge and those fixes had no review of their own.

### Assumptions, for the owner to reverse
questions.md, A1 to A19. Marked for review: A1 (the tools ask the game host for state), A2 (a mod's view is data, not
widgets), A14 (the profiler refreshes on a click), A15 and A16 (what a shipped game keeps of the timing), A19 (the bound
on an answer's memory).

### Still open
**T10, the speed on the owner's PC**, is not measured: 99th percentile frame at most 6.9 ms and none over 13.9 ms with
the inspector over a 1,000,000-row store, 32 plots and 200 systems at 2560x1440, its first baseline, and the memory of a
series after 1,000 and 1,000,000 ticks. It runs in the next quiet window and `plan.json` keeps it open until then.

### Follow-ups
- The two tests that click 40 times beside 32 plots stay green on a fast PC even without the fix; the five tests that
  hold an answer back are the ones that guard it.
- No scenario asks a served world for a merged series; the control API's own tests do.
