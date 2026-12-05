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

## How work happens

The owner hands over goals and expects agents to work for long stretches without checking in.

- Goals live in `work/<goal>/` (see `work/README.md`): `goal.md` (owner), `plan.json`, `progress.md`,
  `questions.md`, `summary.md`. Skills: `plan-goal` → `work-task` (repeat) → `finish-goal`.
- Every change is test-driven (`tdd` skill): red, green, refactor. Commit at each green step; never commit red.
- Every task is checked by the `reviewer` agent before it is marked done; every goal by the `adversary` agent
  before it goes to the owner as a pull request.
- One goal, one branch (`goal/<name>`), one worktree. Agents never share a checkout; push only your own goal
  branch; never push or merge to `main`.
- You cannot end a turn while the repo is red (Stop hook). Fix it or revert to green.
- When something genuinely needs the owner, park it in `questions.md` and keep working on other tasks. Don't
  stop to ask. Don't ask permission for things these rules already allow.

## Escalate to the owner (park a question) when a change would

- weaken, skip or delete a test, or change a golden (`.verified.*`) file;
- edit owner-controlled files: `quality/`, `Directory.*.props`, `global.json`, `.editorconfig`,
  `.claude/settings.json`, `.claude/hooks/`, `scripts/check.ps1`, `.github/workflows/`, `LICENSE`, `CLA.md`
  (the guard hook enforces this);
- add a package not already listed in `quality/Packages.props`;
- change public API, the determinism contract or a save format in a way the design doesn't cover, or deviate
  from the design doc;
- or needs a decision the goal leaves open that a sensible default can't settle.

Everything else: decide as a careful senior engineer would, record the decision and why in `progress.md`.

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
