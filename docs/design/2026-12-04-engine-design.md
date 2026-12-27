# Engine Design — v1.0

**Date:** 2026-12-04 · **Status:** approved by the owner 2026-12-05 · **Name:** Economicon

Changing this document is an owner decision. Goals check themselves against it.

## 1. Purpose and scope

A reusable C# / .NET 10 engine for **simulationist, menu-driven, deep strategy games**: economies, grand strategy,
colony and world simulation. The first game is TradeGame (single-player); later games will be **multiplayer**.

**In scope:** large deterministic simulations, many independent world instances per process, headless operation,
UI-heavy presentation (menus, tables, charts, map views in 2D and 3D), data-driven content and modding,
lockstep multiplayer, first-class diagnostics and automation.

**Moddability:** a core ethos of the engine and of every game built on it (principle 3). Every feature is
designed so that a mod can reach it, from the first version of that feature.

**3D scope:** modest but real, and aimed at two uses. First, **simulation views**: planets and globes, terrain
and maps drawn from sim data (large generated meshes, data-driven colouring and overlays). Second, **"2.5D"**:
scenes that are built in 3D to get depth, lighting, shadows and parallax, but present to the player as 2D (fixed
or orthographic cameras, sprites and flat meshes placed in 3D space). The renderer is designed from the start for
both: meshes with simple materials, perspective and orthographic cameras, direct lighting (a sun plus a limited
number of local lights), shadow maps, and simple animation (keyframed transforms, sprite sheets, shader-driven
motion). Character rigs and skeletal skinning are the least likely need: not ruled out by the design, but nothing
is built for them until a game asks. All of this is built when a game first needs it; the renderer interface,
asset formats and frame structure must never rule it out (section 10).

**Multiplayer scope:** the engine must never block multiplayer, so lockstep is designed in from the start and
every milestone is tested against it (principle 6). Whether a game is multiplayer is the game's choice: TradeGame
is single-player for certain and may ship code that could not run in lockstep; the engine stays multiplayer-ready
regardless. A server-authoritative session type (the sim runs only on the server) is designed for but built after
v1 (section 8).

**Out of scope (non-goals):** AAA rendering (global illumination, large streaming worlds, film-quality materials),
action physics, complex animation pipelines (blend trees, inverse kinematics, retargeting), consoles, mobile, a
visual scene editor, VR. If a future game needs one of these, it is added as an optional module, never in the core.

**Platforms:** PC: Windows, Linux and macOS from day one. Tested in CI on every pull request: Windows x64,
Linux x64, Linux ARM64. Tested every night: macOS ARM64 (owner, 2026-12-23: hosted Macs are
scarce and held every merge up). Expected to work but untested until CI covers them: Windows ARM64, macOS x64.

**Consoles are not a goal.** These are mouse-and-keyboard games with deep menus. No decision is made for a
console, no work is deferred for one, and agents do not weigh console support. Three habits that cost little now
keep a port possible if that ever changes: all platform access goes through `Economicon.Platform` (SDL3), the
code stays AOT-compatible (principle 8), and content stays in data.

## 2. Principles

1. **Simulation first, presentation second.** The sim never depends on a renderer, window, clock or UI. The renderer
   reads sim output and submits commands; nothing else.
2. **Deterministic by construction.** A run is a pure function of (content, parameters, seed, command log, engine
   version). For tier L state that holds bit for bit on every machine. A world that runs tier A (floating-point)
   systems reproduces only on the same binary and CPU family (section 5). Enforced by analyzers and tests, not by
   discipline alone.
3. **Moddable from the ground up.** Every game on this engine is meant to be deeply moddable, and a feature a mod
   cannot reach is unfinished. A game is engine modules plus content packs, and **the base game is the first
   pack**, loaded through exactly the path a mod uses. Everything a modder would want to change is data with a
   stable namespaced ID (defs, tunables, text, UI layout, art), and mods can add, patch, replace and remove any of
   it. Game logic is registered through the same public module API a mod would use. Moddability comes from keeping
   content in data and reusing the engine's registries, not from speculative hooks. Mod logic is rules in data on every
   platform and C# modules (section 7.1).
4. **Everything is an instance.** No static mutable state in the headless stack (Core, Content, Sim, Persistence,
   Session, Net) or in game simulation code. A `World` owns its clock, RNG, ID allocator, logger scope and metrics.
   Many worlds per process is the normal case (tests, sweeps, servers). Presentation wraps libraries with
   process-global state (SDL); it holds their handles in one explicit `App` instance and adds no statics of
   its own.
5. **One mutation path.** State changes only through systems running in a tick, driven by **commands**. The UI,
   console, bots, network peers, mods and tests all submit commands the same way.
6. **Multiplayer-ready engine, opt-in per game.** Every world runs inside a session, so single-player is a
   one-player session over a loopback transport and the command path is exercised every time anyone plays or
   tests. The engine's own samples and tests are tier L, and from M2 CI runs each sample scenario as two or more
   in-process peers and compares hashes, so a change that would block multiplayer fails at the milestone that
   makes it. A game may declare itself single-machine (tier A systems in its tick, as TradeGame does); the engine
   then refuses to start a multi-peer session for that world instead of letting it desync.
7. **Automation is a first-class user.** Every capability is reachable from the CLI with JSON output and meaningful
   exit codes, so Claude (or CI, or a script) can run, inspect, compare and debug anything without a human. Claude
   must be able to see whatever a human developer can see: state, metrics, logs, the UI and the screen. A feature
   whose state an agent cannot inspect is unfinished (section 9).
8. **AOT-compatible code, cheaply.** Consoles are not a goal (section 1), but one habit costs little now and would
   be expensive to retrofit: no `Reflection.Emit`, no runtime Roslyn, no reflection-based serializers (source
   generators instead), and every assembly `IsAotCompatible`, so the build flags code that could not be compiled
   ahead of time. One CI job publishes with NativeAOT and compares its hashes with the JIT build. The game itself
   ships on the regular .NET runtime so that it can load C# mod assemblies (section 7.1); that mod loader is the
   one place that loads code at run time.
9. **Build it ourselves; adopt only for particularly complex work.** The default is our own code on .NET's own
   libraries. An outside library is adopted only where the work is particularly complex and already well solved
   (the platform layer, the GPU abstraction, font rasterization), and it goes behind an engine interface so it can
   be replaced. Anything we can build without much struggle, we build (section 11). The other exception is
   security: where a mistake becomes a vulnerability (encryption, authentication, online services), we use .NET's
   own or a proven third-party implementation, never our own.
10. **Build the debugging tools before the features.** Hashes, replays, diffs and reports come first.
11. **Fast and smooth, always.** Performance is a requirement of every feature, not a later pass: the frame never
    waits for the sim, nothing allocates per tick or per frame, heavy work runs in the background, and every
    feature states a budget and proves it with a test (section 9).

## 3. Architecture overview

```
 Games and mods                    ← a game is a composition root (modules, UI screens) plus content packs;
                                     a mod is more packs and modules, loaded the same way
 ─────────────────────────────────────────────────────────────────────────────
 Optional modules                  reusable feature modules, added only when a second game needs them
 ─────────────────────────────────────────────────────────────────────────────
 Presentation (client only)        Economicon.Platform  Economicon.Render  Economicon.UI  Economicon.Audio  Economicon.DevTools
 ─────────────────────────────────────────────────────────────────────────────
 Session              (headless)   Economicon.Session: lockstep, loopback, server
 Network                           Economicon.Net: transports
 Persistence                       Economicon.Persistence: snapshots, saves, replays, hash trail, versioning
 Simulation runtime                Economicon.Sim: World, Tick, Schedule, Systems, Commands, State, Events
 Content                           Economicon.Content: packs (base game and mods), defs database, loading,
                                   validation, hot reload
 Foundation                        Economicon.Core: fixed-point & deterministic math, RNG, IDs, collections,
                                   jobs/scheduler, logging, metrics, profiling, diagnostics
 ─────────────────────────────────────────────────────────────────────────────
 Tooling                           Economicon.Cli (`econ`), Economicon.Analyzers, Economicon.Testing
```

**Dependency rule:** a project may reference only projects in rows below its own. The headless stack, bottom to
top, is Core → Content → Sim → Persistence → Net → Session; nothing in it may reference Presentation. This is
enforced by project references *and* an architecture test. The headless stack builds and runs on a server with no
graphics libraries present.

**Projects appear when needed.** The diagram is the target, not the starting scaffold: each project is created by
the milestone that first puts code in it (section 13).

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
- **The frame never waits for the sim.** The sim runs on its own threads and rendering runs at its own frame
  rate. At each tick boundary the sim publishes the data that open views have subscribed to into
  presentation-owned buffers: a short, bounded copy, never the whole state. Rendering and UI read only those
  buffers. A slow tick slows game time; it never drops a frame. Things that visibly move between ticks (units on
  a map) opt into interpolation by publishing their previous value too.
- **Heavy one-off work never runs inside a tick or a frame.** World generation, large pathfinding batches,
  autosaves and loading run as background jobs with progress reporting.
- Long-period work (monthly economy update, yearly climate) is expressed as systems with a tick interval, staggered
  deterministically to avoid spikes.

### 4.3 State model

Two storage kinds, both owned by the world, both snapshottable and hashable through one interface (`IStateStore`):

1. **Entity storage** for things that come and go (characters, caravans, buildings, markets): our own archetype
   tables, iterated in stable entity ID order. Strategy-game entity counts (10⁴–10⁶) make this tractable, and
   owning it gives us deterministic order, snapshots and hashing without wrapping someone else's storage.
2. **Tables / fields** for dense data: struct-of-arrays over plain arrays (grids, per-province fields, price
   matrices). This is what the V3 planet sim already uses (`ISimStateBlock`) and maps directly onto snapshots.

Rules: no object references in authoritative state (IDs only); no `Dictionary`/`HashSet` iteration in sim logic
(engine provides ordered alternatives); state is versioned and serializable via source generation.

State refers to content by dense integer ID, and those integers change when the pack list changes. Every snapshot
therefore carries the table that maps them back to `pack:name` strings, so a save can be remapped after a mod is
added or removed (section 6). A C# mod adds state by registering stores like any
module; whether data-only mods get per-entity variables is decided with the rules layer (7.1).

### 4.4 Systems and the schedule

- A **system** is a stateless class with `Run(in SystemContext ctx)`; all state lives in stores. Each system has
  a stable ID (`pack:name`).
- **Order is open to modules and mods.** A system names its phase and may declare before/after constraints on
  other systems' IDs. Within a phase the order is a deterministic sort of those constraints with ties broken by
  ID, so a module or mod inserts a system without editing a list. A cycle is a load error.
- Systems run one after another; parallelism lives inside a system (4.5). Systems declare **reads/writes**
  (stores, components), and debug and test runs fail a system that touches a store it did not declare. That
  keeps the option of running non-conflicting systems in parallel later, if a benchmark shows the need.
- Phases per tick: `ApplyCommands → PreUpdate → Update → PostUpdate → ApplyStructuralChanges → Publish`
  (`Publish` sends events out, samples metrics and takes hashes).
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

Every module has a stable ID, a version and declared dependencies on other modules by ID. The module list with
versions is part of the content fingerprint (section 7), so saves, replays and sessions record exactly which
logic they were made with. A mod that carries logic is a module like any other, loaded as described in 7.1.

### 4.7 Actions, commands and events

- **Action**: a validated state change (buy, build, set a policy). Validation lives *inside* the sim
  (permissions, preconditions) and is the same whoever acts.
- **Command**: an action arriving from outside the sim: a player, the console, a script, a network peer, a test.
  A serializable struct `{ CommandType, PlayerId, TargetTick, Sequence, payload }`. An invalid command becomes a
  deterministic no-op with a rejection event. Order within a tick: (player slot, sequence).
- **AI acts without commands.** AI systems run inside the sim and call the same action code directly. Their
  choices are deterministic, so a replay regenerates them and they are never logged. A game whose NPCs use the
  same mechanics as the player gets that without a logged command per NPC per tick.
- **Sim events**: systems publish events (building completed, contract broken) that later systems read in the
  same tick, in a deterministic order (publishing system's order, then sequence). They let modules and mods
  react to each other without referencing each other.
- **Outbound events**: what presentation, logs and metrics receive at `Publish`. Presentation never writes back.
- Every run records its command log, single-player included. Save = snapshot (+ log since); replay = snapshot + log.

## 5. Determinism policy

| Tier | Where | Numbers | Guarantee |
|------|-------|---------|-----------|
| **L — lockstep** | State that must match on every machine: all engine samples, and the gameplay, economy and AI of any multiplayer game | `long` integers for counts and for money in minor units; fixed-point `Fixed64` (Q32.32) for prices, rates and ratios; `DMath` | bit-identical across OS, CPU (x64/ARM64), JIT vs AOT, thread count |
| **A — authority** | Float-heavy simulations (planet generation, climate) | `float`/`double`, basic ops + `DMath` transcendentals only | identical across runs, thread counts and record/replay on the same binary and CPU family; not promised across platforms |
| **P — presentation** | Rendering, UI, audio, interpolation | anything | none needed |

**Two ways to use tier A.** In a game that is or may become multiplayer, tier A code runs on one machine (the
authority) and its results reach tier L state and other peers **as snapshots**, never by re-simulation. In a
single-machine game (TradeGame), tier A systems may run live in the tick; that world cannot join a multi-peer
session (principle 6), and its replays are only promised to verify on the platform that recorded them.

**Numbers in tier L.** `Fixed64` Q32.32 holds about ±2.1 billion, too small for aggregate quantities (a world
population, an empire's output). Counts and money are therefore `long` integers, and `Fixed64` is for prices,
rates and ratios. Overflow is an invariant failure in debug and test runs, never a silent wrap. M1 proves the
choice with economy-scale tests before anything is built on it.

**Enforcement** applies to assemblies that set `<EconomiconSimTier>` (L or A) in their project file; the build
stamps the tier on the assembly as `[SimAssembly]` so the engine can read it at run time. What catches what:
- **Build error today** (banned symbols, `quality/BannedSymbols.Sim.txt`): `System.Math`/`MathF` (use `DMath`),
  `Vector<T>`, `Random`, `DateTime.Now` and the other wall clocks, `Stopwatch`, `Environment.TickCount` and
  `ProcessorCount`, `Guid.NewGuid`, `Parallel.*`, `Task.Run`, `ThreadLocal<T>`, `Console`.
- **Custom analyzers, due in M1** (`Economicon.Analyzers`): `float`/`double` in tier L state and arithmetic
  (allowed only in explicit conversion at the presentation boundary), enumeration of `Dictionary`/`HashSet`,
  statics with mutable state, `async` in sim code, `GetHashCode()` of strings/objects in logic, culture-dependent
  parsing/formatting. Until each analyzer exists, its rule is enforced by review (`.claude/rules/determinism.md`).
- **Review and tests only**: `ReciprocalEstimate`-style approximate intrinsics, variable-width SIMD in
  reductions, and fixed-width SIMD (`Vector128/256` element-wise), which is allowed only with a fallback path
  proven equal by tests.

Mod logic is bound by the tier of the state it touches: rules in data are evaluated in tier L arithmetic, and a C#
mod module declares its tier and builds with the same analyzers (7.1).

Verification (CI, every pull request): record → replay → equal hash; thread sweep; JIT vs NativeAOT; **x64 vs ARM64** (the
matrix has a Linux ARM64 runner on every pull request and the ARM64 Mac every night). Tier A is also compared across
the matrix as a report, not a gate: if x64 and ARM64 agree in practice, single-machine games get cross-platform
replays for free, and we learn it early.

## 6. Persistence (Economicon.Persistence)

- **Snapshots**: each store serializes canonical bytes (blittable SoA blocks are memcpy; everything else through our own
  source-generated binary writers). Chunked + compressed with .NET's built-in compression (Brotli or Deflate,
  picked by benchmark in M2). The same bytes are hashed. A snapshot copies the stores at a
  tick boundary; compression and writing happen off the sim thread, so an autosave does not stall a large world.
- **Hashing**: xxHash3 per store. Each store has a hash interval (default every tick in debug, every N ticks in
  release), and a store no system has written since its last hash (known from the declared writes, 4.4) is not
  rehashed, so large slow-changing stores such as planet grids stay cheap. The hash trail is kept in a ring buffer
  and written to every report.
- **Saves** = snapshot + metadata (engine version, content fingerprint, pack list and module list with versions,
  the ID table from 4.3, format version) written to the file system.
- **Saves outlive updates; replays do not.** A save keeps loading after an engine or game update, through
  migration functions per format version. A replay is valid only on the engine version and content fingerprint
  that recorded it.
- **Loading with a different pack list**: content IDs are remapped through the save's ID table. If the save refers
  to content from a pack that is no longer loaded, the load is refused with a list of exactly what is missing.
  Loading anyway and dropping the orphaned content is each game's decision, not an engine default.
- **Replays** = initial snapshot (or seed + content fingerprint) + command log + periodic checkpoint hashes.
- **Diff**: canonical dump of two snapshots to a structured diff (per store, per entity, per field), with content
  shown by `pack:name`.
- **Bisect**: given two divergent runs/replays, find the first tick and first store that differ.

## 7. Content and mods (Economicon.Content)

- **Packs**: all content arrives in packs, and the base game is the first one. A pack is a folder or archive of
  defs, text, UI layouts, art and audio, with a manifest: ID, version, dependencies on other packs, compatible
  game versions, and whether it carries code. A file in a later pack overrides the same ID in an earlier one.
- **Defs**: typed definition records (goods, recipes, buildings, cultures...) loaded from JSON (System.Text.Json
  source generation), with comments and trailing commas allowed because modders edit these files by hand.
  Features: inheritance (`parent`), cross-reference resolution to dense integer IDs, schema validation at load
  with pack, file and line in every error.
- **Patching**: a pack can add, replace, patch (field-level merge) and remove any def. Load order follows declared
  dependencies, with ties broken by pack ID; a player-chosen order overrides it.
- **Content fingerprint**: hash of all loaded content that affects the sim, the pack list and load order, and the
  module list with versions. Required to match in saves, replays and multiplayer handshakes.
- **Hot reload**: file watcher → reload → validate → swap the immutable defs database between ticks. Available in
  desktop release builds too, as a mod-development mode.
- **Schema export**: `econ content schema` writes a JSON Schema for every def type, generated from the same
  source as the loader, so modders get editor autocomplete and reference documentation.

### 7.1 Mod logic

Two layers, and no embedded script interpreter:

1. **Rules in data.** A small declarative layer in packs: conditions, effects, modifiers and
   formulas, evaluated deterministically by the engine in tier L arithmetic. The base game authors its own content
   in it, so it is as capable as the game needs. It needs no code, is safe to share, and works in multiplayer. Its first version is
   scoped by the M3 goal from what the base game needs, and it grows by need, not ahead of it. Whether data-only
   mods get per-entity variables is decided there.
2. **C# mod modules.** The game runs on the regular .NET runtime and loads mod assemblies through a mod
   loader. A mod module uses the same public module API as the game (4.6): it can register
   stores, systems, commands, events, def types and UI.

Consequences:
- **Mod code is not sandboxed.** It runs with the game's permissions, as in other moddable C# games. The manifest
  says whether a pack carries code, and the game shows it to the player.
- **Mod code obeys the determinism policy.** A mod module declares its tier to register systems and is built with
  the engine's analyzers and banned-symbol list, shipped as a package. A tier A mod makes the world
  single-machine (principle 6). The assembly's hash is part of the fingerprint.
- **A script interpreter (Lua, JavaScript) was rejected.** Every engine feature would need a second binding,
  which breaks "one path for the game and for mods"; interpreters are slow for per-tick work; and Lua numbers are
  floats.

## 8. Session and networking (Economicon.Session, Economicon.Net)

- **Model**: deterministic lockstep with an authoritative relay. Clients send commands for tick T+k; the host/server
  orders them and broadcasts the turn; everyone simulates. Periodic hashes detect desync → client receives a snapshot.
- **Single-player** = the same session with a loopback transport and one player. Over loopback a command applies
  on the next tick, so single-player has no input delay.
- **Built in v1**: the session layer, the loopback transport, and several peers in one process over loopback. CI
  uses the last for the multi-peer hash checks (principle 6), which is what keeps the engine multiplayer-ready
  before any multiplayer game exists. The network pieces below (UDP transport, relay host, join-in-progress,
  resync) are designed here and built when a multiplayer game starts (section 13).
- **Session-start checks**: a world with tier A systems or mods in its tick is refused for a multi-peer session
  (principle 6). Peers compare content fingerprints, and a mismatch is reported by pack and module, so players see
  which mod differs.
- **Join-in-progress / resync** = chunked snapshot download, then fast-forward through buffered turns headless.
- **Server-authoritative variant** (persistent worlds, competitive anti-cheat) = the sim runs only on the server and
  clients receive view data. Same sim code; different session type. Designed for, not built in v1.
- **Hidden information**: in lockstep every peer holds the full world state, so a modified client can read anything
  (rivals' finances, unexplored map). A game whose multiplayer depends on secrets needs the server-authoritative
  session type, and should choose its session type with that in mind.
- **Transports** behind `ITransport`: loopback (v1), our own TCP transport on .NET sockets (with the first multiplayer game;
  lockstep commands tolerate TCP, and a reliable-UDP library is considered only if measurements show it is needed), store
  services such as Steam later, in their own platform-services module.
- No rollback/prediction (menu-driven games tolerate 100–300 ms command latency); optional cosmetic "pending" overlay.
- **Security**: encryption and authentication come from .NET's TLS, the platform's networking or a proven
  third-party library, never our own code (principle 9). Everything received from a peer is untrusted input:
  parsed by bounds-checked readers, size-limited, and fuzz-tested. The same holds for saves, replays and packs
  that players share (sections 6 and 7).

## 9. Performance, diagnostics and developer experience

**Performance targets** — measured on the owner's development PC, which is the reference machine:

| What | Target |
|------|--------|
| Frame rate | 144 fps at 2560×1440 in every sample scene and game screen: a 6.9 ms frame budget, met at the 99th percentile |
| Hitches | No frame over twice the budget (13.9 ms) during play, including while the sim does its heaviest work (month ends, autosaves, large recalculations). Hitches are counted and reported, and the count must be zero in the benchmark scenes |
| Input | A click or key press is visible on the next frame |
| Tick | Each game and sample states a tick-time budget for its target world size; median, 99th percentile and maximum tick times are reported for every run |
| Allocation | Zero managed allocations per tick and per frame in steady state, because a garbage collection is a hitch |

**How performance is tested** — as part of every feature, by the agents that build it:
- **Allocation tests** (exact, machine-independent, in the fast test tier): a per-tick or per-frame path is run
  repeatedly and must allocate zero bytes. `Economicon.Testing` provides the helper.
- **Benchmark scenarios** (`econ bench`): sim scenarios (N ticks of a standard world) and, from M4, offscreen
  1440p presentation scenes. Each reports median, 99th percentile and maximum tick or frame time and the hitch
  count, compares them with the stored baseline for the same machine, and fails beyond a regression budget.
  A new hot path adds a scenario. Run on the owner's machine when a goal is finished and nightly in CI, where a
  speed difference is a note on the run and only a crash, an allocation or a scenario's own fault fails it,
  because shared runners are noisy and change processor (owner, 2026-12-27).
- **Scale probes**: the adversary runs each feature at several times the size its authors tested, looking for
  super-linear cost and for hitches (maximum far above median).
- **Hitch capture**: in dev builds a tick or frame over budget records its profiler zones, so the cause is in the
  report, not guessed.

**Logging** — `Microsoft.Extensions.Logging` API with our own sinks. Its source-generated log methods allocate
nothing for a message without parameters; with parameters they allocate on every call (measured in
`work/m0-diagnostics`, Q1), so the engine's logger also offers a typed log call that writes the values straight
into the line, for messages with parameters on a tick path. From M1 a generator in `Economicon.Analyzers` writes
those typed calls from attributed partial methods, so authors see one way to log (owner, 2026-12-06). Structured JSON lines with
`world`, `tick`, `system`, `entity` context. Console output human-readable; files JSONL. Per-world scopes.

**Metrics** — `System.Diagnostics.Metrics` instruments registered by modules (tick time per system, entity counts,
game-defined series such as price index, money supply, population). Sampled per tick into an in-memory time series,
written to the run report, and viewable live (dev UI plots). Each
series is a fixed-size ring buffer that downsamples older data, so memory stays bounded however long a game runs.

**Profiling** — two levels. **System timing** is always on, in release builds too: every system's tick time,
attributed to its module and pack, so players and modders can see which mod is slow and hitch capture works in
shipped builds. **Zones** (`using var _ = Profiler.Zone("name")`) are finer-grained and compiled out of retail.
Output: Chrome-trace JSON (viewable in Perfetto, parseable by scripts).

**Diagnostics cost** (owner, 2026-12-06, after research into Unreal Trace, Unity ProfilerMarker, Tracy and .NET's
metrics guidance; `work/m0-diagnostics` and the M1 epic carry the sources) — budgeted for the whole process per
tick, never per world. Zones record only while a capture is on (one flag check otherwise) and stay compiled out of
retail. Metrics accumulate in plain fields and are published every N ticks, not per change. Logging on tick paths
is rate-limited.

**Shipping compilation** (owner, 2026-12-06) — games ship as NativeAOT, so no code is compiled while a player
plays. Development runs use the JIT with settings in `quality/Economicon.props` that keep a compile from stalling
a tick, so every program on the engine gets them, not only `econ`.

**Assertions and invariants** — modules register invariants (money conserved, no negative stock, no NaN); checked
every N ticks in debug/test runs, failures produce a failure bundle.

**Agent visibility** — what lets Claude see the game and iterate quickly, in the order it becomes available:
- **State queries** (M2): any store, entity, def or metric series, from a snapshot or a live world, as JSON.
- **Field images** (M2): a grid store (elevation, temperature, prices by province) rendered to a PNG by a small
  CPU rasterizer, with no window or GPU, so map-like state is visible long before the renderer exists.
- **Watches** (M2): in debug runs, every change to a chosen entity or field is logged with its tick and system,
  which answers "why did this value change?".
- **Live control** (M2 headless, screenshots from M4): step, run to a tick, query, snapshot, set a tunable, submit
  a command. The game itself accepts the same control API when started with `--control`, so Claude can attach to
  the build the owner is playing.
- **Screenshots** (M4): offscreen renders of any scene or screen.
- **The UI as data** (M5): the widget tree of the current screen (type, text, bounds, binding, state) as JSON,
  plus input by widget ID (click, type, navigate), so Claude reads and drives the UI without pixels.
- **Bounded output**: every query has a compact default and a limit, with totals and a way to page, so one
  command never floods an agent's context.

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
| `econ inspect <snapshot> <query>` | Query state offline; `--image` renders a grid field to a PNG |
| `econ serve` | Run a world with a **local control API** (JSON-RPC over loopback or a named pipe only, off by default, requires a per-run token): step, query, watch, snapshot, set tunable, submit command, screenshot, UI tree, UI input |
| `econ content validate` | Load and validate all packs, defs and mods |
| `econ content schema` | Write a JSON Schema for every def type |
| `econ help --json` | Self-describing command and schema list |

For a non-paired `econ bench <suite>`, the exit code reflects the worst scenario outcome: 0 when every
scenario passes, 1 when a scenario fails its checks, and 3 when a scenario cannot run because of an engine
error, even if an earlier scenario failed its checks. An invalid command line exits 2. Text and `--json`
output use the same exit codes.

**Run artifacts** — every run writes `runs/<id>/`: `report.json` (pass/fail, assertions, timings per system,
metrics summary, hash trail, errors with tick/system), `log.jsonl`, optional `trace.json`, optional snapshots.
On any failure: a **failure bundle** (replay + snapshot before failure + last log lines + hash trail) reproducible
with one command.

**In-game dev tools** (built on Economicon.UI, so they arrive with M5 and are themselves moddable): console (same
command registry as the CLI), world inspector (entities, stores, defs), metric plots, profiler view with per-module timing, tunables panel, time controls, replay
scrubber. Present in desktop dev builds, and in release desktop builds when the player turns on **mod-development
mode**, which also enables hot reload (section 7).

**Tunables** — typed, ranged, registered by modules; changes at runtime are commands (so replays stay faithful).
Their default values live in packs, so a mod patches them like any other content.

## 10. Presentation

- **Platform (Economicon.Platform)**: SDL3 via ppy/SDL3-CS — window, input (keyboard, mouse, gamepad), audio, storage.
  One API across Windows, Linux and macOS. Input bindings are data in packs, so
  players and mods can rebind.
- **Rendering (Economicon.Render)**: `IRenderer` with a deliberately small model, designed for the 3D scope in
  section 1:
  - *Drawn things*: textured quads and sprites (lit or unlit), instanced meshes, large generated meshes updated
    from sim data (planets, terrain), lines, text, render targets. Materials are data: they select an
    engine-provided shader and set its parameters.
  - *Cameras*: perspective and orthographic.
  - *Lighting*: a sun plus a limited number of local lights, and shadow maps.
  - *Animation*: keyframed transforms, sprite sheets, shader-driven motion.
  - *Frame*: a fixed sequence of passes (shadows → scene → overlays → UI), not a general render graph.
  - *Build order*: 2D and UI first (M4, M5); lit 3D when a game first needs it. The interface, asset formats and
    pass sequence are designed for it from the start.

  First backend: **SDL_gpu** (D3D12, Vulkan, Metal).
  Shaders in HLSL, precompiled per platform with SDL_shadercross. GPU compute is optional (desktop extras like map
  overlays), never required. **Offscreen rendering** for headless screenshots and benchmark scenes in tests/CI.
- **Game UI (Economicon.UI)**: our own retained UI — layout (flex-like), widgets (text, buttons, lists, tables, tabs,
  tooltips, charts), themes, data binding via source-generated view models, keyboard navigation (gamepad navigation when a game
  needs it), localization hooks. Strategy games live or die on UI; this is where we want full control.
  - *Fast by design* (section 9 targets): layout is cached and recomputed only for what changed; long lists and
    tables draw only their visible rows; glyphs are cached in an atlas; draw calls are batched.
  - *Moddable*: a screen is a layout file in a pack, bound by name to view models. A data-only mod can restyle,
    rearrange or add a screen over existing data; a new view-model property needs a C# mod. Themes, fonts, icons
    and text are pack content.
  - *Resolution-independent*: sizes are in logical units with a scale factor, so one layout works at 1080p,
    1440p and 4K.
- **Text**: font rasterization is the one part we adopt (FontStashSharp, pure C#); the glyph atlas and text layout
  are ours. HarfBuzz shaping when localization needs complex scripts.
- **Audio (Economicon.Audio)**: SDL3 audio behind `IAudio`; revisit (FAudio, miniaudio) when needs grow.

## 11. Library choices

The default is our own code on .NET's own libraries (principle 9). This is the complete list of what we build,
what comes with .NET, and the few outside libraries adopted because the work is particularly complex.

**Outside libraries that ship in a game**

| Need | Choice | Behind | Why not our own |
|------|--------|--------|-----------------|
| Window, input, audio, storage | SDL3 (ppy/SDL3-CS bindings) | Economicon.Platform | Per-platform OS integration on three operating systems |
| GPU | SDL_gpu (part of SDL3), SDL_shadercross at build time | IRenderer | One API over D3D12, Vulkan and Metal; spike first, FNA3D as alternate |
| Font rasterization | FontStashSharp | Economicon.UI | TrueType parsing and rasterizing; HarfBuzz later for complex scripts |
| Store services | Steamworks.NET, later | A platform-services module | Proprietary store SDK |
| Encryption and authentication for online play | .NET's TLS and the platform's networking first; a proven third-party library where those do not reach | ITransport, the platform-services module | A mistake here is a vulnerability |

**Part of .NET** (used directly): System.Text.Json with source generation (defs, reports, JSON Schema export),
System.IO.Compression (snapshots), System.IO.Hashing xxHash3 (state hashes), Microsoft.Extensions.Logging (the
logging API), System.Diagnostics.Metrics, sockets (the network transport), the runtime's assembly loading (C#
mods, desktop only).

**Our own**: fixed-point and deterministic math, RNG, job scheduler, entity tables and state stores, binary
serialization, log sinks, profiler zones and Chrome-trace output, content database and patching, the rules layer,
sessions and transports, renderer front end, the retained UI with its layout and charts, the dev tools.

**Build and test tools** (never shipped): NUnit, CsCheck and BenchmarkDotNet; the Meziantou, Roslynator,
banned-API and public-API analyzers. Listed in `quality/Packages.props`.

**Rules for adopting an outside library** (an owner decision each time):
- The work is particularly complex and the library solves it well; "it saves some time" is not enough. Or the
  work is security-sensitive (encryption, authentication, online services): there a proven implementation beats
  our own even when ours would be easy to write.
- Permissively licensed (MIT, BSD, zlib, Apache), so closed-source builds stay possible.
- Passes a NativeAOT publish with trim warnings as errors.
- Sits behind an engine interface, so game code never sees it and it can be replaced.

## 12. Repository and build

- Projects under `src/` per section 3; tests per project under `tests/`; `samples/` holds small sample games that
  exercise the engine (the first one is the acceptance test for the core), plus a sample data mod and a sample C#
  mod that the tests load.
- `Economicon.Analyzers` (Roslyn analyzers + source generators) ships with the engine and runs in every build.
- **Mod SDK**: the analyzers, the banned-symbol list and the build settings are published as one package, so a C#
  mod builds under the same rules as the game (section 7.1).
- **Declared public API**: each public engine assembly lists its public types and members in
  `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, checked at build time by
  `Microsoft.CodeAnalysis.PublicApiAnalyzers`. Mods and games compile against that surface, so any change to it
  fails the build until the files say so, shows up as a diff and is an owner decision.
- **CI (GitHub Actions)**: build + tests on Windows, Linux x64 and Linux ARM64 on every pull request, and on macOS
  ARM64 after each merge and every night; one NativeAOT publish + determinism
  scenario job, compared with the JIT hashes; cross-platform hash comparison job; from M2, each sample scenario run as several in-process peers with
  hash comparison (principle 6); the tier A cross-platform comparison as a report, not a gate (section 5);
  benchmark job (nightly), which notes a slowdown and fails on an allocation or a crash.
- Warnings are errors; nullable on; `IsAotCompatible` on every library.
- **Packaging**: desktop releases ship self-contained on the regular .NET runtime (so C# mods load); the one
  NativeAOT publish in CI is only a check that the code stays AOT-compatible.
- **License:** AGPL-3.0-only with a CLA for outside contributions (owner keeps the right to dual-license and to
  ship closed builds). Anything that ships in a game must be permissively licensed (section 11).
- Game-specific simulations live in the game repos, not here. TradeGame's planet sim (the Unity V3 port) is part of
  `tradegame-game` and uses only the engine's public API.

## 13. Milestones

Each milestone ends with tests, CLI coverage, docs and a progress-log entry. Every goal inside a milestone carries a
performance budget and a moddability statement (the goal template requires both). No rendering before M4.

| # | Milestone | Delivers | Acceptance |
|---|-----------|----------|-----------|
| **M0** | Foundations | Project layout, CI matrix (3 OS, plus one NativeAOT publish job), `Economicon.Analyzers` with the first banned-API rules, the tier stamp (`[SimAssembly]`), logging/metrics/profiler skeleton, declared public API files | CI green on 3 OS; a banned call fails the build; a public API change fails the build |
| **M1** | Core sim runtime | `Fixed64` + `DMath`, counter-based RNG, IDs, World/WorldBuilder, modules (ID, version, dependencies), schedule with phases and ordering constraints, job scheduler with ordered reductions, our own entity tables and table stores, command buffers, per-store hashing, the custom determinism analyzers, `econ bench` with baselines, the allocation-test helper | 1/2/8/32-thread hash equality; 8 worlds in one process (lowered from 64 by the owner, 2026-12-06); cross-arch equal hashes in CI; a steady-state tick allocates nothing; economy-scale numbers do not overflow; benchmark baselines recorded |
| **M2** | Commands, persistence, tooling | Actions, commands + validation, sim events, loopback session, command log, snapshots with the ID table, saves, replays, diff, bisect, invariants, `econ run/sweep/replay/diff/bisect/inspect`, report.json, failure bundles, state queries, field images, watches, the headless control API (`econ serve`) | Record→replay hash equality; a seeded desync is bisected to the right tick/store automatically; each sample scenario passes as several in-process peers; an autosave of a large world causes no tick over budget; Claude can step a headless world, query it and get a field image |
| **M3** | Content and data mods | Packs and manifests, defs database, validation with pack/file/line errors, inheritance, patch operations, load order, fingerprint, hot reload, `econ content validate` and `schema`, the first rules layer, loading a save with a changed pack list | Sample content round-trips; broken refs fail with precise errors; a sample data mod adds, patches and removes base content; a save loads after a mod is added, and is refused with a precise list after a mod it needs is removed |
| **M4** | Platform and 2D rendering | SDL3 window/input, SDL_gpu renderer (quads, sprites, instanced meshes, text), sim and frame on separate threads with published view data, offscreen screenshots, 1440p frame benchmark scenes, screenshots through the control API | Sample renders on 3 OS; benchmark scenes hold 144 fps at 1440p with no hitches while the sim runs its heaviest tick; Claude can step a running instance and take screenshots |
| **M5** | Game UI and dev tools | Retained UI framework (layout, widgets, themes, data binding, tables/charts, keyboard navigation), layouts as pack data, UI scale, the UI tree and input by widget ID, dev tools built on the UI, mod-development mode | A menu-heavy sample screen built entirely from engine UI holds 144 fps with a 10,000-row table; a data mod restyles one screen and adds another; Claude reads and drives the screen through the control API |
| **M6** | C# mods | Mod loader, the mod SDK package, tier declaration and fingerprinting of mod assemblies, a sample C# mod | The sample C# mod adds a store, a system, a def type and a screen without touching engine or game source; a tier A mod makes the world single-machine; a mod that calls a banned API fails its own build |
| **M7** | Sample game | A small trading/strategy sample using every subsystem, shipped as a base pack plus modules (the engine's integration test) | Playable on 3 OS; soak bots pass invariants; holds the section 9 targets; a mod changes it |

**Built when a game needs them** (designed for throughout, not on the numbered path):
- **Lit 3D**: lighting, shadow maps, large generated meshes, perspective scenes (section 10). TradeGame's planet
  view is the likely first consumer.
- **Network multiplayer**: TCP transport, relay host, join-in-progress, desync detection + resync, speed/pause
  voting, encryption (section 8). Acceptance when built: 4 headless clients + server soak for 1M ticks with zero
  desyncs; an injected desync is detected and recovered.
- **Server-authoritative sessions**, and **gamepad navigation** in the UI.

After M3 the TradeGame planet port can start in parallel in the game repo (tier A), since it only needs M1–M3;
field images (M2) make its output visible without a renderer.

## 14. Risks

1. **Scope creep** — the classic custom-engine failure, and this design now also carries moddability, performance
   targets, agent visibility and a wider 3D scope. Mitigation: milestone gates, the sample game as the only
   consumer until M7, the built-when-needed list in section 13, no editor, no feature without a consumer.
2. **Building more ourselves** (entity tables, serialization, UI, transport, log sinks) is more code to write and
   maintain. Mitigation: each piece is small, tested and benchmarked; the adoption rules (section 11) let any one
   be revisited.
3. **The retained UI is the largest single piece**, and must be fast and moddable at once. Mitigation: M5 starts
   with its hardest case, the large table, as a benchmark.
4. **The rules layer can grow into a poor programming language.** Mitigation: it grows only from base-game need;
   anything complex belongs in a C# mod.
5. **C# mods are not sandboxed.** A malicious mod can harm a player. Mitigation: the manifest flags code, the game
   shows it, and modding is data-first.
6. **The public API will churn early and break mods.** Mitigation: the declared API files make every change visible, the
   API is declared unstable until M7, and pack manifests state the versions they support.
7. **Separating the frame from the sim adds work to every screen.** Mitigation: view models are the published
   data, so screens get the separation from data binding and do not hand-write it.
8. **Fixed-point ergonomics, range and performance** for game logic. Mitigation: `Fixed64` with operators, `long`
   for counts and money, economy-scale tests and benchmarks in M1; tier A exists for float-heavy simulations.
9. **SDL_gpu from C# is lightly trodden** (no C# compute samples found). Mitigation: M4 starts with a spike.
10. **Single-maintainer dependencies** (SDL3-CS, FontStashSharp). Mitigation: both sit behind engine interfaces;
    we can write our own bindings for the part of SDL we use.

## 15. Open questions for the owner

1. ~~CI cost~~ — decided 2026-12-04: the engine repo is public, so the CI matrix runs for free; since
   2026-12-23 its Mac runs every night, and the rest on pull requests and `main`, not on every push.
2. ~~Engine name~~ — decided 2026-12-04: **Economicon**.
3. ~~Planet sim placement~~ — decided 2026-12-04: it lives in the game repo (`tradegame-game`).
4. ~~Reference hardware~~ — decided 2026-12-05: the performance targets in section 9 are measured on the owner's
   development PC. Minimum hardware is deliberately not set yet; it becomes a question when a game nears release.

## 16. Research basis and revisions

**Revised by the owner on 2026-12-05:** the public API check is Microsoft's public-API analyzer with declared
API files (section 12), not a golden file written with Verify. A hand-written lister grew to over a thousand
lines chasing C# details the compiler already knows. Verify is no longer used: golden tests for serialized
formats compare with a committed `.verified.*` file through our own small helper.

**Revised in the owner review of 2026-12-05** (v0.1 draft → v1.0): moddability as a core principle, with packs,
a rules layer in data and C# mods; performance targets and how they are tested; agent visibility tools; build it
ourselves unless the work is particularly complex or security-sensitive; consoles dropped as a goal; network
multiplayer built when a game needs it, with in-process multi-peer checks keeping the engine ready; a 3D scope
aimed at simulation views and 2.5D; tier A allowed in the tick of single-machine games.

**Research behind the original draft.** Three research passes on 2026-12-04 (library ecosystem incl. console viability; multiplayer and determinism;
sim-engine architecture and dev tooling). Key sources: Factorio FFF-47/70/76/188/215/302/415 (lockstep, desyncs,
CRC), "1500 Archers on a 28.8" (AoE lockstep), Gaffer on Games "Floating Point Determinism", Microsoft Learn
`Math.Sin` (CRT-dependent results), Photon Quantum fixed-point docs, Unity Burst deterministic float mode, FNA
"FNA on Consoles" (NativeAOT on Xbox/Switch), MonoGame console docs (no runtime codegen on consoles), SDL3 wiki
(GPU backends; Switch, PS5, GDK READMEs), GitHub release data for every library in section 11.
