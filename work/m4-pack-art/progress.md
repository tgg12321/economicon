# Progress

## Planned 8 tasks (plan, 2026-12-11)

`plan.json` holds the plan: the 8 *Done when* items of goal.md as outcomes, and 8 tasks whose acceptance
criteria trace back to them. The *Approach*'s seven steps map to T1 to T8, with step 7 split in two (see
below), and the *Gates* outcome is checked inside T8 and again by `finish-goal`.

**Why the spike is a task of its own.** goal.md's risk *Context size* asks for the spike, the reader and its
errors, and each waiting task to be planned separately, and the spike's answers decide the public surface
before it is written: the supported forms, the reader's project, the limit values, how decode buffers are
reused, and whether .NET's zlib stream checks its own checksum. The last of those could change the whole
approach - if .NET will not report a wrong checksum or data longer than the header implies, the reader has to
check both itself - so it is proved before the reader is built, not alongside it. T1 builds no public surface,
as `m3-content-packs`' T1 did.

**Why step 7 of *Approach* is two tasks.** It carries two different proofs: textures resolved through the
layered lookup with a mod replacing one (T8's first three criteria) and the scene's baseline recorded from a
generated pack (T8's fourth). Both need the same pack plumbing, so they stay one task; what *was* split out of
step 7 is the scene itself (T7), which is measurable from generated files as evidence before packs land and so
is workable one lane earlier.

Order and why:

1. **T1** is the spike: the forms, the placement, the limits, the buffer reuse and the zlib questions, with
   numbers from a 1024 by 1024 RGBA decode in Release.
2. **T2** builds the reader the record chose - chunks, CRCs, the header, inflate and all five row filters -
   with the test-side writer every later test needs and the file an outside encoder made.
3. **T3** adds every refusal: the unsupported forms and the fourteen malformations goal.md lists, one error
   type, the source's name in the message. Kept apart from T2 because the error surface is as large as the
   happy path and goal.md's *Context size* risk asks for it.
4. **T4** closes the untrusted-input item: the limits enforced by counting produced bytes, the two
   declared-size tests with `Allocation.Measure`, and the CsCheck target at 10,000 cases in the slow tier.
5. **T5** to **T8** are the tasks that wait on another lane, in goal.md's order: the readback and the bench
   option, textures by ID, the scene, then packs and the mod replacement with the baseline.

**What is on `main` and what is not** (checked 2026-12-11 on `origin/main`): `m4-gpu-spike` is there
(`OffscreenTarget`, `TexturedQuad`, `CompiledShader`), `m2-field-images` is there (`PngEncoder` and `Crc32` in
`Economicon.Core`), and `m3-content-packs` is there (`ContentLookup`, `ContentError`, `ContentLimits`,
`FolderPack`, `ZipPack`). `m4-render-core` is **not**: `src/Economicon.Render` holds only the spike's types, no
`IRenderer`, staging, frame report, sprites scene or `TestMod.Presentation`. So T5 to T8 are marked
`blocked_by` "waits on `m4-render-core` reaching main", which goal.md, *Waiting on other lanes*, says is not an
owner question. T1 to T4 need nothing else and can run now. Each waiting task's session merges `origin/main`
first and clears its own `blocked_by` when the work has landed.

**Two limits already in place that the reader's numbers must fit.** `PngEncoder.MaxPixels` is 16,777,216
(4096 by 4096 is 16,777,216, so the reader's pixel limit can equal it), and `ContentLimits.MaxFileBytes`
defaults to 64 MiB, which comfortably admits a 4096 by 4096 RGBA PNG; T8 records the comparison goal.md's risk
asks for.

**Settings, golden and declared-API files tasks will touch**, each with a reason when it happens: the reader's
project's `PublicAPI.Unshipped.txt` (T2, the reader's surface; T3 and T4 if a refusal or a limit type is
public), `src/Economicon.Core/PublicAPI.Unshipped.txt` (T5, only if the readback decision keeps alpha and
`PngEncoder` gains RGBA input), and `src/Economicon.Render/PublicAPI.Unshipped.txt` (T5 and T6). No process
file is needed by any task; the field images' goldens and fingerprint are not changed (T5 proves they are
untouched).
