# Questions for the owner

## A1 (T3, 2026-12-26): Owner review: The nightly checks stay red until you run the record-taking job once

**Question:** The nightly job judges every drawn scene against a record taken on the hosted machines
themselves. Adding the eight interface scenes to that inventory adds eight rows with no record yet, and a row
with no record counts as one failure. How should this goal land them?

**Options:**

- Add the scenes and leave their records to the owner's one dispatch of the nightly workflow's
  `record-presentation-baselines` input, which measures the whole inventory as many times as a record takes and
  hands back `benchmarks/runner-baselines.jsonl` as an artifact to commit. This is exactly what
  `work/m4-frame-bench/summary.md` did for the eight rows already there ("The nightly checks stay red until you
  run the record-taking job once and keep its file"). An agent cannot run it: a workflow dispatch is outside the
  `gh` set agents may use.
- Hold the interface scenes out of the nightly inventory until the records exist. That leaves this goal's
  *Done when* item on nightly rows unmet and nothing to record against, since the records are taken by the very
  job the rows would be in.
- Let a row with no record pass. That would mean loosening the nightly judgement, which is the owner's to
  decide and which this goal's *Scope* rules out.

**Chosen:** The first. The scenes go into the inventory with the nightly policy on them, the scheduled nightly
stays red on the missing records until the owner runs the recording dispatch once and commits the file it hands
back, and summary.md says so under *Before you merge* with the command. The check workflow, the full gate and
the goal's own CI are unaffected: the nightly is a scheduled workflow of its own.

**To change it later:** Removing a scene name from the inventory and its committed record lines; the records
themselves are history and are never written over.

## A2 (T2, 2026-12-26): The scene scrolls and sorts the table by asking the table, not by a pointer

**Question:** The `ui-frame-load` shape asks for one frame that holds a continuously scrolling table, a
re-sort once a second *and* an open tooltip. `WidgetTree.ScrollBy` and `WidgetTree.SortBy` each report a
pointer frame over the widget they act on (`src/Economicon.UI/WidgetTree.Driving.cs:136` and `:167`), so a scene that drove
the table that way moved the only pointer off the chart on every frame and the chart's note never opened
(observed: `noteOpen: false`, `millisecondsHovered: 0`, `under: "samplescreen:spread"`). How should the scene
drive the scroll and the sort?

**Options:**

- Drive them through the table widget's own surface: `TableWidget.ScrollOffset` and `TableWidget.SortBy`.
  That is what `DrawnTableLoad` and `TableLoad` already do, it runs the same layout, rebuild and sort work a
  wheel turn would, and it leaves the pointer resting on the chart, so the note is open in the measured
  frames as the shape asks.
- Keep the wheel and the header press and give up the open tooltip. The shape names the tooltip, so the scene
  would not be the shape the epic gives.
- Alternate: rest the pointer on the chart for some frames and scroll on others. The measured frames then
  differ from each other, and no frame carries the whole shape; the counts and the zero-byte claim would each
  cover only part of the window.

**Chosen:** The first. The scene is a load, not an input test: what it has to exercise per frame is the
table's scroll and re-sort work and the note's own drawing in the same frame, and both widget calls do exactly
the work the pointer path would reach. Pointer input over the table is covered by the widget and control tests
of `m5-widgets` and `m5-ui-control`, which this goal does not touch.

**To change it later:** The scene would need two pointers, or the tree would need a scroll and a sort that
report no pointer frame; nothing else in the scene or its tests depends on the choice.

## A3 (T2, 2026-12-26): The scene's rows all change each tick, above the shape's thousand

**Question:** The shape asks for a 10,000-row table with 1,000 rows changing per tick. The scene composes the
sample screen's own simulation (`SampleEntries.Move`), which moves all 10,000 rows every tick. Should the
scene publish the sample's world as it is, or hold a tenth of it back?

**Options:**

- Compose the sample's world unchanged. Every frame that takes a publication then applies 10,000 changes
  rather than 1,000, which is ten times the binding and row-rebuild work the shape names, so the zero-byte
  and count claims hold over a strictly harder frame than asked.
- Add a thousand-row variant of the sample's movement for the scene alone. That is sample content written for
  a load scene, which no game or mod reaches, and it makes the scene's table a different table from the one
  the sample ships.

**Chosen:** The first, and the report says what it did: `viewModelChangesApplied: 10000` on a publication
frame is in the scene's one JSON object, so the harder load is visible rather than implied. The timing budgets
of T3 are measured against this same scene, so they are measured against the harder load too.

**To change it later:** A tick count or a row count on the sample's own movement system, and new numbers for
whatever the nightly recorded against the scene by then.
