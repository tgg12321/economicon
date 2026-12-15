# Multiplayer checks on one PC

## For the owner
**What changed for you:**
- Any game can now be played as 2 to 8 copies at once on one PC
- Copies that drift apart are caught at once and the cause is named
- A copy that has loaded the wrong things is turned away before play

**Before you merge:**

## Details

### What was built

The engine can now run several copies of the same game side by side in one process, play them in
lockstep, and prove they stay identical. `PeerGroupBuilder` takes the worlds a caller has built and
returns a `PeerGroup` of N peers (up to `PeerGroup.MostPeers = 16`; the CLI allows 2 to 8). Peer 0 orders
every turn; no peer ticks before its turn arrives. At each checkpoint the group compares every peer's
state hash store by store and, on a difference, names the tick, the peer and the store as
`PeerHashMismatch`. A session refuses to start when peers do not match: different stores, different
checkpoint intervals, a different module list (claimed peer to peer as message kind 3, naming the module
and both versions), or a world running a tier A system. Untrusted peer bytes are bounds-checked through
`ByteReader` with per-message and per-inbox limits, fuzzed with CsCheck.

To see it working:

```
dotnet run --project src/Economicon.Cli -- run scenarios/turn-order.json --peers 4
dotnet run --project src/Economicon.Cli -- run scenarios/turn-order.json --peers 4 --json
dotnet run --project src/Economicon.Cli -- bench engine --scenario peers-load
pwsh -NoProfile -File scripts/check.ps1 -Full
```

The peered run prints `Ran 'engine:turn-order' as 4 peers at turn delay 2: 6 of 6 ticks of 1 systems,
seed 1. Pass.` and `Compared 6 checkpoints of every peer's state: they agree.`; `--json` reports
`"checkpointsCompared":6,"checkpointsAgreed":true,"mismatches":[]`. Exit codes: 0 agree, 1 a mismatch or a
failed assertion, 2 a peer count outside 2 to 8 or `--peers` with `--trace`, 3 a refusal or engine error.
CI runs every shipped scenario, and the test mod's own scenarios, as 2 and 4 peers on Windows, Linux and
macOS (the `multi-peer` job, driven by `.github/peered-scenarios.ps1`).

A mod reaches all of it: `PeerGroupBuilder` is public engine API and no engine file names the test mod —
`TestModPeersTests` discovers `testmod/scenarios/*.json` at runtime and plays them as peers through the
same path as a shipped scenario.

### Speed

On the owner's PC (AMD Ryzen 9 9950X3D, 16 logical processors, Release), `peers-load` runs four worlds as
peers against the same four worlds run alone: median 6,876,500 ns as peers against 7,221,300 ns alone, p99
7,941,400 against 9,354,300, maximum 7,967,800 against 9,663,900 — a ratio of **0.95 against the 1.1
allowed**, 0 hitches and 0 bytes allocated per tick. Both runs end on the same state hash
(`0xF4311D0C293E113D`) and 105 checkpoints compared with no mismatch.

### Adversary verdict

**Round 2 (commit `e1da48e2`): SHIP, no findings.** Round 1 (commit `cbf50c34`) returned FIX FIRST with one
blocking finding: `PeerGroup` accepted peers whose worlds checked at different intervals and then reported a
false mismatch between two provably identical worlds. That became task T9 and was fixed as a refusal at
construction (commit `21adb107`). Round 2 confirmed the refusal is on the only path into a group, that the
comparison itself was not narrowed, and that the committed test goes red when the fix is reverted —
reproducing round 1's exact false mismatch. No disagreements were recorded in either round.

### Assumptions the owner can reverse (questions.md)

- A1 — Proof that needs this PC or the build server is recorded output, not a test.
- A2 — A player slot belongs to the peer its number lands on when counted round the peers.
- A3 — Up to eight copies can be run at once, and asking for more is a mistake in the command.
- A4 — The budget compares against four separate games, a new measurement this goal adds.
- A5 — A game that cannot pass a turn on is only fixed here if a shipped scenario reaches it.
- A6 — The refusal for the wrong kind of system is proved with a new test-only piece of code.
- A7 — Two choices the goal leaves open are made by the work, not by the plan.
- A8 — Peered runs submit a scenario's orders earlier so the same tick applies them.
- A9 — Copies tell each other what they have loaded, rather than comparing it on the spot.
- A10 — A system's kind is read from the piece of code it was compiled into.
- A11 — A game plays at most sixteen copies, the number whose start messages fit at once.
- A12 — A run of several copies answers on screen and writes no run folder.
- A13 — The four copies in the speed check play the same game, not four different ones.

Nothing is parked for the owner: questions.md holds no unanswered `Q` entry.

### Decision records (progress.md)

- What shape the public N-peer call takes: a `PeerGroup` owning the peers, built by `PeerGroupBuilder` from
  worlds the caller built, over N independent sessions or a peer count on `PlaySession`.
- Which peer owns a player slot when there are more slots than peers: one modulo in `PeerGroup.PeerOwning`,
  so no peer is left without a slot while slots remain.
- Where a peered scenario run lives: in `ScenarioPeers`, with T5 deciding what such a run reports.
- Whether checkpoint hashes cross the transport: read in-process from each peer's `HashTrail`, since the
  check is for peers in one process; a real network session would send them.
- Where the module-list check runs: a session-start message (kind 3) from every peer to the ordering peer,
  because on a real network the ordering peer cannot see a remote peer's modules at all.
- How a system's tier is read: from the assembly attribute the compiler stamped, one lookup per system at
  session start and never in a tick, so a module cannot declare a tier its assembly does not have.
- Why T9 is a refusal and not a skip: matching on the trail entry's tick inside the comparison would quietly
  narrow the promise that peers which do not differ never report a mismatch.
- Three further blocks of routine one-line choices are recorded in progress.md under *Decisions (routine)*.

### Notes for review from the full gate, with their reasons

- `.github/macos-gate.slnf` — the test mod's authority project added, because the gate-solution test requires
  the macOS gate to list every project.
- `.github/peered-scenarios.ps1` — new; the multi-peer job's one script, so all three operating systems run
  the same loop (T8's own criterion).
- `.github/workflows/ci.yml` — the multi-peer job the goal asks for, plus `peers-load` joining the nightly
  benchmark run.
- `src/Economicon.Session/PublicAPI.Unshipped.txt` — the `PeerGroup`, `PeerGroupBuilder`, `PeerHashMismatch`
  and `PeerGroup.MostPeers` entries: the multi-peer call is public engine API, so it must be declared.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` — the `World.GetSystemTier` entry, a public member a host
  reads to see what a world is fit for.
- `tests/Economicon.Cli.Tests/RunPeersJson.verified.txt` — new golden recording the one line a peered
  `--json` run prints.

Also noted in progress.md: two added baseline lines in `benchmarks/baselines.jsonl`, recorded with
`econ bench engine --record` because the new `peers-load` scenario had no baseline on this machine and CI
was red without one. No test was removed, skipped, renamed or loosened; no budget was changed and no
suppression added.

### Follow-ups (not tasks: the goal's own use does not reach them)

- `scenarios/diag-load.json` runs 10 ticks at a checkpoint interval of 100, so the peered sweep
  hash-compares only its tick 0; the other three shipped scenarios compare every tick.
- Peered `econ run --json` carries no `finalStateHash` and no command counts, so a peered run cannot be
  compared with a solo run from the CLI alone.
- `RunCommand` never asserts `peers.TicksRun == scenario.Ticks`; `EveryScenarioAsPeersTests` does.
- Turn delay is fixed at 2 for peered CLI runs and is not a scenario setting.
- `SessionStartClaim.Read` does not reject duplicate module IDs within one claim.
- Nothing exercises a peer that is late, drops a message or sends a turn out of order over a real
  transport: the lockstep guarantees proven are the in-process ones.
- `HashTrail.ResetTo` zeroes `_ticksHeld`, so a peer whose world were restored mid-group would make the
  trail tail length negative in `TheFirstStoreThatDiffers`. `PeerGroup` exposes no restore; worth a tick
  match there when peered snapshot and resync arrive.
- `PublicationAllocationTests.Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread`
  (in `main`, untouched here) asserts its reader thread was scheduled at least once and can fail on a
  saturated machine. For whoever owns that test.

### The checks

`pwsh -NoProfile -File scripts/check.ps1 -Full` on the owner's PC at `e1da48e2`: **GREEN in 654.5 s**
(build 45.1 s, tests 607.1 s, guard scan 2.3 s), with the six notes above.

`../tradegame-game` on `main` at `89dfc51`, gated against this worktree: **GREEN in 7.6 s**, with no file in
that repo changed.

CI run 49542228867 on `e1da48e2`: green on `check`, `multi-peer`, `native-aot` and `compare-trails`, the
first two on Windows, Linux and macOS.
