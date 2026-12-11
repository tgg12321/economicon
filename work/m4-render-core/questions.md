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

## Q1 (T3, 2026-12-10): A memory check elsewhere in the engine fails on about 1 random input in 100,000
**Decision:** Should reading saved data use a little more memory than its check allows, or be made leaner?
**Why it matters:** The automated check on every push is red because of it, so this work cannot show a clean
run on all three systems until it is settled, even though nothing here caused it.
**Choices:**
- **Make reading leaner** (recommended): find the 32 bytes and remove them, so the check stays as strict as
  it is. Costs a little work in the part of the engine that reads saved data, which no current work touches.
- **Allow the extra memory**: raise the check's allowance by a few per cent. Takes minutes, and the engine
  then promises a little less about how lean reading is.
- **Leave it and judge this work on the other two systems**: nothing to do now, but every push stays red and
  a real problem could hide behind it later.
**Recommendation:** The amount is tiny and the check has held since it was written, so it is likelier a real
leak of a few bytes on an odd input than a check that was always too strict. Finding it keeps the promise.
**Question:** `Economicon.Core.Tests.ByteFormatFuzzTests.Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(Record)`
fails on the `check (windows-latest)` job: "Reading Record from 210 bytes allocated 4960 B, over its bound of
4936 B". Is the bound (`4 * 1024 + 4 bytes per input byte`, `tests/Economicon.Core.Tests/ByteFormatFuzzTests.cs:31-32`)
raised, or is the reader's allocation on that input brought under it?
**Context:** It is **not this goal's**: `git diff origin/main -- src/Economicon.Core tests/Economicon.Core.Tests
src/Economicon.Sim tests/Economicon.Sim.Tests` is empty, so the code and the test are `main`'s own. It
**reproduces here**: `CsCheck_Seed=6naibuTJYF3p dotnet test tests/Economicon.Core.Tests --filter
"FullyQualifiedName~Read_OfManyRandomAndDamagedBytes"` gives 1 failed, 18 passed, "allocated 4968 B, over its
bound of 4936 B" (the Windows runner saw 4960 B on the same shape of input). The test is
`[Category("Slow")]` and draws 100,000 random inputs a run, so a seed that reaches such an input makes it red
and the next seed may not: 21,975 of its cases were skipped and this one was found with 0 shrinks. It is the
job's nested "Check (full), with main's gate" step that goes red, which then fails `compare-trails` (that job
waits for Windows's trail file). The same job also reported
`Economicon.Sim.Tests.WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`
(Expected 0, was -240), which does **not** reproduce here (1 passed) and matches the loaded-runner flake
recorded at T2. `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` are green on this branch
(run 48661862530), so the sprite work of this goal draws right on Direct3D 12, Vulkan and Metal.
**Options:** (a) Fix the allocation: find what the `Record` reader allocates past the bound for an input of
this shape (the seed above reproduces it in 6 s) and remove it; the bound is untouched, which is what the
no-loosening rule wants. (b) Raise `BytesAllocatedWhateverTheInput` or `BytesAllocatedPerInputByte`: a
loosened budget, which is the owner's call and the reason this is parked rather than decided. (c) Leave it:
every push on every branch stays red at random, and this goal's *Gates* item ("CI on the goal branch is green:
the three OS jobs and the NativeAOT job") cannot be met as written.
**Answer:** _(owner)_

## A3 (T6, 2026-12-10): A picture carries one whole number that says what is drawn over what
**Question:** Sprites in a pass are drawn in sort-key order. How wide is that key, and what does a sprite
whose key is the same as another's do?
**Options:** (a) One 32-bit whole number per sprite, ties drawn in the order they were given: about two
billion layers, and the frame's sort takes 0.76 ms at 100,000 sprites on this PC. (b) A 64-bit number: the
same promise with room to pack a layer and a world height into one key, but the sort takes 1.64 ms at 100,000
sprites, because it is sorted one byte at a time and there are twice as many bytes. (c) A pair of numbers
(a layer and a depth) sorted one after the other: the same cost as (b) and a wider public type.
**Chosen:** (a). Measured in this session (the record in progress.md): 32 bits cost 0.76 ms a frame against
1.64 ms for 64, and 0.88 ms of the frame's 3 ms budget is worth having back. Two billion keys is more than a
game needs for layers and depth within a pass, and a game that wants two numbers packs them into one key
itself. A sprite that sets no key gets 0, so sprites with no key keep the order they were given.
**To change it later:** The key's type on the public sprite value, four more counting passes in the sort, and
the games and mods that already build keys. Nothing else: the sort and the batching read the key through one
method.

## A4 (T7, 2026-12-10): A picture's own memory stays the game's until the picture is on the card
**Question:** The thread that copies a texture's pixels is not the thread that asked for the texture, so the
renderer cannot take the pixels as a `ReadOnlySpan<byte>` (a span cannot outlive the call). What does
`IRenderer.CreateTexture` take instead, and who owns the pixels until the upload is done?
**Options:** (a) `ReadOnlyMemory<byte>`, with the caller promising to leave it unchanged until
`Texture.IsReady`: no copy of its own, so a 64 MB texture costs 64 MB once, and a caller may hand over a
slice of a bigger buffer, which is what `m4-pack-art` will decode into. (b) `ReadOnlySpan<byte>` with the
renderer copying it into a buffer of its own first: the caller is free at once, but the copy is on the
calling thread, which for a 64 MB texture is the 20 ms hitch design section 4.2 forbids, and the engine
holds the bytes twice. (c) A `byte[]` the renderer takes ownership of: no slices, and a caller that pooled
its buffers cannot reuse them.
**Chosen:** (a). The copy belongs on the upload thread, which is the whole point of the task, and the
engine never holds a texture's pixels twice. `Texture` lets the memory go as soon as the last row is on the
GPU, so a texture that is ready holds nothing of the caller's alive.
**To change it later:** the signature on `IRenderer` and `Renderer`, the declared public API entry, and
every caller (the smoke program, the test fixtures, and later the pack-art loader and `TestMod.Presentation`).
The upload thread itself does not change.
