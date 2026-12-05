# Engine Design — v0.1 (draft for approval)

**Date:** 2026-12-04 · **Status:** draft, awaiting owner approval · **Name:** Economicon

## 1. Purpose and scope

A reusable C# / .NET 10 engine for **simulationist, menu-driven, deep strategy games**: economies, grand strategy,
colony and world simulation. The first game is TradeGame (single-player); later games will be **multiplayer**.

**In scope:** large deterministic simulations, many independent world instances per process, headless operation,
UI-heavy presentation (menus, tables, charts, map views in 2D and simple 3D), data-driven content and modding,
lockstep and server-hosted multiplayer, first-class diagnostics and automation.

**Out of scope (non-goals):** AAA rendering, action physics, skeletal animation pipelines, mobile, a visual
scene editor, VR. If a future game needs one of these, it is added as an optional module, never in the core.

**Platforms:** Windows, Linux, macOS (x64 and ARM64) from day one; Xbox, PlayStation, Switch later. Every decision
below is checked against those consoles.

## 2. Principles

1. **Simulation first, presentation second.** The sim never depends on a renderer, window, clock or UI. The renderer
   reads sim output and submits commands; nothing else.
2. **Deterministic by construction.** A run is a pure function of (content, parameters, seed, command log, engine
   version). Enforced by analyzers and tests, not by discipline alone.
3. **Everything is an instance.** No static mutable state anywhere in engine or game code. A `World` owns its clock,
   RNG, ID allocator, logger scope and metrics. Many worlds per process is the normal case (tests, sweeps, servers).
4. **One mutation path.** State changes only through systems running in a tick, driven by **commands**. The UI,
   console, bots, network peers and tests all submit commands the same way.
5. **Multiplayer is always on.** Single-player is a lockstep session with one player over a loopback transport, so
   the multiplayer path is exercised every time anyone plays or tests.
6. **Automation is a first-class user.** Every capability is reachable from the CLI with JSON output and meaningful
   exit codes, so Claude (or CI, or a script) can run, inspect, compare and debug anything without a human.
7. **NativeAOT everywhere.** Consoles forbid runtime code generation. No `Reflection.Emit`, no runtime Roslyn, no
   reflection-based serializers; source generators instead. Every assembly is `IsAotCompatible` and CI publishes AOT.
8. **Adopt and wrap.** Mature libraries for commodity work, always behind an engine interface; our own code where
   control matters (scheduler, worlds, determinism, persistence, game UI).
9. **Build the debugging tools before the features.** Hashes, replays, diffs and reports come first.

## 3. Architecture overview

```
 Games (TradeGame, ...)            ← composition roots: list modules, content, UI screens
 ─────────────────────────────────────────────────────────────────────────────
 Optional modules                  Economicon.Planet (world gen), Economicon.Economy?, ...
 ─────────────────────────────────────────────────────────────────────────────
 Presentation (client only)        Economicon.Platform  Economicon.Render  Economicon.UI  Economicon.Audio  Economicon.DevTools
 Session & network                 Economicon.Session (lockstep, loopback, server)  Economicon.Net (transports)
 ─────────────────────────────────────────────────────────────────────────────
 Simulation runtime  (headless)    Economicon.Sim: World, Tick, Schedule, Systems, Commands, State, Events
 Persistence                       Economicon.Persistence: snapshots, saves, replays, hashing, versioning
 Content                           Economicon.Content: defs database, loading, validation, mods, hot reload
 Foundation                        Economicon.Core: fixed-point & deterministic math, RNG, IDs, collections,
                                   jobs/scheduler, logging, metrics, profiling, diagnostics
 ─────────────────────────────────────────────────────────────────────────────
 Tooling                           Economicon.Cli (`econ`), Economicon.Analyzers, Economicon.Testing
```

**Dependency rule:** arrows only point down. Nothing below the line "Presentation" may reference anything above it;
this is enforced by project references *and* an architecture test. The headless stack (Core, Content, Sim,
Persistence, Session, Net) builds and runs on a server with no graphics libraries present.

## 4. Simulation runtime (Economicon.Sim)

### 4.1 World

`World` is the unit of simulation. It owns:
- **State**: registered state stores (see 4.3), the entity ID allocator, the world RNG root.
- **Clock**: `Tick` (a `long`), plus game-defined calendar mapping (e.g. 1 tick = 1 hour, or 1 day).
- **Schedule**: the ordered systems that run each tick.
- **Context services**: logger scope (`world=<id>`), metrics instruments, profiler zones, event channel.

Worlds are created by a `WorldBuilder` from a list of **modules** (4.6) and a content database. Worlds share
nothing mutable; immutable content (defs) may be shared between worlds.

### 4.2 Tick and time

- The sim advances in **fixed ticks**. A tick has no `dt` argument beyond the constant tick length.
- **Game speed** (pause, 1–5) is "ticks per wall-clock second" — a host concern, never a sim concern. Speed and pause
  changes are commands applied at a scheduled tick (identical across peers).
- Rendering runs at its own frame rate and interpolates between the last two published sim frames.
- Long-period work (monthly economy update, yearly climate) is expressed as systems with a tick interval, staggered
  deterministically to avoid spikes.

### 4.3 State model

Two storage kinds, both owned by the world, both snapshottable and hashable through one interface (`IStateStore`):

1. **Entity storage** for things that come and go (characters, caravans, buildings, markets). Candidate:
   **Friflo.Engine.ECS** (managed, AOT, multi-world, parallel queries), wrapped so iteration order is our own
   (sorted by stable entity ID). Decided by spike M1-S1 (determinism, snapshot speed, hashing); fallback is our own
   archetype tables, which strategy-game entity counts (10⁴–10⁶) make tractable.
2. **Tables / fields** for dense data: struct-of-arrays over plain arrays (grids, per-province fields, price
   matrices). This is what the V3 planet sim already uses (`ISimStateBlock`) and maps directly onto snapshots.

Rules: no object references in authoritative state (IDs only); no `Dictionary`/`HashSet` iteration in sim logic
(engine provides ordered alternatives); state is versioned and serializable via source generation.

### 4.4 Systems and the schedule

- A **system** is a stateless class with `Run(in SystemContext ctx)`; all state lives in stores.
- Systems declare **reads/writes** (stores, components). The scheduler builds a deterministic execution graph per
  phase and runs non-conflicting systems in parallel.
- Phases per tick: `ApplyCommands → PreUpdate → Update → PostUpdate → ApplyStructuralChanges → Publish`.
- Structural changes (spawn, despawn, add component) go through **command buffers**, applied at the phase boundary
  sorted by (system order, entity ID, sequence).

### 4.5 Jobs and parallelism (Economicon.Core.Jobs)

Our own scheduler over a fixed worker pool (configurable thread count, default cores − 1):
- **Fixed partitioning**: work split into chunks of constant size, never sized by core count.
- **Ordered reduction**: per-chunk partials combined in chunk order on one thread. The API makes this the easy path
  (`ParallelReduce`), and makes the unordered path impossible in sim assemblies.
- **No shared RNG**: random streams derived from (world seed, system id, entity/chunk id, tick).
- Per-world fairness: many worlds share the pool; a sweep of 32 worlds is a normal workload.
- CI proves determinism with a **thread-count sweep** (1, 2, 8, 32 threads → identical hashes).

### 4.6 Modules

`IModule.Register(ModuleBuilder b)` adds stores, systems, commands, events, def types, metrics, console commands and
inspector views. Games are composition roots that list modules. Module dependencies are explicit and ordered.
Source generators build the registration tables (no reflection scanning at startup).

### 4.7 Commands and events

- **Command**: a serializable struct `{ CommandType, PlayerId, TargetTick, Sequence, payload }`.
  Commands are validated *inside* the sim (permissions, preconditions); invalid ones become deterministic no-ops
  with a rejection event. Order within a tick: (player slot, sequence).
- **Events**: the sim publishes events (sim → presentation, sim → logs/metrics). Presentation never writes back.
- Every run records its command log, single-player included. Save = snapshot (+ log since); replay = snapshot + log.

## 5. Determinism policy

| Tier | Where | Numbers | Guarantee |
|------|-------|---------|-----------|
| **L — lockstep** | All state synchronized between peers (gameplay, economy, AI) | integers, fixed-point (`Fixed64` Q32.32, money as `long` minor units), `DMath` | bit-identical across OS, CPU (x64/ARM64), JIT vs AOT, thread count |
| **A — authority-only** | Heavy float simulations run on one machine (planet generation, offline climate) | `float`/`double`, basic ops + `DMath` transcendentals only | identical on the same binary and CPU family; results reach other peers **as snapshots**, never re-simulated |
| **P — presentation** | Rendering, UI, audio, interpolation | anything | none needed |

Enforcement (`Economicon.Analyzers`, applied to assemblies marked `[SimAssembly(Tier.L|A)]`):
- Banned: `System.Math`/`MathF` (use `DMath`), `Vector<T>` and variable-width SIMD in reductions, `Random`,
  `DateTime`, `Stopwatch`, `Environment.TickCount`, `Guid.NewGuid`, `GetHashCode()` of strings/objects in logic,
  `Dictionary`/`HashSet` enumeration, `Parallel.*`, `Task.Run`, `async`, statics with mutable state, culture-dependent
  parsing/formatting, `ReciprocalEstimate`-style approximate intrinsics.
- Tier L additionally bans `float`/`double` in state and arithmetic (allowed only in explicit conversion at the
  presentation boundary).
- Fixed-width SIMD (`Vector128/256` element-wise) is allowed with a fallback path proven equal by tests.

Verification (CI, every push): record → replay → equal hash; thread sweep; JIT vs NativeAOT; **x64 vs ARM64** (the
macOS runner is ARM64, so the OS matrix gives cross-architecture checks for free).

## 6. Persistence (Economicon.Persistence)

- **Snapshots**: each store serializes canonical bytes (blittable SoA blocks are memcpy; entities via source-generated
  MemoryPack). Chunked + compressed (zstd or LZ4). The same bytes are hashed.
- **Hashing**: xxHash3 per store per tick (debug: every tick; release: every N ticks). Hash trail kept in a ring
  buffer and written to every report.
- **Saves** = snapshot + metadata (engine version, content fingerprint, module list, format version) through
  `ISaveStore` (desktop file system; console save-data APIs later). Migration functions per format version.
- **Replays** = initial snapshot (or seed + content fingerprint) + command log + periodic checkpoint hashes.
- **Diff**: canonical dump of two snapshots to a structured diff (per store, per entity, per field).
- **Bisect**: given two divergent runs/replays, find the first tick and first store that differ.

## 7. Content (Economicon.Content)

- **Defs**: typed definition records (goods, recipes, buildings, cultures...) loaded from text files
  (JSON via System.Text.Json source generation; a friendlier format can come later). Features: inheritance
  (`parent`), cross-reference resolution to dense integer IDs, schema validation at load with file/line errors,
  load order and patching for mods.
- **Content fingerprint**: hash of all loaded defs; required to match in saves, replays and multiplayer handshakes.
- **Hot reload** (desktop dev): file watcher → reload → validate → swap the immutable defs database between ticks.
- **Modding**: data mods first (portable to consoles). Logic scripting (MoonSharp or Jint, interpreter-only, no
  reflection interop, instruction budgets) is a later, desktop-first module.

## 8. Session and networking (Economicon.Session, Economicon.Net)

- **Model**: deterministic lockstep with an authoritative relay. Clients send commands for tick T+k; the host/server
  orders them and broadcasts the turn; everyone simulates. Periodic hashes detect desync → client receives a snapshot.
- **Single-player** = the same session with a loopback transport and one player.
- **Join-in-progress / resync** = chunked snapshot download, then fast-forward through buffered turns headless.
- **Server-authoritative variant** (persistent worlds, competitive anti-cheat) = the sim runs only on the server and
  clients receive view data. Same sim code; different session type. Designed for, not built in v1.
- **Transports** behind `ITransport`: loopback (v1), LiteNetLib UDP (v1 multiplayer milestone), platform services
  (Steam, Xbox, PSN, Nintendo) behind `IPlatformServices` later.
- No rollback/prediction (menu-driven games tolerate 100–300 ms command latency); optional cosmetic "pending" overlay.

## 9. Diagnostics and developer experience

**Logging** — `Microsoft.Extensions.Logging` API with ZLogger sinks (zero-alloc, AOT). Structured JSON lines with
`world`, `tick`, `system`, `entity` context. Console output human-readable; files JSONL. Per-world scopes.

**Metrics** — `System.Diagnostics.Metrics` instruments registered by modules (tick time per system, entity counts,
game-defined series such as price index, money supply, population). Sampled per tick into an in-memory time series,
written to the run report, viewable live (dev UI plots) and exportable (OpenTelemetry on desktop/server).

**Profiling** — `using var _ = Profiler.Zone("name")` zones compiled out of retail. Backends: Chrome-trace JSON
(viewable in Perfetto, parseable by scripts) and Tracy (desktop dev).

**Assertions and invariants** — modules register invariants (money conserved, no negative stock, no NaN); checked
every N ticks in debug/test runs, failures produce a failure bundle.

**The `econ` CLI** — one binary, every verb has `--json` output and documented exit codes (0 ok, 1 assertion/test
failure, 2 usage error, 3 engine error):

| Verb | Purpose |
|------|---------|
| `econ run <scenario>` | Run a scenario (content, modules, seed, scripted commands, ticks, assertions) → `report.json` |
| `econ sweep <scenario> --seeds a..b` | Many worlds in parallel (one process), aggregated report |
| `econ replay <replay>` | Re-run a replay, verify checkpoint hashes |
| `econ diff <snapA> <snapB>` | Structured state diff |
| `econ bisect <runA> <runB>` | First divergent tick and store |
| `econ bench <suite>` | Benchmarks vs stored baselines, fails on regression budget |
| `econ inspect <snapshot> <query>` | Query state offline |
| `econ serve` | Run a world with a **local control API** (JSON-RPC over localhost/named pipe, off by default): step, query, snapshot, set tunable, submit command, screenshot |
| `econ content validate` | Load and validate all defs/mods |
| `econ help --json` | Self-describing command and schema list |

**Run artifacts** — every run writes `runs/<id>/`: `report.json` (pass/fail, assertions, timings per system,
metrics summary, hash trail, errors with tick/system), `log.jsonl`, optional `trace.json`, optional snapshots.
On any failure: a **failure bundle** (replay + snapshot before failure + last log lines + hash trail) reproducible
with one command.

**In-game dev tools** (desktop dev builds, Hexa.NET.ImGui): console (same command registry as the CLI), world
inspector (entities, stores, defs), metric plots (ImPlot), profiler view, tunables panel, time controls, replay
scrubber.

**Tunables** — typed, ranged, registered by modules; changes at runtime are commands (so replays stay faithful).

## 10. Presentation

- **Platform (Economicon.Platform)**: SDL3 via ppy/SDL3-CS — window, input (keyboard, mouse, gamepad), audio, storage.
  SDL3 is the only layer with documented ports for all three consoles.
- **Rendering (Economicon.Render)**: `IRenderer` with a deliberately small model — textured quads/sprites, instanced
  meshes, lines, text, render targets, simple materials. First backend: **SDL_gpu** (D3D12, Vulkan, Metal; Xbox and
  Switch backends exist; PlayStation unverified). Shaders in HLSL, precompiled per platform with SDL_shadercross.
  GPU compute is optional (desktop extras like map overlays), never required. **Offscreen rendering** for headless
  screenshots in tests/CI.
- **Game UI (Economicon.UI)**: our own retained UI — layout (flex-like), widgets (text, buttons, lists, tables, tabs,
  tooltips, charts), themes, data binding via source-generated view models, keyboard/gamepad navigation (consoles),
  localization hooks. Strategy games live or die on UI; this is where we want full control.
- **Text**: FontStashSharp (pure C#) first; HarfBuzz shaping when localization needs complex scripts.
- **Audio (Economicon.Audio)**: SDL3 audio behind `IAudio`; revisit (FAudio, miniaudio) when needs grow.

## 11. Library choices

| Need | Choice | Wrapped by | Notes |
|------|--------|-----------|-------|
| Window/input/audio/storage | SDL3 (ppy/SDL3-CS) | Economicon.Platform | console ports under NDA |
| GPU | SDL_gpu | IRenderer | spike first; FNA3D as alternate backend if needed |
| Entity storage | Friflo.Engine.ECS (pending spike) | IStateStore | own archetype tables as fallback |
| Serialization | MemoryPack (binary), System.Text.Json source-gen (text) | Economicon.Persistence / Content | no reflection modes |
| Compression | zstd or LZ4 (to pick in M2) | Economicon.Persistence | |
| Hashing | System.IO.Hashing xxHash3 | Economicon.Core | |
| Logging | MEL + ZLogger | Economicon.Core.Diagnostics | |
| Metrics | System.Diagnostics.Metrics | Economicon.Core.Diagnostics | |
| Profiling | own zones → Chrome trace; Tracy (dev) | Economicon.Core.Diagnostics | |
| Dev UI | Hexa.NET.ImGui (+ImPlot) | Economicon.DevTools | dev builds only |
| Text | FontStashSharp | Economicon.UI | |
| Networking | LiteNetLib | ITransport | Steamworks.NET in a PC-only platform-services module |
| Tests | NUnit (keep), Verify, BenchmarkDotNet | Economicon.Testing | revisit TUnit if test time hurts |

Every dependency must pass a NativeAOT publish with trim warnings as errors before adoption.

## 12. Repository and build

- Projects under `src/` per section 3; tests per project under `tests/`; `samples/` holds small sample games that
  exercise the engine (the first one is the acceptance test for the core).
- `Economicon.Analyzers` (Roslyn analyzers + source generators) ships with the engine and runs in every build.
- **CI (GitHub Actions)**: build + tests on Windows, Linux, macOS-ARM64; NativeAOT publish + determinism scenario on
  each; cross-platform hash comparison job; benchmark job with regression budget (nightly).
- Warnings are errors; nullable on; `IsAotCompatible` on every library.
- **License:** AGPL-3.0-only with a CLA for outside contributions (owner keeps the right to dual-license and to
  ship closed/console builds). Dependencies must be AGPL-compatible.
- The existing `Economicon.WorldSim` placeholder becomes the optional module **Economicon.Planet** when the V3 port begins
  (after the core milestones), so the core stays game-agnostic.

## 13. Milestones

Each milestone ends with tests, CLI coverage, docs and a progress-log entry. No rendering before M4.

| # | Milestone | Delivers | Acceptance |
|---|-----------|----------|-----------|
| **M0** | Foundations | Project layout, CI matrix (3 OS, AOT publish), `Economicon.Analyzers` with the first banned-API rules, `SimAssembly` tiers, logging/metrics/profiler skeleton | CI green on 3 OS; a banned call fails the build |
| **M1** | Core sim runtime | `Fixed64` + `DMath`, counter-based RNG, IDs, World/WorldBuilder, modules, schedule + phases, job scheduler with ordered reductions, state stores, command buffers, per-store hashing. Spike S1: Friflo vs own tables | 1/2/8/32-thread hash equality; 64 worlds in one process; cross-arch equal hashes in CI |
| **M2** | Commands, persistence, tooling | Commands + validation, loopback session, command log, snapshots, saves, replays, diff, bisect, invariants, `econ run/sweep/replay/diff/bisect/inspect`, report.json, failure bundles | Record→replay hash equality; a seeded desync is bisected to the right tick/store automatically |
| **M3** | Content | Defs database, validation with file/line errors, inheritance, mods load order/patching, fingerprint, hot reload, `econ content validate` | Sample content round-trips; broken refs fail with precise errors |
| **M4** | Platform & rendering | SDL3 window/input, SDL_gpu renderer (quads, instanced meshes, text), offscreen screenshots, ImGui dev overlay (console, inspector, plots), `econ serve` control API | Sample renders on 3 OS; Claude can step a running instance and take screenshots via the API |
| **M5** | Game UI | Retained UI framework, themes, data binding, tables/charts, gamepad navigation | A menu-heavy sample screen built entirely from engine UI |
| **M6** | Multiplayer | LiteNetLib transport, lockstep relay host, join-in-progress, desync detection + resync, speed/pause voting | 4 headless clients + server soak for 1M ticks with zero desyncs; injected desync detected and recovered |
| **M7** | Sample game | A small trading/strategy sample using every subsystem (the engine's integration test) | Playable on 3 OS; soak bots pass invariants |

After M3 the TradeGame planet port can start in parallel as the `Economicon.Planet` module (tier A), since it only needs
M1–M3.

## 14. Risks

1. **PlayStation graphics path unverified** (no public SDL_gpu PlayStation backend). Mitigation: thin `IRenderer`;
   console backends are NDA work regardless; FNA3D spike as an alternative.
2. **.NET 10 NativeAOT on console toolchains unverified** (public material cites .NET 7/8). Mitigation: keep AOT
   publish green on desktop; confirm with platform holders when a developer account exists.
3. **ECS determinism** not guaranteed by any library. Mitigation: M1 spike with hash tests; own tables as fallback.
4. **Single-maintainer dependencies** (SDL3-CS, Friflo, MemoryPack, FontStashSharp, Hexa.NET.ImGui). Mitigation:
   wrappers; we can fork or replace any one without touching game code.
5. **Fixed-point ergonomics and performance** for game logic. Mitigation: `Fixed64` with operators, tests, and
   benchmarks in M1; tier A exists for float-heavy simulations.
6. **Scope creep** — the classic custom-engine failure. Mitigation: milestone gates, sample game as the only
   consumer until M7, no editor, no feature without a consumer.
7. **SDL_gpu from C# is lightly trodden** (no C# compute samples found). Mitigation: M4 starts with a spike.

## 15. Open questions for the owner

1. ~~CI cost~~ — decided 2026-12-04: the engine repo is public, so the full 3-OS matrix runs on every push for free.
2. ~~Engine name~~ — decided 2026-12-04: **Economicon**.
3. **Planet sim placement**: confirm it becomes the optional `Economicon.Planet` module (reusable by future games) rather
   than living in the TradeGame repo.

## 16. Research basis

Three research passes on 2026-12-04 (library ecosystem incl. console viability; multiplayer and determinism;
sim-engine architecture and dev tooling). Key sources: Factorio FFF-47/70/76/188/215/302/415 (lockstep, desyncs,
CRC), "1500 Archers on a 28.8" (AoE lockstep), Gaffer on Games "Floating Point Determinism", Microsoft Learn
`Math.Sin` (CRT-dependent results), Photon Quantum fixed-point docs, Unity Burst deterministic float mode, FNA
"FNA on Consoles" (NativeAOT on Xbox/Switch), MonoGame console docs (no runtime codegen on consoles), SDL3 wiki
(GPU backends; Switch, PS5, GDK READMEs), GitHub release data for every library in section 11.
