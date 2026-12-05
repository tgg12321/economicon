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

**Engine design:** `docs/design/2026-12-04-engine-design.md`, **v1.0, approved by the owner 2026-12-05** after a
section-by-section review (its section 16 lists what the review changed). Settled in it: scope (simulationist,
menu-driven strategy games for PC: Windows, Linux, macOS; consoles are not a goal); deeply moddable (the base game
is the first content pack; rules in data plus C# mods); performance targets (144 fps at 1440p, no hitches) tested
with every feature; agent visibility (state queries, field images, control API, UI as data); our own code unless
the work is particularly complex or security-sensitive (SDL3 + SDL_gpu and font rasterization are the adopted
libraries); lockstep multiplayer designed in and checked by in-process multi-peer tests, network transport built
when a game needs it; determinism tiers L/A/P; milestones M0–M7.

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
- Added in the design review (2026-12-05): rules `performance.md`, `moddability.md` and `visibility.md`; a
  Performance and a Moddability section in the goal template; matching reviewer and adversary checks; tasks
  planned at a fixed small size; a live session orchestrates one subagent per task; the autopilot records each
  session's size in `.autopilot/sessions.jsonl`. None of this has run with real Claude either.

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

- 2026-12-05 (design review): moddability and performance are core requirements of every feature; agents must
  be able to see everything a developer can; build it ourselves unless particularly complex or
  security-sensitive; no console support; TradeGame is single-player for certain, but the engine must never
  block multiplayer; performance is measured on the owner's PC, minimum hardware not set yet.
- 2026-12-05: agents always work on their own branch in their own worktree, commit and push often; the serious
  review happens before merging to `main`.

## Next steps (in order)

1. ~~Review the engine design doc with the owner~~ — done 2026-12-05, approved as v1.0.
2. **First goal: M0 foundations** via `/new-goal` with the owner (CI matrix with one NativeAOT publish job,
   the tier stamp, the public API golden file, logging/metrics/profiling skeletons — see design §13). Then run it with
   `pwsh scripts/autopilot.ps1 m0-foundations` and watch the first real autopilot run closely: it is the
   workflow's shakedown. Fix workflow problems it reveals before starting the next goal.
   **Status 2026-12-05 (later session):** the epic `m0-foundations` is approved (`work/m0-foundations/goal.md`,
   pull request #1). Its children, in order: `m0-build-guarantees`, then `m0-diagnostics`; each still needs its
   own `/new-goal` session, and the epic's Breakdown says which owner files each is granted. Before the first
   child runs, the workflow change on `goal/workflow-autonomy` must be on `main`: a goal.md can grant
   owner-controlled files to its goal (*Owner files this goal may change*), technical questions are logged as
   assumptions and work continues, mechanism choices need a researched decision record, and agents never make
   game-design or creative decisions. It also fixes `check.ps1` crashing on pull request builds (detached
   HEAD), which is why pull request #1's CI is red until this lands. An independent review of the first version
   found holes (a granted file could switch analysis off by adding lines; a forged diff header hid changes;
   loose grant parsing); they are fixed, and `bash scripts/test-gates.sh` reruns the 32 hook and gate scenarios
   after any change to the gates. Web search was seen working in a real unattended session in auto mode (no permission denials), although the
   permission allow list names no web tools
   ; if a run cannot research, adding them there is the fix.
3. **Game design document** (in `tradegame-game`), when the owner wants to start on the game: an epic worked
   with the owner through `/new-goal`-style sessions. No game systems before it is approved.

4. **After the M0 shakedown: split the generic agent workflow into its own repo** (goal skills, reviewer and
   adversary agents, hooks, autopilot and worktree scripts), probably as a Claude Code plugin both repos enable.
   Engine standards (`quality/`, the rules, `check.ps1`, `CLAUDE.md`) stay here. Check what a plugin can carry
   before designing it. Owner, 2026-12-05: the split also includes our own file-driven agent dashboard and
   kanban board (current goals, progress, which agents work where, GitHub status), built on the concept of
   Crucible's Claude module. Project management, not a Claude wrapper. No GitHub Projects board.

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
