# Economicon

A deterministic, headless-first C# / .NET 10 engine for simulationist strategy games (deep economies, grand
strategy, world simulation), multiplayer-ready (lockstep), deeply moddable, built for PC. Public, AGPL-3.0-only.
Design: `docs/design/2026-12-04-engine-design.md`; read the sections relevant to your work before changing
architecture. Games live in their own repos and use only the engine's public API.

## Commands

| What | Command |
|------|---------|
| The gate (fast: builds and tests what changed since it was last green, + guard scan; once per task) | `pwsh -NoProfile -File scripts/check.ps1` (`-Whole`: every project) |
| The full gate (Release, slow tests too; CI runs this) | `pwsh -NoProfile -File scripts/check.ps1 -Full` |
| One test while iterating | `dotnet test tests/<Project> --filter "FullyQualifiedName~<Name>"` |
| Fix formatting | `dotnet format Economicon.slnx` |
| Worktree for a goal | `pwsh scripts/worktree.ps1 new <goal>` |
| Run a goal unattended | `pwsh scripts/autopilot.ps1 <goal>` |
| Engine CLI | `dotnet run --project src/Economicon.Cli -- <verb>` |

Analyzers, formatting, naming, complexity and banned APIs are build errors. Read the error, fix the code.

@docs/agents/workflow.md

## Code

Path-scoped rules load automatically: `.claude/rules/code-quality.md` (all C#), `tests.md`, `determinism.md`,
`performance.md`, `moddability.md`, `visibility.md`. The short version: human-readable, minimal, no speculative abstractions, no
bloat, domain names, comments say why. Simulation assemblies (`<EconomiconSimTier>`) are deterministic by
construction.

**Performance is part of done.** Games must hold 144 fps at 1440p with no hitches while the sim works: the
frame never waits for the sim, nothing allocates per tick or per frame, heavy work runs in the background.
Every feature states a budget and proves it with allocation tests and benchmark numbers.

**Moddability is a core ethos.** Every feature is built so a mod can reach it: content and numbers live in data
with stable IDs, the base game loads as the first content pack through the same path as any mod, and game logic
uses the same public module API a mod would. A feature a mod cannot reach is unfinished.

**Agents must be able to see everything.** Whatever a feature adds (state, metrics, a screen) is inspectable
from the `econ` CLI or the control API as JSON, so Claude can check its own work and iterate without a human
looking at a window. Use those tools to look at what you built, not only the tests.

## Repository rules

- Every `.cs` file starts with `// SPDX-License-Identifier: AGPL-3.0-only`.
- Public repo: no secrets.
- Never merge outside contributions without a signed CLA (`CLA.md`); dependencies must be AGPL-compatible.
- Commits: `<type>: <summary>` (feat, fix, refactor, perf, test, chore, docs), imperative, under 72 chars.

## Layout

`src/` engine projects, `tests/` one NUnit project per source project, `quality/` shared build and analyzer
settings (also used by game repos), `scripts/` gate and workflow scripts, `work/` goals, `docs/` design.
