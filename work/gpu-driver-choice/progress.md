# Progress

## Planned 7 tasks (2026-12-26)

The goal's seven *Done when* items are the outcomes, copied verbatim into plan.json.

**Order.** T1 settles the one unknown goal.md names - whether SDL's own backend selection already covers a
backend that is present but fails to create a device - before anything is built on it, and gives the list of
drivers the system offers that both the fallback order and the saved setting need. T2 builds the fallback and
the record of what was tried; T3 puts the environment, the player's choice and the platform default in order
and is small enough for the same session to take after T2. T4 carries the choice and the record through the
host and into the log, T5 makes it a saved setting, T6 makes it readable as JSON with no window, and T7 walks
the whole path a player's choice takes and checks the game repo against this worktree.

**Dependency.** goal.md starts this goal after `m4-d3d12-frame-budget` reaches `main`. Its work is on `main`
(`src/Economicon.Cli/PressResponses.cs` is there), and its summary records the four host rows and the drawn
rows holding 13.9 ms on Direct3D 12, so the Windows default stays Direct3D 12 and nothing goes back to the
owner before the work starts.

**Measurements.** goal.md asks for start-up time for a normal start and for a fallback. That is start-up work,
not a per-tick or per-frame path, so it is measured and recorded in this file in T2 rather than becoming a
bench scenario with a baseline: the bench suites measure per-frame budgets (`src/Economicon.Cli/
PresentationSuite.Host.cs`) and nothing in this goal runs on a frame.

**Files an agent changes with a reason.** T1 and T4 add lines to the declared public API files
(`src/Economicon.Platform/PublicAPI.Unshipped.txt`, `src/Economicon.Host/PublicAPI.Unshipped.txt`). No process
file is touched by any task.

**Assumptions logged at planning:** A1 (the order of precedence and the split between the strict driver
argument and the player's choice) and A2 (the setting's id and file). No question is parked.

## 2026-12-26: T1, what SDL falls back over by itself, and the drivers this system offers

`App.GpuDrivers` is a new static read: SDL's names for the GPU backends the SDL in use was built with, in the
order SDL itself tries them, as an `ImmutableArray<string>` (the type `PlayerSettings.DeclareChoice` already
takes for a choice setting's options, which T5 hands it). It is static because SDL answers out of a table it
compiled in and starts nothing to do it - the record below has the source and the proof.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 172.4s`, 31 of 40 test projects, with one
note (below). New tests, both in `tests/Economicon.Platform.Tests/GpuDriversTests.cs`, in a fixture that starts
nothing:
`GpuDrivers_WithNoAppStarted_AreTheBackendsSdlCompiledInForThisSystem` (the whole list, in order, against
`SdlGpu.BackendsOfThisSystem`) and `GpuDrivers_ReadASecondTime_AreTheSameNamesInTheSameOrder`. The first
catches a read that drops or reorders a backend, or picks up one SDL has no backend for; the second catches a
read that is not repeatable, which a setting's option list has to be.

**Looked at** (`tmp/t1/look`, a throwaway program on the public API, run as a fresh process whose first
statement is the read): the list is read with SDL never started and no device created, which the shared test
host cannot prove because another fixture may already have started SDL.

```
SDL running before the read: False
drivers: [direct3d12, vulkan] (2)
SDL running after the read:  False
second read equal and in order: True
SDL version: 3.5.0 (SDL-3.5.0-ea7a2da)
```

`econ` reports nothing about the GPU driver yet (`econ diag` carries no SDL or GPU row), so T6 is where this
becomes JSON with no window; the test output line (`GPU drivers: direct3d12, vulkan`) and the program above are
what was looked at here.

### Decision: which driver failure does SDL's own backend selection already cover? (T1, 2026-12-26)

**The question.** goal.md, *Why*, leaves one unknown: "SDL's own pick may already cover a backend that is
missing; whether it covers one that is present but fails to create a device is not established." Everything in
T2 depends on the answer - a fallback SDL already does must not be rebuilt.

**Options:**
- **Reuse SDL's selection for both failures** (nothing to build in T2): the source shows this is not what SDL
  does. `SDL_GPUSelectBackend` returns the *first* backend whose `PrepareDriver` succeeds, and
  `SDL_CreateGPUDeviceWithProperties` then calls `CreateDevice` on that one backend once. When `CreateDevice`
  returns NULL the function returns NULL; no other backend is tried.
- **Reuse SDL's selection for the missing backend, build the fallback over a failed device** (chosen): SDL's
  loop already skips a backend whose `PrepareDriver` fails and goes on to the next, so a backend that is not
  there, or whose libraries do not load, costs nothing to handle. Only the device-creation failure needs the
  engine to try the next driver.

**What SDL does, from the source of the exact SDL in use** (3.5.0, revision `ea7a2da`, which `App.SdlVersion`
reports and the run above prints), `src/gpu/SDL_gpu.c` at that commit:

```c
    for (i = 0; backends[i]; i += 1) {
        if (backends[i]->PrepareDriver(_this, props)) {
            return backends[i];
        }
    }

    SDL_SetError("No supported SDL_GPU backend found!");
    return NULL;
```

```c
    selectedBackend = SDL_GPUSelectBackend(props);
    if (selectedBackend != NULL) {
        SDL_DebugLogBackend("gpu", selectedBackend->name);
        ...
        result = selectedBackend->CreateDevice(debug_mode, preferLowPower, props);
        if (result != NULL) {
            result->backend = selectedBackend->name;
```

So: **covered by SDL** - a backend that cannot prepare (absent, or its libraries do not load): the loop moves
to the next entry of `backends[]`. **Not covered by SDL** - a backend that prepares and then fails to create a
device: `result` stays NULL and the call fails, with no second backend tried. That is the fallback T2 builds.

Three more facts the same source settles, which T2 and T3 build on:

- `SDL_GetNumGPUDrivers` returns `SDL_arraysize(backends) - 1` and `SDL_GetGPUDriver(index)` returns
  `backends[index]->name`. Neither calls `PrepareDriver`, and neither checks `SDL_Init` or any subsystem, so
  the list is every compiled-in backend, including one that would fail to prepare here, and it is a static
  read. That is why `App.GpuDrivers` is static rather than a member of `App`, and the program above confirms
  it on this PC.
- `SDL_GPUSupportsShaderFormats` and `SDL_GPUSupportsProperties` are *not* static reads: both are
  `SDL_GPUSelectBackend(props) != NULL`, which fails with "Video subsystem not initialized" when `_this` is
  NULL. A "would this backend prepare?" question therefore needs SDL started, while the list of names does
  not.
- A named driver is matched with `SDL_strcasecmp` against `backends[i]->name`, the `SDL_HINT_GPU_DRIVER` hint
  wins over the name given in the properties, and a name no backend has, or one whose backend will not
  prepare, gives `"SDL_HINT_GPU_DRIVER %s unsupported!"`. With no backend at all the error is
  `"No supported SDL_GPU backend found!"`. Both match what `work/m4-gpu-spike/progress.md` saw on this PC, so
  nothing there is retested.

`backends[]` at this commit, in order, which is the order SDL tries and the order `App.GpuDrivers` returns:

```c
static const SDL_GPUBootstrap *backends[] = {
#ifdef SDL_GPU_PRIVATE
    &PrivateGPUDriver,
#endif
#ifdef SDL_GPU_METAL
    &MetalDriver,
#endif
#ifdef SDL_GPU_D3D12
    &D3D12Driver,
#endif
#ifdef SDL_GPU_VULKAN
    &VulkanDriver,
#endif
    NULL
};
```

Which of those a build compiles comes from `CMakeLists.txt` at the same commit: Direct3D 12 when `dxgi1_6.h`
is found (Windows), Vulkan wherever SDL has a video driver it supports (Windows, Linux, macOS - `SDL_VULKAN`
defaults on), Metal on Apple only, and `SDL_GPU_PRIVATE` is set by no public build. That gives
direct3d12 then vulkan on Windows, vulkan on Linux, metal then vulkan on macOS, which is what
`SdlGpu.BackendsOfThisSystem` holds. The Windows row is confirmed by the run above; the Linux rows rest on the
CMake source until the goal's pull request runs CI, which is where this test project meets Linux x64 and ARM64
(no CI run starts on a pushed branch). macOS never runs this test project, so its row is source only
(`.github/ci-machines.ps1`, `.github/macos-gate.slnf`).

**Sources** (all opened in this session; the SDL that the repo loads is pinned to this revision):
- https://raw.githubusercontent.com/libsdl-org/SDL/ea7a2da/src/gpu/SDL_gpu.c - the selection loop, the single
  `CreateDevice` call, `SDL_GetNumGPUDrivers`, `SDL_GetGPUDriver`, `SDL_GPUSupportsShaderFormats`,
  `SDL_GPUSupportsProperties`, `backends[]` and the error strings quoted above.
- https://raw.githubusercontent.com/libsdl-org/SDL/ea7a2da/CMakeLists.txt and
  https://raw.githubusercontent.com/libsdl-org/SDL/ea7a2da/cmake/sdlchecks.cmake - which backends a default
  build compiles per platform.
- https://raw.githubusercontent.com/libsdl-org/SDL/main/src/gpu/SDL_gpu.c - read first and kept only as a
  check that the pinned revision is not an outlier: the selection, the enumeration and the error strings are
  identical on `main`, which additionally has a WebGPU entry in `backends[]`.
- The run of `tmp/t1/look` above, on this PC.

No experiment was needed to settle the control flow: the source states it. The failure SDL does not cover is
what T2 proves by test.

**Notes for review.** `src/Economicon.Platform/PublicAPI.Unshipped.txt` changed: one line for the new
`App.GpuDrivers`, the public read T5's setting and T6's report need.

**Follow-ups noticed.** None. (`SdlGpu.Backends`, the older test helper, now sits beside
`SdlGpu.BackendsOfThisSystem`; both are used - the first by the tests that check which backend a device got,
the second by the list test - so neither is dead.)

## 2026-12-26: T2, falling back over a driver that will not start, and the record of every driver tried

`GpuStart` (`src/Economicon.Platform/GpuStart.cs`) holds the record of how a run reached its GPU device: every
`GpuDriverAttempt` (driver, and the reason SDL gave when no device came of it) in the order it was asked for,
the driver the device runs on, the driver asked for first and whether the start fell back. `App` builds it and
offers it as `App.GpuStart`, and the GPU half of `App` moved to `src/Economicon.Platform/App.GpuDevice.cs` (a
partial, as `Mixer.Music.cs` and `DrivenTicks.Screenshots.cs` are) because the walk pushed `App.cs` past the
guard's 400-line limit.

With nothing named, the start now walks `GpuStart.OrderOn`: direct3d12 then vulkan on Windows, and nothing at
all on every other platform, where naming none leaves SDL's own pick - Linux and macOS keep the driver they
have (goal.md, *Done when*). A driver named outright through `App`'s existing `gpuDriver` argument still
measures that driver or throws, untouched (questions.md A1). SDL's own `SDL_GPU_DRIVER` environment variable
still comes first: when it names a driver the engine names none of its own over it, so the gate, the benchmarks
and the render smoke program keep forcing a backend.

**Evidence.** `GREEN in 167.9s` (build 54.7s, fast tests 108.2s, guard scan 5.0s), and
`Economicon.Platform.Tests` 144 passed. The new tests:
`GpuStartTests.Walk_WhenTheFirstDriverCannotCreateADevice_AsksForTheNextAndKeepsTheReasonTheFirstGave`,
`Walk_WhenNoDriverWorks_KeepsEveryDriverAndItsReasonInTheOrderTheyWereTried`,
`Walk_OverSdlsOwnPick_AsksForNoDriverByName`, `OrderOn_Windows_NamesDirect3D12FirstAndVulkanAfterIt`,
`OrderOn_AnythingOtherThanWindows_NamesNoDriverSoSdlsOwnPickStands` (linux, osx, freebsd),
`OrderOnThisSystem_IsTheOrderForThePlatformTheTestsRunOn`,
`NoDriverStarted_NamesEveryDriverTriedInOrderWithTheReasonItFailed` and its SDL's-own-pick case,
`AskedFor_IsTheFirstDriverTheWalkAskedSdlFor`, `FellBack_WhenTheFirstDriverAskedForWorked_IsFalse`; and against
real SDL, `AppLifetimeTests.Create_WithNoDriverNamed_UsesTheFirstDriverTheEngineNamesAndRecordsNoFallback`,
`Create_WhenADriverCannotPrepare_FallsBackToTheNextAndKeepsTheReasonSdlGave`,
`Create_WhenNoDriverStarts_ThrowsNamingEveryDriverTriedAndLeavesSdlShutDown` and
`Create_WhenSdlsEnvironmentVariableNamesADriver_LeavesThatDriverToSdlRatherThanNamingItsOwn`.

**A bug the real-SDL test caught.** Falling back from a named driver to SDL's own pick left the earlier name in
SDL's overriding hint, so SDL kept failing on the driver that had already failed. The walk now resets
`SDL_HINT_GPU_DRIVER` before an attempt that names nothing, which puts the hint back to what SDL's environment
variable says (`src/Economicon.Platform/App.GpuDevice.cs`, `AskSdlForADevice`). The production order never
mixes a name and no name, so nothing shipped was wrong, but the engine would have needed this the moment it
did.

**What I looked at besides the tests.** `dotnet run --project src/Economicon.RenderSmoke` - a real window, real
drawing, `runs/render-smoke/report.json` reporting `"gpuBackend": "direct3d12"` on the RTX 3090 with every
pixel check passed, so the default start still lands where the owner chose after the walk replaced the single
attempt. `econ info --json` and `econ diag` create no GPU device, so the record reaches the CLI in T6.

### Decision: how a driver that prepares and then fails to create a device is simulated (T2, 2026-12-26)
**Options:**
- *A delegate seam at SDL's device creation, with the test project given the assembly's internals.* The walk
  takes "ask SDL for a device on this driver, and tell me why not"; a test hands it a function that fails for
  the driver it names. The code-quality rule names a delegate as the seam for a single boundary, and the tests
  rule allows a fake at a true boundary, which SDL is. Every other source project in the repo already grants
  its own test project `InternalsVisibleTo` (`Economicon.Audio`, `Economicon.Core`, `Economicon.Host` and the
  rest); `Economicon.Platform` was the one that did not.
- *A hint or environment variable the engine reads that makes a named driver fail.* Tests the real path end to
  end, but it is a backdoor in shipped code whose only caller is a test, which the tests rule forbids outright
  ("do not special-case test inputs in production code").
- *Find a machine state that makes a real backend prepare and then fail.* No knob does it on demand: SDL
  checks shader formats and the backend's libraries during selection, so everything reachable from outside
  fails at *prepare*, which is the case SDL already covers (T1).
**Sources:** the T1 decision record above, from SDL's own `src/gpu/SDL_gpu.c` at the pinned revision, which
shows the single `CreateDevice` call that no second backend follows; `.claude/rules/code-quality.md` ("use a
delegate for a single seam") and `.claude/rules/tests.md` (fakes at true boundaries, no test backdoors);
`grep InternalsVisibleTo src/**/*.csproj` in this worktree for the repo's own practice.
**Chosen:** the first. `GpuStart.Walk` takes the order and a `Func<string?, string?>`, and
`Economicon.Platform.Tests` sees the assembly's internals, which also lets an `App` be built over a given order
so the fallback is proven against real SDL as well as against the fake - that pair is what caught the leftover
hint above. The public surface grows by the record alone (`GpuStart`, `GpuDriverAttempt`, `App.GpuStart`),
which T4, T5 and T6 need anyway; the order and the walk stay internal.

**Start-up time on this PC** (AMD Ryzen 9 9950X3D, 31 GB, RTX 3090, Windows 11; two Claude sessions, Windows
Terminal, Explorer and a compiler server running, CPU about 11% at the time), three runs each after a warm-up,
measured with a throwaway timing test that created and disposed an `App`:

| Start | Runs |
|-------|------|
| A normal start (direct3d12, one driver asked for) | 263.8, 252.1, 256.6 ms |
| A start that falls back once (a driver SDL cannot prepare, then a device) | 256.1, 252.0, 257.3 ms |

A fallback over a driver SDL cannot prepare costs nothing a run would notice: the failed attempt is a string
comparison against SDL's table, and the two sets of runs overlap. The timing file was deleted after the
measurement rather than committed, so no test was removed from the suite.

**Notes for review.** `src/Economicon.Platform/PublicAPI.Unshipped.txt`: twenty lines for `GpuStart`,
`GpuDriverAttempt` and `App.GpuStart`, the record T4 logs, T5 reads and T6 prints as JSON.

**Follow-ups noticed.** `GpuStart.Used` repeats what `App.GpuBackend` already says; once T4 carries the record
through `GameHost` and T6 prints it, one of the two may be worth dropping. Not done here: `App.GpuBackend` is
public API several benchmarks and the CLI read.

## 2026-12-26: T3, the environment first, the player's choice next, and an unknown name reported clearly

`GpuStart.OrderFor` is the one place the precedence lives: SDL's own `SDL_GPU_DRIVER` environment variable
stands alone with nothing behind it, so a measured run gets the backend it named or no device at all; a
player's choice is asked for first with the platform's own order behind it, so a choice this system cannot
start never keeps the game from starting; and with neither, the platform's order stands as T2 left it. `App`
takes the choice as `chosenGpuDriver`, separate from the existing `gpuDriver`, which still measures that driver
or throws (questions.md A1) and whose three tests are untouched. `GpuStart.AskedForByTheEnvironment` says which
of the two asked.

A chosen driver that is also the platform's own is asked for once, not twice: SDL compares driver names without
regard to case (`SDL_strcasecmp` in `SDL_gpu.c`, T1's sources), so the order behind the choice drops it the same
way.

**Evidence.** `GREEN in 224.4s` (build 93.7s, fast tests 123.9s, guard scan 6.7s), and
`Economicon.Platform.Tests` 153 passed. The precedence tests:
`GpuStartTests.OrderFor_WhenTheEnvironmentNamesADriver_AsksForThatOneAndNothingBehindIt`,
`OrderFor_WithAPlayersChoiceThePlatformDoesNotName_AsksForItFirstAndKeepsThePlatformOrderBehindIt`,
`OrderFor_WithAPlayersChoiceThePlatformAlsoNames_AsksForItOnlyOnceAndFirst` (vulkan, VULKAN),
`OrderFor_WithAPlayersChoiceWhereThePlatformNamesNone_KeepsSdlsOwnPickBehindIt`,
`OrderFor_WithNothingChosenAndNothingInTheEnvironment_IsThePlatformsOwnOrder`; and against real SDL,
`AppLifetimeTests.Create_WhenSdlsEnvironmentVariableNamesADriver_UsesItWhateverThePlayerChoseAndSaysSoInTheRecord`,
`Create_WhenSdlsEnvironmentVariableNamesADriverThatCannotStart_DoesNotFallBackToThePlayersChoice`,
`Create_WithAChosenDriverThisSystemOffers_UsesItAndSaysTheEnvironmentDidNotAskForIt` and
`Create_WithAChosenDriverThisSystemDoesNotOffer_StartsOnAnotherAndNamesTheUnknownOne`.

**What I looked at besides the tests.** `SDL_GPU_DRIVER=vulkan dotnet run --project src/Economicon.RenderSmoke`
- a real window and real drawing - wrote `"gpuBackend": "vulkan"` to `runs/render-smoke/report.json` with no
failed pixel check, against `"gpuBackend": "direct3d12"` from the same program with the variable unset. The gate
and the benchmarks force a backend exactly that way, so the override they rely on still reaches a running
program and not only a test.

Two choices worth a line, neither with a trade-off to weigh. *The environment's driver is named outright rather
than left for SDL to read*: it is the same driver either way, and naming it is what lets the record say what was
asked for in the one field `AskedFor`, so the record needs no second place to keep a name. The T2 test that
covered this was renamed accordingly
(`..._LeavesThatDriverToSdlRatherThanNamingItsOwn` to `..._DoesNotFallBackToThePlayersChoice`) and now also
passes a choice, because the behaviour it guards is the one T3 added. *Naming both `gpuDriver` and
`chosenGpuDriver` uses the strict one*, documented on the parameter: nothing in the engine or a game passes
both, and a benchmark's named backend must win over whatever a player happens to have chosen.

**Notes for review.** `src/Economicon.Platform/PublicAPI.Unshipped.txt`: the constructor's new
`chosenGpuDriver` parameter and `GpuStart.AskedForByTheEnvironment`, both of which T4 hands through `GameHost`.

**Follow-ups noticed.** None.

## 2026-12-26: T4, the choice and the record through GameHost, and the start-up in the log

`GameHost` takes the player's choice as a last optional `chosenGpuDriver` and hands it to the `App` it builds,
surfaces the record as `GameHost.GpuStart` and the drivers this system offers as the static
`GameHost.GpuDrivers`, and writes one line of its own log when the device is up:

```
GPU device on direct3d12, asked for direct3d12
GPU device on direct3d12, asked for no-such-driver, after no-such-driver failed: SDL_HINT_GPU_DRIVER no-such-driver unsupported!
```

The line is written before the renderer rather than beside "Host started": a driver that comes up and then
misbehaves breaks the renderer first, and the log of such a run still has to say which driver it was.
`GpuDrivers` is static because a game picks the driver before any host exists, which is also what T5 needs.

**Evidence.** `GREEN in 162.1s` (build 46.7s, fast tests 109.7s, guard scan 5.6s). Five tests in
`GameHostTests.GpuDriver.cs`: `GpuDrivers_ReadThroughTheHost_AreTheOnesSdlOffers`,
`GameHost_WithAChosenGpuDriverThisSystemOffers_ComesUpOnItAndLogsWhatItAskedForAndUsed`,
`GameHost_WithAChosenGpuDriverThisSystemDoesNotOffer_StartsOnAnotherAndLogsTheFallback` and
`GameHost_WithNoChosenGpuDriver_StillLogsTheDriverItCameUpOn`. Each was seen red before it was green: with the
choice not handed to the `App`, the "does not offer" test fails; with the asked-for driver and the fallback
taken out of the template, all three log tests fail. Every existing host test is untouched and green, which is
how a host built with no choice is shown to come up as it did before.

**What I looked at besides the tests.** `dotnet run --project src/Economicon.RenderSmoke -- --host`, a real
program that builds a `GameHost`, draws and writes this log to standard output:
`"message":"GPU device on direct3d12, asked for direct3d12"`, and
`"message":"GPU device on vulkan, asked for vulkan"` with `SDL_GPU_DRIVER=vulkan` in the shell. So the line
reaches a running game's log and not only a test's stream.

**How the chosen driver is proven, and why not by driving a host onto Vulkan.** The task's wording asks for a
host driven onto vulkan. Hard-coding vulkan would fail on CI: the hosted Windows runner has no GPU and no
Vulkan driver installed (`.github/workflows/ci.yml` installs Mesa's software Vulkan on Linux alone), so the
host there would fall back to Direct3D 12 and the test would be red for the machine and not for the code.
Instead the two tests together prove the same thing on every machine: the chosen driver is `App.GpuDrivers[0]`
in one, which the host must come up on, and a name SDL has no backend for in the other, where `AskedFor` can
only read `no-such-driver` if the choice reached SDL through the host - the test that goes red when the
handover is removed, on Windows and on Linux alike. Driving a host onto Vulkan by hand is covered by the
RenderSmoke run above.

**A choice worth a line.** *`GameHost.GpuStart` is not nullable* though `App.GpuStart` is: every host creates a
GPU device, so the record is always there, and a nullable property would make every caller - the CLI in T6
among them - check for a null that cannot happen. Cheap to reverse if a host without a device ever exists.

**Notes for review.** `src/Economicon.Host/PublicAPI.Unshipped.txt`: three lines, for the constructor's new
`chosenGpuDriver` parameter, `GameHost.GpuStart` and `GameHost.GpuDrivers`, which are what acceptance asks a
game to reach the choice and the record through. `src/Economicon.Platform/PublicAPI.Unshipped.txt` is T2's and
T3's note, already given its reason above.

Also in this change, forced by the build: the constructor's two display-scale checks moved into
`CheckTheDisplayScale`, because three more lines put the constructor one line over the 50-line limit
(MA0051). A pure move, no behaviour changed.

**Follow-ups noticed.** The test helpers that read and set SDL's own copy of `SDL_GPU_DRIVER` now exist twice,
in `AppLifetimeTests` and in `GameHostTests.GpuDriver.cs`. Ten lines in two test projects that cannot see each
other's internals; worth linking into one file if a third suite needs them.

## 2026-12-26: T5, the graphics driver as a saved setting

`GpuDriverSetting` (src/Economicon.Platform) declares `economicon:gpu-driver` as a choice over
`automatic` and every driver `App.GpuDrivers` offers, at `SettingEffect.AtTheNextStart`, and answers
`Chosen`: SDL's name for the driver the player picked, or null where they left it to the system, which is
exactly what `GameHost`'s `chosenGpuDriver` takes. It stands apart from `EngineSettings` because that one is
built from a host's displays and this choice has to be in hand before the host exists. `econ settings`
declares it beside the screenless engine settings, so the verb lists, reads, sets and resets it like the rest
and writes it to the player's own file.

**Evidence.** `GREEN in 164.0s` (build 56.8s, fast tests 101.6s, guard scan 5.6s). Seven tests in
`GpuDriverSettingTests`: `Declare_OverAFreshRegistry_OffersEveryDriverThisSystemHasBehindTheSystemsOwnPick`,
`TheSystemsOwnPick_AmongTheDriversSdlOffers_IsNoDriversOwnName`,
`Declare_WhereNothingCanNameADriver_StandsAloneAtTheSystemsOwnPick`,
`Set_ToADriverThisSystemOffers_IsHandedToTheHostAndSaysItActsAtTheNextStart`,
`Declare_ThenAFileHoldingADriverThisSystemOffers_HandsThatDriverToTheHost`,
`Declare_ThenAFileHoldingADriverThisSystemDoesNotOffer_StaysAtTheSystemsOwnPickAndSaysWhyOnce` and
`Declare_BeforeAHostExists_HasTheChoiceInHandAndLeavesTheEnginesOwnSettingsDeclarable`, which is the order a
game follows: no App and no SDL running, the choice read, then the engine's own settings declared beside it
over the same registry. The red was seen twice: first as a missing type, then by mutation - with `Chosen`
handing back the option as it stands and the effect left at `AtOnce`, three of the six tests then written
failed, and both lines are needed to pass them.

Two tests in `SettingsCommandTests` cover the verb
(`SettingsSet_OnTheGraphicsDriver_WritesItToThePlayersFileAndReadsItBackAtTheNextStart`,
`SettingsReset_OnTheGraphicsDriver_PutsItBackToTheSystemsOwnPick`), and the listing tests now assert the
driver's options and its effect in the JSON and in the line a person reads.

**The same state hash.** `FloorSettingsTests.Advance_TwoRunsOfOneWorldWhosePlayerSettingsDiffer_GivesTheSameStateHash`
now sets the graphics driver too, so two runs of one world whose driver choice differs are compared at the
same tick. That the choice reaches no save, replay or content fingerprint is structural rather than asserted
per setting: it lives in `PlayerSettings`, which `PresentationArchitectureTests.ThePlayerSettingsRegistry_LivesInAPresentationAssembly`
pins to a presentation assembly, and `HeadlessOrSimulationProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother`
holds persistence, the session and content unable to reference it at all.

**A bug the task found.** `econ` has to run where SDL will not load at all
(`Economicon.Cli.WithoutSdl.Tests.SettingsList_WithSdlUnloadable_ListsTheSettingsAWindowIsNotNeededFor`), and
the first version of the declaration read `App.GpuDrivers` itself, which ended `econ settings list` there with
a missing-library failure - the existing test caught it. The drivers are now handed in (questions.md A4), the
CLI answers for the machine with no SDL, and that test asserts the driver choice is listed there too.

**What I looked at besides the tests.** `econ settings` over a folder of its own, on this PC:
`settings list --json` wrote
`{"id":"economicon:gpu-driver","kind":"Choice","takesEffect":"AtTheNextStart","value":0,...,"options":["automatic","direct3d12","vulkan"],"chosenOption":"automatic","defaultOption":"automatic"}`
beside the other two settings (`"total":3`); `settings set --id economicon:gpu-driver --value vulkan` answered
`"chosenOption":"vulkan","saved":true` and left `"economicon:gpu-driver": "vulkan"` in the player's
`settings.json`; `settings read` without `--json` wrote
`economicon:gpu-driver: vulkan (one of automatic, direct3d12, vulkan, default automatic, in force at the next
start)`; and a set to `opengl` was refused with
`not one of its options (automatic, direct3d12, vulkan)`. So an agent sees the options, the effect and the
saved choice with no window at all.

**Decisions.** Both are assumptions for the owner's list: questions.md A3 (the `automatic` option and why the
default is not simply the first driver) and A4 (the drivers handed to the declaration rather than read inside
it). One routine choice besides: *the served run (`econ serve`) does not declare the driver*, because it
creates no GPU device and its sets reach no file, so the setting would answer about nothing there; `econ
settings`, over a real player folder, is what the acceptance names.

**Notes for review.** `src/Economicon.Platform/PublicAPI.Unshipped.txt`: five lines for `GpuDriverSetting`,
which is the setting this task declares and what a game reads the choice through.
`src/Economicon.Host/PublicAPI.Unshipped.txt` is T4's note, already given its reason above.

**Follow-ups noticed.** Nothing in the engine reads the setting into a host yet; that is T7's walk, which also
takes the choice through `IdleGame`'s own `PlayerChoices`.

## 2026-12-26: T6, the driver asked for, the driver used and every fallback as JSON from the CLI

`econ info --gpu` creates a graphics device through the same public path a game's host takes - no window, no
frame drawn - and answers with `GpuStartReport`: the drivers this system offers, the driver asked for,
whether SDL's own variable asked for it, the driver the device runs on, the device's own name, whether the
start fell back, and every driver tried in order with the reason each one failed. `--driver <name>` names the
driver it asks for first, exactly as a player's choice is asked for, so the fallback a choice this system
cannot start takes is visible from the CLI and not only from a test. With `--json` it is one line of JSON;
without, four lines for a person. Which surface carries it is questions.md A5.

**Evidence.** `GREEN in 72.8s` (build 5.3s, fast tests 62.7s, guard scan 4.8s), 16 of 40 test projects, with
the fast-test time limit judged (other programs used 8% of this PC). Three tests off a real start-up in
`Economicon.Cli.Rendering.Tests.InfoGpuTests`, which is where a GPU device exists on every OS the gate runs:
`InfoGpu_AsJson_NamesTheDriverAskedForTheDeviceItGotAndTheDriversThisSystemOffers`,
`InfoGpu_WithADriverThisSystemDoesNotOffer_StartsOnAnotherAndSaysWhyThatOneFailed` and
`InfoGpu_WithoutJson_WritesTheSameFallbackAsTextForAPerson`. The first catches a report that drops or
reorders the offered drivers, names a driver the device does not run on, or claims a fallback where one
driver answered; the second catches a chosen driver that keeps the start from happening at all, or a fallback
whose record does not say why the first driver failed; the third catches a text form that leaves the reason
out, which is all a person with no window would have. `Economicon.Cli.WithoutSdl.Tests.
InfoGpu_WithSdlUnloadable_SaysSoAndLeavesAnEngineError` covers the machine whose driver will not load at all;
it was seen red by mutation (narrowing the catch to `PlatformException` fails it), and `econ info` and
`econ info --json` still run there as before. Two usage cases were added to
`InfoCommandTests.Info_WithAnArgumentItDoesNotKnow_ExitsTwo_AndNamesIt` (`--driver` with no `--gpu` to ask it
of, and `--driver` with no name), because the verb now parses its options in a loop rather than matching the
whole line.

**What I looked at besides the tests**, on this PC, through the built binary:

- `econ info --gpu --json`:
  `{"drivers":["direct3d12","vulkan"],"askedFor":"direct3d12","askedForByTheEnvironment":false,"used":"direct3d12","device":"NVIDIA GeForce RTX 3090","fellBack":false,"tried":[{"driver":"direct3d12","failure":null}]}`
- the same without `--json`: `GPU device on direct3d12 (NVIDIA GeForce RTX 3090)` / `Asked for direct3d12` /
  `This system offers: direct3d12, vulkan`
- `econ info --gpu --driver no-such-driver --json`: `"askedFor":"no-such-driver"`, `"fellBack":true`,
  `"used":"direct3d12"`, and
  `"tried":[{"driver":"no-such-driver","failure":"SDL_HINT_GPU_DRIVER no-such-driver unsupported!"},{"driver":"direct3d12","failure":null}]`;
  as text, the same with the line `Fell back over no-such-driver: SDL_HINT_GPU_DRIVER no-such-driver unsupported!`
- `econ info --gpu --driver vulkan --json`: `"used":"vulkan"` on the same device, so a choice this system does
  offer is honoured
- `SDL_GPU_DRIVER=vulkan econ info --gpu --json`: `"askedForByTheEnvironment":true`, `"used":"vulkan"`
- `econ help` prints `econ info [--json] [--gpu] [--driver <name>]` with a line for each option and the three
  exit codes.

**Decisions.** questions.md A5 records which surface carries the report. Two routine choices besides. *The
report carries the device's own name beside the driver*: the three reports that already name a backend name
the device too (`HostLoad`, `FrameLoad`, `HeaviestWorldLoad`), and it is the line that tells an agent which
GPU answered. *A start with no device at all leaves an engine error (3) rather than throwing*: `econ info
--gpu` is the command whoever has a broken driver runs, so it has to answer rather than end in a stack trace;
the exception's message, which already names every driver tried and why, is what it writes.

**One test change with a reason.** The ten lines that read and set SDL's own copy of `SDL_GPU_DRIVER` stood
in `AppLifetimeTests` and `GameHostTests.GpuDriver.cs` - the follow-up T4 noted, "worth linking into one file
if a third suite needs them". A third suite needs them: the exit-code table has to reach the engine error, and
the only way a machine whose SDL works gives no device is SDL's own variable naming a driver no backend has,
which stands alone with nothing behind it to fall back to. They are now one file,
`tests/Economicon.Platform.Tests/SdlEnvironment.cs`, linked into `Economicon.Host.Tests` and
`Economicon.Cli.Tests` the way those projects already link shared fixtures; the two private copies are gone
and every call site reads as it did (`using static`). `EveryExitCodeTests` gains the row that reaches
`info 3`, which is what the table demands of every code a verb declares.

**Notes for review.** This task added none. The two public API notes the check still lists are T4's and T5's,
each given its reason in those entries.

**Follow-ups noticed.** `econ info --gpu` on a machine where no driver starts writes the error and the exit
code but not the offered drivers, which only the successful answer carries; `econ settings list --json` names
them with no device at all, so nothing is unreachable, but one answer carrying both would save an agent a
second command.

## 2026-12-26: T7, the whole path a player's choice takes, and the game repo green

The sample game now reaches the setting the engine declares: `PlayerChoices` declares the graphics driver
over its own registry beside the window mode, the interface scale and the window size, and `IdleGameRun`
hands `PlayerChoices.GpuDriver` to its `GameHost` as the chosen driver. The drivers are handed to
`PlayerChoices` by the program (`GameHost.GpuDrivers`) rather than read inside it, as questions.md A4 settled
for the declaration itself. Nothing else about the game changed: a player who chose no driver gets exactly
the start they got before.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 992.6s` (build 84.2s, all tests
903.2s, guard scan 5.2s) in this worktree. The game repo, unchanged and on `main`, built against this
worktree: with the `EngineRoot` environment variable set to this worktree's folder, this worktree's
`scripts/check.ps1 -Full` was run from `../tradegame-game` and gave `GREEN in 13.4s` (build 8.1s, all tests
5.1s, guard scan 0.1s). Its `src/Game/obj/project.assets.json` names
`economicon--gpu-driver-choice/src/Economicon.Core/Economicon.Core.csproj`, so it really did build against
this branch, and `git status` in that repo is still clean.

New tests, three in `tests/IdleGame.Rendering.Tests/TheGraphicsDriverAPlayerChoseTests.cs`, each over a
player folder of its own holding a settings file that names a driver and a command line that names none:

- `AStartOverASettingsFileNamingADriverThisSystemOffers_ComesUpOnThatDriver` follows the chain to the device
  for the driver SDL itself tries first, which is the one a machine that can draw at all comes up on. It
  catches a run that reads the saved choice and then opens its device without it, and a chosen driver that
  keeps the game from starting.
- `AStartOverASettingsFileNamingADriver_AsksSdlForItBeforeThePlatformsOwnOrder` names the last driver the
  system offers, which the platform's own order does not put first, so it catches the choice being dropped on
  a machine whose default already is the first driver - which is this PC. Seen red by mutation (handing
  `IdleGameRun`'s host no chosen driver fails it, `AskedFor` direct3d12 against vulkan) while the other two
  stayed green, which is why it is there. What the device ends up on is left to the machine: a system may
  name a driver it cannot create a device on, and that fallback is T2's and T6's ground.
- `AStartOverASettingsFileNamingADriverThisSystemDoesNotOffer_StillComesUpAndSaysOnWhat` catches a saved
  choice from another machine keeping the game from starting, and a run that writes the player's unreadable
  file away without keeping it aside.

Two in `tests/IdleGame.Presentation.Tests/PlayerChoicesTests.cs` over two driver names no SDL build has, so a
declaration that read this machine's drivers instead of the ones handed to it could not pass:
`GpuDriver_OfAFreshRegistry_IsNoDriverAtAll` and
`GpuDriver_AfterASecondRegistryReadsWhatTheFirstChose_IsTheDriverTheFirstLeft`.

**What I looked at besides the tests.** The game itself, built in Release and run for 12 ticks three times
over three player folders, each time reading `gpuBackend` out of the report it writes with `--report`:

- no settings file at all: `"gpuBackend":"direct3d12"`, the platform's own first driver
- a file holding `{"economicon:gpu-driver": "vulkan"}`: `"gpuBackend":"vulkan"`, and the report's render row
  `{"backend":"vulkan","device":"NVIDIA GeForce RTX 3090"}` - the choice reached the device from the file and
  from nowhere else, since the line named no driver
- a file holding `"metal"`, which this machine does not offer: the run still came up, on
  `"gpuBackend":"direct3d12"`, the file was left holding `metal` and a `settings.json.unreadable` copy sat
  beside it, so the player's own choice is kept for the machine that can honour it
- `econ settings list --json` over that same folder: `"chosenOption":"automatic"` with
  `"options":["automatic","direct3d12","vulkan"]`, which is how an agent sees that the saved `metal` did not
  take

**One thing the walk established.** A saved choice naming a driver this system does not offer never reaches
SDL at all: the registry refuses a value that is no option, so the run comes down the platform's own order
with nothing tried twice. The fallback the host does over a chosen driver therefore serves the other case -
a driver this system offers but cannot create a device on, which is what a driver update or a removed GPU
leaves behind - and that case is covered by `GpuStartTests` and by `econ info --gpu --driver`.

**One test change with a reason.** The test that holds the whole declared list,
`PlayerChoices_OverAFreshRegistry_DeclareTheWindowSizeTheModeAndTheScaleAndNoDisplay`, is renamed to
`...DeclareTheWindowSizeTheModeTheScaleAndTheDriverAndNoDisplay` and now expects the fourth ID: the task
changes exactly that behaviour.

**Notes for review.** `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: two lines, the constructor's
new parameter and the `GpuDriver` read, which is how the game hands the choice to its host. The renamed test
above is the second note. The two engine public API notes the check still lists are T4's and T5's, each given
its reason in those entries.

**The full check was red once before it was green.** The first run failed on
`Economicon.Moments.Tests.MomentReportingTests.Cancel_TheRequestThePressBegan_PublishesNothingAndLetsAnotherPressThrough`
inside the nested gate the public API quality test runs: `Directory.Exists` of the cancelled report's folder
was still true. Nothing in this goal touches moment reports; the test passed on its own in Release
(`--filter FullyQualifiedName~Cancel_TheRequestThePressBegan`, 1 passed) and the whole full check passed on
the next run. `MomentReport.Remove` (src/Economicon.Reports/MomentReport.cs:202-218) deliberately swallows
`IOException` and leaves a folder somebody is holding where it is, while the test asserts the folder is gone
whatever happened, so the assertion is unreliable on a loaded Windows PC, which a gate nested inside a gate
is. Left as a follow-up rather than touched: it is another goal's test, and loosening it is not this goal's
to do.

**Follow-ups noticed.** The unreliable moment-report assertion above. The sample game writes its log to
`Stream.Null`, so the one line the host writes about the driver it came up on cannot be read off a run of
that game; its report's `gpuBackend` and render row are what an agent reads instead, which is why the looking
above went through the report.

## Adversary round 1 (2026-12-26)

**Verdict: SHIP.** No blocking findings: every *Done when* item met, nothing the adversary could break. It
reviewed commit `15df1477` and ran the fast check green in its own worktree (`GREEN in 422.8s`, 31 of 40 test
projects, the same four notes for review, each with its reason above), plus the slow and rendering tests of
what this goal changed in Release: `Economicon.Platform.Tests` slow tier 13 passed, the `GameHost` driver
tests 4 passed, `InfoGpuTests` 3 passed, `TheGraphicsDriverAPlayerChoseTests` 3 passed.

**Probes that held**, worth keeping for whoever touches this next: three mutations were killed (precedence
reversed, the `SDL_ResetHint` of the driver hint dropped, the sample game handing its host no chosen driver);
the environment really beats a player's choice on real SDL; a start where no driver works leaves exit 3 with
every driver named and SDL shut down; `--driver ""` and `--driver DIRECT3D12` both behave (the second asks
once, nothing tried twice); two 200-tick Release runs of the sample game differing only by a chosen driver in
a settings file came up on `direct3d12` and `vulkan` and gave identical simulation readings; a saved `metal`
leaves `chosenOption: automatic` with the file kept aside; start-up measured at twenty times the order tested
here allocates 880 B to 7.1 KB and touches no frame or tick path; no guardrail is crossed.

**Risks it named, none blocking.** (1) The one failure SDL does not cover - a backend that prepares and then
fails to create a device - is proven through the `GpuStart.Walk` seam, while the `App`-level composition is
proven with a driver that fails at *prepare*; no knob makes a real backend fail at device creation on demand,
which is what the T2 decision record argues from SDL's own source and the adversary agreed with. (2) Only
Windows was exercised; "Linux and macOS keep their current drivers" rests on `GpuStart.OrderOn` returning
`[null]` for every non-Windows platform, unit-tested over linux/osx/freebsd but not run there. (3) On a
machine where SDL will not load, `econ settings` declares the driver with `automatic` as its only option, so a
saved `vulkan` is refused and the next `set` drops it from the live file while the `.unreadable` copy keeps
it - the engine's existing rule for any refused value, to which this goal adds one new way in.

**Follow-ups from the round** (none is a *Done when* item and none is reached by what this goal built, so none
became a task):

- `econ info --gpu --driver --json` takes `--json` as the driver name and prints text; it does say
  `Asked for --json`, and no verb in this CLI rejects an option-looking value.
- The rewritten option loop accepts repeats (`--json --json`, `--gpu --gpu`, `--driver a --driver b`) where
  the old whole-line match made a repeated option a usage error. The loosening is this goal's; nothing depends
  on the stricter reading, so it is listed rather than fixed in a review session.
- `GameHost.GpuStart => _app.GpuStart!` is non-nullable, so a host later built with `createGpuDevice: false`
  would throw rather than answer null. Unreachable today: `createGpuDevice` is an `App` option the CLI uses
  directly and every `GameHost` creates a device.
- The host's one log line names the driver asked for, the driver used and the fallback reasons but not the
  drivers this system offers (plan.json T3's wording asked for both, goal.md does not; both are in
  `econ info --gpu --json` and `econ settings list --json`).
- `GpuStart.OrderOn` hard-codes `[direct3d12, vulkan]` for Windows, so a third Windows backend in a later SDL
  is reachable only through the player setting until that one line changes.
- `GpuDriverSetting` exposes only `Chosen`, so an M5 settings screen would set it through
  `PlayerSettings.SetChoice` rather than through the type, unlike `PlayerChoices.ChooseTheNextWindowMode()`.
- `SDL_GPU_DRIVER=` (empty) reads oddly in the error text; the behaviour is unchanged from before this goal.
- `econ settings` passes no logger to `SettingsFile`, so the "not one of its options" reason is written
  nowhere a CLI user sees. Pre-existing for every setting.
- `GpuStart.Used` duplicates `App.GpuBackend`, and the sample game logs to `Stream.Null`: both already above.

**Nothing was disagreed with.**

## Finish: the full check at review time (2026-12-26)

`pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree: **`GREEN in 928.7s`** (build 98.5s, all
tests 824.8s, guard scan 5.4s), with the same four notes for review, each given its reason in the task entries
above.

**It was red on the run before, on two tests outside this goal.** The first run (`RED in 1,165.8s`) failed on
`Economicon.Audio.Tests.MixerMusicTests.Render_OverSeveralMinutesOfALoopingTrack_HoldsOnlyItsBuffersHoweverLongItPlays`
(2,075,312 bytes of growth against a 262,144 bound) and
`Economicon.Cli.Rendering.Tests.TextLoadRefillTests.RunTick_WithGlyphsItsAtlasCannotHold_StillDrawsTheOnesItHas`
(0 glyphs drawn). Neither is this goal's: the diff touches no file in `Economicon.Audio` and nothing in the
text or glyph path. Both were checked rather than assumed:

- each passes alone in Release (`TextLoadRefill...` 1 passed, `MixerMusic...` 1 passed);
- the whole `Economicon.Cli.Rendering.Tests` assembly passes, all 116, which rules out the one theory that
  would have made it this goal's - that the new `InfoGpuTests` in that same assembly leaves SDL or a GPU
  device behind for the glyph test to trip over;
- the run that failed had four other agent sessions building and testing on this PC beside it (three peer
  sessions plus this goal's own adversary in its own worktree), and the clean re-run is green.

So both are load-sensitive assertions in code this goal does not touch, of the same kind as the
`MomentReportingTests.Cancel_TheRequestThePressBegan_...` flake recorded in the T7 entry. Left alone and
listed as a follow-up: they are other goals' tests, and loosening a bound is not a goal's to do.
