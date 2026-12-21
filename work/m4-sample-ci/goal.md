# The sample checked on every system: base and modded reference images, PNG and frame-report artifacts, and sample NativeAOT publication

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-21, drafted by Codex for the orchestrator; approved by the owner 2026-12-21
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** The sample checked on every system
**Summary:** Every push checks the sample's picture on Windows, Linux and Mac, including its modded version. You get pictures and reports to inspect, and the sample is also checked in the build games ship as.
**You'll get:**
- The original and modded pictures checked on all three systems
- Pictures and drawing reports saved on GitHub, including failures
- Proof that moving a picture by a few pixels makes the check fail
- The sample checked in the build games ship as

## Why
The epic's tenth child proves **renders on 3 OS**. `m4-sample` supplies the sample itself, its
windowed and repeatable offscreen entry points, and proofs that its data mod changes a texture,
material colour, font and key binding. This goal runs that composition on every push, compares
its pictures with committed per-OS references, saves the evidence, and adds the sample to the
existing NativeAOT job.

The existing CI already renders through `Economicon.RenderSmoke`, installs Mesa's software Vulkan
driver on Linux, and publishes the smoke program with NativeAOT. Those checks establish that the
engine can draw; they do not establish that the assembled sample still draws the intended picture.
Keep them and extend the existing workflow rather than replacing them with the sample.

The comparison must catch a sprite moved by a few pixels. A successful render, a nonempty file,
matching draw counts or two newly generated pictures matching one another cannot establish that.
Each content variant needs its own stored reference on Windows x64, Linux x64 and macOS ARM64.

## Dependencies
- **Starts after `m4-sample` reaches `main`.** Its executable, capture arguments, resource-readiness
  rules, modded input setup and report are this goal's inputs. Follow what actually merges; the
  approved goal does not establish implemented project names or command-line flags.
- **Requires the sample's foundations on `main`:** `m4-platform-input`, `m4-render-core`,
  `m4-pack-art`, `m4-meshes-materials`, `m4-text`, `m4-publication`, `m4-frame-pacing` and
  `m4-game-host`, together with the M1, M2 and M3 dependencies listed by `m4-sample`.
  Do not rebuild their mechanisms.
- **Host handoff.** At drafting, `m4-game-host` is finished in
  `../economicon--m4-game-host` and merging. Its `GameHost` owns graphics on the program's
  starting thread, drives `PlaySession.TryAdvance()` on a simulation thread and exposes
  frame-scoped publication leases. Consume the merged version through the sample.
- **No wait on `m4-d3d12-frame-budget`.** That approved goal fixes the default Windows driver's
  timing misses and must precede `m4-frame-bench`. This goal judges pixels and successful
  execution on CI, with no frame-time budget. It neither fixes those misses nor changes the
  ordinary default backend to work around them.
- **No wait on `m4-frame-bench` or `m4-control-screenshots`.** Their nightly performance checks,
  combined load acceptance, control server and live screenshots remain their work.
- **Real merged surfaces:**
  - `.github/workflows/ci.yml` has the three-OS `check` matrix, `native-aot`, `compare-trails`,
    multi-peer and full-size acceptance jobs.
  - `src/Economicon.RenderSmoke` is a standalone executable because macOS graphics setup must
    run on the starting thread. The sample executable must retain that ownership.
  - `.github/macos-gate.slnf` and `ECONOMICON_GATE_SOLUTION` route the macOS gate; dedicated
    main-thread rendering checks supply the GPU coverage outside ordinary test workers.
  - `Economicon.Core.PngDecoder` and `PngEncoder`, and `Economicon.Render.PictureWrites`,
    already supply PNG reading, writing and background encoding.
  - `FrameReport` carries drawing information and distinguishes submitted from completed frames.
  - `PackArt` and `ContentLookup`, material defs, and `FontLibrary.RegisterFromPacks` already
    implement the replacement paths the sample uses.
- **Existing driver decision.** `m4-gpu-spike/questions.md` Q3 already permits per-run Linux
  `mesa-vulkan-drivers` installation, with `libvulkan1` if needed. Windows and macOS use their
  existing drivers. Do not park that answered question again.
- **Clearing a wait.** Before consuming another lane's work, merge `origin/main` in the goal
  worktree. If it is absent, mark dependent tasks blocked with “waits on `<child>` reaching main”.
  Clear landed waits at orientation; the orchestrator updates the goal branch and restarts the
  autopilot. These are lane waits, not owner questions.
- **Health while waiting.** Continue independent work. When only another lane holds up the work
  left, status.md says `slowed`, with a plain explanation in its `**Now:**` line.

## Done when
A **capture** is the sample's completed offscreen picture at its requested publication tick,
after its required resources are ready. It is not whichever picture happens to finish after
a fixed wall-clock delay.

- [ ] **One repeatable capture specification drives every system.**
  - Use `m4-sample`'s executable and capture path, with an explicit fixed seed, target tick,
    2560x1440 dimensions and base or modded variant. Record the exact values and commands.
  - Reuse its bounded readiness preparation and disabled wall-clock interpolation. Do not add
    a second sample composition, renderer or simulation runner.
  - The modded capture uses the sample's existing repeatable input or command schedule that
    demonstrates the rebound key's effect, alongside its texture, material and font replacements.
  - Parse the report and require the requested dimensions, seed, variant and shown tick.
    Resource failure, timeout, unavailable rendering, missing output or an incorrect shown tick
    fails the check with a clear reason.
  - Repeated captures of each variant on the same backend satisfy the chosen comparison rule
    before references are committed.

- [ ] **Six stored references and a stated comparison rule.**
  - Commit a base and modded PNG reference for each of Windows x64, Linux x64 and macOS ARM64.
    Generate each on the corresponding system using the documented capture specification.
  - Compare decoded pixels, using the existing PNG reader, rather than PNG compression bytes.
    Require equal dimensions; missing or unreadable references are failures.
  - State the exact metric and tolerance in the test or comparator and document their reason
    in progress.md. Begin with exact pixels where repeat captures support them.
  - Any nonzero tolerance is supported by measured repeated-render differences and remains
    sensitive to the required few-pixel sprite movement. Do not add broad masks or thresholds
    merely to obtain green results.
  - Reference provenance records OS, architecture, actual GPU/backend, source revision, capture
    arguments and how the files were obtained.
  - CI reads committed references and never updates them automatically. A changed picture is
    reviewed through an explicit reference change with a reason.
  - Focused comparator tests prove matching pixels pass and changed pixels beyond the stated
    tolerance fail. Wrong dimensions and missing files fail too.

- [ ] **Every push renders and checks both variants on all three systems.**
  - Extend `.github/workflows/ci.yml` so Windows x64, Linux x64 and macOS ARM64 each run both
    2560x1440 captures and compare them with that system's references.
  - The checks run on pull requests as well as pushes, following the existing workflow triggers.
    Neither variant is hidden by the other variant failing.
  - Reuse the established driver setup. Linux uses the already permitted Mesa installation.
    Windowless captures need no new display server; if a hidden window is required, follow the
    merged host's SDL driver rules and existing CI setup.
  - Run graphics setup and capture through a program that owns its starting thread on macOS.
    The solution filter is not permission to omit either sample variant.
  - A machine that cannot render fails. No skipped platform, allowed failure, empty-image fallback
    or comparison against a reference from another OS satisfies the item.
  - Preserve existing rendering, hash, fingerprint and multi-peer checks and their coverage.

- [ ] **Artifacts explain a failure.**
  - Each OS uploads both actual PNGs and their machine-readable frame reports, with names that
    identify the OS, architecture and variant.
  - A comparison report names the reference, actual picture, metric, tolerance, measured difference
    and pass or failure. A pixel difference image is saved when comparison fails.
  - Reports retain the sample's seed, dimensions, variant, requested and shown tick, GPU/backend,
    pass order, drawing counts and available input-response fields.
  - Artifacts upload after a capture or comparison failure when the job has not been cancelled.
    Missing required outputs still fail the check; an upload warning cannot stand in for them.
  - If capture fails before a PNG exists, preserve the available error report and command output.
    Do not manufacture a successful-looking picture or frame report.
  - The summary links a successful run containing all six captures. The agent opens the base and
    modded artifacts from each OS and records what it saw.

- [ ] **A deliberate sprite movement makes CI red.**
  - On a throwaway branch, change one existing sample sprite's position by a few pixels without
    changing any references or tolerance. Use synthetic fixture data; introduce no new content.
  - Run the same CI capture and comparison path and record the run URL, revision, movement and
    failing image-comparison result in progress.md.
  - The comparison, rather than a build error or unrelated gate, must fail. Confirm the mutation
    is detected for each OS's reference pair through the relevant captures.
  - The final goal branch contains neither the mutation nor altered references that accept it.
    Its unmodified sample checks are green.

- [ ] **The existing NativeAOT job publishes and runs the sample.**
  - Extend `native-aot` to publish the actual sample executable for its existing Linux x64 runner,
    with trimming and AOT warnings treated as errors and zero warnings. Keep the existing CLI,
    benchmark, font and render-smoke publication checks.
  - Run the published executable for both base and modded captures through the same Mesa setup,
    capture specification and comparison rule as the regular-runtime sample.
  - Both native captures match their Linux references and the corresponding regular-runtime
    captures within the stated rule. Compare stable capture metadata as well; elapsed times,
    machine-local paths and transient frame identifiers need not be byte-identical.
  - Run from the published output with the content and native libraries that publication supplies,
    so missing copied packs, fonts, notices or rendering assets cannot be hidden by the checkout.
  - Upload native PNGs, frame reports and comparison results with distinct names, including on
    failure. A publish that succeeds but leaves a sample unable to draw is a failure.

- [ ] **Gates and handoff are complete.**
  - `pwsh scripts/check.ps1 -Full` is green here and in `../tradegame-game` built against this
    worktree, with no file in that repo changed.
  - The existing three-OS, NativeAOT, hash comparison and multi-peer checks are green, together
    with the new sample comparisons.
  - The summary gives exact local reproduction commands, reference and artifact locations,
    tolerance and its evidence, successful and deliberate-red run links, native results,
    owner-review assumptions and full-gate time before and after.

## Scope
**In:**
- CI invocation of the merged sample's repeatable base and modded captures.
- Six per-OS reference PNGs, comparison and focused failure checks.
- Required runner setup through the established rendering arrangements.
- PNG, frame-report and comparison artifacts, including failure evidence.
- The throwaway-branch sprite-movement red run.
- Sample publication and functional capture in the existing NativeAOT job.
- Narrow CI helpers, tests and reproduction instructions needed for those checks.

**Out:**
- Sample projects, content, views, capture preparation, input proofs and multi-peer registration
  already owned by `m4-sample`.
- Rebuilding rendering, text, materials, pack loading, publication or the host.
- Default Direct3D 12 timing diagnosis and fixes (`m4-d3d12-frame-budget`).
- Frame pacing, queue-depth changes or fence-observer improvements.
- Combined 10,000-frame heaviest-world acceptance, performance baselines, nightly timing policy,
  regression framework and hitch capture (`m4-frame-bench`).
- Control-server integration, live screenshots and `econ serve` rendering
  (`m4-control-screenshots`).
- Runtime hot reload or replacement of textures, fonts or meshes.
- New game design, creative content, mesh import formats or unrelated sibling follow-ups.

## Decisions already made
- Acceptance requires Windows x64, Linux x64 and macOS ARM64 on every push.
- Both content variants have their own references on each OS.
- Captures are offscreen at 2560x1440, from a fixed seed at a fixed publication tick.
- Per-OS references accommodate backend differences; identical pixels between different OSes
  are not required. Each OS must match its own reference.
- The tolerance must catch one sprite moved by a few pixels.
- The sample's startup content selection uses ordinary packs, not hot reload.
- Graphics setup stays on the program's starting thread. Reuse the merged sample and host.
- The Linux software driver decision is already answered; it is installed per run and does not
  ship in a game.
- Use the existing PNG reader and shared writer. No image-processing package is expected.
- CI has no frame-time budget for this child. Functional rendering cannot be skipped because
  software drivers are slow.
- Native Windows supplies local builds and checks; Linux and macOS are verified in CI.

## Approach
1. After the sample merges, read its actual entry point, content publication and report. Record
   one capture specification for each variant and reproduce both locally.
2. Add the smallest decoded-pixel comparator and focused positive and negative checks. Measure
   repeated captures before choosing any tolerance.
3. Wire both captures into the three existing OS jobs, retaining the established driver and
   main-thread arrangements. Collect candidate references and inspect all six pictures.
4. Commit references with provenance, enable mandatory comparisons and save failure artifacts.
5. Publish and run the sample in `native-aot`, including content and both capture comparisons.
6. Demonstrate the few-pixel movement on a throwaway branch, then finish green on the unchanged
   sample and record the evidence.

Research choices with real trade-offs before deciding. Compare viable approaches against repeatable
pixels, failure diagnosis, AOT and the existing workflow. Record sources actually opened and experiments
in progress.md; routine reversible wiring choices need only a short reason.

Rejected:
- Comparing two pictures generated in the same run without a stored reference.
- Using draw counts or file existence as a substitute for checking pixels.
- Replacing the sample with a smoke scene, or silently leaving one OS unchecked.
- Automatically accepting new references when CI fails.
- Applying the owner's GPU timing budgets to hosted software renderers.

## Performance
The epic's child 10 row is the acceptance here. It supplies no CI frame-time budget.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| Base and modded sample, 2560x1440 offscreen | Renders and matches its own reference on all three OSes | Epic child 10; renders-on-3-OS acceptance |
| Few-pixel movement of an existing sprite | Comparison fails with references unchanged | Epic renders-on-3-OS acceptance |
| Native sample, both variants | Publishes without warnings and renders matching Linux pictures | Epic NativeAOT acceptance |
| Ordinary warmed sample frame path | Existing zero-allocation contract remains intact | Epic allocation rule; sample and host contracts |

Comparison, JSON serialization and artifact preparation run outside the normal frame path.
Preserve GPU-inclusive timing and submitted/completed frame identity in reports; reported timing
is evidence, not a hosted-runner speed gate.

Full-size captures are CI steps or slow checks. Focused comparator tests use small generated images
and stay within the existing fast-test limit. Bounded process and readiness timeouts catch hangs;
they are not new frame budgets.

No throughput baseline is added or re-recorded. The overall owner-PC targets remain p99 at most
6.9 ms, maximum at most 13.9 ms and zero warmed-frame allocations. Their combined acceptance belongs
to `m4-frame-bench`; the default Windows driver fix belongs to `m4-d3d12-frame-budget`.
Keep local full-size runs brief and record full-gate time before and after.

## Moddability
The modded check runs the same executable and presentation code with the sample's data mod selected
through ordinary pack ordering. Its separate reference records the replacement texture, patched material
colour, replaced font and the existing rebound-key demonstration.

Do not add a CI-only mod loader, substitute assets or mod-specific engine branches. The targeted proofs
of each replacement remain `m4-sample`'s; this goal catches changes in their assembled result on every OS
and in the native build.

Proof: the *Done when* items requiring both variants in the three-OS comparisons and NativeAOT job.

## Visibility
- GitHub exposes actual PNGs and frame reports for both variants on every OS.
- Each comparison reports its reference, exact rule, measured difference and result.
- A failed comparison includes a difference picture and retains the actual render.
- Capture reports identify seed, variant, size, requested and shown tick, actual GPU/backend,
  passes and drawing counts, with the sample's input evidence preserved.
- Error output names unavailable rendering, unfinished resources, malformed reports and missing files.
- The summary links successful artifacts and the deliberate-red run, with exact reproduction commands.
- The agent opens the downloaded pictures and records observations rather than relying on counts alone.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Reference locations, naming and provenance format.
- The decoded-pixel metric and exact tolerance, supported by repeat captures and the movement proof.
- CI step layout, narrow helpers, artifact names and comparison-report format.
- Bounded capture and process timeouts within the existing workflow.
- Difference-image representation and concise failure diagnostics.
- The exact few-pixel displacement used for the deliberate-red run.
- Stable metadata comparisons between regular-runtime and native captures.
- Narrow project publication adjustments required to include the sample's existing content.

Significant technical trade-offs, including an unexpected tool or package, are researched, decided
and logged in questions.md as `A<n> (<task>, <date>): Owner review:` assumptions. Packages must be
AGPL-compatible; anything shipped also needs AOT evidence. Reuse answered dependency decisions.
This does not permit weakening an explicit acceptance requirement.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
No showstopper is known at drafting. Park only an actual inability to meet the three-OS or native
rendering requirement without weakening a check, loosening a budget, re-recording an existing
performance baseline, changing an ungranted protected process file or departing from an explicit
requirement. A missing dependency is a lane wait; a technical comparison choice is an agent decision.

## Owner files this goal may change
None. `.github/workflows/*.yml`, narrow helpers under `.github/`, reference PNGs, tests,
project publication wiring and legitimate settings are agent changes with a recorded reason under
the workflow's *Settings and test changes are yours* rule.

No edits to `scripts/`, workflow documentation, existing goal files or other protected process files
are granted. A reference change that conceals an unintended rendering regression weakens a check;
the ordinary permission to maintain intended reference output does not authorize that.

## Risks and unknowns
- **The sample has not been built yet.** Follow its merged capture interface and content packaging;
  do not invent parallel machinery from the approved goal.
- **The macOS solution filter can obscure missing coverage.** Both sample variants must execute
  on the starting thread and produce checked artifacts regardless of ordinary test routing.
- **Background readiness can change a picture.** Reuse the sample's bounded preparation and verify
  the actual shown tick; do not replace readiness with sleeps.
- **Backend or runner updates can alter pixels.** Preserve actual backend and reference provenance.
  Diagnose changes before replacing references or adjusting tolerance.
- **A global error average can hide a small movement.** The comparison rule must retain local
  sensitivity and pass the deliberate sprite-movement proof.
- **References can encode an already broken render.** Inspect every candidate and retain the
  sample's targeted sprite, mesh, font and mod checks.
- **AOT publication can omit content or native assets.** Execute from published output and exercise
  both variants; publication alone is insufficient.
- **Successful uploads can hide missing evidence.** Required PNGs and reports are explicitly checked;
  upload available diagnostics after failures.
- **Host timing has a separate known Windows miss.** Do not turn this functional CI goal into the
  frame-budget investigation or claim its green result resolves that miss.
- **Hot reload has separate constraints and memory costs.** Startup variant selection needs none
  of that work and does not reopen its follow-ups.

## How the owner will check it
1. GitHub Actions on the goal branch: Windows, Linux, Mac and NativeAOT sample checks are green.
2. Download each system's base and modded artifacts. Open the pictures and read their comparison
   reports: the intended references were checked at the stated seed, tick and size.
3. Open the linked throwaway-branch run: moving one sprite by a few pixels failed image comparison.
4. Read the native results: both variants ran from published output and matched the Linux pictures.
5. Run the summary's local capture and comparison commands and `pwsh scripts/check.ps1 -Full`.
   The unchanged sibling game's gate is green against this worktree.
6. Read progress.md and questions.md for tolerance evidence, reference provenance, gate timings and
   Owner review assumptions.
