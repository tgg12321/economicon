# Progress

## 2026-12-16 - Planned 10 tasks

The eight *Done when* items became ten tasks, two over the usual six to eight. Why: the first item alone
maps every *Done when* item and subclause of the M2 epic and sixteen merged child goals, whose goal.md and
summary.md files are about 650 KB together - more than one session can read. The matrix is split into four
family tasks of four children each (T2 bytes/images/reports/commands, T3 sessions/peers/snapshots/saves,
T4 replays/diff/bisect/invariants/queries, T5 control API/tier A/decimal math/faulted world), so each
session reads four children's *Done when* sections and summaries, reruns those proofs at full size and
fills its own rows. The remaining items are one task each; the three that are nearly whole goals of their
own (TestMod across every path, the scenarios working together, full-size CI) are not split further
because each needs one build and one set of worlds in front of it.

Order follows the goal's *Approach*: T1 pins the ground truth and measures the whole engine suite on the
owner's PC first, so a budget miss or a missing baseline shows before any CI wiring. The family tasks are
independent of each other and only need T1's matrix format. TestMod (T6) comes before the combined run
(T7), which snapshots and restores a TestMod world. CI wiring (T9) comes after the combined cases exist,
so it wires cases that have already run here. The trading-game job (T10) depends only on T1 and can be
taken whenever a session has the machine free, since it spends most of its time waiting on two gates.

No task is blocked. All of M1 and every one of the sixteen listed children are on `main` already (checked
with `git log origin/main --grep "finish <child>"` on 2026-12-16), and `origin/main` is an ancestor of this
branch, so the *Decisions already made* "waits on `<child>` reaching main" case does not arise. T1 records
the merge commits as the goal's closure item asks.

What the first session will find waiting for it, from the survey done while planning (each to be confirmed
in the session, not taken from here):

- `benchmarks/baselines.jsonl` holds 54 entries for this PC covering 53 scenario names; `engine:id-keys` is
  the one registered scenario with no entry. T1's fourth criterion is that gap.
- The nightly job runs `econ bench engine` over the whole suite with no filter, so M2 benchmarks are
  covered by construction; T1's fifth criterion is the test that keeps it that way.
- `.github/` is marked `open` in `quality/protected-paths.txt`, so the two CI tasks are the agents' to do
  with a reason here. `scripts/` is not: neither CI task may change the gate script.
- The game finds the engine by walking up for a folder named `economicon` holding `Economicon.slnx`
  (`tradegame-game/Directory.Build.props`, `scripts/check.ps1`), and `Directory.Packages.props` imports
  `quality/Packages.props` from the same place. T10's checkout layout has to satisfy both; locally that
  means `-p:EngineRoot=` pointing at this worktree.
- Help is already table-driven (`src/Economicon.Cli/Verbs.cs` is read by both `Program` and `HelpCommand`),
  and `HelpCommandTests` covers much of item 4. T8's work is the subcommands, the verbs added outside M2,
  the exit-code coverage and the deliberate-failure demonstration.
- Follow-up 24 lists budgets already at or past their limit on the owner's PC (content read, publish,
  sprites). `econ bench engine` exits non-zero on any of them, so T1 may meet a miss that is not M2's.
  A miss is remeasured on a quieter PC; if it stands, it is a narrow fix or a parked question, never a
  loosened budget.
