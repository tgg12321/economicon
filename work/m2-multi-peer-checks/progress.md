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

## 2026-12-15 - T3: refuse an authority-tier world or a differing module list at the start

Two checks now run in `PeerGroup`'s constructor, both before a single `PlaySession` exists and so before any
peer can tick: a world running a system from a tier A assembly is refused naming that system, and a peer whose
claimed module list is not the ordering peer's is refused naming the module and both versions (or the one
version, where only one peer has it). Both throw `SessionStartRefusedException`, which carries `Peer`, `What`,
`Found` and `Expected` beside its message so T5's `--json` can print the refusal as fields rather than prose.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - GREEN in 35.1s (build 10.1s, tests (fast) 23.1s,
guard scan 2.0s). `SessionStartCheckTests`: 6 passed, 204 ms -
`Build_AWorldRunningAnAuthorityTierSystem_RefusesTheGroupNamingTheSystem`,
`Build_APeerAtAnotherVersionOfAModule_RefusesTheGroupNamingTheModuleAndBothVersions`,
`Build_APeerMissingAModuleTheOrderingPeerLoaded_RefusesTheGroupNamingTheOneVersion`,
`Build_APeerLoadingAModuleTheOrderingPeerDidNot_RefusesTheGroupNamingTheOneVersion`,
`Build_APeerLoadingMoreModulesThanAClaimCarries_RefusesTheGroupNamingTheLimit`,
`TryAdvance_PeersOfOneModuleListAndNoAuthorityTierSystem_RunsEveryTickOnEveryPeer` (five ticks on both peers,
no mismatch, equal final state hashes). The whole session suite: 91 passed, 0 failed.

**The tests bite.** Making every peer claim the ordering peer's own list (one line in
`RefusePeersClaimingOtherModules`) fails 4 of the 6; the two that still pass are the tier A refusal, which
never reaches the claim, and the run that has nothing to differ over.

**Looked at:** `econ info --json` reports each loaded assembly with its tier (`Economicon.Core` L,
`Economicon.Sim` L, presentation assemblies null), which is the same stamp read at run time that the new
`World.GetSystemTier` reads - the CLI loads no tier A assembly, so none is listed. `econ run
scenarios/turn-order.json --json` still passes (6 ticks, 9 of 10 commands applied) after `ScenarioPeers` was
changed to keep each peer's module list. A peered run cannot be driven from the CLI until T5 wires
`econ run --peers`; the refusal's exit code and JSON shape are that task's.

### Decision: where the module-list check runs (T3, 2026-12-15)

**Options:** (a) A session-start message, kind byte 3, from every peer to the ordering peer, carrying each
module's ID and version; the ordering peer reads it with `ByteReader` and compares it with its own list.
(b) Compare the lists in `PeerGroup` directly, as T2's hash check reads the worlds in process: both lists are
in hand, so no message is needed for peers inside one process. (c) Hash each peer's list into one number and
compare the numbers: one small message, but a difference names no module.

**Sources:** the code opened this session - `src/Economicon.Core/ByteReader.cs` and `ByteWriter.cs` (the
bounded reader and `ReadCount(name, limit, smallestElementSize)`), `src/Economicon.Session/PeerMessage.cs`
(kinds 1 and 2 and the layout table), `src/Economicon.Persistence/ReplayedRun.cs`
(`RefuseUnlessTheseModules`: the two-pass comparison and the wording a replay already refuses with),
`src/Economicon.Persistence/ReplayReadLimits.cs` (`MaxModules` = 256); goal.md, *Agents decide*, which
suggests a session-start message to peer 0; plan.json T4, whose acceptance names "the session-start message
carrying the module list" as definite where it treats checkpoint hashes as conditional.

**Chosen:** (a). On a real network the ordering peer cannot see a remote peer's modules at all, so the list
has to cross the wire and be read as untrusted bytes; writing that message now is what T4 fuzzes, and T2's
in-process hash comparison is the one that stays in process because a network session will carry hashes in
its own messages anyway. (a) also gives `m3-schema-session-checks` the place its content fingerprint belongs:
the fingerprint joins this same claim, and a claim read whole and compared field by field reports the first
difference and refuses once, however many parts it grows - two separate checks would refuse twice for one
mismatched build. (c) is out because the goal asks for an error naming the module and both versions.

### Decision: how a system's tier is read while the game runs (T3, 2026-12-15)

**Options:** (a) Read `SimAssemblyAttribute` off the assembly of the `ISystem` instance a world's schedule
holds, through a new `World.GetSystemTier(int order)`. (b) Carry the tier in `SystemRegistration` /
`SystemDeclaration`, so a module states its systems' tier as data. (c) Carry it on the module and take every
system of a module to be its module's tier.

**Sources:** the code opened this session - `quality/Economicon.props` (which stamps
`[assembly: SimAssemblyAttribute(SimTier.X)]` into every project that sets `<EconomiconSimTier>`, so the tier
is already on the assembly and nowhere else), `src/Economicon.Cli/EngineAssembly.cs:28` (`econ info` reads exactly
that attribute per loaded assembly, and its output this session lists each one's tier), `src/Economicon.Sim/Schedule.cs:44` (`SystemAt`, the instance a world
holds), `src/Economicon.Sim/SystemDeclaration.cs` and `SystemRegistration.cs` (neither carries an assembly or
a tier); `.claude/rules/determinism.md` and design section 5 for what tier A means.

**Chosen:** (a). The tier is a fact about the assembly the compiler stamped, and reading it keeps one source:
(b) and (c) let a module declare a tier its assembly does not have, which is a lie the build cannot catch, and
both are a public API change modders would have to fill in for a property the compiler already knows. The
reflection is one attribute lookup per system at session start, never in a tick, and reflection is not banned
in simulation assemblies. An unstamped assembly reads as null and is allowed: test and CLI modules carry no
tier, and only tier A is refused.

**Routine choices (one line each).** Took the module lists from the caller as `PeerGroupBuilder.Modules`
rather than from the worlds, because a `World` keeps its stores and systems and not the modules and versions
they came from, and because M3's content fingerprint will come from the host for the same reason. Bounded a
claim at 256 modules, the same bound a replay reads its module list under (`ReplayReadLimits.MaxModules`), and
refused a larger list where it is written as well as where it is read, so no peer can send a claim no peer
could take back (workflow doc, *a boundary, not completeness*). Compared IDs and versions and not their order,
because the order modules register in changes a world's stores and peers whose stores differ are already
refused one check earlier. Put the tier A module in `testmods/TestMod.Authority/`, beside `TestMod` and
`TestMod.Presentation`. Gave the module-list tests a content-only module (`TradeRulesModule`, registering no
store and no system) so a difference in the list is not also a difference in the stores, which the earlier
check would catch first.

**Owner-open files changed:**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - the `World.GetSystemTier` entry, because a public member that
  is not declared there fails the build.
- `src/Economicon.Session/PublicAPI.Unshipped.txt` - the `PeerGroupBuilder.Modules` and
  `SessionStartRefusedException` entries, for the same reason.
- `.github/macos-gate.slnf` - `TestMod.Authority` added, because `GateSolutionTests` requires the macOS gate
  filter to hold every project of the solution but the ones that need a GPU.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` - `TestMod.Authority` added to the roster
  of projects held apart from presentation, which is the list that test keeps so a simulation assembly added
  later cannot go unchecked; the per-project rule now covers it.

**Follow-ups (not tasks):**

- A peer's claim is sent and drained inside `PeerGroup`'s constructor because a `PlaySession` throws on a kind
  byte it does not know. Once T5 builds real sessions over a socket, the claim belongs in a start handshake
  the session itself runs, not in the group's constructor.
- `SessionStartClaim.Read` is called only on messages this process wrote; T4 fuzzes it against arbitrary bytes.

## 2026-12-15 - T4: read every peer message with the bounded reader and fuzz it

The only message this goal adds that crosses the transport is the session-start claim (kind 3): T2's decision
compares checkpoint hashes in process (`PeerGroup.CompareTheStateHashesOf`), so no hash message exists to
read. `SessionStartClaim.Read` now takes the peer it came from and the tick, refuses a message longer than
`SessionStartClaim.MostBytes` (36,869: the kind byte, the count and 256 modules whose IDs are each as long as
an ID may be) before reading a single field of it, refuses a negative version part the way `ByteReader`
refuses a negative entity slot, and wraps every `ByteFormatException` it throws with `Peer <n> at tick <t>:`
while keeping the offset and the field name as fields. `PeerGroup.MostPeers = 16` caps a group at the peers
whose claims fit the ordering peer's inbox at once, refused in `PeerGroupBuilder` with a message that names
the cap.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - GREEN in 59.2s (build 35.7s, tests (fast) 21.6s,
guard scan 1.9s). `SessionStartClaimTests`: 6 passed, 59 ms - the largest claim a peer can send reads every
module back and is inside both `MostBytes` and `PlaySessionBuilder.DefaultMessageByteLimit`
(`Read_TheLargestClaimAPeerCanSend_ReadsEveryModuleBackWithinTheLimit`), and one refusal test per fault, each
asserting the peer and the tick are named: cut short of its last module, over the bytes a claim may take, a
module count changed to 0xFF, a message of another kind, a negative version.
`SessionStartClaimFuzzTests`: 2 passed, 580 ms - `Read_RandomAndDamagedClaims_...` (2,000 cases, fast) and
`[Category("Slow")] Read_ManyRandomAndDamagedClaims_...` (100,000 cases), both catching `ByteFormatException`
alone, so any other exception fails the test. The slow run refused 85,358 and read 14,642 whole; the fast one
1,685 and 315. Both counts are asserted above a two-hundredth of the cases, so neither side can go vacuous.
`PeerGroupTests`: 17 passed, 2 s, three of them new -
`Build_TheMostPeersEachClaimingTheLargestModuleList_StartsTheGame`,
`Build_TheMostPeersWhereTheLastClaimsAnotherVersion_RefusesThatPeer` (which proves every one of those largest
claims really is read, not just sent) and `Constructor_MoreWorldsThanAGroupPlays_Throws`.

**The tests bite.** Removing the length check leaves the oversized-claim test failing on the count bound
instead of the length bound; dropping the peer-and-tick wrap fails all five refusal tests; dropping the
negative-version refusal makes the fuzz test throw `ArgumentOutOfRangeException` out of `ModuleVersion` on
damaged bytes rather than refuse.

**Looked at:** no CLI surface reaches a peer group until T5 wires `econ run --peers`, so the refusals were
read by printing them from the claim tests with `--logger "console;verbosity=detailed"` (the prints were then
reverted): `Peer 3 at tick 7: At byte 577, reading claimed module version patch (Int32): needs 4 bytes, 3
left.` and `Peer 3 at tick 7: At byte 28, reading claimed module version minor: a version part cannot be
negative, found -2.` The second was reworded to the reader's own `name (kind)` form afterwards so every
refusal of a claim reads the same way. `econ info --json` and `econ diag` still run (contract version 0, 15
job threads; the diag run wrote `20261215-071512-a8f659`).

**Routine choices (one line each).**

- Chose a claim bound computed from the format (`MostModules` x the largest module) over a round number: a
  number the format derives cannot drift away from what a legal claim takes.
- Chose refusing a negative version inside the claim read over validating in `ModuleVersion`: the bytes are
  the untrusted thing, and `ModuleVersion` is a value a peer already parsed.
- Chose `InternalsVisibleTo` for the test assembly over a public seam: `PeerGroup` makes its own network and
  drains claims in its constructor, so no public call can hand `Read` damaged bytes, and 100,000 peer groups
  would not fit the slow tier. `InternalsVisibleTo` is how the repo already tests internals.
- Chose a shared `Plays.LongestNamedModules(count)` helper and a settable `TradeRulesModule.Named` over a
  per-fixture copy: both the claim tests and the peer-group tests need the largest legal module list.

**Owner-open files changed:**

- `src/Economicon.Session/PublicAPI.Unshipped.txt` - `PeerGroup.MostPeers` added, because a public member the
  file does not declare fails the build.

**Follow-ups (not tasks):**

- `PeerGroup` writes a claim into a `ByteWriter(PlaySessionBuilder.DefaultMessageByteLimit)` where
  `SessionStartClaim.MostBytes` would do: the buffer is four times the largest claim, once per peer at start.
- Draining each claim as it arrives instead of after all are sent would lift `MostPeers` past the inbox's 28;
  the T5 handshake is where that belongs, with the T3 follow-up about moving the claim out of the constructor.

## 2026-12-15 - T5: econ run --peers, its exit codes, JSON and help entry

`econ run <scenario> --peers N` plays the scenario as N in-process peers of one game at turn delay 2,
comparing every peer's state hashes store by store at each checkpoint, instead of writing a run folder.
`ScenarioPeers` gained `MostPeers = 8` (A3), `TurnDelay`, `SystemCount` and an error boundary: a system that
throws ends the group's run and is reported as `PeerError` (the peer, then the tick, system, module and
message that `ScenarioRun` already reports for a single world, through a shared `RunError.Of`). The peer is
found as the first world still on the tick that was running, since a world that threw never left it.
`RunCommand` parses `--peers`, refuses a count outside 2 to 8 before reading the file (exit 2) and `--trace`
with it (exit 2, a peered run writes no run folder to hold a trace), then prints either lines for a person or
`PeeredRunSummary` for a tool: scenario, pass, peers, turn delay, seed, ticks run, systems, checkpoints
compared, whether they agreed, the mismatches (tick, peer, store, expected, found), every peer's claims and
any engine errors. A start the engine refuses prints its line on the error stream and `PeersRefused` on the
output stream, as a refused playback does, and exits 3. `SayWhatDidNotHold` now takes an optional peer, so a
solo run's output is byte-identical to before.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - GREEN in 75.9s (build 46.0s, tests (fast) 27.9s,
guard scan 2.0s). `dotnet test tests/Economicon.Cli.Tests` (whole project, slow tests included): Passed! -
Failed: 0, Passed: 1251, Skipped: 0, Total: 1251, 14 m 44 s - which is criterion 5, that `econ run` without
`--peers` behaves exactly as today, including its goldens. `RunPeersTests`: 16 passed, 172 ms, covering each
criterion - `Run_WithPeers_PlaysTheScenarioAsThatManyPeers` (exit 0 when every checkpoint agrees),
`Run_WithPeersWhoseStateParts_FailsNamingTheTickPeerAndStore` (exit 1),
`Run_WithPeersWhoseClaimDidNotHold_Fails` (exit 1), `Run_WithPeersWhoseSystemThrew_SaysWhereAndStops`
(exit 3), `Run_WithPeersClaimingOtherModules_RefusesTheRun` (exit 3), `Run_WithTooFewPeers_` /
`Run_WithTooManyPeers_SaysWhatOneRunPlays` (exit 2), `Run_WithPeersAndTrace_RefusesBoth` (exit 2), and four
`--json` tests ending in the golden `RunPeersJson`. `HelpCommandTests`: 29 passed - the run verb's option list
now holds `--peers`.

**The tests bite.** Dropping the peer from `PeerError` fails the engine-error test on which peer is named;
returning 1 instead of 3 for an engine error fails it on the code; printing the refusal only to the error
stream fails the refusal's JSON test; leaving `--trace` through writes a run folder a peered run has no path
for and fails the trace test; adding `--peers` without the `Verbs.cs` entry fails
`Help_WithJson_GivesTheRunVerbEveryOptionItTakes`.

**Looked at:** `econ run scenarios/turn-order.json --peers 4` - `Ran 'engine:turn-order' as 4 peers at turn
delay 2: 6 of 6 ticks of 1 systems, seed 1. Pass.` / `Compared 6 checkpoints of every peer's state: they
agree.`, exit 0; the same with `--json` on one line, with `"peers":4,"turnDelay":2`,
`"checkpointsCompared":6,"checkpointsAgreed":true`, four claims entries (6 claims each, 0 failed) and empty
mismatches and errors. With `--runs` pointed at a fresh folder, no folder was written at all, which is what
the JSON says. `--peers 9` printed `Cannot run as 9 peers: econ run --peers plays a scenario as 2 to 8
peers.` (exit 2) and `--peers 2 --trace` printed `Cannot run as peers with --trace: a peered run writes no run
folder to hold a trace.` (exit 2). `econ help --json` lists `--peers count` in the run verb with its means
text and the widened exit texts for 0, 1 and 3.

**Routine choices (one line each).**

- Chose parsing `--peers` in `RunCommand` over `RunOptions`: `RunOptions` is shared with `econ sweep`, which
  plays no peers.
- Chose checking the count before reading the scenario file over after: a usage error should not depend on a
  file being readable.
- Chose stopping the tick loop at the first disagreement over playing to the end: the first divergence is what
  a person debugs, and later ticks are all downstream of it.
- Chose ignoring `--runs` and `--hitches` with `--peers` but refusing `--trace`: the first two only name where
  a run folder would go, while `--trace` asks for a file a peered run never writes.
- Chose keeping `claims[n].claims.{total,failed,listed}` nested over flattening it: `RunClaims` is then the
  same shape a solo run prints, so a tool reads one claims type.

**Owner-open files changed:**

- `tests/Economicon.Cli.Tests/RunPeersJson.verified.txt` - new golden, the one line
  `econ run scenarios/turn-order.json --peers 2 --json` prints; read field by field before committing. It is
  stable because a peered run writes no run folder and no time into its answer.

**Follow-ups (not tasks):**

- The render smoke tests sit close to the fast tier's 3 s limit on a busy PC (two runs this session came in at
  3.9 s and 3.0 s before later runs cleared); they would be steadier split or moved.
- A peered run could report which peer diverged *first* across stores rather than per store; today each
  mismatch names its own store and the run stops at the tick.

## 2026-12-15 — T6: TestMod's scenarios as 2 and 4 peers through the public API alone

**What changed**

- `tests/Economicon.Cli.Tests/TestModPeersTests.cs` (new, 10 tests). It discovers TestMod's shipped scenarios
  at runtime (`testmod/scenarios/*.json` beside the mod's assembly, ordinal-ordered, never listed by hand) and
  crosses them with the peer counts the goal names, 2 and 4.
- `testmods/TestMod/StockroomModule.cs`: `Version` became `{ get; init; }` (default still 1.0.0), so a catalog
  can hand one peer the mod at another version. The mod builds its own modules, so version drift between
  players can only be played out from the mod's side.
- `tests/Economicon.Cli.Tests/ModWorld.cs`: exposes the `Modules` its world was built from, which is what a
  peer of that world claims to the others at session start.

**Each criterion and the test that proves it**

1. *Every shipped scenario as 2 and as 4 peers, equal hashes at every checkpoint* —
   `Run_WithAScenarioTheModShips_AsPeers_AgreesAtEveryCheckpoint(scenario, peers)`, slow tier, four cases
   (two scenarios x two peer counts). Asserts exit 0, `peers` as asked, `checkpointsCompared` positive,
   `checkpointsAgreed` true, `mismatches` empty, `ticksRun` equal to the scenario's ticks, and one claims
   entry per peer with zero failures. Guarded by a fast test,
   `TheScenariosTheModShips_AreFoundBesideTheModsAssembly`, so the case source can never silently find nothing.
2. *Scripted commands from two slots applied identically on every peer, in the same order* —
   `TryAdvance_WithTheModsCommandsFromTwoSlots_AppliesThemInTheSameOrderOnEveryPeer` (command logs of all
   peers equal the ordering peer's, and are not empty) and
   `..._LeavesEveryPeerTheSameWorld` (hash trails equal, and both slots' lanes hold the crates they sent), each
   at 2 and 4 peers.
3. *A peer holding TestMod at another version is refused, naming TestMod and both versions* —
   `Run_WithAPeerHoldingTheModAtAnotherVersion_RefusesTheRun_NamingTheModAndBothVersions`: exit 3, the error
   names `Peer 1`, `testmod:stockroom`, `1.0.0` and `1.0.1`; the JSON form carries `"pass":false` with the
   same module id.
4. *No engine file names TestMod* — `git grep -in testmod -- src/ quality/` prints nothing and exits 1
   (`git grep -il testmod -- src/` likewise); `git ls-files src quality | grep -ic testmod` is 0. Output:

   ```
   $ git grep -il testmod -- src/
   exit 1
   $ git grep -in testmod -- src/ quality/
   exit 1
   $ git ls-files src quality | grep -i -c testmod
   0
   ```

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1` — `GREEN in 39.3s` (build 13.4s, fast tests 23.7s, guard scan 2.1s).
  Three earlier runs this session were red only on pre-existing render-smoke and job-measurement timing tests
  going over the fast tier's 3 s limit while the owner's PC was busy (Chrome, Discord, two game launchers,
  MSI Afterburner, all above 30 s CPU); each passed alone in 163 ms and 1 s respectively. Nothing in this
  change touches them.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~TestModPeersTests"` — 10 passed, 1 s.
- Looked at the work, not only the tests: the peered runs' JSON, read through the in-process entry point
  (`"scenario":"testmod:dispatch-desk-orders","pass":true,"peers":4,...,"checkpointsCompared":4,
  "checkpointsAgreed":true,"mismatches":[],...` and `"testmod:stockroom-deliveries"` with `"ticksRun":10,
  "checkpointsCompared":2`), and the refusal's line
  `Peer 1 has module 'testmod:stockroom' version 1.0.0 where peer 0 has module 'testmod:stockroom' version
  1.0.1, so the two would not simulate the same game.` The real `econ` binary cannot run a mod's scenarios —
  its catalog holds no mod's modules, which `TestModScenarioTests` already covers — so the in-process JSON is
  the look.

**Decisions (routine, one line each)**

- Chose the public `Program.Run` entry point over the internal scenario-peers helper for criterion 1: the
  criterion says the public API alone, and the helper is `internal`.
- Chose the public peer-group builder with one command log per peer, plus each world's hash trail, over the
  command-line route for criterion 2: a peered run reports agreement, not the order each peer applied commands
  in, so only the per-peer logs can show identical order.
- Chose a catalog whose stockroom module drifts on one instance over editing the scenario files for
  criterion 3: the scenario keeps naming 1.0.0, so the difference is between peers alone, which is the case a
  player hits.

**Notes for review added by this change:** none. The four the gate lists (the macOS gate filter, two declared
public API files, the peered-run golden) all predate this task and carry their reasons in earlier entries.

**Follow-ups**

- The mod's two shipped scenarios are the whole case source; a third scenario with more slots would widen
  criterion 2's coverage without new engine work.
- A peer could be handed a module the others do not have at all (not just another version); the refusal path
  for that is covered by the session tests, not from a mod's side.

## 2026-12-15 — T7: the `peers-load` bench scenario, its zero-byte proof and its first baseline

**What changed**

- `src/Economicon.Cli/CoreLoadPeers.cs` (new): four `core-load` worlds on one shared 8-worker pool and one
  shared profiler, built from one seed, run either as four independent worlds or as a four-peer group at
  k = 2 (`ScenarioPeers.LongestTurnDelay`). It owns the worlds, the group and their disposal, and exposes the
  live entity count, the checkpoints compared, the mismatch count, the per-system times and the state hashes.
- `src/Economicon.Cli/EngineSuite.PeersLoad.cs` (new): the pair `engine:core-load-4-worlds` (the four worlds
  alone) measured first, then `engine:peers-load` (the same four played as four peers), both 5 warm-up and
  100 measured ticks, with `AddedCostLimit(engine:core-load-4-worlds, PercentOfItsMedian: 10)` on the peered
  half. Both halves report `liveEntityCount`, `peerMismatches` and their final state hash; the peered half
  also reports `checkpointsCompared`.
- `tests/Economicon.Cli.Tests/PeersLoadScenarioTests.cs` (new, 4 tests, one of them slow-tier): the pair is in
  the suite in that order, the peered half carries the limit, and an end-to-end JSON run shows both halves
  ending on the same non-zero hash with 400,000 live entities, 105 checkpoints compared and no mismatch.
- `tests/Economicon.Cli.Tests/PeersLoadAllocationTests.cs` (new): a peered tick allocates exactly zero bytes on
  the calling thread and on all eight workers after warm-up, with 120 checkpoints compared and no mismatch.
- `benchmarks/baselines.jsonl`: two lines for this PC, both written by `econ bench engine --record`, never by
  hand — the two new scenarios had no baseline, and a missing baseline is a budget failure.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the two new names added to its three scenario lists — a
  legitimate test change, because this task adds two scenarios to the suite the lists assert over.

**The numbers (owner's PC: AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
available to the agent job; Release, `econ bench engine --json`)**

The verification pass, both halves judged against the baselines recorded just before it:

| | median | 99th percentile | maximum | hitches | bytes |
|---|---|---|---|---|---|
| four worlds alone | 7,221,300 ns | 9,354,300 ns | 9,663,900 ns | 0 | 0 |
| the same four as four peers | 6,876,500 ns | 7,941,400 ns | 7,967,800 ns | 0 | 0 |

Ratio 0.95 against the 1.1 the goal allows. Both report `passes: true` with no failure line; both end on
`0xF4311D0C293E113D`, the peered half after 105 checkpoints compared with no mismatch. The committed baselines
are 6,895,500 / 9,377,600 / 9,522,600 ns for the four worlds alone and 7,064,300 / 8,120,000 / 8,350,500 ns for
the peered half (each the median of five separate runs, as `--record` requires).

Across seven Release passes the peered half came in at 0.95 to 1.01 times the four solo worlds in six of them.
The exception was a single loaded window where the peered half's 99th percentile and maximum spiked to 44 ms
and 51 ms and its median landed at 1.76 times the solo half. The budget was not loosened and no baseline was
re-recorded; the goal's allowance holds whenever the PC is not fighting the benchmark for cores.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1` — GREEN in 35.0 s (an earlier run, 42.5 s, also green). Two runs
  during the task were red only on the pre-existing render-smoke and job-measurement timing tests going over
  the fast tier's 3 s limit on the owner's busy PC; each passed alone in under 50 ms.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~PeersLoadScenarioTests"` — 4 passed, 17 s.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~PeersLoadAllocationTests"` — 1 passed,
  981 ms (zero bytes on the calling thread and on each of the eight workers).
- Looked at the work, not only the tests: seven Release `econ bench engine --json` reports. The whole suite
  exits 1 in each of them, and that predates this task: the verification pass reported 26 passed and 7 failed,
  every failure a pre-existing scenario over its own 99th-percentile or maximum budget on a PC that is never
  idle (`engine:diag-load` maximum 15,157,800 ns against a 2,000,000 ns budget, `engine:content-read` median
  379,501,300 ns against 300,000,000 ns, and five more). Neither new scenario has a tick budget of its own, so
  neither is judged on its absolute time; their only failure line before the baselines existed was the missing
  baseline.

**Decisions (routine, one line each)**

- Chose 100 measured ticks and 5 warm-up over the suite's longer runs: 100 ticks is the smallest count that
  gives the nearest-rank 99th percentile a whole tick to name, and it keeps a pass of the pair near 14 s.
- Chose one seed on all four peers over four different seeds (assumption A13): peers of one game play the
  same world, which is what the budget is about.
- Chose no command log on any peer: the budget measures the tick under the checkpoint comparison, and an empty
  turn still advances the group at k = 2.
- Chose to let `CoreLoadPeers` build its own worlds rather than reuse `EngineSuite`'s eight-world set: the
  existing `CoreLoadWorlds` sets the precedent, and the peered half needs worlds it can hand to a peer group.

**Criterion 5 needed no edit:** `.github/workflows/nightly.yml:60` already runs `econ bench engine --against
"$AGAINST" --json` over the whole suite, so `peers-load` joins the nightly job by being in `Scenarios()`. No
step was removed or allowed to fail.

**Notes for review added by this change:** none. The gate lists the same four entries as before (the macOS
gate filter, two declared public API files, the peered-run golden), all with reasons in earlier entries.

**Follow-ups**

- The pair runs only at four peers; the same load at 8 and 16 peers would show how the comparison cost grows,
  and needs no engine work.
- The two timing tests that go over the fast tier's 3 s limit on a busy PC are still worth a look; they
  predate this goal.

## 2026-12-15 — T8: the multi-peer CI job and the slow-tier run of every shipped scenario

**What changed**

- `.github/peered-scenarios.ps1` (new): walks a folder for `*.json` in ordinal name order, plays each file as
  every peer count it is given with `econ run --peers`, prints the file, the peer count, the exit code and the
  elapsed seconds per run, collects every non-zero exit and reports them all at the end. It exits 1 when the
  folder holds no scenario file, so a job that found none can never pass having compared nothing.
- `.github/workflows/ci.yml`: a new `multi-peer` job, a matrix of `windows-latest`, `ubuntu-latest` and
  `macos-latest` (Windows x64, Linux x64, macOS ARM64) with `fail-fast: false`, which builds `econ` in Release
  and runs the script over `scenarios` at peer counts 2 and 4 with two worker threads. The script finds the
  files itself, so a scenario shipped later is played with nothing to change in the workflow.
- `tests/Economicon.Cli.Tests/EveryScenarioAsPeersTests.cs` (new): the job's in-process twin in the slow tier.
  It discovers every file under the engine's shipped `scenarios/` folder and under TestMod's own scenario
  folder, and plays each as 2 and as 4 peers through `Program.Run`, asserting exit 0, the peer count, that
  checkpoints were compared, that every peer agreed, no mismatch, every tick run and no failed claim on any
  peer. A fast guard test asserts both folders are found non-empty, so the sweep can never silently shrink to
  nothing.
- `tests/Economicon.Cli.Tests/ModScenarios.cs` (new): the mod's scenario folder, its file list and its
  seven-module catalog in one place. `TestModPeersTests` (T6) now calls it instead of holding its own copy; no
  test of its was removed, renamed or skipped.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1` — GREEN in 71.9 s (build 47.4 s, fast tests 22.0 s, guard scan
  2.4 s), and GREEN in 34.7 s at the commit before the CI half.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~EveryScenarioAsPeersTests"` — 13 passed,
  0 failed, 0 skipped, 1 m 23 s (the guard plus 12 sweep cases: 6 scenario files × 2 peer counts).
- The no-file guard, run locally against an empty folder:

  ```
  > pwsh -NoProfile -Command "./.github/peered-scenarios.ps1 -Econ src/Economicon.Cli/bin/Release/net10.0/econ.dll -Folder tmp/t8/empty -Peers 2,4 -Threads 2"
  No scenario file under tmp/t8/empty. A multi-peer job that found none would pass having compared nothing.
  (exit 1)
  ```

- The whole sweep, run locally against `scenarios` with the Release build: all eight runs exit 0, ending
  `Every peered run passed.` with exit 0. Per run, e.g. `Ran 'engine:core-load' as 4 peers at turn delay 2:
  200 of 200 ticks of 13 systems, seed 1. Pass.` and `Compared 200 checkpoints of every peer's state: they
  agree.` Times (2 peers / 4 peers): autosave-load 1.6 / 3.0 s, core-load 1.6 / 2.9 s, diag-load 0.2 / 0.2 s,
  turn-order 0.3 / 0.3 s — 10.1 s for the set on the owner's PC, which is why no scenario size had to be
  reduced (goal.md, *Risks*).
- The failure path, run locally at a peer count the CLI refuses (`-Peers 9`): every file is still played,
  each line reads `exit 2`, the end lists all four as `<file> as 9 peers exited 2`, and the script exits 1.
  It was first proven by accident before the call moved to command mode: launched with `-File`, `-Peers 2,4`
  bound as the single value 24 and every run exited 2 with "Cannot run as 24 peers".
- CI run on the goal branch, the new job green on all three operating systems:
  https://github.com/tgg12321/economicon/actions/runs/49524016245 — every job `success`, `multi-peer
  (windows-latest)`, `multi-peer (ubuntu-latest)` and `multi-peer (macos-latest)` among them, beside the full
  check on all three. The job's own log carries the per-run line the *Risks* section asks for; on the macOS
  runner, autosave-load 3.4 / 6.2 s, core-load 3.0 / 5.5 s, diag-load 0.5 / 0.4 s and turn-order 0.4 / 0.5 s
  for 2 / 4 peers — about 20 s of runs, the slowest of the three runners. (An earlier run, 49513476052, had
  the same three jobs green before the PowerShell preference below was pinned.)

**Reasons for the "Notes for review" this change adds** (both files are `open` in
`quality/protected-paths.txt`, CI):

- `.github/workflows/ci.yml` — the task adds the multi-peer job itself (plan.json T8, criterion 1).
- `.github/peered-scenarios.ps1` — the job's one script, so all three operating systems run the same loop and
  the no-file guard can be proven locally rather than only on a push.

**Decisions (routine, one line each)**

- Chose a script in `.github/` over an inline workflow loop: `compare-trails.ps1` is already there as the
  precedent, one loop serves three systems, and the no-file guard is testable locally (criterion 2).
- Chose a job of its own over a step of `check`: a peer that drifts on one system is then named by a job, and
  the gate's own red is never mixed with it.
- Chose `--threads 2` over the eight some of the files ask for: a hosted runner has four logical CPUs, and the
  thread sweep already proves a thread count never changes a result.
- Pinned `$PSNativeCommandUseErrorActionPreference` to `$false`: PowerShell 7.4 made a non-zero native exit
  under `Stop` a terminating error and the three runners need not share a version; off, one failed run no
  longer aborts the sweep, so the list at the end names every peer count that drifted.
- Chose the plain human summary over `--json` in the job log: a reader of the log wants the tick count and the
  checkpoint verdict in words, and the elapsed line beside it carries the time the *Risks* section asks for.
- Chose to keep `TestModPeersTests` beside the new sweep rather than fold it in: it holds the mod's scenarios
  to more than agreement (its own command type from two slots, a peer holding the mod at another version). The
  catalog literal they shared moved to `ModScenarios`.

**A red full check from T7, fixed here**

The first full check since T7 landed (run 49516363600) was red on
`EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`: "33
scenarios: 31 passed, 2 failed", both failures "the baseline for this machine is missing" for
`engine:core-load-4-worlds` and `engine:peers-load`. That test records a zero baseline for every scenario of
the suite against a standing clock, and T7 added the two scenarios without adding their two lines. Two
`baselines.Record` lines fix it; nothing in the test's expectations was loosened. It passes in 4 m 44 s on the
owner's PC (`dotnet test tests/Economicon.Cli.Tests --filter
"FullyQualifiedName~Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad"` — 1 passed). `compare-trails` was red in
the same run only because no check job uploaded a trail: two were red on this test and the third never got a
macOS runner.

Both macOS jobs of run 49516363600 (the new one and the pre-existing check) ended `cancelled` at exactly 15
minutes with no step run — GitHub could not assign a macOS runner. The macOS evidence for this task is run
49513476052, where `multi-peer (macos-latest)` succeeded.

**Follow-ups**

- The job builds `econ` with `dotnet build` and runs it on `dotnet`; running the published NativeAOT binary
  instead would also prove the peer loop in the build games ship as, and needs no engine work.
- The sweep plays every file at 2 and 4 peers only; the 8-peer ceiling is exercised by the unit tests alone.

## Adversary round 1 (2026-12-15, commit cbf50c34)

**Verdict: FIX FIRST.** One blocking finding, seven non-blocking notes, three risks. The reviewer ran the full
gate in its own worktree at cbf50c34: green in 707.6 s, all six "Notes for review" lines with a reason here.

**Finding 1 (bug, becomes T9).** `PeerGroup` accepts peers whose worlds have different `CheckpointInterval`
and then reports a false mismatch between two provably identical worlds. `CompareTheStateHashesOf` gates on
`tick % _worlds[OrderingPeer].CheckpointInterval`, and `TheFirstStoreThatDiffers` compares each peer's last
`StoreCount` trail entries without ever checking `HashTrailEntry.Tick`, so a peer with a longer interval has a
stale tick at the tail and peer 0's tick-N entry is compared against its tick-M entry. The reviewer's probe
(two worlds, same module, same commands, intervals 1 and 5) reported "mismatch tick 1 peer 1 store play:stock"
where both worlds agreed at every tick both had recorded. Agreed, and it is a *Done when* item 2 breach
("peers that do not differ never report a mismatch"): a false positive stops the run at exit 1 and tells the
owner a drift happened where none did. Nothing in the repo hits it (the CLI and the bench give every peer one
interval), but `PeerGroupBuilder` is public and goal.md's *Moddability* section promises exactly that path, so
it is in the goal's own use. Fixed as a refusal at construction beside `RefuseWorldsOfDifferentStores`, not as
a silent skip inside the comparison, which would quietly narrow item 2.

**Risk 1 answered.** CI on the branch head cbf50c34 (run 49531059652) is green on every job: `check` and
`multi-peer` on Windows, Linux and macOS, `native-aot` and `compare-trails`. The sibling-repo gate that
*Done when* item 9 also asks for is run in the finishing session, after T9.

**Follow-ups from the round (not tasks: the goal's own use does not reach them)**

- `scenarios/diag-load.json` has 10 ticks at `checkpointInterval: 100`, so the peered sweep hash-compares only
  its tick 0; the other three shipped scenarios compare every tick.
- Peered `econ run --json` carries no `finalStateHash` and no command counts, so a peered run cannot be
  compared with a solo run from the CLI alone (the bench's `finalStateHash` and `compare-trails` do cover it).
- `RunCommand` never asserts `peers.TicksRun == scenario.Ticks`; `EveryScenarioAsPeersTests` does, so an
  out-of-process transport that could stall short would have no CLI-level guard.
- Turn delay is fixed at 2 for peered CLI runs and is not a scenario setting; a k other than 2 would need a
  field threaded through `ScenarioPeers`.
- `SessionStartClaim.Read` does not reject duplicate module IDs within one claim; harmless today because every
  claim is compared element-wise against peer 0's.
- Nothing exercises a peer that is late, drops a message or sends a turn out of order over a real transport:
  the lockstep guarantees proven are the in-process ones.

**A pre-existing flake seen under two concurrent gates**

The first full gate of this session ran while the reviewer's own full gate ran on the same PC, and was red on
`PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`;
inside its nested gate the failure was
`PublicationAllocationTests.Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread`
asserting `reader.Takes > 0` and finding 0. Neither file is touched by this goal (both are in `main`): the
test needs its reader thread to be scheduled at least once during the measured ticks, which a saturated
machine does not guarantee. A follow-up for whoever owns that test, not a task here.

**The gate and CI at review time**

`pwsh -NoProfile -File scripts/check.ps1 -Full` on the owner's PC at cbf50c34: green in 631.1 s (build 53.7 s,
tests 573.5 s, guard scan 4.0 s), with the same six "Notes for review" lines. Two earlier runs this session were
red only under machine load: the first (871.8 s) while the reviewer's own full gate ran beside it, and the stop
hook's fast check on `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` taking 3.5 s against the
3 s fast-tier limit while the full gate still held the machine. Neither test is touched by this goal.
CI on cbf50c34 (run 49531059652): green on `check`, `multi-peer`, `native-aot` and `compare-trails`, the first
two on Windows, Linux and macOS. The `../tradegame-game` gate that *Done when* item 9 also asks for has not
been run yet; it belongs to the finishing session after T9.

## T9 (2026-12-15): refuse peers whose worlds have different checkpoint intervals

Adversary round 1's finding 1, fixed. `PeerGroup` now refuses at construction, beside
`RefuseWorldsOfDifferentStores` and in the same shape (`ArgumentException`, `nameof(worlds)`), any peer whose
world's `CheckpointInterval` differs from the ordering peer's, with a message naming the peer and both
intervals (src/Economicon.Session/PeerGroup.cs:247).

**The probe, before the fix.** A temporary probe built a group through the public `PeerGroupBuilder` from two
`WorldHost` worlds, both running `DriftModule`, intervals 1 and 5, and advanced six ticks. Today's code
reported `mismatch tick 1 peer 1 store play:stock`, while peer 1's trail held tick 0 and tick 5 alone and both
peers' hashes agreed at both of them (peer 0 tick 0 `play:stock` 8167250983752046056 = peer 1 tick 0; peer 0
tick 5 12360953970143877950 = peer 1 tick 5). A false positive between two provably identical worlds, which is
a *Done when* item 2 breach. The probe was then inverted into
`PeerHashCheckTests.Build_WorldsOfDifferentCheckpointIntervals_RefusesTheGroup`, which asserts the refusal and
fails if the refusal is reverted (the probe passing is exactly that failure).

**Why a refusal and not a skip.** Making `TheFirstStoreThatDiffers` match on `HashTrailEntry.Tick` and skip a
peer whose trail has no entry at the checkpoint tick would keep the group running while silently comparing
fewer peers at fewer ticks, which narrows item 2 ("peers that do not differ never report a mismatch") into
"peers whose checkpoints happen to line up". The comparison already refuses worlds whose stores differ for the
same reason: a trail that cannot be read side by side is a setup error, not a run-time case. Routine choice,
one line of evidence: the repo already does it this way one method above.

**Nothing else is reached.** Every caller gives all its peers one interval, so none is refused:
src/Economicon.Cli/ScenarioPeers.cs:331 takes the scenario's single `settings.checkpointInterval` for every
peer, and src/Economicon.Cli/CoreLoadPeers.cs:248 pins 1. `TheFirstStoreThatDiffers` is untouched.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 31.2s (build 7.9s, tests (fast) 21.0s, guard
scan 2.2s), with the same six "Notes for review" lines as before and no new one. `dotnet test
tests/Economicon.Session.Tests --filter "FullyQualifiedName~PeerHashCheckTests"`: 8 passed, 0 failed.

**Looked at.** `econ run scenarios/turn-order.json --peers 4 --json` still runs clean and unaffected:
`"checkpointsCompared":6,"checkpointsAgreed":true,"mismatches":[]`, exit 0.

## Adversary round 2 (2026-12-15, commit e1da48e2)

**Verdict: SHIP.** No findings. Round 2 was confirm-only, as the finish-goal skill asks: it checked round 1's
single blocking finding (the false mismatch between worlds at different `CheckpointInterval`, fixed as T9 in
commit `21adb107`) and swept nothing new.

**What the reviewer confirmed.** The refusal runs at construction on the only path into a group:
`RefuseWorldsOfDifferentCheckpointIntervals(worlds)` at `src/Economicon.Session/PeerGroup.cs:50`, before
`_worlds` is assigned and before any peer or session exists; `PeerGroup`'s constructor is `internal` and its
one caller is `PeerGroupBuilder.Build()` (`src/Economicon.Session/PeerGroupBuilder.cs:100`), and
`World.CheckpointInterval` is get-only (`src/Economicon.Sim/World.Hashes.cs:17`), so the checked value cannot
drift afterwards. `TheFirstStoreThatDiffers` is unchanged: no skip, no narrowing of *Done when* item 2. The
trail is written only by `HashTrail.Record(tick)` from `World.Tick.cs:79` under `tick % CheckpointInterval == 0`,
and a checkpoint records every store, so with one shared interval every peer's trail has an entry at exactly
the same ticks and the `Count - StoreCount` tail compare is tick-aligned by construction.

**The test bites.** The reviewer re-ran round 1's scenario through the public `PeerGroupBuilder` (two worlds,
same module, same commands, intervals 1 and 5) and then replaced the refusal call with a no-op in its own
worktree: both its own probe and the committed guard test went red, the probe reproducing round 1's exact
false mismatch (`Tick = 1, Peer = 1, Store = play:stock`) and
`Build_WorldsOfDifferentCheckpointIntervals_RefusesTheGroup` finding no `ArgumentException`. Restoring
`PeerGroup.cs` put all 9 tests in the fixture green again. The committed test therefore fails when the fix is
reverted, which is what round 2 exists to establish; the reviewer's scratch probe was deleted.

**No weakened check in the round's diff.** `git diff cbf50c34..HEAD` touches five files: the refusal (+24
lines in `PeerGroup.cs`), one added test (+21), and plan.json, progress.md and status.md. No test removed,
skipped, renamed or loosened, no budget, baseline, suppression, golden or package change, and the six "Notes
for review" lines are unchanged.

**Follow-up from the round (not a task).** `HashTrail.ResetTo` (restore) zeroes `_ticksHeld`, so a peer whose
world were restored mid-group would make `trail.Count - trail.StoreCount` negative in
`TheFirstStoreThatDiffers`. `PeerGroup` exposes no restore and nothing in the repo reaches it, so it is
outside the goal's own use; it is worth a tick match there when peered snapshot and resync arrive.

**Reviewer's own check.** Fast gate in its worktree at `e1da48e2`: GREEN in 67.6 s (build 41.0 s, fast tests
24.4 s, guard scan 2.2 s), same six notes, no new one. It did not re-run the full gate, by design: the round's
changes touch only `Economicon.Session`, and two concurrent full gates on this PC have twice produced false
reds (below).

**The gate at finish**

`pwsh -NoProfile -File scripts/check.ps1 -Full` on the owner's PC at `e1da48e2`: **GREEN in 654.5 s** (build
45.1 s, tests 607.1 s, guard scan 2.3 s), with the same six "Notes for review" lines, each reasoned here.

The run before it was red on the pre-existing flake round 1 already recorded:
`PublicationAllocationTests.Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread`
asserting `reader.Takes > 0` and finding 0 after 2,100 measured ticks. The test needs its reader thread to be
scheduled at least once while the sim thread runs flat out, which a machine holding ~110 `dotnet` processes
(the nested gates of `PublicApiGateTests`) does not guarantee. The test and `PublicationHandover` are both in
`main` and untouched by this goal — its only `Economicon.Sim` change is the additive, read-only
`World.GetSystemTier` — and the test passes alone in Release (2 passed, 198 ms) and in the green full gate
above. A follow-up for whoever owns that test, not a task here; nothing was skipped or loosened.

**The sibling-repo gate (*Done when* item 9)**

`../tradegame-game` on `main` at `89dfc51`, clean, gated against this worktree with `EngineRoot` pointing at it
(trailing slash required, or `Directory.Build.props`'s import of `$(EngineRoot)quality/Economicon.props` fails
restore): `pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 7.6 s** (build 4.2 s, tests 3.3 s, guard
scan 0.1 s). `git -C ../tradegame-game status --porcelain` printed nothing afterwards, so the game repo built
and passed against the new engine with no file in it changed, as *Out* requires.
