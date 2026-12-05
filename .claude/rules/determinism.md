---
paths:
  - "src/**/*.cs"
---

# Determinism (simulation assemblies)

Applies to projects with `<EconomiconSimTier>` set (L = lockstep, A = authority). A simulation run must be a
pure function of (content, parameters, seed, command log, engine version). Tier L: identical across OS, CPU
(x64/ARM64), JIT vs NativeAOT, and thread count. Tier A: identical across runs, thread counts and record/replay
on the same binary and CPU family. See docs/design (section 5) for the full policy.

The compiler bans wall-clock time, `System.Random`, `System.Math`, `Vector<T>`, `Parallel`, `Task.Run` and
`Console` in these assemblies (quality/BannedSymbols.Sim.txt). It can't catch these, so you must:

- **No unordered iteration** that affects results: never enumerate `Dictionary`, `HashSet` or
  `ConcurrentDictionary` to produce state, events or output. Iterate arrays, sorted keys, or stable IDs.
- **No hash codes in logic**: `GetHashCode()` of strings and objects differs per process.
- **No static mutable state**, no `[ThreadStatic]`, no lazily initialized caches that change behavior. All state
  belongs to a `World`; many worlds run in one process.
- **Ordered reductions**: parallel work is split into fixed-size chunks (never sized by core count) and partial
  results are combined in chunk order. Use the engine scheduler's reduction API.
- **Randomness** only from the engine RNG, keyed by (world seed, system, entity or chunk, tick).
- **Tier L** (state that must match on every machine): no `float`/`double` in state or arithmetic. Counts and
  money are `long` integers; `Fixed64` is for prices, rates and ratios; use `DMath`. Overflow must fail, never
  wrap silently. Floats appear only when converting for presentation.
- **Tier A** (float-heavy simulation, e.g. world generation, climate): floats allowed, with basic operations and
  `DMath` transcendentals only. In a game that is or may become multiplayer, tier A runs on one machine and its
  results reach other machines as snapshots. A single-machine game may run tier A systems in its tick.
- **Culture-invariant** parsing and formatting only.
- Every system that changes state gets a determinism test (same seed twice, thread counts 1 and 8, record then
  replay → equal hashes).
