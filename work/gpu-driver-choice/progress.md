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
