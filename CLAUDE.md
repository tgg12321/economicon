# CLAUDE.md — TradeGame Engine

Guidance for Claude Code in this repository. (Working name; the project will be renamed later.)

## What this is

A standalone C# / .NET 10 engine for a deep, long-term **world and economy simulator**. It replaces Unity
(decided 2026-12-04) so the simulation can run headless, multi-threaded, in many instances at once, and be
developed, tested, audited and simulated end to end from the command line without an Editor.

The game itself lives in the sibling repo `../tradegame-game`, which references this engine's projects.

**Reference implementation:** the Unity project at `C:\Users\Trenton\TradeGame` (GitHub `tgg12321/TradeGame`)
holds the V3 world simulation (~19K lines of Burst C#, `Assets/Scripts/WorldSim/`), its approved design spec
(`docs/superpowers/specs/2026-10-02-world-simulation-v3-design.md`), the implementation plan and the handoff log
(`docs/superpowers/plans/v3-progress.md`). Port from it; don't re-derive the physics.

## Layout

| Path | Contents |
|------|----------|
| `src/Engine.Core` | Engine services shared by everything: grid, math, parallel scheduling, RNG, logging |
| `src/Engine.WorldSim` | The planet simulation (tectonics, climate, surface, biosphere, ...) |
| `src/Engine.Cli` | Headless runner, `worldsim` executable: run, sweep and inspect simulations |
| `tests/*` | NUnit test projects, one per source project |
| `docs/` | Design docs, plans, progress log |

New subsystems get their own project when they have a clear boundary (e.g. a renderer, `Engine.Economy`).

## Build & test

```
dotnet build TradeGame.Engine.slnx -c Release
dotnet test TradeGame.Engine.slnx
dotnet run --project src/Engine.Cli -c Release -- info
```

Always build and run the tests yourself before reporting work as done. Warnings are errors.

## Problem-solving approach

- **Be decisive. Start simple. Iterate.** One hypothesis at a time; smallest fix first.
- **Evidence first.** When a bug isn't obvious, add instrumentation, run it, read the output. Don't speculate in loops.
- **Ask early** when a decision is genuinely the owner's (architecture, spec deviations, naming, scope).

## Engineering rules

- **Determinism.** A run is a pure function of (parameters, seed, engine version). All randomness through the
  engine's seeded RNG, keyed by stage and step; parallel reductions in a fixed order; no `DateTime.Now`, `Random`
  without a seed, or hash-order iteration in sim code. State hashes are how we prove a refactor changed nothing.
- **Data layout.** Simulation state is structure-of-arrays over plain arrays / `Span<T>`; hot loops allocate nothing.
  Use `System.Numerics` / `Vector<T>` / hardware intrinsics where profiling says it matters.
- **Threading.** Parallelism via `Parallel.For` (or the engine's scheduler) over disjoint index ranges; two-phase
  updates (read old state, write new) instead of locks; no shared mutable state inside a parallel loop.
- **Headless first.** Nothing in `Engine.Core` / `Engine.WorldSim` may depend on a renderer, window or UI. The
  viewer reads simulation output (keyframes / replays); it never drives the physics.
- **Parameterize.** Physical constants and tunables live in settings records, not magic numbers in kernels.
- **Tests.** Every subsystem ships with unit tests plus a statistical gate (behaviour over several seeds), and a
  benchmark for its hot kernels once they exist. Gates are statistical, not bit-exact against Unity.
- **Fail loudly.** NaN sweeps and invariant checks on state blocks; never swallow exceptions.

## Source control

Solo project, `main` is primary; short-lived `feature/…` / `fix/…` branches for risky work.
Commit format: `<type>: <summary>` (feat, fix, refactor, perf, test, chore, docs), imperative, under 72 chars.
Confirm before pushing, force operations, history rewrites or deleting branches.

## License

AGPL-3.0-only, with a CLA for outside contributions (`CLA.md`, `CONTRIBUTING.md`). Every `.cs` file starts with
`// SPDX-License-Identifier: AGPL-3.0-only`. **Never merge outside code without a signed CLA** — the owner's
closed-source games and console ports depend on owning every line. Only add dependencies whose licenses are
AGPL-compatible (MIT, BSD, zlib, Apache-2.0, LGPL); never copy code from incompatible or unlicensed sources.
This repo is public: no secrets, no console SDK material (NDA; console backends live in private repos).
