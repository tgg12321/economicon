# Progress

## 2026-12-14 — Planned 8 tasks

goal.md's nine *Done when* items became eight tasks (`plan.json`), the count its *Approach* proposes and
inside the skill's 6-to-8 range, so no justification is owed. One item maps to one task, in *Approach* order:

| *Done when* item | Task |
|---|---|
| Several peers in one process | T1 |
| Hashes compared at every checkpoint | T2 |
| Session-start refusals | T3 |
| Peer messages are untrusted input | T4 |
| `econ run --peers N` | T5 |
| A mod can use it | T6 |
| The `peers-load` budget | T7 |
| The multi-peer CI job | T8 |
| Gates | none — `finish-goal` runs the full check, the sibling repo's gate and CI once, at the end |

Order: peers first (T1), then what they are for (T2's comparison and T3's refusals), then the bytes those two
put on the wire (T4), then the verb (T5) and the mod (T6) that both need them, then the budget (T7) before the
CI job (T8). goal.md's *Approach* allows the budget to run before the CI work "if a miss would change the
design", and it would: a miss is an owner question, and the answer could change how a peer's world is built.
T8 depends on T5 and T6 because the job runs `econ run --peers` and the slow tier runs TestMod's scenarios.

Dependency state, checked on `origin/main` at `18804c7e` (this branch's merge base, and its tip):
every child goal.md names is there — `src/Economicon.Net/` (`ITransport`, `LoopbackNetwork`),
`src/Economicon.Session/` (`PlaySession`, `PlaySessionBuilder`), `scenarios/` with `core-load.json`,
`autosave-load.json` and `turn-order.json`, and `benchmarks/baselines.jsonl`. Nothing waits; no task carries
`blocked_by`.

Risks from goal.md, and where each is proved or disproved:

- **A turn that never arrives (a full inbox).** T1 sizes the inbox for N = 4 and the largest turn
  `turn-order.json` can produce and records the numbers; goal.md asks for a fix here only if a shipped
  scenario reaches it, and T8's sweep of every shipped scenario at 2 and 4 peers is what would show it
  (questions.md, A5). If one does, a task is appended for the session failing with the peer and the tick named
  instead of waiting, with a test.
- **CI time grows with every scenario shipped.** T8's third criterion prints each run's scenario, peer count
  and elapsed time, so the growth is visible per push.
- **A tier A system to refuse.** T3's second criterion builds a new test-only assembly stamped
  `<EconomiconSimTier>A</EconomiconSimTier>`; that is the one thing in T3 that could fail late, so it is proved
  inside the task that needs it rather than assumed.
- **The 1.1x budget leaves little room.** T7 pairs `peers-load` with a four-solo-world scenario and records
  both medians and their ratio, so a miss arrives with its numbers.
- **Context size.** Peers, comparison, refusals, the verb and the CI job are five separate tasks, as goal.md
  asks.

Owner-open files these tasks will change (`quality/protected-paths.txt` marks each `open`), with the reason:

- `src/Economicon.Session/PublicAPI.Unshipped.txt` (T1) — the multi-peer call is public API, so it must be
  declared there or the analyzer fails the build.
- `.verified.*` goldens for `econ run --peers --json` and `econ help --json` (T5) — they record the verb's new
  option and JSON fields, which is the intended change.
- `benchmarks/baselines.jsonl` (T7) — the first `peers-load` baseline for the owner's PC only; no existing
  line is re-recorded.
- `.github/workflows/nightly.yml` (T7) and `.github/workflows/ci.yml` (T8) — `peers-load` joins the nightly
  benchmark job and the multi-peer job is new; no existing step is removed or allowed to fail.

No task needs a process file. Seven choices are logged as assumptions in questions.md; nothing is parked for
the owner.

## 2026-12-14 — T1: N peers over one loopback transport

`PeerGroup` and `PeerGroupBuilder` (`src/Economicon.Session/`) build N sessions over one `LoopbackNetwork`,
each over its own world, peer 0 ordering every turn, with k and the slot count from the caller;
`ScenarioPeers` (`src/Economicon.Cli/`) plays a shipped scenario as N such peers. The peers never share a
world and never share a session: the only thing in common is the transport and the turn peer 0 sends over it.

Evidence:

- `GREEN in 38.2s` (build 10.3s, fast tests 25.7s, guard scan 2.3s).
- `dotnet test tests/Economicon.Session.Tests --filter "FullyQualifiedName~PeerGroupTests"` —
  `Passed: 14, Total: 14, Duration: 259 ms`. The cases that carry the acceptance criteria:
  `Build_FourWorlds_GivesEachPeerItsOwnSessionOverOneNetwork`,
  `PeerOwning_MoreSlotsThanPeers_GivesSlotToThePeerItsNumberFallsOn` (six slots over four peers),
  `Submit_ACommandOfASlot_SendsItFromThePeerThatOwnsThatSlot`,
  `TryAdvance_AtTurnDelayTwo_AppliesTheSameCommandsOnEveryPeerInTheSameOrder`,
  `TryAdvance_AtTurnDelayTwo_LeavesEveryPeerTheSameWorld`,
  `TryAdvance_OnAPeerWhoseTurnHasNotArrived_RunsNoTick` (criterion 3's proof that no peer advances early).
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ScenarioPeersTests"` —
  `Passed: 12, Total: 12, Duration: 4 m 54 s` (slow tier, as goal.md asks). Criteria 4 and 5 are
  `Run_AtTurnDelayTwo_AppliesTheSameCommandsOnEveryPeerInTheSameOrder` and
  `Run_AtTurnDelayTwo_HoldsTheScenariosClaimsOnEveryPeer`, each at k = 2 over `core-load`, `autosave-load`
  and `turn-order` at N = 2 and N = 4. The first compares every peer's command log record for record (tick,
  slot, sequence, type, payload), so a peer that applied the same commands in a different order fails it;
  `turn-order` logs 10 records on every peer, which is its 9 applied plus the 1 its world refused, so
  "rejected ones included" is what is being compared. The second counts the peers whose every claim held:
  6 of 6 on `turn-order`, 4 of 4 on `autosave-load`, at both peer counts.
- Looked at (visibility rule): `econ run scenarios/turn-order.json --json` → exit 0,
  `"assertions":{"total":6,"failed":0}`, `"commands":{"submitted":10,"applied":9,"rejected":1}`, and
  `econ replay runs/.../replay.erpl --json` → `"rejected":1` with `{"tick":4,"slot":2,...,"reason":
  "engine:turn-order-no-such-mark"}`. The single-peer run at k = 1 refuses the same order on the same tick as
  the peered runs at k = 2 do, which is what the submission shift below is for. A peered run has no verb of
  its own yet; T5 adds `econ run --peers N` and the fields a reader sees.

### Decision: What shape does the public N-peer call take? (T1, 2026-12-14)

**Options:**
(a) A type that owns the peers - `PeerGroup`, built by `PeerGroupBuilder` from the worlds the caller built -
holding one `PlaySession` per peer over one `LoopbackNetwork`, routing a slot's command to the peer that owns
it and advancing every peer through one call. GGRS, the maintained Rust lockstep library, has each client
build its own session and hand its local players' input to it by handle (`add_local_input(handle, input)`,
`docs/sessions.md`), and its test-only `SyncTest` session is the same idea for one process: the library owns
the local participants rather than making the caller route them.
(b) Return N independent sessions and let every caller route slots to peers, drive peer 0 first and check that
no peer ran early. Every caller - this goal's tests, T5's verb, T6's mod scenarios, T7's benchmark - would
repeat that routing, and a caller that got the order wrong would get a drift that looks like an engine bug.
(c) Give `PlaySession` a peer count and let one session hold N worlds. It would put multiplayer's N-world
case inside the type single-player uses, and the worlds would share a session's buffers, which is the one
thing goal.md's *Rejected* list rules out ("one shared world stepped once for all peers").

**Sources:** https://docs.rs/crate/ggrs/latest/source/docs/sessions.md,
https://docs.rs/crate/ggrs/latest/source/docs/setup.md,
https://docs.rs/crate/ggrs/latest/source/docs/main-loop.md (read this session: GGRS 0.13's session builder,
`add_local_input`, `advance_frame`, and "All participating clients create their own `P2PSession`"),
https://github.com/pond3r/ggpo (GGPO, the C library GGRS follows),
https://warman.pages.dev/blog/determinism-in-a-lockstep-simulation (a same-process test can miss what differs
between processes, which is why the peers here are worlds, not threads). No engine was found that ships a
multi-peer in-process harness, so the shape is ours to choose.

**Chosen:** (a). The caller passes the worlds in, because only the caller knows what a world is built from
(`ScenarioFile` is internal to `Economicon.Cli`, and a game builds its worlds its own way); everything a peer
group does the same way for every caller - the transport, the slot routing, the ordering peer and the "no
tick before its turn" check - lives in the group. `PeerGroup.TryAdvance` advances peer 0 first and then every
other peer, and throws naming the peer and the tick if one of them waits, because over loopback peer 0 has
already sent that turn to all of them: a peer that waits is an engine fault, not a late peer.

### Decision: Which peer owns a player slot when there are more slots than peers? (T1, 2026-12-14)

**Options:**
(a) Round-robin: slot s belongs to peer `s % N`. With the four slots of `turn-order.json` at N = 3 the peers
own {0, 3}, {1} and {2}: every peer owns at least one slot whenever N <= S, so every peer submits in every
run and the "no peer advances before its turn" case is exercised on all of them.
(b) Contiguous blocks: peer p owns `[p * S / N, (p + 1) * S / N)`. At S = 4, N = 3 that is {0, 1}, {2} and {}:
a peer that owns nothing never submits, so a run of three peers tests two submitting peers and one silent
one, which is strictly less than (a) tests.

**Sources:** The experiment is the goal's own scenario: `scenarios/turn-order.json` has 4 slots, and the goal
asks for N = 2 and N = 4, so both mappings agree at those two counts and differ only at N = 3, which T5's
`--peers` range (2 to 8, questions.md A3) admits. GGRS leaves the mapping to the caller (a player handle is
added to a session by the client that owns it, `docs/setup.md`), so there is no prior art to follow here.

**Chosen:** (a), as questions.md A2 assumed. It is one modulo in `PeerGroup.PeerOwning`, it never leaves a peer
without a slot while there are slots to go round, and it is what the tests at N = 2 and N = 4 and the
six-slots-over-four-peers case check.

### Decision: Where does a peered scenario run live? (T1, 2026-12-14)

**Options:**
(a) A new `ScenarioPeers` beside `ScenarioRun`: N worlds, one claim set and one in-memory command log per
peer, no run folder, no report, no replay, no hitch capture. 295 lines.
(b) Make `ScenarioRun` take a peer count. Everything it holds is per-world - the run folder's four files, the
report, the replay, the per-system times, the hitch capture - so N peers would mean N folders and N reports
for one run, and every one of those pieces would have to learn an index. The verb that reads a report
(`econ run --json`) would change shape before T5 decides what a peered run reports.

**Sources:** The measurement is the code: `src/Economicon.Cli/ScenarioRun.cs` is 399 lines plus
`ScenarioRun.Hashes.cs`, `ScenarioRun.Orders.cs` and `ScenarioRun.Zones.cs` (120 more), of which the world,
the claims and the scripted commands - what a peer actually needs - are about 40.

**Chosen:** (a). T5 is the task that decides what a peered run reports, and it can give `ScenarioPeers` the
report shape it picks without touching single-player runs. What the two share is already shared:
`ModuleCatalog.Build` per peer (fresh module instances, the scenario's own seed and settings),
`ScenarioAssertions.Over` per world, and `ScriptedCommands`, which got a second `SubmitThoseAfter` overload
that submits through the group instead of through one session.

**Inbox sizing at N = 4 (questions.md A5).** Each peer's inbox holds `LoopbackNetwork.DefaultInboxByteCapacity`
= 1 MiB and no message may exceed `PlaySessionBuilder.DefaultMessageByteLimit` = 163,853 bytes, so a peer's
inbox holds at least 6 turns of the largest size the session can send, whatever the peer count: the turn peer
0 sends is one message per peer, and a peer polls its inbox every tick. `turn-order.json`'s largest turn is 5
orders of 4 payload bytes. No capacity knob is exposed on `PeerGroupBuilder`: no caller needs one, and goal.md
asks for a fix here only if a shipped scenario reaches the limit.

**Owner-open file changed:** `src/Economicon.Session/PublicAPI.Unshipped.txt` — the 21 `PeerGroup` and
`PeerGroupBuilder` entries, because a public type that is not declared there fails the build.

**Follow-ups (not tasks):**

- T5 decides what a peered run reports (`econ run --peers N --json`): peer count, per-peer claims and the
  commands each applied. `ScenarioPeers` exposes the claims and the command log per peer already.
- The twelve peered scenario cases take 4 m 54 s, almost all of it `core-load` and `autosave-load` at 200
  ticks over 100,000 entities. They are slow-tier, which is where goal.md puts them, but T8 should watch that
  number when the CI job runs them.
- `NoTestFileButTheSampleDataPacksOwn_NamesOne` (content tests) took 4.0 s once on this busy PC and failed the
  3 s fast-tier bound; the immediate re-run was 1.3 s. Unrelated to this task, worth a look if it recurs.

- 2026-12-15 orchestrator: lane restarted fresh on main's lean rules. An earlier, unchecked attempt at T2 (9 files, never green) is saved on branch `wip/m2-multi-peer-checks-t2`; reuse any of it only if it helps, otherwise start T2 clean.

## 2026-12-15 - T2: compare every peer's state hashes at each checkpoint

A group now checks itself as it ticks. After every tick `PeerGroup.TryAdvance` compares, store by store, the
hash each peer's world just recorded against peer 0's (the ordering peer, design section 8), counts the
checkpoints it compared in `CheckpointsCompared`, and lists the first checkpoint at which a peer differed in
`Mismatches` as a `PeerHashMismatch` (tick, peer, store as `pack:name`, expected and found hash). A peer whose
world holds a different list of stores is refused when the group is built, naming the peer and the store, since
no checkpoint of such a world could be compared store by store. `ScenarioPeers` passes both figures through, so
a scenario run can be asked the same questions; printing them is T5's.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` -> `[ok] build 13.6s, [ok] tests (fast) 22.6s,
[ok] guard scan 2.0s, GREEN in 38.2s`. New fast tests (`PeerHashCheckTests`, 7 passing in 108 ms):
`TryAdvance_EveryPeerAgreeing_ReportsNoMismatchAndCountsEveryCheckpoint`,
`TryAdvance_BetweenTwoCheckpoints_ComparesTheCheckpointTicksAlone`,
`TryAdvance_OnePeersTableStoreDrifting_NamesTheTickThePeerAndTheStore`,
`TryAdvance_OnePeersComponentDrifting_NamesTheTickThePeerAndTheStore`,
`TryAdvance_FourPeersAndOneDrifting_NamesNoPeerThatAgrees`,
`Build_WorldsOfDifferentStores_RefusesTheGroup` and
`TryAdvance_AtACheckpointAfterWarmUp_AllocatesNothingOnTheTickThreadOrAnyWorker` (100 warm-up + 1000 measured
ticks of two peers: 0 bytes on the tick thread and 0 on the workers of both peers' pools). New slow test
`ScenarioPeersTests.Run_AtTurnDelayTwo_ComparesEveryCheckpointAndFindsNoMismatch` at 2 and 4 peers (2 passing
in 62 ms): `turn-order` hashes every tick, so its six ticks are six checkpoints compared with no mismatch.

**Looked at:** `econ run scenarios/turn-order.json --json` -> `"pass":true, "ticksRun":6`, and the run's
`report.json` `hashTrail`, which holds one hash for each of ticks 0 to 5 - the same six checkpoints the peered
run compares, there per store rather than combined. No verb shows a peered run yet; that is T5.

### Decision: do checkpoint hashes cross the transport as messages, or are they read in-process? (T2, 2026-12-15)

**Options:**
(a) Read each peer's `World.HashTrail` in-process. The group already holds every peer's world, and after a tick
the latest `StoreCount` entries of each trail are that tick's hashes, in ordinal store-id order, each with its
store id (`src/Economicon.Sim/HashTrail.cs`, `src/Economicon.Sim/World.Tick.cs:79`). A checkpoint costs
`(N - 1) x StoreCount` `ulong` comparisons and no allocation: the mismatch list is taken at `N - 1` when the
group is built.
(b) Send the hashes over the loopback transport as a new message kind. The report has to name the differing
store by `pack:name`, so a peer would have to send every store's hash each checkpoint (not one combined hash),
or send one hash and then be asked for the stores on a second round trip. Either way it is a new message kind
with its own writer, bounded reader and fuzz surface (T4), and a peer's answer arrives a tick or more after the
checkpoint it describes, so the group would report a mismatch later than the tick it happened on.

**Sources:** the code opened this session - `src/Economicon.Sim/HashTrail.cs` (tick-major ring, store id per
entry), `src/Economicon.Sim/World.Tick.cs:55-95` (every store's hash recorded at a checkpoint tick),
`src/Economicon.Session/PeerGroup.cs` (holds the worlds already) - and the measurement in the allocation test
above: 1000 compared checkpoints of two peers allocate nothing on any thread.

**Chosen:** (a). The check is for peers in one process, which is what this goal runs; a real network session
will carry hashes in its own messages, and that message is T4's and T5's business, not this check's. Nothing
of (a) has to be undone for it: the comparison itself takes two trails and is reused as it stands. Reading
in-process also names the store for free and reports at the tick of the drift.

**Routine choices (one line each).** Compared store by store rather than through `FinalStateHash()`: one walk
both finds the drift and names the store, and a combined hash would need a second walk to say which store.
Stopped after the first differing checkpoint, as `ReplayDifference` does: every later tick follows from drifted
state, and a fixed list keeps the comparison allocation-free. Took peer 0 as the reference because it already
orders the turns (design section 8), which is what makes acceptance 5 - the three peers that agree are never
named - a property of the check and not of the test.

**Owner-open file changed:** `src/Economicon.Session/PublicAPI.Unshipped.txt` - the `PeerGroup`
`CheckpointsCompared` and `Mismatches` entries and the `PeerHashMismatch` record struct, because a public type
that is not declared there fails the build.

**Follow-ups (not tasks):**

- A world may hold two stores of one id only if the world builder allows it; the refusal compares the ordinal
  lists pairwise, which is all a group needs. The richer refusal - different module lists, same stores - is T3.
- `WorldHost` (session tests) builds one world per host: two worlds from one host throw on the duplicate metric
  series. Its summary still says two worlds of one host are the same world twice; worth correcting when a task
  next touches that file.
