# Handoff: engine and workflow setup (2026-12-04 → 2026-12-05)

Written at the end of the session that created this repo, for the next agent. Read this, then `CLAUDE.md`
(which imports `docs/agents/workflow.md`), then the design doc sections relevant to what you do next.

## Where things stand

**Two repos, side by side in `C:\Users\Trenton\source\repos\`:**

| Repo | Visibility | Contents today |
|------|-----------|----------------|
| `economicon` (this one) | public, AGPL-3.0-only + CLA | .NET 10 skeleton (`Economicon.Core`, `Economicon.Cli` → `econ`, tests), the full agent workflow, the shared quality settings, the design doc |
| `tradegame-game` | private | `Game` exe + tests referencing the engine; imports the engine's quality settings, hooks, rules and workflow; forwards scripts to the engine's |

The original Unity project at `C:\Users\Trenton\TradeGame` (GitHub `tgg12321/TradeGame`, branch
`feature/early-planet` pushed, unmerged) is now only the **reference implementation** for porting the V3
planet simulation into the game repo. No engine or game code has been written yet beyond placeholders.

**Engine design:** `docs/design/2026-12-04-engine-design.md`, **status: draft, not yet approved by the owner.**
Settled in it: scope (simulationist, menu-driven strategy games; no AAA, no action physics, no mobile);
platforms (Windows, Linux, macOS from day one, consoles later → NativeAOT everywhere, SDL3 + SDL_gpu);
deterministic lockstep multiplayer designed in from day one (commands only, fixed ticks, determinism tiers
L/A/P, fixed-point for lockstep state); headless-first with an `econ` CLI and JSON reports; milestones M0–M7.

**Agent workflow (built and tested this session):**
- `scripts/check.ps1`: the gate (build with analyzers as errors, fast tests ≤ 1 s each, guard scan). ~3 s.
- Hooks: `.claude/hooks/guard.py` (owner-controlled paths → ask; destructive git → deny; fails closed) and
  `.claude/hooks/stop_gate.py` (can't stop while red). Protected paths: `quality/protected-paths.txt`.
- Goals: `/new-goal` (always interactive with the owner; template `docs/agents/goal-template.md`) →
  `plan-goal` → `work-task` (per task; `reviewer` agent, Opus) → `finish-goal` (`adversary` agent, Opus; PR).
- `scripts/autopilot.ps1 <goal>` runs an approved goal unattended in its own sibling worktree
  (`scripts/worktree.ps1`), exit codes documented in the script. Tested with a stub `claude` in six scenarios;
  **never run with real Claude yet** — the first real goal is its shakedown.
- An independent Opus review found 24 defects in the first version; all fixed and re-tested except the two
  deferred items below.

## Owner decisions (with dates)

- 2026-12-04: leave Unity; C#/.NET 10 (owner knows C#; Rust weighed and rejected for ownership reasons).
- 2026-12-04: the engine is reusable beyond TradeGame; game-specific sims (the planet) live in game repos.
- 2026-12-04: engine name **Economicon**; public, AGPL-3.0-only with a CLA; game repo private.
- 2026-12-04: code must be human-readable with no AI bloat; everything test-driven; agents work autonomously
  from goals; reviewer and adversary on Opus; **no budget or usage caps, don't make agents cost-conscious**;
  keep test loops fast.
- 2026-12-04: agents may push their own `goal/*` branches and open PRs; only the owner merges; parallel agents
  always in separate worktrees.
- 2026-12-05: goal creation always loops the owner in (`/new-goal`); goals must be concrete and approved.
- 2026-12-05: the VPS (PokeBowl Hetzner CX22) is **deferred**; agents run on the owner's PC (32 cores) in the
  `auto` permission mode. If revisited: it has 2 vCPU / 3.8 GB / no swap / 6.5 GB disk free and hosts other
  services, so it needs a resize or swap + memory caps and a non-root agent user.

## Next steps (in order)

1. **Review the engine design doc with the owner** and get it approved or revised (it is what every engine
   goal checks itself against). Mark its status approved when they agree.
2. **First goal: M0 foundations** via `/new-goal` with the owner (CI matrix incl. NativeAOT publish, `SimAssembly`
   tier markers, logging/metrics/profiling skeletons — see design §13). Then run it with
   `pwsh scripts/autopilot.ps1 m0-foundations` and watch the first real autopilot run closely: it is the
   workflow's shakedown. Fix workflow problems it reveals before starting the next goal.
3. **Game design document** (in `tradegame-game`), when the owner wants to start on the game: an epic worked
   with the owner through `/new-goal`-style sessions. No game systems before it is approved.

## Open items and known limits

- **Owner's Claude sign-in expires 2026-12-07 to 12-10.** Remind them: `claude auth login` (or
  `claude setup-token` for unattended runs) before starting the autopilot.
- **Deferred:** parallel *game* goals share the engine checkout's build output (possible file locks); the game
  repo has no CI (private repo minutes; it would also need the engine checked out beside it).
- **New worktrees must be trusted** in `~/.claude.json` or Claude Code silently ignores their hooks, permissions
  and engine imports. `worktree.ps1` does this via `scripts/claude_trust.py`; a worktree made any other way
  (e.g. `claude -w`) isn't trusted.
- **The guard hook applies to the owner's interactive sessions too:** editing protected files (quality
  settings, `.claude/`, `CLAUDE.md`, `scripts/`, CI...) prompts the owner for approval. That is intended.
- **The Stop hook blocks ending a turn while the repo is red** (after three identical blocks it lets the stop
  through). Owner override: start Claude with `ECON_ALLOW_RED_STOP=1`.
- The IDE0003 analyzer (`this.` qualification) doesn't run in command-line builds; the reviewer covers it.

## Research behind the decisions

Summarized in the design doc §16 and §11 (library choices with console viability), §5 (determinism policy),
§8 (multiplayer), §9 (diagnostics and agent tooling). The agent-workflow design follows Anthropic's published
guidance on long-running agents (JSON feature list where agents only flip `passes`, one task per session,
progress file, separate evaluator agent) and Claude Code's docs (hooks over CLAUDE.md for hard rules).
