# Economicon

A deterministic, headless-first C# / .NET 10 engine for simulationist strategy games (deep economies, grand
strategy, world simulation), designed for lockstep multiplayer, NativeAOT and consoles. Public, AGPL-3.0-only.
Design: `docs/design/2026-12-04-engine-design.md`; read the sections relevant to your work before changing
architecture. Games live in their own repos and use only the engine's public API.

## Commands

| What | Command |
|------|---------|
| The gate (fast: build + fast tests + guard scan, seconds) | `pwsh -NoProfile -File scripts/check.ps1` |
| The full gate (Release, slow tests too; CI runs this) | `pwsh -NoProfile -File scripts/check.ps1 -Full` |
| One test while iterating | `dotnet test tests/<Project> --filter "FullyQualifiedName~<Name>"` |
| Fix formatting | `dotnet format Economicon.slnx` |
| Worktree for a goal | `pwsh scripts/worktree.ps1 new <goal>` |
| Run a goal unattended | `pwsh scripts/autopilot.ps1 <goal>` |
| Engine CLI | `dotnet run --project src/Economicon.Cli -- <verb>` |

Analyzers, formatting, naming, complexity and banned APIs are build errors. Read the error, fix the code.

@docs/agents/workflow.md

## Code

Path-scoped rules load automatically: `.claude/rules/code-quality.md` (all C#), `tests.md`, `determinism.md`.
The short version: human-readable, minimal, no speculative abstractions, no bloat, domain names, comments say
why. Simulation assemblies (`<EconomiconSimTier>`) are deterministic by construction.

## Repository rules

- Every `.cs` file starts with `// SPDX-License-Identifier: AGPL-3.0-only`.
- Public repo: no secrets, no console SDK material (NDA; console backends live in private repos).
- Never merge outside contributions without a signed CLA (`CLA.md`); dependencies must be AGPL-compatible.
- Commits: `<type>: <summary>` (feat, fix, refactor, perf, test, chore, docs), imperative, under 72 chars.

## Layout

`src/` engine projects, `tests/` one NUnit project per source project, `quality/` shared build and analyzer
settings (also used by game repos), `scripts/` gate and workflow scripts, `work/` goals, `docs/` design.
