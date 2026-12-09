# Text on screen: an engine font interface in a new `Economicon.UI` with a generated test rasterizer, our glyph atlas and text layout, FontStashSharp behind the interface, glyphs drawn as quads

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 6). The only choice the epic reserves for this child, beyond its guardrails, is the package question it names (FontStashSharp's dependencies). So *Owner decides* holds that question and the guardrails
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Text on screen
**Summary:** The engine draws text: it turns a font into letters, lines them up, wraps them at a width and draws them fast, with no stutter when new letters or fonts load. Mods can swap fonts. First you're asked which extra parts the font library may bring into the game.
**You'll get:**
- 20,000 letters, 2,000 changing each frame, typically in a third of a frame
- Text that wraps at a set width, spaced the way the font intends
- No stutter when new letters or fonts load while the game runs
- Mods can replace the game's fonts or add their own

## Why
Nothing in the engine can show text today. Design §10 says font rasterization is the one part of text we adopt: FontStashSharp, behind an engine interface in `Economicon.UI` (§11's library table). The glyph atlas and the text layout are ours, and HarfBuzz comes later, for complex scripts. §10 also asks that glyphs be cached in an atlas and draw calls be batched. §9 sets the frame targets: 6.9 ms at the 99th percentile, nothing over 13.9 ms, zero managed allocations per frame. §4.2 says heavy one-off work never runs inside a frame. Rasterizing glyphs and loading fonts are exactly that kind of work.

FontStashSharp's own dependencies ship in a game and are not named in the design. The epic grants only the package itself, so this goal parks them on its first day and adds a package line only once they are answered. Every later child that shows text builds on this goal: `m4-sample` draws text, `m4-frame-bench` runs `text-load` inside `frame-load`, and M5's whole UI uses it.

## Dependencies
- **Starts now, before `m4-render-core` is on `main`.** The epic's lane list says `m4-text` starts once `m4-render-core` is on `main`. Its general rule, though, lets a child start early when most of its work does not need what it waits on. The day-one question, the project, the font interface with its test rasterizer, the layout, the atlas and the loading off the frame thread need no GPU. Starting early is a scheduling choice under the owner's 2026-12-09 delegation, recorded for his review. The goal merges to `main` only after `m4-render-core`, as the epic's Breakdown says.
- **M1 on `main`:** `m1-measurement` (`econ bench`, baselines, `Allocation.Measure` in `Economicon.Testing`) and `m1-rng-ids` (`NamespacedId` in `Economicon.Core`, the `pack:name` rule for font IDs). Both are already merged. No other M1 child is needed.
- **Waits on (last tasks only):**
  - `m4-render-core` for drawing glyphs as quads, the frame report, the presentation `econ bench` suite, the `text-load` scene and `TestMod.Presentation`. `m4-render-core` itself lands after `m4-gpu-spike`, which brings `Economicon.Platform`, `Economicon.Render` and the first architecture test.
  - `m3-content-packs` for fonts from packs (its layered file lookup) and the font-replacing data mod.
  - The shared PNG writer for the atlas picture, from whichever of `m2-field-images` or `m4-pack-art` brings it to `main` first (epic, *Decisions*).
  - The owner's answer to the day-one question, for the FontStashSharp-backed rasterizer.
- **Clearing a wait.** A task that needs any of these merges `origin/main` first. If what it needs is not on `main` yet, the task is marked blocked with the reason "waits on `<child>` reaching main". For the PNG writer the reason is "waits on `m2-field-images` or `m4-pack-art` reaching main (the shared PNG writer)". That is not an owner question.
  - At orientation, each session merges `origin/main` and clears `blocked_by` on every task whose wait is over.
  - The orchestrating session does the same merge and clearing on the goal branch, pushes it and then restarts the autopilot.
- **Health while waiting.** When the tasks left wait on another lane (some may also wait on the owner's answer), status.md says Health `slowed`, not `stuck`, with a `**Now:**` line saying the work waits for another part of the engine. When every task left waits only on the owner's answer, Health is `stuck`, as the `work-task` skill says.
- **Shared with sibling children:**
  - the architecture test (created by `m4-gpu-spike`, extended by `m4-platform-input` and `m4-render-core`);
  - the presentation `econ bench` suite (`m4-platform-input` / `m4-render-core`);
  - `econ info`'s presentation listing (`m4-platform-input`).

  Before building any of them, merge `origin/main`. Extend what is on `main`; create only what is not.

## Done when
In this goal a **frame** is one call of the text system's per-frame update on the thread that draws. The frame loop itself is `m4-game-host`'s. Items marked *(waits on …)* follow *Dependencies*.

- [ ] **Day-one question parked.** On the goal's first day, before any other task is worked, `questions.md` holds one owner question about the font library's parts. It has its owner layer (workflow doc, *Write for the owner*) and cites sources opened in this goal. For each package version it considers, it lists:
  - every package it brings in, read transitively from its NuGet dependency groups;
  - every native library it ships under `runtimes/`;
  - for each of them: its licence and whether that licence is on §11's list, whether it ships in a game, and its NativeAOT result.

  The NativeAOT result comes from a throwaway program under the git-ignored `tmp/`, with each download in its own new, empty folder. The program rasterizes one glyph of a font whose licence is on §11's list, is published NativeAOT for `win-x64` with trim warnings as errors, and its bitmap is compared with the JIT build's.

  The question also states:
  - whether the library's rasterizing can be used apart from its own atlas and drawing, and which of its packages that takes;
  - how it reads a malformed font file (bounds checks, unsafe code).

  Its choices (at most four, as the format allows) are drawn from: the granted `FontStashSharp` package with everything it brings in; the framework-free package the library now releases, with what it brings in; only the parts that rasterize, if the library's packages split that way; StbTrueTypeSharp used directly (epic, *Risks*). It ends with a recommendation from the evidence.

  Evidence seen on NuGet while this goal was drafted, re-read from the source by the first task:
  - `FontStashSharp` 1.3.10 (zlib) depends on Cyotek.Drawing.BitmapFont, FontStashSharp.Base, FontStashSharp.Rasterizers.StbTrueTypeSharp, StbImageSharp and System.Numerics.Vectors.
  - The framework-free package `FontStashSharp.PlatformAgnostic` 1.6.2 (zlib) depends on the same set.
  - `FontStashSharp.Rasterizers.StbTrueTypeSharp` 1.3.1 (zlib) depends only on FontStashSharp.Base and StbTrueTypeSharp.

  Until the owner answers, no package line is added and the FontStashSharp task is blocked with the question as its reason. Every other task goes on.

- [ ] **A new `Economicon.UI` and the font interface.**
  - **Projects.** `src/Economicon.UI` and `tests/Economicon.UI.Tests` are in `Economicon.slnx`, so `scripts/check.ps1` runs them. `IsAotCompatible` is in effect, there is no `EconomiconSimTier` (tier P, §5), the project has declared public API files (§12) and no static mutable state of our own.
  - **References.** It references no presentation project until glyphs are drawn. From the drawing task on it references `Economicon.Render`, and through it `Economicon.Platform`, under the project order `m4-gpu-spike` parked.
  - **Font interface.** A public engine interface describes a font face at a pixel size:
    - ascent, descent and line gap;
    - the glyph for a code point, and the font's missing glyph;
    - each glyph's advance and bounds;
    - the kerning between two glyphs;
    - rasterizing one glyph into a caller-owned 8-bit coverage buffer.

    Its threading contract is stated in the decision record: it may be called from a thread that is not the frame's. A test checks the contract the record states.
  - **Test rasterizer.** A generated test rasterizer implements the interface with no font file. Its glyph shapes, metrics and kerning pairs are computed from code (for example patterned boxes sized by code point), so layout and pixel tests are exact.
  - **No library types exposed.** A test reads `Economicon.UI`'s declared public API files and finds no FontStashSharp, StbTrueTypeSharp or SDL type in them.
  - **Architecture test.** The architecture test shows that no headless project (`Economicon.Core`, `Economicon.Content`, `Economicon.Sim`, `Economicon.Testing`, and each later headless project as it appears) references `Economicon.UI`, and no tier L or A assembly (`testmods/TestMod` among them) does either. It extends the test on `main` (see *Dependencies*).
  - **Listed by `econ`.** `econ info --json` lists `Economicon.UI` as a presentation assembly with no sim tier, extending `m4-platform-input`'s listing if it is on `main` and adding the listing otherwise. A test parses it back.

- [ ] **Text layout.** Layout runs one direction, left to right. It lays out a `ReadOnlySpan<char>` in a font at a size into a caller-owned glyph buffer: each glyph's position, its glyph, and the laid-out width, height and line count. It applies:
  - wrapping at a width, at spaces;
  - a word wider than the width broken between glyphs;
  - `\n` and `\r\n` as line breaks;
  - the line height from the font's metrics, with an override the caller passes;
  - kerning where the font has it.

  Exact-position tests with the test rasterizer cover:
  - one line;
  - a wrap at a space;
  - a word longer than the width;
  - explicit line breaks;
  - consecutive spaces;
  - spaces at a wrap point, which do not count toward the line's width;
  - the empty string;
  - a kerning pair, shifted by its kerning;
  - a line-height override;
  - a surrogate pair, read as one code point;
  - a lone surrogate and a code point the font lacks, both laid out as the missing glyph and counted.

  These throw an exception naming the value and the limit: a width of 0 or below, a size outside the limit the decision record states, and a glyph buffer too small. Glyph positions are snapped to whole pixels unless the decision record chooses otherwise. Layout allocates exactly 0 bytes (`Allocation.Measure`). On request, a layout result is one JSON object (lines, size, glyph count, missing-glyph count, positions) that a test parses back.

- [ ] **Glyph atlas and loading off the frame thread.** Our own atlas keeps glyph bitmaps in pages of a size and page count passed in by whoever builds it. Glyphs are cached by font, size and glyph.
  - **Cache.** A glyph used twice is rasterized once (a counting test).
  - **Packing.** Packing (our own) never overlaps two glyphs and keeps the padding the decision record states. A property test over many random glyph sizes checks every pair.
  - **Off the frame thread.** Rasterizing never runs on the frame thread (a test checks the rasterizer's calling thread).
  - **Bounded per frame.** At most a per-frame limit the decision record states (glyphs or pixels) enters the atlas per frame. A test asks for 5,000 new glyphs in one frame and shows that no frame takes in more than the limit, and that all of them are present after the frames the limit implies.
  - **Never blocks.** A glyph not in the atlas yet never blocks the frame. What a frame does with it is the decision record's choice (default: skipped and counted as pending), with a test.
  - **Refill when full.** When the atlas is full it is refilled with the glyphs in recent use. After a refill, every cached glyph's pixels read back from the atlas match its rasterized bitmap, and no rectangles overlap. How a refill avoids glyphs already on screen vanishing is the decision record's choice, with a test of what it promises.
  - **Too many glyphs.** Glyphs needed in one frame that cannot fit in the whole atlas give a structured-log error naming the counts and the atlas size, never an exception on the frame thread. A test reaches that case.
  - **Fonts by ID.** Fonts are registered by `pack:name` ID from bytes. They are loaded and parsed off the frame thread, and text in a font still loading never blocks the frame (its glyphs count as pending; tested with a test rasterizer given an artificial load delay). Font data over a size limit the decision record states, and data the rasterizer rejects, give an error naming the font ID (and, from a pack, the pack and file), never a crash.
  - **Statistics.** The atlas keeps statistics: pages, fraction used, glyphs cached, rasterized this frame, pending, evicted, refills. They are available as JSON that a test parses back.
  - **Zero allocation.** Looking up cached glyphs and the per-frame update allocate exactly 0 bytes after warm-up.

- [ ] **FontStashSharp behind the interface** *(waits on the owner's answer to the day-one question)*.
  - **Implementation.** The package set his answer allows implements the font interface. Only those `quality/Packages.props` lines are added.
  - **Test font.** Tests use a committed test font whose licence is on §11's list (MIT, BSD, zlib, Apache), with its licence text beside it. An OFL font is an owner question.
  - **Behaviour.** Tests show:
    - code points map to the font's glyphs, and a missing one gives the missing glyph;
    - a kerning pair the font defines is applied by our layout;
    - a rasterized glyph's coverage lies inside its reported bounds and is not empty.
  - **Malformed fonts.** A truncated file, random bytes, corrupt table offsets and an oversized file each give the clear error above and never crash the process. A fuzz run over corrupted copies of the test font (CsCheck, slow tier) shows the same.
  - **NativeAOT.** The way `m4-gpu-spike` set up its AOT check: a program that rasterizes a glyph through this adapter publishes NativeAOT for `win-x64` on native Windows with trim warnings as errors and zero warnings, and its glyph bitmap matches the JIT build's. CI's NativeAOT job publishes with this rasterizer included, trim warnings as errors. A warning from inside the library is recorded with its cause, never suppressed.
  - **No library types exposed.** No library type appears in the public API.
  - **If the answer is no.** If the answer excludes every route, the owner's answer says what replaces this item.

- [ ] **Glyphs drawn and seen** *(waits on `m4-render-core` reaching main; the atlas picture on the shared PNG writer)*.
  - **Uploads.** Atlas pages become textures uploaded through `m4-render-core`'s staged uploads, within its per-frame limit.
  - **Drawing.** Laid-out text is drawn as quads through the public render API, in the scene, overlays or UI pass, with a tint and a sort key. It is batched with the atlas page as its texture and keeps the renderer's sort-key and submission-order promise when mixed with sprites.
  - **Pixel tests with the test rasterizer.** These read back exact pixels:
    - a string laid out over two lines lands its glyph boxes on exactly the expected pixels, in its tint, with the background elsewhere;
    - text and a sprite overlapping with crossed sort keys show the promised order;
    - 1,000 glyphs from one atlas page take one draw call in the frame report.

    A real-font check (once the FontStashSharp item is in) shows drawn coverage only inside each glyph's laid-out box.
  - **Frame report.** The frame report gains glyphs drawn, glyphs pending and the atlas statistics, and its JSON carries them.
  - **Atlas picture.** On request, the atlas pages are written as PNG through the shared writer, off the frame thread, with their paths in the report. A test reads a written page back and finds each cached glyph's pixels at its atlas rectangle.

- [ ] **Speed and zero allocation** *(the CPU parts start at once; the scene waits on `m4-render-core` reaching main)*.
  - **CPU-side allocation test.** Run early with `Allocation.Measure`: 20,000 cached glyphs are laid out, 2,000 of them changing each frame from span-formatted numbers. Layout, atlas lookups and the per-frame update allocate exactly 0 bytes per frame after warm-up.
  - **CPU timing evidence.** The CPU part of the `text-load` shape is timed and recorded in progress.md as evidence, with no budget. A layout that would sink the 2 ms median is caught before the renderer arrives.
  - **Drawn allocation test.** The same frame, drawn into a small offscreen target with the frame report filled, allocates 0 bytes per frame (fast test).
  - **Scene and refill run.** `econ bench` has the `text-load` scene of *Performance*, offscreen at 2560×1440 for at least 1,000 frames, and its refill run. That run sizes the atlas so at least one full refill happens during it, and also loads a second font while drawing (the epic's *Done when*: font loads and refills cause no frame over 13.9 ms).
  - **Owner's PC.** In Release on the owner's PC, both exit 0 within budget at 0 bytes per frame once glyphs are cached, with a recorded baseline for that PC. The budget run and the baseline use the FontStashSharp-backed rasterizer once that item is in; numbers taken on the test rasterizer before then are evidence only. The numbers are in progress.md. `--json` carries the last frame's report with its text fields.

- [ ] **A mod can use it.**
  - **Presentation mod** *(waits on `m4-render-core` reaching main)*: `testmods/TestMod.Presentation` registers a font by its own ID, lays out and draws a string through the public API alone, and a test of its code reads the pixels back.
  - **Data mod** *(waits on `m3-content-packs` reaching main)*: fonts load as pack files by ID through the layered file lookup. A test data mod replaces a font by ID with a second test font and adds a font under a new ID. Tests show layout and drawing use the replacement (its metrics, not the first font's) and the new font. A font file error names the pack and the file. The test packs hold files the rasterizer in use reads: the committed test fonts once the FontStashSharp item is in, or files the test rasterizer reads before then. No engine file names either mod.

- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the NativeAOT job and the hash comparison once `m1-ci-hash-compare` has added it, with GPU tests running on each runner the way `m4-gpu-spike` and `m4-render-core` set them up.

## Scope
**In:**
- The day-one package question with its NativeAOT trial, licences and malformed-font findings.
- `src/Economicon.UI` (text only, no widgets) and `tests/Economicon.UI.Tests`, with declared public API; `Economicon.UI` in `econ info`'s presentation listing and in the architecture test.
- The engine font interface and the generated test rasterizer.
- Our text layout: one direction, wrapping at a width, line breaks, line height, kerning, missing glyphs.
- Our glyph atlas:
  - pages, packing, cache and refill;
  - a bounded amount of rasterizing per frame, off the frame thread;
  - statistics as JSON.
- Fonts registered by ID and loaded off the frame thread.
- The FontStashSharp-backed rasterizer, through the package set the owner's answer allows.
- Glyphs drawn as quads through the public render API; the frame report's text fields; the atlas as PNG.
- The `text-load` scene with its refill run in `econ bench`, its baseline, and the allocation tests.
- Fonts from packs by ID; `TestMod.Presentation` drawing text; the font-replacing test data mod.
- Decision records for:
  - the atlas page format and packing method (measured on at least two packers);
  - the per-frame rasterizing limit and how rasterizing is spread off the frame thread (epic, *Agents decide*);
  - the refill policy and what a pending glyph does;
  - size quantization for cache keys;
  - whole-pixel snapping;
  - the font size and data limits;
  - the font-ID-to-pack-file rule (the same as textures if `m4-pack-art` is on `main`; otherwise set here and recorded so it can reuse it);
  - whether text needs its own shader or texture format in `Economicon.Render`;
  - the test font and its licence.

**Out:**
- Widgets, UI layout, alignment beyond left-aligned lines, themes, logical units and display scale, layout caching of unchanged text, text entry and IME (M5).
- HarfBuzz shaping, right-to-left and bidirectional text, combining-mark placement, rich text, localization (epic, *Out*).
- Distance-field text, subpixel positioning, outlines and shadows: nothing in M4 asks for them. A follow-up if a later goal does.
- Reloading fonts while running (epic, *Out*).
- Textures, meshes, materials and the engine shader list (`m4-pack-art`, `m4-meshes-materials`); the shared PNG writer itself.
- Hitch counting, hitch capture, the regression check, the nightly job and `frame-load` (`m4-frame-bench`).
- The sample's text (`m4-sample`).
- Any change to `tradegame-game`.

## Decisions already made
- **FontStashSharp for rasterization only** (design §10, §11; epic). The glyph atlas and text layout are ours. Granted: the `FontStashSharp` package itself. Its dependencies, and which of the library's packages to use, are the day-one owner question; no package line is added before his answer.
- **Every adopted library sits behind an engine interface** (§11): game code never sees FontStashSharp, StbTrueTypeSharp or SDL types.
- **`Economicon.UI` holds only the text pieces for now** (epic, *Scope*). From the drawing task on it references `Economicon.Render` and `Economicon.Platform` under the project order `m4-gpu-spike` parked, and nothing references back.
- **Heavy one-off work never runs inside a frame** (§4.2). Fonts load and glyphs rasterize off the frame thread, and only a bounded amount enters the atlas per frame. The frame never waits for either.
- **Presentation is tier P** (§5): floats allowed, no `EconomiconSimTier`, nothing hashed. `TestMod.Presentation` is separate from `TestMod`.
- **No statics of our own** (principle 4). Atlas size, page count, per-frame limit and size limits are passed in by whoever builds the text system.
- **The §9 frame targets are not provisional**; the `text-load` scene's sizes are (see *Performance*).
- **Code stays AOT-compatible** (principle 8): `IsAotCompatible`, no reflection-based code.
- **Test fonts carry a licence from §11's list** (MIT, BSD, zlib, Apache). OFL is not on it, so an OFL font is an owner question (epic, *Decisions*).
- **Packs are untrusted input** (design §8): a font file from a pack is size-limited and a malformed one fails with a clear error.
- **The GPU is shared with the owner's games**:
  - Fast GPU tests render small offscreen targets, each at most 1 s.
  - 2560×1440 runs are slow tests or brief `econ bench` runs.
  - Only one lane at a time across all epics records a baseline.
  - The busy-PC rule is as in the epic.
- **Native Windows only** for builds, tests and measurements; Linux and macOS are checked in CI.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence for trade-offs, never copied.

## Approach
1. **Day one:** research and park the package question. Find the package sets, licences and native libraries, run the NativeAOT trial in `tmp/`, and check whether rasterizing can be used apart from the library's atlas and how it handles malformed fonts. Every other task depends on this one. The FontStashSharp task carries `blocked_by` on the question from the start.
2. **The project and the interface:** `Economicon.UI`, its test project and public API files, the font interface, the generated test rasterizer, the architecture test and the `econ info` listing (merge `origin/main` first; extend what landed).
3. **Layout:** its tests first, then the CPU timing of the `text-load` shape and the CPU allocation test, so a slow layout is found early.
4. **The atlas and font loading:** first a spike timing at least two packers on generated glyph sets. Then the cache, the per-frame limit, rasterizing and loading off the frame thread, the refill, and statistics as JSON.
5. **FontStashSharp behind the interface**, once the owner has answered (blocked on his answer).
6. **Drawing, the scene and the presentation mod** (waits on `m4-render-core` reaching main): atlas uploads, glyph quads, the frame report's text fields, `text-load` and its refill run, the baseline, and `TestMod.Presentation`.
7. **Fonts from packs and the data mod** (waits on `m3-content-packs` reaching main).
8. **The atlas as PNG** (waits on `m2-field-images` or `m4-pack-art` reaching main, the shared PNG writer).

Tasks 5 to 8 are planned last. Each one that needs another child merges `origin/main` first and is marked blocked "waits on `<child>` reaching main" if that child is not there yet.

Rejected:
- **FontStashSharp's own atlas and drawing.** The design makes the atlas and layout ours, and its drawing is written per game framework.
- **Rasterizing or loading fonts on the frame thread** (§4.2).
- **A layout or atlas inside the rasterizer adapter.** That would tie them to one library and break the single-maintainer mitigation (design risk 10).
- **Distance-field text.** Nothing in M4 needs it, and it would need a generator of our own.

## Performance
Measured on the owner's PC by `econ bench`, Release build, offscreen at 2560×1440. **Frame time** is the epic's: the interval between consecutive frames, taken where the GPU finishes each frame, so a GPU-bound frame counts.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 6 `m4-text` | `text-load`: 20,000 glyphs on screen, 2,000 of them changing every frame; plus a run forcing a full atlas refill | median ≤ 2 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms including the refill; 0 bytes per frame once glyphs are cached | provisional (scene); §4.2, §9 |

**Scene shape and run length**
- The scene's shape within those numbers is the agents' choice, recorded in progress.md: glyph sizes, how many fonts and sizes, how the 2,000 change. Each scene runs at least 1,000 frames here; `m4-frame-bench` later runs it for 10,000.
- The refill run also loads a second font while drawing. It is held to the same maximum, because the epic's *Done when* says font loads and a full refill cause no frame over 13.9 ms.
- The budget run and the baseline use the FontStashSharp-backed rasterizer once it is in.

**Before the renderer arrives**
- The CPU part of the scene is timed early and recorded as evidence, with no budget.
- Its zero-allocation test runs as a fast test.

**Provisional budgets** follow the epic's rule:
- Agents may tighten one from their measurements, never loosen it.
- A budget that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go on.
- A budget measured while other lanes run or while the owner plays is judged as measured. A pass stands; a miss is re-measured on a quieter PC before it counts.

**Loading and the developer loop**
- Font loading has no time budget of its own beyond "never blocks a frame".
- Developer loop: no new limit. Each fast test stays within the gate's 1 s, and the fuzz run and full-size scenes are slow tier.
- The summary states the full gate's time before and after.

## Moddability
M3 gives packs, and M6 the mod loader, so a C# mod is handed in in-process. What a mod reaches here:
- **Fonts are pack files by ID** (`pack:name`). A data mod replaces a font by giving a file with the same ID in a later pack, or adds a font under a new ID, through the same layered lookup the base pack uses.
- **A presentation mod** reaches exactly what the engine's own code reaches: font registration by ID, layout, and drawing text through the public render API. `testmods/TestMod.Presentation` plays that mod.
- **Engine numbers a game or mod would tune** (atlas page size and count, the per-frame rasterizing limit, font size limits) are passed in by whoever builds the text system, so they can move into content without a rewrite.
- No hooks, callbacks or options for modders.

Proof: the *Done when* item "A mod can use it".

## Visibility
- A layout result as JSON on request: lines, size, glyph and missing-glyph counts, positions.
- Atlas statistics as JSON on request: pages, fraction used, cached, rasterized this frame, pending, evicted, refills. Once drawing lands, the same fields appear in the frame report and in `econ bench --json` for `text-load`.
- The atlas pages as PNG on request, through the shared writer, with paths in the report. Claude opens them to see what is cached.
- The structured log records each font load (ID, source pack and file when from a pack, time taken), every font error with its ID, pack and file, each refill with its frame number, and each frame whose glyphs could not fit.
- `econ info --json` lists `Economicon.UI` as a presentation assembly with no sim tier.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- public type and member names;
- the font interface's exact shape within *Done when*;
- the test rasterizer's glyph shapes, metrics and kerning pairs;
- whole-pixel snapping or not;
- the wrapping details beyond *Done when* (default: control characters other than line breaks are laid out as the missing glyph and counted);
- the atlas page format (8-bit coverage or RGBA) and whether text needs its own shader or texture format, adding only the smallest piece to `Economicon.Render`, with tests;
- the packing method, by measurement;
- padding;
- size quantization for cache keys;
- the per-frame rasterizing limit and how rasterizing and loading are spread off the frame thread;
- the refill policy and what a pending glyph does (default: skipped and counted);
- font size and data limits;
- the font-ID-to-pack-file rule (aligned with `m4-pack-art`'s for textures if that is on `main`);
- which permissively licensed test fonts to commit;
- where the generated test rasterizer lives (default: test code, shared by the test projects that need it);
- the JSON shapes beyond the required fields;
- how the atlas PNG is requested (no new top-level `econ` verb);
- the scene's shape within the provisional sizes;
- exception types;
- internal naming and file layout.

**Owner decides (park in questions.md):**
- **The day-one question:** FontStashSharp's dependencies and which of the library's packages to use: the granted package with everything it brings in, the framework-free package, its rasterizing parts alone, or StbTrueTypeSharp directly. Each package has its licence and NativeAOT result.
- An OFL-licensed test font.
- Loosening any budget, or re-recording a baseline.
- Any package beyond his answer.
- Building our own rasterizer, a departure from the design, if he rejects every library route.
- Anything that weakens a check, such as a CI runner that cannot run the GPU text tests.
- Any owner-controlled file not granted below.
- Any other departure from the design doc.

The project order, the shader compilers and the CI GPU driver are questions `m4-gpu-spike` parked. This goal does not park them again.

## Owner files this goal may change
- `quality/Packages.props`: the lines for the package set the owner's answer to the day-one question allows (the granted `FontStashSharp` line among them only if his answer keeps it). Nothing is added before that answer.

Declared public API files, settings, CI and the architecture test are changes agents make with a reason (workflow doc, *Settings and test changes are yours*).

## Risks and unknowns
- **FontStashSharp may not split rasterizing from its own atlas cleanly** (epic, *Risks*). The day-one task checks this. Meanwhile the atlas and layout are written against the engine interface with the generated test rasterizer, so the answer changes only the adapter. Using StbTrueTypeSharp directly is then the owner's answer to the same question.
- **The plain `FontStashSharp` package looks less actively released than its framework-free variant** (1.3.10 against `FontStashSharp.PlatformAgnostic` 1.6.2 when this was drafted). The grant names the plain package. Which package to use is part of the day-one question, not an agent's choice.
- **Malformed fonts.** The rasterizer is a port of C code and may read font tables through unsafe pointers. A corrupt pack font could crash rather than throw. The day-one task looks; the fuzz run proves the adapter's checks. If the library cannot be made safe, that is a trade-off for the owner.
- **AOT and trimming** of the library are unproven here. The day-one trial finds out before a package line is added.
- **Kerning coverage.** The rasterizer may read only some of a font's kerning tables. The decision record states which it reads, and the test font is chosen to have kerning it reads.
- **A text shader.** If text needs its own shader, it goes through the shader pipeline `m4-gpu-spike` set up; it joins the engine shader list only if `m4-meshes-materials` has put that list on `main`.
- **Pixel-exact text across D3D12, Vulkan and Metal.** Pixel tests use the test rasterizer's pixel-aligned glyphs and point sampling. Where a tolerance is unavoidable, the test states it and why.
- **A full refill in one frame** could exceed 13.9 ms. The refill must be spread across frames by the per-frame limit, and the refill run measures it.
- **`m4-render-core` may not be on `main` for a while**, and may ship a different surface than guessed here. Follow what shipped. If its public API lacks something text needs, add the smallest piece with tests.
- **The GPU is shared with the owner's games**, and GPU runs can skew other lanes' CPU baselines. Fast tests stay small, full-size runs are brief, and one lane at a time records a baseline.
- **Context size.** Plan the day-one research, the packer measurement and each later piece as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. Read the day-one question in `work/m4-text/questions.md` and answer it.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite): exit 0, with `text-load` and its refill run listed with their frame times, 0 bytes per frame and their baselines.
4. Open the atlas PNG the summary names: the letters the scene cached, laid out in their pages.
5. Read in `work/m4-text/progress.md`: the NativeAOT trial, the packer measurement, the CPU timing and the decision records.
6. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
