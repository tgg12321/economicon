# Backup graphics driver

## For the owner
**What changed for you:**
- Games start on Windows' own graphics driver as before
- If it can't start, the game tries the other one by itself
- Players can pick either driver in a setting, kept for next start

**Before you merge:**
- Five choices were made for you; reverse any you don't like

## Details

### What was built

Windows now has an order of graphics drivers rather than one: `direct3d12`, then `vulkan`. A start walks that
order, and every driver it tries is kept in a record (`GpuStart`) with the reason SDL gave when no device came
of it, the driver the device finally runs on, the driver asked for first, and whether the start fell back.
When no driver starts at all, the error names every driver tried, in order, each with its reason, and leaves
SDL shut down. Linux and macOS name no driver at all, so SDL's own pick still stands there.

A player's choice arrives as its own input (`chosenGpuDriver`) that may fall back, separate from the existing
exact `gpuDriver` argument, which still throws rather than falling back so a benchmark measures the driver it
names or fails. `SDL_GPU_DRIVER` beats both. The choice is a declared player setting,
`economicon:gpu-driver`, over the drivers the system offers plus an `automatic` option that is its default; it
lives in the player's existing settings file, takes effect at the next start, and reaches no save, replay,
hash or content fingerprint. `GameHost` takes the choice, surfaces the record and the drivers this system
offers, and writes one log line about the driver it came up on. The sample game reads the setting into its
host, so the whole path a player's choice takes is exercised by a real game.

**How to see it working:**

- `dotnet run --project src/Economicon.Cli -- info --gpu --json` - the drivers this system offers, the driver
  asked for, the driver used, the device, and every fallback with its reason. On this PC:
  `{"drivers":["direct3d12","vulkan"],"askedFor":"direct3d12","used":"direct3d12","device":"NVIDIA GeForce RTX 3090","fellBack":false,...}`
- `... info --gpu --driver no-such-driver --json` - a choice this system does not offer still starts, exit 0,
  `"fellBack":true`, `"used":"direct3d12"`, with the refused driver and SDL's reason in `tried`
- `SDL_GPU_DRIVER=vulkan ... info --gpu --driver direct3d12 --json` - `"askedForByTheEnvironment":true`,
  `"used":"vulkan"`: the environment beats a player's choice
- `... settings list --json` - the setting with its options, its default and `takesEffect: AtTheNextStart`
- `dotnet test tests/Economicon.Platform.Tests --filter "FullyQualifiedName~GpuStartTests"`

### Adversary verdict

**Round 1: SHIP**, no blocking findings; every *Done when* item met. It killed three mutations (precedence
reversed, the driver-hint reset dropped, the sample game handing its host no chosen driver), confirmed the
precedence and the fallback on real SDL, and measured start-up allocation at 880 B to 7.1 KB with no frame or
tick path touched. **Nothing was disagreed with.** Its three named risks, none blocking: the backend that
prepares and then fails to create a device is proven through a seam rather than end to end (no knob makes a
real backend do that on demand); only Windows was exercised, so Linux and macOS rest on a unit-tested order;
and on a machine where SDL will not load, a saved driver is refused like any other refused value.

### Assumptions made (reverse any of these)

- **A1** - When a driver comes from more than one place, which wins? The shell's variable first, then the
  player's choice, then the platform's order; a player's choice may fall back, an exactly named one may not.
- **A2** - Where does the chosen driver live? In the player's existing settings file, as one more setting
  (`economicon:gpu-driver`), taking effect at the next start.
- **A3** - What does the setting stand at before a player chooses? An `automatic` option of the engine's own,
  first in the list and the default, which hands the host no driver and keeps today's behaviour exactly.
- **A4** - Does the setting read the drivers itself or take them? Takes them from whoever declares it, so
  the CLI can still list and change settings on a machine with no graphics library at all.
- **A5** - Which command reports the driver? An option on the existing one, `econ info --gpu`, rather than a
  new verb; the three benchmark reports keep their own fields and nothing moved.

### Decision records

- **T1** - Which driver failure does SDL's own selection already cover? Read SDL's own source: it covers a
  backend that cannot prepare, not one that prepares and then fails to create a device. That second case is
  what this goal adds.
- **T2** - How is a backend that prepares and then fails to create a device simulated? Through a seam
  (`GpuStart.Walk`), because no knob makes a real backend fail that way on demand.
- **T2** - Start-up time measured for a normal start and for one that falls back, on this PC with the machine
  loaded; a failed attempt costs a string comparison.
- **T5** - The served run does not declare the driver: it creates no device and its sets reach no file.
- **T6** - The report carries the device's own name beside the driver, and a start with no device at all
  answers with an engine error rather than a stack trace, because that is the command a player with a broken
  driver runs.
- **T7** - A saved driver this system does not offer never reaches the graphics library at all: the setting
  refuses a value that is no option, so the fallback serves the other case - a driver this system offers but
  cannot create a device on.

### Notes for review (not failures)

- `src/Economicon.Platform/PublicAPI.Unshipped.txt`, `src/Economicon.Host/PublicAPI.Unshipped.txt`,
  `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt` - the new public members this goal declares (the
  record, the drivers list, the setting, the host's choice and the game's read). Reasons in progress.md.
- One test renamed, `PlayerChoices_OverAFreshRegistry_Declare...AndNoDisplay`, because the task changes
  exactly that behaviour: the declared list now has a fourth entry.
- One shared test helper extracted into `tests/Economicon.Platform.Tests/SdlEnvironment.cs` (the ten lines
  that read and set the graphics library's own driver variable), because a third test suite needed them. No
  test was removed and every call site reads as it did.

### Still parked

Nothing. There are no unanswered questions.

### Follow-ups (not done, nothing depends on them)

- `econ info --gpu --driver --json` takes `--json` as the driver name, and the rewritten option loop accepts a
  repeated option where the old one made it a usage error.
- `GameHost.GpuStart` is non-nullable, so a host later built without a graphics device would throw rather than
  answer nothing. Unreachable today.
- The host's log line names the drivers tried but not the drivers this system offers; both are in the CLI.
- The Windows driver order is one hard-coded line, so a third Windows backend in a later graphics library
  needs that line changed.
- The setting exposes only a read, so a settings screen would set it through the general settings API.
- `GpuStart.Used` duplicates `App.GpuBackend`; the sample game logs to nowhere, so its driver line is read
  off its report instead.
- Pre-existing, found on the way and left alone: two tests outside this goal fail only under heavy load on
  this PC (an audio memory-growth bound and a glyph-atlas refill count), and
  `MomentReportingTests.Cancel_TheRequestThePressBegan_...` asserts a folder is gone where the code
  deliberately leaves a locked one. Loosening a budget is not a goal's to do.

### Check

pwsh -NoProfile -File scripts/check.ps1 -Full in this worktree: GREEN in 928.7s (build 98.5s, all
tests 824.8s, guard scan 5.4s). An earlier run was red on two load-sensitive tests outside this goal, both
of which pass on their own and in their whole assembly; progress.md records what was checked.
