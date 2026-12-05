---
paths:
  - "src/**/*.cs"
---

# Determinism (simulation assemblies)

Applies to projects with `<EconomiconSimTier>` set (L = lockstep, A = authority-only). A simulation run must be
a pure function of (content, parameters, seed, command log, engine version), identical across OS, CPU
(x64/ARM64), JIT vs NativeAOT, and thread count. See docs/design (section 5) for the full policy.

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
- **Tier L** (state synchronized between players): no `float`/`double` in state or arithmetic; use integers,
  `Fixed64`, and `DMath`. Floats appear only when converting for presentation.
- **Tier A** (runs on one authority, e.g. world generation): floats allowed, with basic operations and `DMath`
  transcendentals only; results reach other machines as snapshots.
- **Culture-invariant** parsing and formatting only.
- Every system that changes state gets a determinism test (same seed twice, thread counts 1 and 8, record then
  replay → equal hashes).
