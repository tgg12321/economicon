# Questions for the owner

## A1 (plan, 2026-12-10): The engine's own tool gains the drawing code, with a new check that it loads no graphics
**Question:** `econ bench` must run the `sprites-load` scene, so `Economicon.Cli` has to reference
`Economicon.Render`. Today `PresentationArchitectureTests` asserts that `Economicon.Cli` reaches no
presentation project. Which gives way?
**Options:** (a) Drop the `Economicon.Cli` case of that test and replace it with the check goal.md asks for:
`econ` verbs that do not render run without loading SDL (outcome 7). (b) Keep the reference ban and put the
scene in a separate rendering program, so `econ bench` cannot run it and `econ bench --json` cannot carry the
frame report, against outcome 7 and goal.md *Visibility*. (c) Keep both by loading `Economicon.Render`
dynamically by name, which NativeAOT and the trimmer cannot follow (principle 8).
**Chosen:** (a). goal.md's own reference rule (outcome 8) names the headless projects as `Economicon.Core`,
`Economicon.Sim` and `Economicon.Testing`, and leaves `Economicon.Cli` out; the SDL-not-loaded test is the
guarantee that replaces the reference ban for it, and it is a stronger one, since it checks what the process
actually loads rather than what a project file says. The other cases of the test (`Economicon.Core`,
`Economicon.Sim`, `Economicon.Testing` and the benchmarks project) do not move.
**To change it later:** The reference and the one test case; the scene itself would have to move to its own
program, and `econ bench --json` would lose the frame report.

## A2 (plan, 2026-12-10): In the measuring tool, one frame is counted the way one simulation step is
**Question:** `econ bench` measures a scenario in ticks (`BenchmarkScenario`: warm-up ticks, measured ticks,
a tick budget), timed with the host's clock around each tick. The epic defines frame time as the interval
between consecutive frames, taken where the GPU finishes each frame. How does `sprites-load` report the
epic's frame time through a tick-shaped scenario?
**Options:** (a) A measured tick is one frame, and the frame ends where the GPU reports it finished, so the
clock interval the bench records is the epic's frame time. (b) Add a frame-shaped scenario kind beside the
tick-shaped one, with its own budget type and report fields: more surface for a mod to learn, and every
report consumer changes. (c) Report the CPU submit time as the scenario's tick time and the GPU frame time
only as a side number, which goal.md and the epic forbid ("a scene can never pass on CPU time alone").
**Chosen:** (a). It needs no change to `BenchmarkScenario`, the report or the baseline format, a mod declares
a rendering scene exactly as it declares a simulation one, and the number judged against the budget is the one
the epic defines. T5's decision record states how the frame's end is taken and T8 proves the reported time is
not CPU time.
**To change it later:** The scenario and its baseline; the baselines recorded under this shape would be
re-recorded, which is the owner's call.
