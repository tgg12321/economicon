# A sample mod, proved everywhere

## For the owner
**What changed for you:**
- An example mod with its own screen, built as a modder would
- A guide from an empty folder to a running, modded mod
- The same results on Windows, Linux and a Mac, screen included

**Before you merge:**
- The new screen is compared on Windows and Linux by the merge check; the Mac waits for a nightly run
- Two choices are marked for your review below; reverse either if you disagree
- A review left about 300 MB of scratch files in your temporary folder; no session may delete them

## Details

### What was built
`samples/SampleCodeMod` is a C# mod that compiles against the published `Economicon.ModSdk` package alone,
outside the engine's solution and naming no engine project or repository path. Its module declares itself in
its assembly, registers a table store of its own (`sample.code:tallies`), a system that writes that store
every tick (`sample.code:tallying`), and a def type of its own (`sample.code:part`) with two defs in its pack.
`samples/SampleCodeModPatch` is a data-only pack that patches one of those defs, so a mod can be modded.
`samples/SampleCodeMod.Screens` is a second, screens-only pack: it adds `sample.code:tally`, a screen over the
mod's own store, reached from the sample screen by `sample.code:to-tally` and left by `sample.code:tally-back`.
`docs/modding/code-mods.md` takes a modder from an empty folder through the built pack, a run that loads it,
its store and defs shown, a data-only pack over it and the drawing half, and says plainly that mod code is not
sandboxed. CI builds both halves on Windows, Linux and a Mac, plays the mod's scenario and compares the trail,
the content fingerprint and the screen's picture across them.

### How to see it working
- The whole of it: `pwsh -NoProfile -File scripts/check.ps1 -Full`.
- The mod alone: `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~SampleCodeMod"`.
- The guide's own commands, in order, in a folder of their own: `dotnet test tests/Economicon.Quality.Tests
  --filter "FullyQualifiedName~ModdingGuideTests"`.
- Build the mod and play its scenario by hand, as CI does: `pwsh -NoProfile -File .github/sample-mod-trail.ps1`
  with the engine CLI, a packed feed, a scratch folder and an output file.
- The store changing: `econ run <scenario> --snapshot` then `econ inspect <snapshot> sample.code:tallies/0/0`
  with both packs named; the defs: `econ content def --id sample.code:part-001` over the pack.
- The screen: `dotnet run --project samples/SampleScreen.Run -- --screen sample.code:tally --mod <the mod's
  pack> --mod <the screens pack>`, or with `--control <folder>` and then `econ call ui:tree` /
  `econ call ui:click --widget sample.code:tally-back`.

### The review
**Adversary round 2: SHIP, no findings.** Round 1 was FIX FIRST with one blocking finding - a run started on
the mod's own screen sized its draw list for that screen alone, so the first frame after the way back to the
sample screen overflowed and the served run died. That became T10 and is fixed in `32557af3`. Round 2
confirmed it: reverting the sizing in the reviewer's own worktree turns
`Screen_StartedOnTheModsScreen_DrawsTheSamplesOwnAfterTheWayBack` red with round 1's own overflow message, the
live control-API probe now survives the click and serves the sample's own 17 widgets, the paths that already
worked still work, and the new allocation test was proved non-vacuous (a 64-byte allocation injected into the
draw path turns it red at 704 bytes). No disagreements were recorded in either round; round 1's one
"checked and not a defect" was the `codemod` picture's provenance, whose arguments are complete across two
fields rather than missing from one.

### Assumptions, each reversible
- **A1 (T1):** the mod is built in a folder of its own, away from the engine's build - copied out of the
  checkout and restored from the packed SDK feed - rather than being another project of the solution.
- **A2 (T2):** the run that proves the mod is set up by the test, rather than by a scenario file kept in the
  repository.
- **A3 (T6):** the three systems are compared on the mod's results and its content hash, not on its assembly's
  bytes; the mod's assembly is not byte-reproducible across folders.
- **A4 (T9, marked for your review):** the mod's screen arrives as a second pack beside the mod, not inside
  the mod's own pack, so a player installs two folders.
- **A5 (T9, marked for your review):** the sample screen takes mod packs by name on its command line
  (`--mod`), rather than gaining another named variant.
- **A6 (T9):** the mod's screen writes its labels as plain text rather than as wordings in a text table, since
  its pack declares no language.
- Nothing is parked: the one question (Q1, where the three reference pictures come from) is answered - a
  dispatched run drew all three and they are committed with their provenance.

### Decisions recorded with their evidence
- **T1:** how a committed mod project outside the solution is built, and where the tests and CI read its laid
  out pack folder from, with two options compared.
- **T6:** what three machines can be compared over when each builds the mod itself - the tick trail and the
  content hash, not the assembly's bytes (this is A3).
- **T9:** the screen's shape, recorded as A4 to A6 in questions.md rather than as a separate record.
- **T10:** sizing the draw list once at startup from every published screen of the load, over re-sizing when a
  screen opens - the run owns one list for its life, so re-sizing means mutable state and an allocation on the
  frame path.

### Notes for review in the check output, with their reasons
- `.github/workflows/ci.yml:1190` - `compare-trails` now also waits for this goal's new `sample-mod` job; a
  strengthening, not a loosened gate.
- The two mod project files write `<Nullable>enable</Nullable>` out themselves, because a mod project outside
  the solution inherits none of the repository's settings and must stand alone.
- `.github/ci-machines.ps1`, `.github/sample-mod-screen.ps1`, `.github/sample-mod-trail.ps1`,
  `.github/sample-screen-capture.ps1`, `.github/sample-screen-comparison.ps1`, `.github/workflows/ci.yml` -
  the CI steps that build the mod, play its scenario and draw its screen on the three systems.
- The three `codemod` reference pictures and their provenance files - the screen's references, drawn by the
  dispatched run that answered Q1.
- `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt` - the declared public API of the sample screen's
  presentation side, updated for what the mod's screen needed.

### CI as it stands
The one finished run on this branch (the dispatched 51906762663, at an earlier revision) is red, and every red
job of it is accounted for: the gate jobs failed on three test reasons this branch has since fixed, which left
`compare-trails` short of artifacts for its three engine-wide steps, and the `sample-mod` jobs failed only at
the screen comparison, the step that had no reference picture until that very run drew it. **This goal's own
comparisons were green in that run** - the sample mod's trail and what the idle game printed with both mods
were the same bytes across the three systems. The pull request's own run re-proves the rest on Windows and
Linux; the Mac's screen comparison waits for a nightly run.

### Follow-ups (not tasks; nothing a *Done when* item reaches)
- A data-only pack can patch the mod's defs but cannot add a part: the module fixes its store to the two defs
  it ships, so a third is ignored in silence. Deliberate; a line in the guide would save a modder the puzzle.
- The guide's `NuGet.config` has no `<clear/>`, so a modder holding a stale `Economicon.ModSdk 0.1.0-alpha` in
  their package cache still meets the `CS0246 DeclaredModulesAttribute` failure the file records.
- The new "a screen of the load that cannot be opened fails the run at startup" branch has no test of its own
  (round 2's note): a modder's broken screen now stops a run that never visits it.
- A capture writes its provenance beside the picture under the same name with a different extension, which is
  also the obvious name for a redirect of the run's own output; a run whose output went there exits 1.
- `econ run` given a scenario naming a pack folder that is not there says the scenario's module is one the
  program does not have, rather than naming the folder. Seen in T4 and T7; not this goal's code.
- A run over content packs whose claim fails crashes `econ run` with a stack trace instead of the report
  (T5); identical to `main`, not this branch's.
- A run folder cannot be named in advance, a scenario takes no comments, and a pack folder's path is spelled
  out by hand with its configuration and framework - the three gaps the guide had to work around.
- `samples/SampleCodeMod` is reached by neither `dotnet format` nor the gate's formatting pass, because it is
  in no solution.
- The sample mod is built three times in a full run (once per fixture) past the one shared pack; seconds, not
  worth a task.

### The check
`scripts/check.ps1 -Full` GREEN in 1,026.8s (build 83.0s, all tests 937.8s, guard scan 6.0s) on
`25b52371`. The fast check and the full check were both green in round 1 as well.
