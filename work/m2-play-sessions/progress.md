# Progress

## 2026-12-10 — Planned 10 tasks

goal.md's nine *Done when* items became ten tasks (`plan.json`). The skill's range is 6 to 8, with up to 10
when a goal needs them and the reason is recorded. Why ten here:

- Seven of the nine items carry three to six sub-bullets of their own, each with its own tests. Grouping two
  items into one task put nine or more acceptance criteria on it, past the five a task may hold.
- goal.md's *Risks and unknowns* ends with "**Context size.** Plan the spike and its implementation as
  separate tasks", so T1 (the research spike and the early measurement) is a task of its own and T2 builds the
  transport it decided.
- The item "Gates" gets no task: `finish-goal` runs the full check, the sibling repo's gate and CI once, at
  the end.

Dependency state, checked on `origin/main` at `626860e`:

| Child this goal needs | On `main`? | What depends on it |
|---|---|---|
| The empty `Economicon.Net` and `Economicon.Session` projects | yes (`626860e`) | T2, T3 |
| `m2-commands-events` (with `m2-binary-format`, `m1-table-stores-hashing`) | yes (`a56aa8e`) | T3, T4, T5 |
| `m1-acceptance` (`core-load`) | yes (`10cb3ba`) | T6 |
| `m2-run-reports` (`econ run`, `econ sweep`, scenario files, the run folder, `report.json`, the module catalog) | **no** — `work/m2-run-reports/` holds only goal.md; the CLI has no `run`, `sweep` or `help` verb | T7, T8, T9, T10 |

So T1 to T6 can be worked now, and T7 to T10 carry `blocked_by` "waits on `m2-run-reports` reaching main"
(goal.md, *Approach*, step 0; questions.md, A6). More of the goal is runnable than the [waits] marks suggest,
because the command log's layout, writer and reader need only `m2-commands-events` and `m2-binary-format`
(questions.md, A3) and the session's own proofs can run on test-only worlds (A4).

Order: the spike (T1), the transport (T2), the session with turns and k (T3), waiting on a turn with the fuzz
and allocation proofs (T4), the command log (T5), the bench scenario and its baseline (T6); then, once
`m2-run-reports` lands, runs inside a session with the log in the run folder (T7), scripted commands with
their refusals and the report's command section (T8), the multi-slot scenario (T9) and TestMod's scripted
command (T10). The chain is linear because each task's tests run on the piece before it.

Six assumptions are logged in questions.md (A1 to A6); none passes the bar for an owner question. One is
worth repeating here: `m2-commands-events` shipped no text form for command payloads, only the byte reader and
writer, so scripted payloads use goal.md's documented hex stopgap (A5). **Follow-up for a later goal:** give
command types a text form so a scenario's payloads are readable by a person, not only by tools.

## 2026-12-10 — T1: the transport and turn shapes, and what a session tick costs

The spike. Nothing under `src/` changed; the prototype is throwaway code under git-ignored `tmp/spike/`
(questions.md, A2). `pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch at `131cdfb`, before the
goal's first source change: **GREEN in 352.0s** (build 27.0s, tests 323.8s, guard scan 1.2s), the "before" of
goal.md's *Performance*. `pwsh -NoProfile -File scripts/check.ps1` after the task: **GREEN in 15.2s**
(build 6.2s, fast tests 7.9s, guard scan 1.1s), with no "Notes for review" and nothing under `src/` changed.

### Decision: what shape is `ITransport`, and the loopback transport? (T1, 2026-12-10)

**Options:**

- **(a) One peer's view: byte messages to numbered peers, taken by polling into the caller's buffer.**
  `Send(int toPeer, ReadOnlySpan<byte> message)` and `bool TryReceive(Span<byte> into, out int fromPeer, out
  int byteCount)`, with `LocalPeer`, `PeerCount` and `MessageByteLimit`. The two engines whose transport
  interfaces I read are both this shape. Unity's Netcode for GameObjects declares exactly
  `public abstract void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)` and
  `public abstract NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float
  receiveTime)`: a numbered peer, a byte payload, and a poll that hands the caller one message at a time.
  ENet's tutorial is the same model in C: "ENet uses a polled event model to notify the programmer of
  significant events. ENet hosts are polled for events with enet_host_service()", the recommended use being
  "call enet_host_service() with a 0 timeout (meaning non-blocking) at the beginning of every frame in a game
  loop", with `enet_peer_send(peer, channelId, packet)` for sending. ENet's own docs never claim a thread of
  its own: the application drives every byte through the poll.
- **(b) Callbacks: the transport hands each message to a delegate as it arrives.** Unity's `NetworkTransport`
  offers this beside the poll (`OnTransportEvent`, raised through `InvokeOnTransportEvent`), and its own
  remark is that the invocation "has to occur on the Unity thread in the Update loop" — that is, a callback
  transport still has to be driven from one known place, so the callback buys nothing here and costs two
  things this goal cannot give up: the delivery point stops being a line in the tick loop (a tick must be
  gated by its turn's *arrival*, which has to be a value the session can test and report), and a delegate per
  message is a closure to allocate or a captured field to keep.
- **(c) A byte stream: the transport is a pipe and framing is the caller's job** (`System.IO.Pipelines`, a
  bare TCP socket). Rejected as the interface, but it is the reason (a) is written the way it is: a stream
  transport implements a message interface by framing underneath it, so the TCP transport design §13 leaves
  for later is a `Send` that writes a length and the bytes and a `TryReceive` that reads one framed message.
  The reverse does not hold — a stream interface would push framing into the session and into every future
  transport.

**Sources** (opened in this session):
- Unity Netcode for GameObjects 2.2, `NetworkTransport`:
  https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@2.2/api/Unity.Netcode.NetworkTransport.html
- ENet's tutorial, the polled event model and `enet_peer_send`:
  https://raw.githubusercontent.com/lsalzman/enet/master/docs/tutorial.dox (from
  https://github.com/lsalzman/enet; the library's own homepage, `sauerbraten.org/enet/`, refused the
  connection)
- Glenn Fiedler, "Deterministic Lockstep", on a tick gated by its input:
  https://gafferongames.com/post/deterministic_lockstep/
- Mark Terrano and Paul Bettner, "1500 Archers on a 28.8", on gathering a turn and on command latency:
  https://www.gamedeveloper.com/programming/1500-archers-on-a-28-8-network-programming-in-age-of-empires-and-beyond
- The prototype under `tmp/spike/` and its numbers (below).

**Chosen:** (a). Against this goal's constraints:

| Constraint | How (a) meets it |
|---|---|
| Any number of numbered peers | A peer is an `int`; `Send` names the peer it goes to and `TryReceive` reports the peer it came from. The loopback fabric holds one inbox per peer and hands each peer its own view, so 1, 2 and 4 peers are the same code. |
| A turn delay k > 1 | k is nothing to the transport: it is in the target tick the session writes into a command message. The transport carries bytes and holds no tick. |
| A later stream (TCP) transport | Option (c): framing goes under the same two calls. Nothing in the interface assumes one process. |
| Delivery only when the receiver polls | `TryReceive` is the only way a message arrives. Nothing is pushed. |
| No thread, no static mutable state | The fabric is an object the caller makes and holds; sending copies into the receiver's inbox on the sender's own thread. Two fabrics in one process share nothing, which is the test goal.md asks for. |
| 0 bytes a send and a receive | The inbox is one `byte[]` taken at construction; `Send` copies into it and `TryReceive` copies out into the caller's buffer. Measured: 0 bytes a tick over 200,000 ticks (below). |
| NativeAOT, readability | No reflection, no generics over message types, two calls and three properties. |

**For `m2-multi-peer-checks` without a rewrite:** that child spreads 4 slots over 2 and 4 peers and compares
hashes between them. It builds one fabric with that many peers, gives each peer's session its own view from
`PeerAt`, and drives them all from one loop; the slots a peer holds are the session's business, not the
transport's. Hash comparison is a message like any other — a peer sends its hash for a tick as bytes, so the
comparison needs no new transport call. Refusing a peer's command for a slot it does not hold is a check on
the command message's slot against what the ordering peer knows that peer holds, in the session.

### Decision: the byte layout of a command and a turn message (T1, 2026-12-10)

Both are read with `Economicon.Core`'s `ByteReader` under a size limit, so everything a peer sends is
untrusted input (design §8) and a bad message is one `ByteFormatException`.

```
command message (a peer -> the ordering peer)        turn message (the ordering peer -> every peer)
  u8     kind = 1                                      u8     kind = 2
  u64    command type key                              i64    tick
  i32    player slot                                   u32    command count
  i64    target tick                                   then that many records, each
  i64    sequence                                        u64    command type key
  u32    payload length                                  i32    player slot
  bytes  payload                                         i64    sequence
                                                         u32    payload length
                                                         bytes  payload
```

An 8-byte payload makes a command message 41 bytes, an empty turn 13 bytes, and a turn of four such commands
141 bytes (printed by the prototype).

**The command type travels as `NamespacedId.Key`, its 64-bit number, not as its text.** Options: the text
(`ByteReader.ReadNamespacedId`), which decodes a string on every read — an allocation on the tick path, which
the 0-bytes rule forbids outright; the type's index in the run's sorted type table, two bytes and no hashing,
but a dense integer that means nothing outside the run (the moddability rule) and that moves if registration
order ever does; or the key, which `NamespacedId` documents as "the same in every process and on every
machine", resolves by a binary search over a sorted `ulong[]` with no allocation, is independent of
registration order so a peer joining later or a log read back resolves it the same way, and lets a refusal
name the number it could not place. Chosen: the key. The session is handed the command types it may carry by
whoever builds it (the run or the scenario loader, which resolve `pack:name` already); a key no type of the
run has is a format refusal, and two registered types with one key are refused when the session is built.
`Economicon.Sim` publishes no listing of a world's registered command types, so handing them in is also the
only way that needs no change to another child's project; if `m2-multi-peer-checks` wants a listing to refuse
differing module lists, that is its own addition.

**A command record inside a turn does not repeat the target tick:** the turn's own tick is it. Eight bytes a
command, and there is no message that can contradict itself.

**The kind byte** separates the two messages on one transport, rather than two channels (ENet's model) or two
transports. One peer receives both kinds — the ordering peer receives commands and its own turn — so the
receiver has to tell them apart somehow, and a byte is cheaper than a channel number per send and gives the
fuzz corpus of T4 one shape to mutate.

### Decision: an empty turn is a message (T1, 2026-12-10)

**Options:** (a) send a turn message every tick, even with no commands. (b) Leave an empty turn implied and
run the tick when no turn is waiting.

**Chosen:** (a). (b) cannot gate the tick, and goal.md requires that it does either way: with nothing on the
wire a peer cannot tell "no commands this tick" from "the turn has not arrived", which is the whole of
lockstep — Fiedler puts it as "the right simulation can't simulate frame n without input n, so it has to
pause to wait for input n to be resent!", and Age of Empires sent a message per turn per player for the same
reason (its "Turn Done" message, which also carried the speed control's numbers). Any (b) that still gated the
tick would need a separate "nothing this tick" signal, which is (a) under another name. The cost is one
13-byte message a tick, measured below at 0.034 µs and 0 bytes.

### Decision: the default message size limit and inbox capacity (T1, 2026-12-10)

Both are passed in by whoever builds the transport (goal.md, *Decisions*); these are the defaults.

- **Message size limit: 65,536 bytes.** It is `WorldBuilder`'s default `CommandPayloadByteCapacity`
  (`src/Economicon.Sim/WorldBuilder.cs:26`), so one turn message can carry as many payload bytes as the
  world's whole command queue holds at once, and it is a sixty-fourth of `ByteLimits.DefaultBlockBytes` (4
  MiB, the size gRPC accepts), which is the limit for a whole file. A later UDP transport's own limit is
  *smaller* — one datagram carries 65,507 payload bytes over IPv4 — which is exactly why the number is passed
  in and not a constant.
- **Inbox capacity: 1,048,576 bytes a peer.** The inbox holds what was sent and not yet polled. A tick's
  commands are at most the 4,096 a world's default command queue takes
  (`src/Economicon.Sim/WorldBuilder.cs:25`), which at the 41 bytes a small command message costs is about 168
  KiB, so 1 MiB holds a tick whose queue is full with room over, and a peer that stops polling is refused
  rather than growing without bound.

**The inbox is a byte queue, not a queue of message-sized slots.** Options: a ring of `capacity` slots each as
wide as the message size limit, which is one number but multiplies it (16 slots at the default limit is 1
MiB whether the messages are 13 bytes or 64 KiB); a byte ring with a second ring of lengths, which needs two
capacities; or one byte array with each message stored as `[i32 length][i32 sender][bytes]`, appended at the
tail, and the queued bytes packed to the front when the tail cannot take a message the capacity still can.
Chosen: the third. One capacity number, memory proportional to the traffic there really is, no message split
across the end, nothing allocated — and it is the pattern `Economicon.Sim`'s own `CommandQueue` already uses
for its payloads (`src/Economicon.Sim/CommandQueue.cs`, `PackThePayloads`), so there is one idea in the
codebase and not two. The pack costs a copy of the bytes still queued, which over loopback is a tick's worth,
and never happens at all for a peer that drains its inbox each tick.

### Decision: where the ordering peer lives in `Economicon.Session` (T1, 2026-12-10)

**Options:** (a) its own type the session owns and drives when it polls — the session calls it, and only the
session whose `LocalPeer` is the ordering peer constructs one. (b) Methods on the session type itself.

**Chosen:** (a), a type of its own (`OrderingPeer`, the goal's own word for it). The session already holds the
world, the slots, the per-slot sequence numbers and the turn it is waiting on; gathering is a different job
with its own state (the commands received for ticks that have not come), and in `m2-multi-peer-checks` exactly
one of several sessions will have it. A type that only that session constructs keeps the split where the
design puts it and can be tested on its own. It stays internal: the session is the public surface, and a game
host picks the ordering peer by a number it passes in.

### What a session tick costs

Command, run twice with the same numbers (the second run is quoted where they differ by more than the last
digit):

```
dotnet build tmp/spike/Spike.csproj -c Release
dotnet run -c Release --project tmp/spike/Spike.csproj --no-build
```

Machine: DESKTOP-IG3NH9D (the owner's PC), 16 logical cores, .NET 10.0.16, Release, `TieredCompilation`
false as every build with these settings has it. The world is the smallest a command can reach — one table
store, one action, one command type, no module system — so what is measured is the session and not a world.
20,000 warm-up ticks, then 2,000 samples of 100 ticks each (200,000 ticks). The batch is deliberate: the
stopwatch counts in 100 ns steps on this PC, and a single tick of a tenth of a microsecond would be one step
wide, so a per-tick median would be a rounding of it.

| Run | Median a tick | 99th | Max | Bytes a tick |
|---|---|---|---|---|
| The world stepped directly with `World.Advance` | 0.117 µs | 0.142 µs | 0.185 µs | **0** |
| A one-player loopback session at k = 1, empty turns | 0.151 µs | 0.267 µs | 3.28 µs | **0** |
| The same session, 4 commands a tick from 4 slots | 0.756 µs | 0.809 µs | 1.61 µs | **0** |

**The session adds 0.034 µs to the median tick** (0.033 µs in the second run): submitting nothing, gathering
an empty turn, sending it, taking it back and gating the tick on it. That is **1/1,470th of the 50 µs budget**
of goal.md's *Performance*, so the budget is not in danger from the session's own path; what T6 measures is
`core-load` inside it, where the world's own tick is thousands of times larger than this one. With four
commands a tick from four slots — submitted, sent as bytes, gathered into a turn, sent back, read back and
applied by the world — the whole path costs 0.64 µs a tick, about 0.16 µs a command.

Every one of the three allocates **exactly 0 bytes over 200,000 ticks** (`GC.GetAllocatedBytesForCurrentThread`
around the measured loop), which is the shapes' main claim: the writer and the inbox are taken once and
`ByteWriter.Clear` keeps the buffer. The empty-turn run's maximum is one batch in 2,000 at about 0.33 ms;
the path allocates nothing, so it is the process's pause and not the tick's (the harness's own sample arrays
are what there is to collect). T4's allocation test and T6's bench will say whether it survives in the real
code.

**Nothing is parked.** The budget is met with three orders of magnitude to spare, so T6 is not blocked.

### Follow-ups noticed
- `Economicon.Sim` publishes no read-back of a world's registered command types. This goal does not need one
  (the session is handed the types), but `m2-multi-peer-checks` has to refuse differing module lists and
  `econ inspect` would show them. Worth a task in the child that needs it.

## 2026-12-10 — T2: `ITransport` and the loopback transport

`src/Economicon.Net/` now holds the public `ITransport` (`PeerCount`, `LocalPeer`, `MessageByteLimit`,
`Send(int toPeer, ReadOnlySpan<byte>)`, `TryReceive(Span<byte>, out int fromPeer, out int byteCount)`) and the
public `LoopbackNetwork`, built with `(peerCount, messageByteLimit, inboxByteCapacity)` and handing out one
peer's view through `PeerAt(int peer)`. `Inbox` is internal: one byte array a peer, each message stored as
`[i32 length][i32 sender][bytes]`, packed to the front when the tail cannot take a message the capacity still
can. The shapes are T1's, unchanged by the build.

**Names and defaults.** `LoopbackNetwork.DefaultMessageByteLimit` = 65,536 and
`LoopbackNetwork.DefaultInboxByteCapacity` = 1,048,576 (1 MiB a peer), the numbers and reasons of T1's
decision record, as public constants beside the type that takes them — a host passes them in and nothing in
the transport reads them, so a game or a mod can hand in its own. The word "inbox" is the one `Inbox` and the
constructor use for the queue capacity goal.md names.

**What the build added to T1's shapes** (every one driven by a test first):
- `PeerAt` and `Send` refuse a peer number the network does not have (`ArgumentOutOfRangeException`), rather
  than an index-out-of-range from an array.
- `TryReceive` into a buffer smaller than the waiting message is an `ArgumentException` naming both sizes. A
  caller holding a buffer of `MessageByteLimit` never meets it; a caller that trims its buffer learns why.
- The constructor refuses an inbox too small for one message of the limit (`messageByteLimit` + 8), so the
  "does not fit that peer's inbox" refusal is always about traffic and never about the host's own numbers.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 28.8s** (build 8.1s, fast tests 18.1s,
guard scan 2.4s). 25 tests in `tests/Economicon.Net.Tests`, all passing:
- order and exactly-once with 1, 2 and 4 peers: `TryReceive_OnTheOnlyPeerOfANetwork_GivesBackWhatThatPeerSentItself`,
  `TryReceive_OfSeveralMessagesFromOnePeer_GivesThemInTheOrderTheyWereSent`,
  `TryReceive_OfInterleavedSendsFromThreePeers_GivesEveryMessageOnceInSendOrder`,
  `TryReceive_OfAMessageSentToAnotherPeer_IsFalseOnThePeerItWasNotSentTo`,
  `TryReceive_WhenNothingIsWaiting_IsFalseAndReportsNoPeer`,
  `TryReceive_OnceTheInboxIsDrained_IsFalseAgain`,
  `Send_OfManyMoreBytesThanTheInboxHolds_DeliversThemAllOverSeveralRounds` (100 rounds through an inbox two
  messages wide: the pack path);
- refusals: `Send_OfAMessageOverTheLimit_NamesTheSizeThePeerAndTheLimit`,
  `Send_PastTheInboxCapacity_NamesTheSizeThePeerAndTheCapacity`,
  `TryReceive_AfterASendWasRefused_StillGivesTheMessagesAlreadyQueued`,
  `TryReceive_IntoABufferSmallerThanTheMessage_NamesTheMessageAndTheBuffer`, and the four argument refusals;
- allocation: `SendAndTryReceive_AfterWarmUp_AllocateNothing` and
  `TryReceive_OnAnEmptyInboxAfterWarmUp_AllocatesNothing`, 2,000 measured rounds each after 100 of warm-up,
  **exactly 0 bytes** (`Allocation.Measure`), with the inbox sized so the pack runs inside the measurement;
- no static state and no leaking between networks:
  `EconomiconNet_HoldsNoStaticStateANetworkCouldReachOrChange` and
  `TryReceive_OnAPeerOfAnotherNetwork_DoesNotSeeThatNetworksMessages`.

**Looked at it, not only the tests.** `Economicon.Net` has no CLI surface yet (`econ run` comes with
`m2-run-reports`), so a throwaway console program outside the repo's build settings, referencing only the
public API (git-ignored `tmp/t2-look/`, questions.md A2), drove a four-peer network: three peers' commands
interleaved into the ordering peer in send order, one turn sent back to all four peers and polled once each
(the second poll `False`), then the three refusals as a host sees them:

```
peers=4 local=0 limit=65536
  peer 0 received from 1: "command from slot 1, round 0" (28 bytes)
  ... (6 commands, in the order the three peers sent them)
  peer 1 polled: True from 0: "turn for tick 11: 6 commands"
  peer 1 polls again: False
  refused: A message of 65537 bytes to peer 1 is over the 65536 bytes a message of this transport may carry.
  refused: toPeer ('9') must be less than '4'. (Parameter 'toPeer')
  refused: A message of 40 bytes to peer 0 does not fit that peer's inbox, which holds 48 of the 72 bytes
           that are its capacity. That peer has not polled for what was sent to it.
  this network's peer 0 polls: False; the other network's peer 0 polls: True
```

**The static-state check is a shared helper now, with its own mutation check.** The metadata walk that
`SimStaticStateTests` held privately moved to `Economicon.Testing.StaticState.FieldsThatCouldChange`, because
`Economicon.Net` sets no tier (`quality/Economicon.props` gives the determinism analyzers to tier-stamped
assemblies only), so this test is the whole of its no-static-state guard and a second copy of the walk would
be a near-duplicate (the code-quality rule). `SimStaticStateTests` was rewritten to call it: same assembly,
same rule, same pass. Proof the test can fail: a temporary `internal static readonly int[] Shared` in
`Economicon.Net` made it red (`But was: < "Shared" >`), and the field was deleted again.

**Notes for review (both reasons):**
- `src/Economicon.Net/PublicAPI.Unshipped.txt`: declares `ITransport`, `LoopbackNetwork`, its constructor,
  `PeerAt` and the two defaults — the public API this task's acceptance asks for.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt`: declares `StaticState.FieldsThatCouldChange`, the shared
  static-state check two test projects now use.

**One flake seen and not reproduced.** The first `check.ps1` of the task ran its fast tests while a 54s cold
build of every project was still finishing on this PC and four tests of other projects came in over the 1 s
fast-test limit (1.3 to 1.8 s: `Open_APathTheBasePackAndAModBothHold_FindsTheModsAndSaysWhatItOverrides`,
`NoFileTheEngineShips_NamesATestPack`, `EngineSources_NameTheStandInModNowhere`,
`Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread`). It happened a second time at the end of the task
(a 24s build, and `Advance_OfTwoWorldsOnOneSharedPoolFromTwoThreads_GivesEachTheTrailItsSeedGivesAlone`,
`Advance_TheTickAfterTheFirstSpawns_LeavesEveryEntityTheLevelTenVisitsOfItsChunkGiveIt(8)`,
`Run_WithTwoCallsInProgress_DealsTheWorkersChunksToBothInTurn` and the same timing test over the limit) - a
different set each time, none of them touched by this task, all of them tests that time threaded work. Both
times the next run was green with the whole fast suite in about 18s. Noted as a measurement taken while the
PC was busy (goal.md, *Performance*), not as a finding.

### Follow-ups noticed
- Those timing-sensitive fast tests sit close to the 1 s limit when the PC is busy. If they go red again on an idle PC or
  on CI, they belong in the slow tier; that is their own goal's call, not this one's.

## 2026-12-10 — T3: the one-player session, its slots, sequences and turns

`src/Economicon.Session/` now holds the public `PlaySession` and `PlaySessionBuilder`, and the internal
`OrderingPeer` and `PeerMessage`. The shapes are T1's, unchanged by the build but for the two points below.

**The type names, and where the ordering peer lives.**

- `PlaySession` (public): `SlotCount`, `TurnDelay`, `Tick` (the tick the world runs next),
  `LastGatheredTurnTick`, `NextSequenceFor(int playerSlot)`,
  `Submit(int playerSlot, NamespacedId type, ReadOnlySpan<byte> payload)` and `TryAdvance()`.
  `TryAdvance` is the whole tick: take what the transport has, gather and send this tick's turn if this peer
  is the one that gathers, then run the tick if its turn is here. False means the turn is not here — nothing
  ran, nothing waited (T4 adds the property that says which tick is waited on).
- `PlaySessionBuilder` (public), the shape `WorldBuilder` uses: `new PlaySessionBuilder(world, transport)`
  with required `SlotCount`, `TurnDelay` and `CommandTypes`, and `OrderingPeer` (0 by default, the one peer
  of a one-player session), `GatheredCommandCapacity` (4,096), `GatheredPayloadByteCapacity` (65,536 bytes)
  and `CommandPayloadByteLimit` (1,024 bytes) beside their `Default...` constants. A builder rather than a
  constructor of eight arguments: it is the engine's own shape for a thing a host hands many numbers, every
  one is named at the call site, and T5's command log and T8's rejected-command limit are added without
  changing a call. The three capacities are `WorldBuilder`'s own defaults for a world's command queue
  (`src/Economicon.Sim/WorldBuilder.cs:25-27`), so the ordering peer holds what a world's queue holds and no
  more; a host passes in its own.
- `OrderingPeer` (internal), T1's choice (a): the session owns one only when its own peer is the one that
  gathers, and drives it from `TryAdvance`. It keeps the commands sent for ticks that have not come in one
  `Gathered[]` with one `byte[]` of payloads packed to the front as commands leave, the way
  `Economicon.Sim`'s `CommandQueue` packs its own. It stays internal: the session is the public surface, and
  a host picks the peer that gathers by the number it passes in.

**The message layouts, as built,** are T1's to the byte (`src/Economicon.Session/PeerMessage.cs` holds the
layout and the kind bytes). A command is 33 bytes and its payload, an empty turn 13 bytes, and a record
inside a turn 24 bytes and its payload. The command type travels as `NamespacedId.Key` and resolves by a
binary search over the sorted keys the session was built with, as T1 decided.

**What the build added to T1's shapes** (each driven by a test first):

- **A command's target tick is `world.Tick - 1 + k`, not `world.Tick + k`.** goal.md's *Done when* says a
  command submitted after tick 10 is applied in tick 11 at k = 1, and `World.Tick` is the tick the world runs
  *next* (`src/Economicon.Sim/World.Commands.cs`: "a command for Tick applies on the next Advance"), so the
  last tick run is `Tick - 1`. T1's prototype used `Tick + k`, which would have applied a k = 1 command in
  tick 12. Caught by `Submit_AfterATickHasRun_HasTheCommandAppliedTheTurnDelayAhead`, whose two cases are the
  goal's own: k = 1 applies in tick 11, k = 2 in tick 12.
- **A tick's turn takes every command kept for that tick, wherever it sits in the pile**, not a prefix of it.
  The prototype assumed the pile was in target-tick order, which holds only while one peer submits at one k;
  a peer joining at another k, or `m2-multi-peer-checks` with several senders, would have left a command
  behind forever.
- **The receive loop stops at a turn** rather than draining the inbox: whatever a sender put behind the turn
  stays queued and keeps its order, which is what makes the exactly-once, in-order claim of T2 worth
  anything on the session's side. A session that is behind by several ticks takes one turn a tick.
- **Three more format refusals**, because a command message is untrusted input (design section 8) and T4
  fuzzes it: a type key no command type of the session has, a player slot the session does not hold, and a
  target tick whose turn was gathered already are each a `ByteFormatException` naming the number and what the
  session holds. A command sent to a peer that does not gather says which peer does. The same two checks
  (type key, player slot) run again on a turn's records: the turn is as untrusted as the command.
- **Four refusals of numbers no session can have**: no player slot, a turn delay under 1 tick, an ordering
  peer the network does not have, and a payload limit over what one message of the transport carries (so
  `Submit` cannot fail for every command a host sends). `Economicon.Session` is tier L, so each message is
  built with `CultureInfo.InvariantCulture` and each refusal names a parameter of its own method, the shape
  `WorldBuilder.RefuseSettingsNoWorldCanHave` uses.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 22.5s** (build 9.6s, fast tests 11.0s,
guard scan 1.8s). 33 tests in `tests/Economicon.Session.Tests`, all passing, over a test-only orders module
whose action posts an amount as its row's next decimal digit, so a row reads back as the order its commands
applied in (questions.md, A4):

- the turn delay: `Submit_AfterATickHasRun_HasTheCommandAppliedTheTurnDelayAhead(1, 11)` and `(2, 12)`;
- what a command carries: `Submit_OfCommandsFromTwoSlots_PutsEachSlotsOwnSequenceAndTheTargetTickOnTheWire`,
  which reads the command messages off a second peer's transport and asserts the slot, the target tick and
  the sequence of each - the only test that sees what `Submit` puts on the wire;
- the order: `TryAdvance_WithATicksCommandsSubmittedOutOfOrder_AppliesThemInPlayerSlotThenSequenceOrder`
  submits (2,0), (0,0), (1,0), (0,1) in that order with the amounts 1, 2, 3, 4, and the row reads 2341, the
  (player slot, sequence) order, not the 1234 they were submitted in;
- the same run either way: `TryAdvance_OfAWorldWithNoCommands_LeavesTheTrailThatWorldLeavesAdvancedDirectly`
  compares the whole hash trail of 11 ticks, entry by entry, against the same world advanced with
  `World.Advance`;
- the state: `NextSequenceFor_AfterTwoCommandsOfOneSlot_IsTwoForThatSlotAndZeroForTheOthers`,
  `LastGatheredTurnTick_BeforeAnyTickHasRun_IsMinusOne`,
  `LastGatheredTurnTick_AfterSomeTicksHaveRun_IsTheLastOfThem`;
- the refusals: five of the builder's numbers, four of `Submit` and `NextSequenceFor`, and five of what a
  peer sent (`PlaySessionRefusalTests`).

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| `Tick + k` for a command's target tick (T1's prototype) | the turn-delay test: `Expected: 11, But was: 12` and `Expected: 12, But was: 13` |
| one sequence counter for every slot (`_nextSequence[0]`) | the wire test: `slot 1 ... sequence 2` where `sequence 1` was due |
| a turn that mangles a command's sequence (`-sequence`) | the order test: `Expected: 2431, But was: 4231` |

The second mutation is why the wire test exists: the order test alone passed it, because a shared counter
still gives each slot increasing numbers, so the applied order came out the same.

**Looked at it, not only the tests.** No `econ run` yet (`m2-run-reports`), so a throwaway console program
outside the repo's build settings, on the public API alone (git-ignored `tmp/t3-look/`, questions.md A2),
drove a four-slot session over a one-peer loopback network, which is what T7's `econ run` will build
(goal.md, "One loopback peer drives every scripted slot"):

```
slots=4 turn delay=1 tick=0 last gathered turn=-1
  ran tick 0: ledger=0,0,0,0 posted-in=0,0,0,0 last gathered turn=0
  ran tick 1: ledger=0,0,0,0 posted-in=0,0,0,0 last gathered turn=1
submitted 4 commands for tick 2: next sequences 2,1,1,0
  ran tick 2: ledger=2341,0,0,0 posted-in=2,0,0,0 last gathered turn=2
  (slot 0 applied first, so row 0 reads 2341 and not the 1234 they were submitted in)
  ran tick 3: ledger=2341,0,0,0 posted-in=2,0,0,0 last gathered turn=3
  rejections last tick: slot 3 sequence 0 reason key 12217849625834288180
refused: playerSlot ('4') must be less than '4'. (Parameter 'playerSlot') Actual value was 4.
refused: This session carries no command type 'look:absent': it carries look:post.
refused: A turn delay of 0 ticks would have a command apply in a tick already run: the least is 1, the next
         tick.
8 ticks with no commands: the trail inside the session is the trail of a direct advance: True (16 entries)
```

A command the module's own validation rejects (the amount 99, which is not a digit) left the run going and
came back as the rejection event of its tick, which is what T8's `report.json` will list.

**Notes for review (the reason for each).** The task added one:
- `src/Economicon.Session/PublicAPI.Unshipped.txt`: declares `PlaySession`, `PlaySessionBuilder` and their
  members - the public API this task's acceptance asks for.

The other two lines of the check's notes (`Economicon.Net` and `Economicon.Testing`) are T2's, with their
reasons in T2's entry.

`src/Economicon.Session/Economicon.Session.csproj` gained a project reference to `Economicon.Sim`: the
session holds a world. Sim is below Net and Session in design section 3, and
`LayerDependencyTests` is green, so the dependency rule holds.

### Follow-ups noticed
- **A turn with two records of one (player slot, sequence) is an `ArgumentException` from `World.Submit`, not
  a `ByteFormatException`.** No peer this goal builds sends one, but T4's fuzz of mutated turn bytes can, and
  its acceptance says only `ByteFormatException` may come out. T4 decides whether to check it as it reads the
  turn, or to fuzz only what a well-formed turn can hold.
- **A tick whose turn is larger than one message of the transport** is refused by the transport mid-tick
  (`ArgumentException` from `Send`), which is correct but is a refusal a host meets in the middle of a run
  rather than when it builds the session. It cannot be checked at build time, because it depends on how many
  commands a tick really carries. Worth a thought in T9, whose multi-slot scenario is the first that sends
  several commands a tick.

With that file gone and nothing else changed, `pwsh -NoProfile -File scripts/check.ps1 -Full` is **green**
in the goal worktree: build 12.9 s, tests (all) 469.6 s, guard scan 3.0 s, with the same notes for review
the adversary read.

### CI on this branch, seen at the end of T3

T2's push (run 48650863029) was **red on macOS only**: `Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`
in `tests/Economicon.Sim.Tests` measured 240 bytes where it asserts 0. The three other jobs (Ubuntu, Windows,
NativeAOT) were green. It is not this goal's code: the test and the path it measures came with
`m2-commands-events` and are on `main`, and nothing in T2 or T3 touches a failed tick. It does not reproduce
on the owner's PC (`dotnet test tests/Economicon.Sim.Tests --filter
"FullyQualifiedName~Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating"`: passed in 45 ms), so it is
either a macOS-only allocation on that path or a runner flake.

It matters to this goal only through its last *Done when* item ("CI on the goal branch is green"). Watched
rather than acted on for now, as the workflow doc says to do while a newer run is in progress; if T3's run
(48657873661) is red on macOS the same way, it is a finding for the epic, not a task of this goal, and
`finish-goal` carries it to the owner.

## T4 — Hold back a turn, fuzz the messages a peer sends, and show a session tick costs 0 bytes (2026-12-10)

A session now says which tick's turn it is waiting on, reads a turn whole before any of it reaches the world,
refuses two more things no peer could have sent, and is held to exactly 0 bytes a tick by a test.

### Decision: how the session says it is waiting on a turn (T4, 2026-12-10)

**Options:**
- (a) `WaitingOnTurnForTick`, the tick whose turn the session polled for and did not find, and -1 when it
  waits on nothing. One number answers both "is it waiting" and "on what".
- (b) A `bool IsWaitingOnATurn` beside `Tick`. Two reads that can disagree: between them the tick can run, so
  a host can read `true` and the tick after it.
- (c) An enum returned by `TryAdvance` (`Advanced` / `WaitingOnTheTurn`). It puts the answer where only the
  caller of that one call can see it, and changes the shape of the call every host makes for a state most
  hosts read somewhere else.
- (d) A callback or event when a turn is late. A seam with no consumer, which the code-quality rule forbids,
  and the session would have to decide what "late" is, which needs a clock it may not read (design section 5).

**Sources:** the engine's own shape for "state a host reads between ticks" is a property on the type that
holds it (`World.Tick`, `World.QueuedCommandCount`, `PlaySession.LastGatheredTurnTick`), and goal.md's
*Visibility* says the session's state is "readable through its public API", listing "the turn it is waiting
on" beside the per-slot sequence numbers and the last gathered turn - three values of one kind.

**Chosen:** (a). `m2-control-api` reads session state to answer a query, which is a read of a property and not
the return value of a call it did not make; and -1 for "waiting on nothing" is the value
`LastGatheredTurnTick` already uses for "none yet", so the two read alike. `TryAdvance` keeps its `bool`: the
caller that only wants to know whether to draw a frame needs nothing more.

### Decision: an empty turn is a message (T1, confirmed by measurement in T4)

T1 chose to send a turn message every tick, even with no commands, because nothing on the wire cannot gate a
tick. The build keeps that, and T4 measures it: `TryAdvance_OfATickWithNoCommandsAfterWarmUp_AllocatesNothing...`
runs 1,100 ticks of empty turns through the real session and reads **0 bytes** on the tick thread and 0 on the
workers, and the spike's timing of the same path (T1, above) was 0.034 µs a tick over `World.Advance`. A tick
is gated by its turn either way, which
`TryAdvance_OfATickWithNoCommands_SendsThatTicksTurnAsAnEmptyMessage` reads off a second peer's transport: one
message, 13 bytes, for tick 0, with 0 commands.

### What the build added

- **`PlaySession.WaitingOnTurnForTick`** (public, declared in `PublicAPI.Unshipped.txt`). Set to the tick when
  a poll finds no turn, back to -1 when a tick runs. `TryAdvance` returns rather than waiting, so a host polls,
  draws, takes a command and comes back.
- **A turn is read twice: once to judge it, once to submit it.** Before T4 a bad record mid-turn left the
  records before it in the world's command queue and the turn itself in the session's buffer, so the next poll
  read the same bad bytes again, forever. Now `RefuseATurnNoPeerSent` reads every record first and
  `SubmitTheTurn` only runs if it passed, and the turn is taken off the session before either, so a refused
  message is a message that has been delivered and judged. Two reads of bytes already in hand, nothing
  allocated either time. Tests: `TryAdvance_AfterAPeerSentATurnWhoseLastRecordIsWrong_QueuesNoneOfIt` and
  `TryAdvance_AfterTheTurnItRefused_ReadsTheNextTurnInsteadOfThoseBytesAgain`.
- **A turn lists one slot's commands with rising sequences** (`RefuseASequenceThatDoesNotRise`). A slot's
  commands reach the peer that gathers in the order that slot sent them - a transport keeps a sender's order
  (T2) and `Submit` hands out rising sequence numbers - so a record that stands still or goes back on its slot
  is a message no peer sent. It is the check that closes T3's first follow-up: a turn with two records of one
  (player slot, sequence) was an `ArgumentException` out of `World.Submit`, which T4's fuzz forbids. O(1) a
  record over one `long` a slot, taken once at build.
- **A command cannot target a tick further out than the turn delay reaches** (`OrderingPeer`). The furthest is
  `LastGatheredTurnTick + 1 + k`, which is what a peer one tick ahead of the turn that comes next would send.
  Without it a peer could fill the pile with commands for a tick that never comes, and `CountFor` and
  `DropTheCommandsOf` would walk over them every tick for the rest of the run: the bound is what keeps the
  pile proportional to the ticks in flight and not to the run. Test:
  `TryAdvance_AfterAPeerSentACommandForATickFurtherOutThanTheTurnDelayReaches_NamesThatTick`.
- **A command submitted while the session waits on a turn it has gathered goes into the next tick that can
  carry it** (`TargetTick`, questions.md A7). The tick the turn delay points at has had its turn gathered
  already, so a command for it would be refused as a command for a tick already gathered; `long.Max` with
  the tick after the gathered one puts it in the first tick that can take it. With no wait,
  `LastGatheredTurnTick` is always one behind `World.Tick` and the delay alone decides, so k means what it
  says and every T3 test is untouched. Test:
  `Submit_WhileTheSessionWaitsOnATurnItHasGathered_HasTheCommandAppliedInTheNextTick`.
- **`PlaySession` split in two** (`PlaySession.cs` and `PlaySession.Messages.cs`), the way `World` splits off
  `World.Commands.cs`: the public surface and the numbers it is built with in one file, and how it reads what a
  peer sends in the other. The guard scan's 400-line limit is what asked for the split; the line it drew is
  the one the design already draws between a session and untrusted input.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 30.2s** (build 20.3s, fast tests 8.1s, guard scan 1.8s).
`dotnet test tests/Economicon.Session.Tests`: 45 tests, all passing (33 at the end of T3). The slow tier in
Release: `dotnet test tests/Economicon.Session.Tests -c Release --filter "Category=Slow"` passed in 1 s.

- **The wait** (`PlaySessionWaitingTests`, five tests): a turn held back at the transport leaves the tick
  unrun with `WaitingOnTurnForTick` on that tick and `HashTrail.Count` at 0, two polls in a row say the same
  and neither waits, the delivered turn runs the tick and clears the wait, and a run that holds every one of
  11 turns once leaves the same hash trail, entry by entry, and the same ledger as the same run with no hold.
  The fake (`HeldTransport`) holds back turn messages only and delivers commands, which is what "the
  loopback's turn held back" means: the session gathers, sends and reads its turns for real.
- **The fuzz** (`PeerMessageFuzzTests`): random bytes, command messages and turn messages of 0 to 4 records,
  written for the tick the session has yet to run and then left whole, bit-flipped, cut short, or with bytes
  added or lost. Any exception but `ByteFormatException` fails the sample. The fast tier runs 2,000 cases in
  9 ms, the slow tier 100,000 in 424 ms - both far inside the gate's second, so the slow one is kept for the
  size goal.md asks for rather than for the time it takes. Of the 100,000 cases, 98,090 were refused and 1,910
  read whole; of the 2,000, 1,918 and 82. The test asserts a fiftieth of each, so neither claim is vacuous.
- **0 bytes a tick** (`PlaySessionAllocationTests`, `Allocation.MeasureEveryThread` with
  `WorkerBytes`): 100 warm-up ticks then 1,000 measured, with an empty turn and with a command from every one
  of 4 slots, at **0 bytes on the tick thread and 0 on the workers** in both. The second test covers
  submitting, sending over loopback, gathering the turn, delivering and applying.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| `TargetTick` back to `World.Tick - 1 + k` (T3's rule) | the submit-while-waiting test: `ByteFormatException`, "targets tick 0, and the turn for tick 0 was gathered already" |
| the rising-sequence check loosened to `last > sequence` | **both fuzz tiers**: `ArgumentException`, "a command from that player slot with that sequence is already queued for that tick" |
| a copy of one `long[]` a turn (`Clone`) in the turn's read | both allocation tests: `Expected: 0, But was: 56000` (56 bytes a tick) |

The second is the one that matters: the fuzz test exists to catch exactly the exception the loosened check
lets through, and it caught it in 9 ms at the fast size as well as at the full one. Two other mutations were
refused by the analyzers before a test could see them (dropping the sequence check left an unused member,
`_turn[..turnBytes]` for `AsSpan` is CA1832), which is the build doing the same job.

**Looked at it, not only the tests.** No `econ run` yet (`m2-run-reports`), so a throwaway console program on
the public API alone (git-ignored `tmp/t4-look/`, questions.md A2) drove a four-slot session whose turns a
host holds back:

```
slots=4 turn delay=1 tick=0 waiting on=-1
poll with the turn held back: ran=False tick=0 waiting on turn for tick 0
poll again:                   ran=False tick=0 waiting on turn for tick 0
the turn arrives:             ran=True tick=1 waiting on=-1
the next tick:                ran=True tick=2 ledger=0,5,0,0 posted-in=0,1,0,0
what a peer cannot say:
  a command for a tick far ahead: A command peer 1 sent targets tick 42, and the furthest tick a command can
    reach is 3: a turn delay of 1 ticks past tick 2, the tick the turn that comes next is for.
  a command of a type no module registered: A command peer 1 sent names the command type key 99, which no
    command type of this session has.
  a turn listing one slot's sequence twice: The turn that reached peer 0 lists a command of player slot 1 with
    sequence 3 after one with sequence 3, and a slot's commands come in the order it sent them.
  random bytes: Peer 1 sent peer 0 a message of kind 7, which is neither a command nor a turn.
the session goes on after each: tick=3 ran=True tick=4
a turn with a bad last record: Player slot 9 is not one of the 4 slots this session holds.
  queued commands after it: 0, tick still True
20000 ticks of 4 commands: 0 bytes on the tick thread
next sequences=22000,22000,22000,22000 tick=22000
```

The command the host submitted while the session was waiting posted to row 1 in tick 1, the next tick that
could carry it. Every refusal names the number it refused and what the session holds, and the session ran its
next tick after each of them. 20,000 ticks of four commands each cost 0 bytes outside the test harness too.

### Notes for review (the reason for each)

The task added none of its own. `src/Economicon.Session/PublicAPI.Unshipped.txt` gained one line
(`WaitingOnTurnForTick`), which is the public state this task's acceptance asks for; the other two lines of
the check's notes (`Economicon.Net`, `Economicon.Testing`) are T2's, with their reasons in T2's entry.

`tests/Economicon.Session.Tests/Economicon.Session.Tests.csproj` gained three things, each one the work needs:
a `CsCheck` reference (the fuzz target of this task; the version is already in `quality/Packages.props`, so no
new dependency), a reference to `Economicon.Testing` (for `Allocation.MeasureEveryThread`), and
`ConcurrentGarbageCollection` false (an allocation test reads bytes nobody allocated while a background
collection runs - the same line `Economicon.Sim.Tests` and `Economicon.Net.Tests` carry).

### Follow-ups noticed

- **The session cannot check the world's own command limits when it is built.** `World` exposes neither its
  command capacity nor its payload byte limit (only `WorldBuilder` does), so a host that gives a session a
  payload limit above the world's, or lets a turn carry more records than the world's queue holds, meets an
  `ArgumentException` or an `InvalidOperationException` from `World.Submit` in the middle of a run rather than
  a refusal when it builds the session. Every caller in this goal passes the same numbers to both. A fix is
  either three properties on `World` or one `World.RefuseASessionItCannotServe`; T7, which builds both from
  one place, is where it would pay off.
- **The four damage functions a fuzz corpus is built from now exist in three test projects**
  (`Economicon.Core.Tests`' `FuzzInputs`, `Economicon.Sim.Tests`' `CommandPayloadFuzzTests`, and this task's
  `MessageDamage`). One file linked into the three, the way `Economicon.Cli.Tests` links
  `WhileTheCultureIs.cs`, would do; it touches two other projects' tests, so it is not this task's.
- **A failing fuzz case prints the message that was in flight, not the whole of what made it fail.** One
  session takes every case, so the session's state carries from case to case and CsCheck's shrinking narrows
  the message rather than the history. The seed it prints beside the case runs the same cases in the same
  order, which is what reproduces a failure; it is written in the test's own remarks. A session per case would
  make the print exact and cost a world per case (about 100,000 worlds at the slow size).

### The fast tier's one-second limit on a busy PC (seen at the end of T4, 2026-12-10)

With a clean tree and T4 committed, `scripts/check.ps1` came back green in 53.0s, then red twice, then green
again in 37.4s. Each red was a different pair of fast tests breaching the gate's 1 s a test, none of them in a
project this goal touches and none of them failing an assertion:

| Run | What breached the second |
|---|---|
| 1 | `Advance_OfTwoWorldsOnOneSharedPoolFromTwoThreads_...` (1.0s), `Run_TimesTheMeasuredTicks_...` (1.9s) |
| 2 | `On_ASmallTarget_ReportsTheFenceWaitMethodAndBothTimes...` (1.1s), `On_ASmallTarget_ReportsTheSdl...` (1.0s) |
| 3 | none: green |

The machine was carrying a QEMU virtual machine, Steam, a game and Docker at the time, and the build stage
itself went from 17s to 104s across the same runs. The goal's own 45 tests passed in every run, and the three
tests that breached are timing-sensitive ones of other children (two worlds on one job pool, the bench
harness's own timing, and the two render-target reports). It is the case the workflow doc warns about - "a
check that only holds on an idle PC is wrong" - but the fix is either to make those three tests cheaper or to
raise the gate's limit, and both belong to whoever owns them: raising a limit is the owner's call, and the
tests are not this goal's. Recorded here so `finish-goal` carries it to the owner with the rest.

## T5 — Record the command log: a versioned layout, a writer that flushes in bounded pieces, and a reader (2026-12-10)

Every command of every turn, the rejected ones included, is now written to a versioned log in the order its
tick applies it, through a writer whose memory does not grow with the run and a reader that refuses anything
a run did not write.

### Decision: the command log's layout and its file name (T5, 2026-12-10)

**Options:**
- (a) **A turn frame a tick, as the lockstep engines that were read do it.** 0 A.D.'s `CReplayLogger::Turn`
  writes `turn <n> <length>`, a line per command and an `end` line; Murk's binary frame is `tick_id` (u64),
  `command_count` (u32), the commands, then a `snapshot_hash` (u64). Both frame per tick because both keep a
  per-tick hash or turn length beside the commands. This engine keeps neither in the log: the hash trail is
  the world's own and goes to the report (`HashTrail`), and a turn's length is not a thing here. So a frame
  would carry a tick and a count and nothing else, and every tick with no commands would cost 12 or 13 bytes
  of nothing - 200,000 ticks of `core-load` would be 2.6 MB of empty frames.
- (b) **One self-describing record a command, to the end of the file** (chosen). A record carries its own
  tick, so the log says what every tick applied without a frame for the ticks that applied nothing, and a
  tick with no commands writes nothing at all. The end of the log is the end of its last record, which is
  Murk's rule as well ("EOF is detected by a clean zero-byte read at a frame boundary"), and a record cut
  short is the format refusal rather than an end.
- (c) **The payload's text form**, as 0 A.D. does (`cmd <player> <JSON>`). `m2-commands-events` ships no text
  form for command payloads (questions.md, A5) and reflection is banned, so there is none to write.

**Sources:** 0 A.D.'s replay recorder, read in this session
(sources.debian.org/src/0ad/0.28.0-3/source/ps/Replay.cpp and
sources.debian.org/src/0ad/0.0.23.1-5/source/ps/Replay.h): `CReplayLogger::Turn` writes the turn header, a
`cmd` line a command and an `end` terminator, `CReplayLogger::StartGame` writes one `start` line whose JSON
holds `engine_serialization_version`, and `CReplayLogger::Hash` interleaves state hashes in the same file.
Murk's replay format (tachyon-beep.github.io/murk/replay-format.html): magic `b"MURK"`, a u8 version
(currently 3), little-endian throughout, per-frame `tick_id`/`command_count`/commands/`snapshot_hash`, no
frame count in the header, and a partial frame header is a `MalformedFrame` error rather than a clean end.
Design section 4.7 (a command is `{ CommandType, PlayerId, TargetTick, Sequence, payload }`) and section 6
(a replay is a snapshot or seed, the command log and checkpoint hashes).

**Chosen:** (b), with a header taken from Murk's shape: the four bytes `ECMD`, a u8 version (1), the most
payload bytes a command of the run carried, and the command types the run carried as `pack:name`. The file
is `commands.ecmd`. Both engines read prove the parts worth copying - a magic, a version, little-endian
numbers, length-prefixed strings, no frame count in the header - and the part worth leaving out is the frame,
because this log's sibling data (the hash trail) is not in it.

Why the header carries what it does:
- **The version**, so a later layout is told from this one rather than guessed at (`m2-replays` reads this
  log; design section 6 says a replay is valid only on the engine version that recorded it).
- **The payload limit**, so a reader bounds a record's payload by what the run that wrote it allowed rather
  than by a constant of the build reading it. A length a damaged byte made huge is refused against the log's
  own number.
- **The command types as `pack:name`**, because a record names its type by `NamespacedId`'s key, a number;
  the moddability rule says what is written out "carries the string ID, or the table that maps the integers
  back to string IDs". With the table in the file, a tool, a mod's type and a later replay all name a type
  without the run's module list. The key itself is written in each record rather than an index into the
  table: `NamespacedId.Key` is the same number in every process, so the writer needs no lookup on the tick
  path at all, and a record is still readable if a tool only wants its numbers. It costs 4 bytes a record.

### Decision: how the writer flushes, and whether empty turns are logged (T5, 2026-12-10)

**Options:**
- (a) **One buffer of a fixed size, put in the stream on the tick's own thread when the next record would
  not fit** (chosen). What the writer holds is below the buffer it was built with, whatever the run's length;
  a record is never split; the bytes are byte-identical in two runs because nothing about timing reaches
  them. 0 A.D. does the same on its own simulation thread, and more often: `m_Stream->flush()` at the end of
  every turn.
- (b) **Full buffers handed to a thread of the writer's own**, as `Economicon.Core`'s `LogStreamWriter` does
  for the JSON lines log (16 buffers of 64 KiB, a thread a log). No tick ever waits for a file. It costs a
  thread and a monitor a log, and the engine already carries one such writer whose cost M0 measured; the
  measurement below says a tick does not need it.
- (c) **No buffer: a stream write a record.** .NET's own `FileStream` buffers at 4,096 bytes by default
  ("The default buffer size is 4096") and the .NET 6 file-I/O work says buffering is what "combine[s] small
  logical read and write requests into fewer-larger physical disk I/O requests", so this would push the
  buffering down into the stream and give up the writer's own bound on what it holds.

**Sources:** 0 A.D.'s `CReplayLogger::Turn` (above), which flushes once a turn on the game's own thread;
`src/Economicon.Core/LogStreamWriter.cs` and work/m1-jobs/progress.md (T6), the engine's own measured
hand-over writer, where 64 KiB is the buffer size M0 measured and "a write to the stream per line or per tick
costs more than the lines themselves"; Microsoft Learn on `FileStreamOptions.BufferSize` ("The default buffer
size is 4096", "0 or 1 means that buffering should be disabled") and the .NET 6 file-I/O post
(devblogs.microsoft.com/dotnet/file-io-improvements-in-dotnet-6/, "Buffering is also applied to all
`Write*()` methods. That is why calling `Write*()` doesn't guarantee that the data is immediately saved to
the file and we need to call `Flush*()` to flush the buffer").

**Chosen:** (a), with the buffer's size passed in (`DefaultBufferByteCapacity`, 64 KiB, the size M0 measured
for the other log's buffers). The measurement that settles it, on the owner's PC in Release through the
public API alone (throwaway `tmp/t5-look`, questions.md A2), 200,000 ticks of a four-slot session after 2,000
warm-up ticks, the log on a real file:

| | median a tick | 99th | max |
|---|---|---|---|
| with the log recording | 1.000 µs | 1.000 µs | 110.4 µs |
| the same run with no log | 0.900 µs | 1.000 µs | 96.1 µs |
| **the log adds** | **0.100 µs** | **0.000 µs** | **14.3 µs** |

A tick costs 0.1 µs more with four commands recorded, which is a five-hundredth of the 50 µs the goal's
*Performance* allows the whole session path, and the 99th percentile is unchanged: the flushes do not land
where a tick can feel them (the run wrote 35.5 MB, so the buffer was filled and emptied some 540
times). The maxima are 110 µs against 96 µs on a PC carrying other work; a tick that long happens without the log too, so it is the machine and not the writer. T6 measures the
same thing on `core-load` against a baseline.

**Empty turns are not logged.** A record carries its own tick, so a tick with no commands needs nothing
written for the log to say what every tick applied; and `econ run` of a scenario with no scripted commands
then writes a header and no records at all rather than 12 bytes a tick. The tick is still gated by its turn
either way, which is the transport's business and not the log's (T1, T4). Test:
`TryAdvance_OfTicksWithNoCommands_RecordsNoRecordsAtAll`.

**Can `m2-run-reports`' flushing writer be reused?** (goal.md, *Risks*; questions.md, A3.) Not yet: that
child is not on `main` and has no plan, so there is no writer to look at. What this one needs from a
replacement is small and worth writing down for T7: a stream it does not own, a buffer whose size the caller
passes, a `Flush` the host calls at the end of a run, and a count of the bytes it is holding
(`BufferedByteCount`) for the bounded-memory test. If `m2-run-reports` brings a writer with those, T7 swaps
it in behind `CommandLogWriter.Record` and neither the layout nor the reader changes.

### What the build added

- **`Economicon.Persistence`** holds the log: `CommandLogWriter`, `CommandLogReader` and the layout
  (`CommandLogFormat`, internal). It is the project design section 3 gives "snapshots, saves, replays, hash
  trail, versioning", it is below `Economicon.Net` and `Economicon.Session` in the dependency rule, and it
  came to `main` while T4 was being built (merged `origin/main` at the start of this task). `Economicon.Session`
  now references it, which `LayerDependencyTests` allows and checks.
- **`PlaySessionBuilder.CommandLog`**, a `CommandLogWriter?`: null for a session that records none (the
  session's own tests, a world stepped for a benchmark). The session records a tick's commands between
  submitting its turn and running the tick.
- **The log is read off the world's own queue, not off the turn.** `World.GetQueuedCommand` gives the queued
  commands "by target tick, then player slot, then sequence", which is the order the tick applies them; a
  turn lists them in the order the peers sent them. Reading the queue is what makes the log's order the
  applied order with no sort of its own, and the rejected commands are in it because the queue holds every
  command submitted and a rejection is a no-op inside the tick (design section 4.7). Test:
  `TryAdvance_WithACommandLog_RecordsATicksCommandsInTheOrderThatTickAppliesThem`, which submits slot 1's
  command between slot 0's two and reads the log back in (slot, sequence) order.
- **A session is refused at build if its log carries less payload than it does**, so a command over the log's
  limit cannot be refused in the middle of a run. It is the same shape of check as T4's follow-up asked for
  against the world's own limits.
- **`ByteWriter` gained a second constructor** (`ByteWriter(int limit, int firstCapacity)`): a writer whose
  buffer is taken at full size from the start rather than grown into. The growth itself is what an allocation
  test caught - a 64 KiB buffer reached by doubling allocates 98,304 bytes along the way, and with a log
  recording four commands a tick that growth happens after any sane warm-up. The one-argument constructor is
  unchanged and still grows lazily, which is right for a message writer that stays small.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 31.5s** (build 20.7s, fast tests 8.7s, guard scan 2.1s).
`dotnet test tests/Economicon.Persistence.Tests`: 21 tests, all passing. `dotnet test
tests/Economicon.Session.Tests`: 54 tests (45 at the end of T4). The slow tier in Release:
`dotnet test tests/Economicon.Persistence.Tests -c Release --filter "Category=Slow"` passed in 531 ms.

- **Read back** (`CommandLogTests`): a log of three commands reads back as the three that were recorded, tick,
  slot, sequence, type and payload each; a log of none reads back as no commands, with its version, its
  payload limit and the types the run carried; `Record_OfOneCommand_WritesTheDocumentedBytes` writes the
  header and one record out by hand and compares every byte, so a change to the layout fails rather than
  hides; a payload of no bytes reads back as one.
- **Identical runs**: `Record_OfTheSameCommandsTwice_GivesByteIdenticalLogs`.
- **Bounded memory** (`CommandLogWriterCostTests`): over 1,000,000 commands the writer never held
  `BufferByteCapacity` bytes or more, and `stream bytes + buffered bytes` came to exactly the header plus
  1,000,000 records - every record but the ones still buffered was in the stream already, so a run of any
  length costs the writer the same. A second test at a 4 KiB buffer shows the bound is the buffer the writer
  was built with and not a constant, and that it came within one record of filling it.
- **0 bytes a tick**: `Record_OfATicksCommandsAfterWarmUp_AllocatesNothing` (`Allocation.Measure`, 100 warm-up
  and 1,000 measured runs of four commands) reads 0 bytes with the flushes inside the measured window, and
  `TryAdvance_OfATickWhoseCommandsTheLogRecordsAfterWarmUp_AllocatesNothingOnAnyThread`
  (`Allocation.MeasureEveryThread`) reads 0 on the tick thread and 0 on the workers for a whole session tick
  with the log recording.
- **Bad logs** (`BadCommandLogTests`): bytes that are not a command log (an ELF header), a version this build
  does not read, a header saying a command carries no payload bytes, a header naming one type twice, a record
  naming a type the header does not, and a record whose payload is longer than the log allows - each a
  `ByteFormatException` naming the number it refused. `ReadingALogCutShortAtAnyLength_...` cuts a two-command
  log at every length from none of it to all of it and finds exactly three that read back whole: the end of the header and
  the end of each record. Nothing else was read as a log that ended.
- **The fuzz** (`CommandLogFuzzTests`): random bytes and logs of up to four commands with a bit flipped, the
  end cut off, or bytes added or lost. Any exception but `ByteFormatException` fails the sample. The fast tier
  runs 2,000 cases in 93 ms, the slow tier 100,000 in 227 ms.
- **The same trail**: `TryAdvance_WithACommandLog_LeavesTheSameHashTrailAsARunWithNoLog` - recording changes
  nothing about what the world does.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| record the queue backwards (the turn's order rather than the applied one) | the applied-order test: the three records came back reversed |
| never flush when the buffer is full | both bound tests and the allocation test: `ByteFormatException`, "At byte 65532, writing Int64: needs 8 bytes, the limit is 65536" |
| swap a record's player slot and sequence | the documented-bytes test and both round-trip tests |
| let the reader take any format version | the version test |
| the unknown-type refusal thrown as `InvalidOperationException` | **both fuzz tiers**, the fast one in 93 ms |
| `ByteWriter(limit)` for the log's buffer instead of the full-size one | both allocation tests: `Expected: 0, But was: 98352` |

The last two are the ones that matter: the fuzz exists to catch exactly an exception that is not the format's
own, and the allocation test caught a buffer that grows - which is how the second `ByteWriter` constructor
came to be written.

**Looked at it, not only the tests.** No `econ run` yet (`m2-run-reports`), so a throwaway console program on
the public API alone (git-ignored `tmp/t5-look/`, questions.md A2) ran a four-slot session with its log on a
real file and read the file back with the reader:

```
a short run: tick=3 recorded=4 buffered=0
ledger=1,3,7,0
the log: 202 bytes, version 1, payload limit 1024, types play:post
  tick 0 slot 0 sequence 0 play:post row 0 amount 1
  tick 0 slot 0 sequence 1 play:post row 4 amount 9
  tick 0 slot 1 sequence 0 play:post row 1 amount 3
  tick 2 slot 2 sequence 0 play:post row 2 amount 7
...
the log on disk  35,552,026 bytes for 800,000 commands
read back        808,000 commands
```

Tick 0's three commands are in (slot, sequence) order although slot 1's was submitted first, and the second
of them is the one the module's own check rejected (row 4 of a four-row ledger): it changed nothing - the
ledger reads 1,3,7,0 - and it is in the log, which is what "rejected ones included" means. Tick 1 took no
commands and wrote nothing; tick 2's command follows tick 0's with no frame between them. The long run's file
is 808,000 records of 44 bytes plus a 26-byte header, to the byte, and reading it back gives 808,000 commands
(800,000 measured ticks' worth and the 2,000 warm-up ticks', which the log records too).

### Notes for review (the reason for each)

- `src/Economicon.Core/PublicAPI.Unshipped.txt`: one line, the second `ByteWriter` constructor, which a
  writer on a tick path needs so its buffer does not grow into its limit (above). The other PublicAPI lines
  are `Economicon.Persistence`'s new types (this task's acceptance asks for them declared) and
  `Economicon.Session`'s `CommandLog`; the `Economicon.Net` and `Economicon.Testing` entries are T2's.
- `tests/Economicon.Core.Tests/MessageDamage.cs` is T4's `tests/Economicon.Session.Tests/MessageDamage.cs`,
  moved: this task fuzzes a second kind of bytes and needs the same four damages, and the repo's way to share
  a test file is to keep it in the lowest test project that uses it and link it (as `Economicon.Cli.Tests`
  links `WhileTheCultureIs.cs`). No test changed; the two fuzz fixtures that use it are unchanged.
- `tests/Economicon.Session.Tests/Economicon.Session.Tests.csproj` and
  `tests/Economicon.Persistence.Tests/Economicon.Persistence.Tests.csproj` link that file, and the session's
  one also links `CountedBytes.cs` (a stream that counts bytes and keeps none, so an allocation test can see
  the log reach a stream without a buffer that grows). Persistence's gained `CsCheck` (this task's fuzz
  target; the version is already in `quality/Packages.props`), `Economicon.Testing` (for
  `Allocation.Measure`) and `ConcurrentGarbageCollection` false (the line every allocation-testing project
  carries).

### Follow-ups noticed

- **`FuzzInputs` in `Economicon.Core.Tests` still has its own copies of the four damage functions**, now
  beside the shared `MessageDamage` in the same project. Folding them together is a change to a test of
  another child (`m2-binary-format`), so it stays a follow-up; the duplication is down from three copies to
  two.
- **A log is read from a span, so reading one means holding the whole file.** A 35 MB log of 800,000 commands
  is read as one array here. `m2-replays` reads a log while it runs a world, and may want the reader to take
  its bytes a piece at a time; the layout does not change for it - a record is self-describing - but
  `CommandLogReader` would gain a way to be fed.
- **Nothing yet writes a log into a run folder**, which is T7's clause of the same *Done when* item
  (questions.md, A3). The file name chosen here is `commands.ecmd`.

## 2026-12-11 — T6: the bench scenario, `core-load` played inside a one-player session

`econ bench engine` has a new scenario, **`engine:core-load-in-session`**: the `core-load` world played the
way a multiplayer game plays it - one player slot over a loopback transport at a turn delay of one tick, with
the command log recording - instead of stepped with `World.Advance`. It runs in the same pass as plain
`core-load`, straight after `command-load`, and its promise is the difference between the two medians of that
one pass: the session path may add 50 µs to a tick of that world (goal.md, *Performance*).

### Decision: the scenario's name, and what it measures (T6, 2026-12-11)

**Options:**
- (a) **`engine:core-load-in-session`** (chosen), core-load's world verbatim with the session over it. The
  suite already names a variant of a scenario after what was changed about it
  (`core-load-8-worlds-capture-off`, `jobs-load-8-threads`), and the name says both halves of the pair a
  reader is asked to subtract. `session-load` was the other candidate and was dropped: it reads as a load of
  sessions, which is `m2-multi-peer-checks`' work and not this.
- (b) **core-load's world with commands submitted through the session every tick.** It would measure the
  recording path with records to write, but its median would then differ from core-load's by the commands as
  well as by the session, and that is `command-load`'s own measurement (a thousand commands a tick, one
  millisecond allowed). goal.md's *Performance* row asks for "`core-load` in a one-player loopback session
  vs. stepped directly", so the world stays core-load's.

**Chosen:** (a). core-load's world registers no command type, so the turns of this scenario are empty and the
log records nothing: what a tick pays here is the turn - gathering it, writing it to the transport, polling it
back, reading it under the payload limit - and the log's look at the tick's commands. A tick with commands
from every slot is T9's multi-slot scenario, whose allocation test covers submitting, sending, gathering,
delivering, applying and recording together.

### A world that registers no command type is now played too

`PlaySession` refused a session with no command type ("A session carries at least one command type"). That
refusal was wrong for the thing this goal is for: *every* world of a run is played inside a session (T7), and
the engine's own benchmark worlds - core-load among them - register no command type at all. The refusal is
gone; such a session carries no command, so `Submit` refuses every type ("it carries none") and so does a
command message off the transport, which is the same path a type the session does not carry already took.
Nothing was weakened to get green: no test asserted the refusal, and two new ones pin the new behaviour
(`TryAdvance_OfASessionCarryingNoCommandType_RunsItsTicks`,
`Submit_ToASessionCarryingNoCommandType_SaysItCarriesNone`). Recorded as questions.md A9.

### The numbers, on the owner's PC in Release

Command: `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json` (and `--record` for the
five runs of the baseline). Machine: AMD Ryzen 9 9950X3D 16-Core, x64, windows, 16 logical processors, the
agent job's cores 16-31 (`allowedProcessors: 16-31 (mask 0xFFFF0000)`). Times in microseconds.

| Pass | `core-load` median | in-session median | the session adds | in-session 99th | in-session max | hitches |
|---|---|---|---|---|---|---|
| 1 | 1669.9 | 1713.3 | +43.4 | 3924.3 | 15582.1 | 1 |
| 2 | 1677.6 | 1682.6 | +5.0 | 1888.3 | 2080.6 | 0 |
| 3 | 1670.8 | 1675.0 | +4.2 | 1835.8 | 2052.5 | 0 |
| 4 | 1672.0 | 2069.2 | +397.2 | 30125.6 | 66766.4 | 43 |
| 5 | 1827.9 | 1693.1 | -134.8 | 1866.9 | 1981.0 | 0 |
| 6 | 1703.9 | 2017.3 | +313.4 | 18146.0 | 34261.3 | 18 |
| 7 | 1677.6 | 1686.8 | +9.2 | 1866.8 | 2227.1 | 0 |
| 8 | 1707.6 | 1719.6 | +12.0 | 1911.3 | 2137.1 | 0 |
| 9 | 1680.1 | 1681.5 | +1.4 | 1887.7 | 2096.1 | 0 |
| 10 | 1679.9 | 1678.5 | -1.4 | 1847.6 | 1977.3 | 0 |
| 11 | 1689.9 | 1679.3 | -10.6 | 1867.8 | 2029.8 | 0 |
| the five `--record` runs | 1694.2 to 1714.2 | 1700.6 to 1720.1 | -13.6 to +21.0 | 1874.2 to 1898.4 | 1960.6 to 2387.1 | 0 |
| the run after the baseline | 1671.7 | 1680.1 | **+8.4** | 1893.1 | 2099.4 | 0 |

**The budget holds with room to spare.** Over the fourteen passes with no hitch the session adds **-13.6 to
+21.0 µs** to a 1.7 ms tick, against the 50 µs goal.md allows: the cost of playing a tick rather than stepping
it is below what two medians of one pass can tell apart on this machine, and three of the fourteen measured it
as faster than stepping. **Bytes a tick: exactly 0**, on the tick thread and on the eight workers, in every
pass, with the command log attached (`allocatedBytes: 0`, `bytesAllowed: 0`).

Passes 1, 4 and 6 are the machine and not the work: 1, 43 and 18 hitches and worst ticks of 15.6, 66.8 and
34.3 ms, where every quiet pass came in at 1.98 to 2.39 ms. goal.md's *Performance* says a miss measured while
other lanes run is re-measured on a quieter PC before it counts, and the eleven quiet passes around them are
that re-measure. The budget is **not tightened**: the figure the owner's epic set is a promise about the
frame, and what these numbers bound is not the session's cost but this comparison's noise floor (±21 µs), so
tightening to it would fail runs that are only the machine.

**The baseline**, newly committed for this PC and the only line added to `benchmarks/baselines.jsonl` (a
stored baseline is never written over, and the engine stores only a run inside its own budget that allocated
nothing):

```
{"scenario":"engine:core-load-in-session","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64",
 "os":"windows","logicalProcessors":16,"medianNanoseconds":1704300,"percentile99Nanoseconds":1878700,
 "maximumNanoseconds":2086000}
```

Its own budget is core-load's plus the 50 µs: median 4.05 ms, 99th percentile 6.95 ms, slowest tick 13.95 ms.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 40.8s** (build 30.5s, fast tests 8.4s, guard scan 1.9s).
`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`: **exit 0**, with the new
scenario listed, judged and compared against its baseline.

- `Scenarios_TheEnginesSuite_HoldCoreLoadInASessionAtItsSizeWithTheGoalsAllowanceOverIt` (fast): the
  scenario's warm-up and measured ticks are core-load's, its allowance is `AddedCostLimit(engine:core-load,
  50 µs)`, its three times are core-load's budget plus that 50 µs, its chunks and pool are core-load's, and
  before a pass it has gathered no turn, recorded no command and holds no slot or delay.
- `BenchJson_TheEnginesSuite_RunsCoreLoadInASessionAfterCoreLoad_AndLeavesTheSameStateHash`
  (`[Category("Slow")]`, 55 s): the pair handed to the verb together. A turn for every one of the pass's 1,301
  ticks, no command recorded, one player slot at a turn delay of 1, the difference read against 50,000 ns, and
  `allocatedBytes` 0. Its world ends at **core-load's own final state hash** - playing a world inside a
  session changes nothing about what that world does, which is the scenario-level shape of T7's proof.
- `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` (slow, 2 m 48 s) runs the
  whole suite: it gained the new scenario's baseline line, which is why that test changed.
- `RecordsCommands_OfASessionBuiltWithNoCommandLog_IsFalse` and the two session tests named above;
  `dotnet test tests/Economicon.Session.Tests`: 59 tests, all passing, the slow tier in Release too.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| step the world with `World.Advance` instead of `session.TryAdvance` (the tick method deleted with it: the build refuses it unused) | the pass test: `turnsGathered` 0 against 1,301 |
| count the turns as `LastGatheredTurnTick + 1` | the pass test: 1,401 against 1,301 - the 100 fill ticks are the world's setup and were stepped, not played, so a pass's turns are counted from the tick the session took the world over |
| the 50 µs written as a share of core-load's median (`PercentOfItsMedian: 3`) | the shape test: `AddedCostLimit` not equal |
| the command log left off the session (`CommandLog = commandLog` deleted) | **nothing, at first.** `commandsRecorded` is 0 either way for a world with no command type, so the scenario would have stopped measuring a recording run with no test to say so. That is what `PlaySession.RecordsCommands` was added for - one line, read by the scenario's report and by the pass test - and the mutation now fails the pass test (`Expected: True, But was: False`) |

**Looked at it, not only the tests.** The text report of a Release pass, which is what the owner reads:

```
ok      engine:core-load-in-session: median 1690300 ns, 99th percentile 1857100 ns, maximum 2059900 ns, hitches 0, bytes 0
        engine:core-load-in-session: the median of 1690300 ns is -0.8 % against its baseline of 1704300 ns.
        engine:core-load-in-session: the 99th percentile of 1857100 ns is -1.1 % against its baseline of 1878700 ns.
        engine:core-load-in-session: it adds median 3900 ns, 99th percentile 600 ns, maximum 103400 ns over engine:core-load; its median may add 50000 ns.
        counted commandsRecorded 0
        counted turnsGathered 1301
        systems 13, slowest by median: engine:core-load-visit-0 (Update) 136900 ns, ...
        final state hash 0x6CF0D71E08FB928E, stores 6
```

and the same pass's two final state hashes, read out of `--json`: `engine:core-load 0x6CF0D71E08FB928E` and
`engine:core-load-in-session 0x6CF0D71E08FB928E`, six stores each.

### Notes for review (the reason for each)

- `src/Economicon.Session/PublicAPI.Unshipped.txt`: one line, `PlaySession.RecordsCommands`, which a host
  reads to see that a run is recording and which is what makes "with the command log recording" provable
  for a world that has no command to record (the mutation table above). The other four
  `PublicAPI.Unshipped.txt` entries the check lists are T2 to T5's; `Economicon.Cli` is the binary and has
  no such file, so the new scenario declared nothing.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the whole-suite pass test gained one line, the new
  scenario's baseline of zeros, because that test records a baseline for every scenario of the suite; its
  expectations are otherwise untouched. The two lists of scenario names in it gained the new name for the
  same reason.
- `src/Economicon.Cli/EngineSuite.CoreLoad.cs`: core-load's world build moved into
  `ACoreLoadWorldFilledToSize`, so that the session scenario plays the same world and the two medians of one
  pass differ by the session alone. Nothing about the world changed; its baseline is untouched and the pass
  above reads -18.7 % against it, as it did before.
- `src/Economicon.Cli/EngineSuite.CoreLoadInSession.cs` holds its own size and budget rather than
  `EngineSuite.Budgets.cs`: that file is at the 400 lines the guard scan allows, and the eight-world
  variants' ticks are in their own file for the same reason. The budget is read where it is used rather than
  held in a static field, because a static field of one file of a partial class may not be built from one of
  another file (MA0195).

### Follow-ups noticed

- **This scenario's log records nothing**, because core-load's world has no command type. The recording path
  it measures is the per-tick look at the world's queue and the writer's flush check, not records being
  written. T9's multi-slot scenario measures a tick that records four commands, and T5 measured the writer
  itself at 0.1 µs a tick for four records; neither gap is in this goal's *Done when*.
- **The comparison's noise floor is ±21 µs on this PC**, a hundredth of core-load's tick. A difference the
  epic wants read to a few microseconds would need the two scenarios measured in one interleaved pass rather
  than one after the other; nothing in this goal needs that.

### CI on this branch: two hosted-runner flakes in another child's tests

The three pushes of this session ran as 48675419246 (**all jobs green**), 48677835129 and 48681035283. The
two later runs failed the same way, in tests that are on `main` and that nothing in this goal touches:

- `Economicon.Content.Tests.DefSetFuzzTests.Of_AnyDefFileAtAll_...` and `Of_ADefFilePastALimit_...` on
  `check (windows-latest)`: their per-case watchdog (`PerCase`, 1 s) fired - "the load took 00:00:01.65",
  and 00:00:17.79 on the earlier run - on reading one def file, which is well under a millisecond here. The
  test came to `main` with `m2-binary-format`'s content work (5057a9c) and reads a wall clock on a shared
  runner.
- `Economicon.Sim.Tests.WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` on
  `check (macos-latest)` in run 48677835129 only, at -240 bytes: an exact allocation test, and it was green
  again in the next run.
- `compare-trails` fails downstream of either: it wants four trails and the job that failed uploaded none.

Reproduced with the failing filter as the skill asks: `dotnet test tests/Economicon.Content.Tests -c Release
--filter "FullyQualifiedName~DefSetFuzzTests"` passes here, 3 tests in 39 s, and the whole fast and slow gate
is green on this machine. Neither test reaches the transport, the session, the command log or the bench, so
there is nothing of this task to fix in them. Left for `finish-goal`, whose *Gates* item wants CI green: both
are time-and-allocation assertions on hosted runners, and whether they need the owner (a watchdog that only
holds on a quiet runner) is that session's call with the whole branch in front of it.

The local gate also went red three times in this session, at 70.0 s, 137.0 s and 56.3 s, between runs that
were green at 22.9, 30.9, 37.3 and 24.0 s. Every failure was the same: fast tests over the gate's 1 s limit -
27 of them in the longest run - and no assertion anywhere. They are the multi-threaded tests of
`Economicon.Core.Tests` (the job scheduler, the profiler's zones, the log's writer), `Economicon.Sim.Tests`
and `Economicon.Content.Tests`, all on `main`, and in that run the build itself took 102.6 s against its usual
13 s. Two other lanes were running whole-solution test runs on this PC at the time
(`economicon--m3-rules-division` in Release and `economicon--m2-snapshots` in Debug: 193 `dotnet` processes,
16 test hosts), and the gate was green again at 24.0 s on the next try with no change made. Worth knowing -
the gate's per-test limit is what a busy PC trips first, and the tests it trips are the ones that start eight
threads - and not worth a task here: nothing this task added is timed in the fast tier, and the limit is the
gate's own (`scripts/`, the owner's).

## Merge hygiene (orchestrator note, 2026-12-11T03:01Z)

Three lanes merge into main in parallel. Put any new benchmark scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` partial, and keep edits to shared lists (engine suite scenario list, PublicAPI files, baselines.jsonl, .github/macos-gate.slnf) to appended lines. Main merged in at this point (run reports, division change, flaky-test fixes); EngineSuite.Dispose split to stay under the complexity limit.

## 2026-12-11 — T7: every world of a run and a sweep is played inside a session

`econ run` and `econ sweep` no longer step a world. Every world of either is played inside a one-player
session over a loopback transport at a turn delay of one tick, and every run leaves its record of orders -
`commands.ecmd` - in its own folder, a sweep's worlds each in theirs. `econ diag` and `econ hash-trail` play
their worlds the same way, so the only thing in the binary that still steps a world with `World.Advance` is
`econ bench`, whose scenarios are what the session's own scenario is measured against.

### Where `World.Advance` is called now (the goal's `git grep`)

`git grep -n "\.Advance()" -- src/ testmods/ | grep -v "^src/Economicon.Sim/"`:

```
src/Economicon.Cli/CoreLoadWorlds.cs:154            bench: the eight-world core-load variants
src/Economicon.Cli/EngineSuite.CommandLoad.cs:88    bench: command-load's fill ticks
src/Economicon.Cli/EngineSuite.CommandLoad.cs:158   bench: command-load's measured tick
src/Economicon.Cli/EngineSuite.CoreLoad.cs:84       bench: core-load's measured tick
src/Economicon.Cli/EngineSuite.CoreLoad.cs:118      bench: core-load's fill ticks
src/Economicon.Cli/EngineSuite.EntityLoad.cs:79     bench: entity-load's fill ticks
src/Economicon.Cli/EngineSuite.EntityLoad.cs:90     bench: entity-load's measured tick
src/Economicon.Cli/EngineSuite.ScheduleLoad.cs:78   bench: schedule-load's measured tick
src/Economicon.Cli/EngineSuite.cs:290               bench: the suite's own world scenario
src/Economicon.Session/PlaySession.cs:208           the session
testmods/TestMod/NightShiftBenchmark.cs:147,158     the stand-in mod's own bench scenario
```

Outside tests, that is the session and `econ bench`'s own scenarios, which is what goal.md's *Every run
inside a session* asks for. The two scenario files under `scenarios/` and the one under
`testmods/TestMod/scenarios/` all run through `ScenarioRun`, so they are played.

### Decision: `econ diag` and `econ hash-trail` are played too, not only `econ run` and `econ sweep`

**Options:**
- (a) **Play every world the binary runs but a benchmark scenario's** (chosen). goal.md's *Done when* asks
  that outside tests `World.Advance` be called "only by the session and by `econ bench`'s own scenarios", and
  `econ diag` (a diagnostics run folder) and `econ hash-trail` (the cross-machine determinism trail) are
  neither. Both are a world ticked by a verb, which principle 6 says runs inside a session. It is ten lines
  each through the one helper `econ run` uses.
- (b) **Move `econ run` and `econ sweep` alone**, which is what *Scope* lists, and record the two verbs that
  still step a world. The *Done when* clause would then be unmet by its own words, and the next agent to read
  the grep would have to decide the same question again with less in front of it.

**Sources:** the clause itself (goal.md, *Done when*, *Every run inside a session*); principle 6 and design
section 8; the measurement below, which is what made (a) safe for the trail.

**Chosen:** (a), after proving the trail does not move. `econ hash-trail` is the file CI compares between
Windows, Linux, macOS ARM64 and the native build, so its bytes were checked rather than argued about: the
engine trail written by this branch and the one written by a Release build of `6e5193a` in a throwaway
worktree are **byte-identical**, 458,945 bytes, every section's fingerprint equal, `engine:core-load`
`54dfc6b39af92ff1` both ways. `econ diag`'s `log.jsonl` and `metrics.json` are byte-identical across the same
two builds as well. Playing a world rather than stepping it changes nothing the world does, which is also
what T6 measured (the same final state hash) and what the hash-trail test below proves for a scenario.

### A bug this found: a session's first tick allocated 280 bytes

`PlaySession._command` and `OrderingPeer._turn` were built with `new ByteWriter(limit)`, whose buffer starts
empty and grows on the first write (`ByteWriter.FirstCapacity`, 256 bytes, plus 24 for the array header). So
the **first tick of every session allocated 280 bytes** and every tick after it none. T4's allocation tests
did not see it: `Allocation.Measure` warms up on the session it then measures, so a session's first tick is
never inside the measurement. The sweep's own check caught it - `SweepRun.BytesAllocatedInTicks` counts from
the first tick of each world and is asserted to be exactly zero - and it failed at 280 the moment a run's
world was played.

Fixed by giving both writers their room up front, which is what `ByteWriter`'s second constructor is for
("what a writer on a tick path is built with, where a buffer that grows is a tick that allocates"): the
command writer gets `PeerMessage.CommandHeaderBytes + CommandPayloadByteLimit`, the largest command message
a session can write, and the turn writer the transport's whole message limit, since only that limit bounds a
turn's size. Pinned by a new test, `TryAdvance_OfTheFirstTickOfASession_AllocatesNothingOnTheThreadThatRunsIt`,
measured by hand for the reason above. Nothing was weakened: the fix is in the engine, not in the check.

This matters beyond the gate: the first tick of a world is a tick, and a game that builds a session during
loading would pay a collection in its opening second (.claude/rules/performance.md).

### What the build added

- **`src/Economicon.Cli/OnePlayerSession.cs`**: the session every world of the binary is played inside - one
  peer, one player slot, a turn delay of one tick, the transport's own default limits - with
  `CommandTypesOf(world)` for the types a session carries and a log's header names, and `PlayOneTick`, which
  refuses a turn that did not arrive from a peer that gathers its own. Four call sites use it: `ScenarioRun`,
  `DiagRun`, `CoreLoadTrail` and the bench's session scenario, whose own copy of the tick helper is gone.
- **`src/Economicon.Cli/PlayedWorld.cs`**: one run's world played inside a session with its command log on a
  file of the run folder - the session, the writer and the file, which end together. `ScenarioRun` holds one
  and plays a tick through it. In a type of its own because `ScenarioRun.cs` was at 398 of the 400 lines the
  guard scan allows; the hash trail went into `ScenarioRun.Hashes.cs` for the same reason, a partial of the
  same class, as `EngineSuite` is split.
- **`World.CommandTypeCount` and `World.GetCommandType(int)`** (`Economicon.Sim`): the command types a
  world's modules registered, the engine's own `engine:set-tunable` among them, in registration order, which
  is the modules' dependency order and so the same list in every process. A session needs them to carry a
  type at all, and the log's header needs them so a record naming its type by a key resolves to `pack:name`
  without the run's module list (.claude/rules/moddability.md). T8 reads them again to refuse a scripted
  command naming a type the run's modules do not register.
- **`RunFiles.Commands`** (`commands.ecmd`, the name T5 chose) and the `"commands"` field of `report.json`'s
  `run` object, always written: every world of a run is played, so every run records, and a run nobody gave
  an order to leaves the header alone.
- **`docs/formats/command-log-file.md`**: the log's layout, its header and why it carries what it does, how
  to read one back and what it promises. `docs/formats/report-file.md` and `sweep-report-file.md` name the
  new file and say every world of a run is played inside a session.
- **`ScenarioRun.Session`**: the run's session, so a host can see its slots, its turn delay, the turn it last
  gathered and the tick it waits on (.claude/rules/visibility.md).

**Could `m2-run-reports`' flushing writer replace T5's?** (goal.md, *Risks*; questions.md, A3; T5's note.)
**No**, and the question is settled now that the child is on `main`: what it brings is `RunReport` and
`SweepReport`, `Utf8JsonWriter`s over a stream that flush when their pending bytes pass 4,096
(`RunReport.BytesBeforeAFlush`), and `HitchCapture`'s `JsonLinesWriter`. All three write JSON, none writes
records of bytes, and none takes a buffer size from its caller. `CommandLogWriter` stays as T5 built it. What
the two do share is the shape T5 asked for - a stream they do not own, a flush the host calls when the run
ends, and a reading of the bytes they hold - and `ScenarioRun` now closes all of them the same way.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 27.7s** (build 14.2s, fast tests 11.4s, guard scan 2.1s).

- `Run_OfAScenarioThatScriptsNoCommand_GivesTheHashTrailOfTheSameWorldSteppedDirectly`: twenty ticks of
  `diag:load` hashed on every tick, played inside the session, against the same world built with the same
  seed and stepped with `World.Advance` - the same trail fold and the same final hash.
- `Run_OfEveryTickOfAScenario_GathersATurnForEachOfThem`: the run's session gathered the turn of all twenty
  ticks, holds one player slot at a turn delay of one, and is recording.
- `Run_OfAnyScenario_LeavesTheCommandLogTheSessionGatheredInItsRunFolder`: the log read back out of the run
  folder with `CommandLogReader` - no records, because nothing was scripted, and a header naming
  `engine:set-tunable`.
- `Run_OfAModsWorld_NamesTheModsCommandTypeInTheCommandLogsHeader`: a run of the stand-in mod's dispatch
  desk names `testmod:dispatch` in its log's header.
- `CommandTypes_OfAWorld_AreTheOnesItsModulesRegisteredAndTheEnginesOwn` and
  `GetCommandType_OfAnOrderTheWorldHasNot_IsRefused` (`Economicon.Sim.Tests`).
- `TryAdvance_OfTheFirstTickOfASession_AllocatesNothingOnTheThreadThatRunsIt` (`Economicon.Session.Tests`).
- Unchanged and green: `SweptWorld_OfASeed_LeavesTheTrailFoldOfThatSeedRunAlone_AndItsTicksAllocateNothing`
  (the swept world's ticks allocate exactly 0 again, and its trail fold still equals the same seed run
  alone's), `AdvanceTick_AfterWarmUp_AllocatesNothingOnTheThreadThatRunsTheTick`, every `RunReportTests`,
  `HitchCaptureTests`, `SweepCommandTests`, `DiagCommandTests` and `CoreLoadTrailTests`.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| step the run's tick with `World.Advance` instead of playing it | `Run_OfEveryTickOfAScenario_GathersATurnForEachOfThem`: the turn last gathered is -1 against 19 - no tick was gated by a turn. The hash-trail test stayed green, which is its job: a stepped world and a played one reach the same state, and that is what it is there to say |
| the two `ByteWriter`s left as they were (`new ByteWriter(limit)`) | `TryAdvance_OfTheFirstTickOfASession_AllocatesNothingOnTheThreadThatRunsIt` at 280 bytes, and the sweep's own `SweptWorld_OfASeed_..._AndItsTicksAllocateNothing` at 280 - which is how the bug was found |
| the command log left off the session (`CommandLog = null`) | `Run_OfEveryTickOfAScenario_GathersATurnForEachOfThem`: the run says it is not recording |

**Looked at it, not only the tests.** Release build, the owner's PC:

```
$ econ run scenarios/diag-load.json --runs tmp/t7-look/runs --json      exit 0
{"scenario":"engine:diag-load","pass":true,"runId":"20261211-033519-57433b", ... "ticksRun":10, ...}

$ ls runs/20261211-033519-57433b/
commands.ecmd  log.jsonl  report.json

$ report.json, the run object
{ "id": "20261211-033519-57433b", "folder": "...", "log": "log.jsonl",
  "report": "report.json", "commands": "commands.ecmd", "trace": null }

$ xxd commands.ecmd
00000000: 4543 4d44 0100 0400 0001 0000 0012 0000  ECMD............
00000010: 0065 6e67 696e 653a 7365 742d 7475 6e61  .engine:set-tuna
00000020: 626c 65                                  ble
```

35 bytes: the four bytes `ECMD`, version 1, the 1,024 payload bytes a command of this run could carry, the
one command type the run carried, and its `pack:name`. No record, because nothing gave this world an order -
T8 scripts the first ones.

```
$ econ sweep scenarios/diag-load.json --seeds 1..3 --runs tmp/t7-look/sweeps --json    exit 0
{... "totals":{"worlds":3,"passed":3,...}}
$ find . -name commands.ecmd
  .../seed-1/commands.ecmd  .../seed-2/commands.ecmd  .../seed-3/commands.ecmd

$ econ diag --runs tmp/t7-look/diag --json          exit 0, log.jsonl and metrics.json byte-identical to 6e5193a's
$ econ hash-trail engine --out tmp/t7-look/trail.txt --json   exit 0, byte-identical to 6e5193a's trail
{"trail":"engine","sections":[ ... {"section":"engine:core-load","lines":768,"fingerprint":"54dfc6b39af92ff1"}]}
```

### Notes for review (the reason for each)

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: two lines, `World.CommandTypeCount` and
  `World.GetCommandType(int)`. A session cannot carry a world's command types without them, and a log that
  did not name them would write type keys no reader could resolve - the lie A9 refused to put in the one
  file a replay reads. The other `PublicAPI.Unshipped.txt` entries the check lists are T2 to T6's and
  `main`'s.
- `tests : test removed or renamed: Run_OfAScenarioThatPasses_LeavesAFolderOfItsOwnHoldingTheReportAndTheLog`:
  renamed to `..._HoldingTheReportTheLogAndTheCommands`, because that is now what a passing run leaves. Its
  expectation changed in the one way goal.md allows ("Only expected outputs may change, and only to add the
  fields this goal adds"): the list of the run folder's files gained `commands.ecmd`. The same one-line
  change to the two other lists that name those files (`RunReportTests`' trace list and `HitchCaptureTests`'
  list) and to `RunsFolder`, the test helper that refuses to delete a folder holding a file it does not know.
  No test was deleted, skipped or loosened, and no `.verified.*` file changed: the report has none.

### Follow-ups noticed

- **`econ diag` records no command log.** Its folder holds the three files its format names, and the verb
  gives its world no order. A later goal that wants a replay of a diagnostics run would add one; nothing in
  this goal's *Done when* asks for it.
- **The session is built with the transport's default limits** (64 KiB a message, 1 MiB an inbox, 1 KiB a
  payload) wherever a verb plays a world. A scenario cannot yet say otherwise; T8 gives scenarios a slot
  count and the limits could follow the same way if a game ever needs them.
- **The turn writer now takes the whole message limit up front** (64 KiB a session). That is in line with
  what a session already holds - the received buffer and the kept turn are each the message limit - but a
  host that builds many sessions in one process pays it per session. A turn's largest size could be computed
  from the gathered-command capacity instead; nothing in this goal needs it.

## 2026-12-11 — T8: a scenario gives its world orders, and the report says what became of them

A scenario file can now list the orders its players give, and `econ run` and `econ sweep` submit each to the
session its world is played inside: the file gives a player slot, the tick the order is submitted after, the
command type and the payload bytes, and the session gives it that slot's next sequence number and the tick
its turn delay points at. What the file alone cannot be right about is refused before any tick runs, with
exit code 2. An order the world's own checks refuse is play rather than a broken run: the run exits on its
claims, and `report.json` says which order was refused and why.

### Decision: how a host reads which orders a tick refused, and whether bytes are an order's input

The report has to name a refused order's command type and its reason as `pack:name`
(.claude/rules/moddability.md: what is written out carries the string ID or the table that maps the integers
back). Nothing outside the sim could:

- the engine's rejection event (`engine:command-rejected`, `CommandRejected`) carries both as
  `NamespacedId.Key`, because a sim event's payload is an `unmanaged` value a tick copies. A key is FNV-1a
  plus Moremur over the text: it resolves to nothing, and a reason's text is nowhere else in the world. A
  reason is an action's own ID and no registry holds the set of them, so the CLI could not build a table of
  its own either;
- reading the event at all needs a module (`ModuleBuilder.GetEventType`), and a host has none. A module the
  CLI slipped into every scenario's world would also change the module list and the registration order every
  world hash is taken over - the thing T7 proved had not moved.

**Options for the refusals:**
- (a) **Two readings on `World`, filled by the command step** (chosen): `World.RejectedCommandCount` and
  `World.GetRejectedCommand(int)` over a new public `RejectedCommand` (tick, player slot, sequence, type,
  reason as IDs), held in `RejectedCommands` - one array taken at the command queue's capacity, which is the
  most refusals a tick can have, forgotten as each tick starts. The step already has both IDs in hand where
  it publishes the event and the log line; writing a struct of two string references into a taken array
  allocates nothing, which `WorldAllocationTests`' tick with rejections still proves.
- (b) **A text form for every rejection reason**, declared by each action at registration
  (`ActionDeclaration.Rejects`). Every mod would then have to list its reasons, and a reason an action
  returned but did not declare would be unreportable: a moddability trade-off for a reporting problem, and
  outside this goal's size.
- (c) **Leave the report with the keys** and let a reader guess. That is the lie the moddability rule names:
  a hash in the one file a replay and the owner read.

**Options for the payload check** (goal.md's refusal "its payload does not read as its type's payload"):
- (a) **`World.CommandPayloadReads(type, payload)`** (chosen), which runs the command type's own reader and
  nothing else - the same `TryRead` the tick uses, so the check and the tick cannot disagree. A type the
  world has not is an `ArgumentException`, because that is a question about the world and the caller asks
  `CommandTypeCount` first.
- (b) **Submit the order and watch for `engine:unreadable-payload`**: the refusal would then come from tick
  k rather than before tick 0, against the goal's "refused before any tick runs", and a scenario of twenty
  bad orders would run to the end and pass.
- (c) **Read the payload in the CLI**: a command type's input is a mod's struct and reflection is banned
  (principle 8), so the CLI cannot know its shape.

**Sources:** the three paths a refusal already takes (`CommandStep.Report`), `WorldEvent<T>`'s `unmanaged`
constraint, `NamespacedId.Key` (one-way by construction, work/m1-rng-ids/progress.md T3), and the rules named
above. No external source: this is a question about this engine's own shapes.

### Decision: the scenario format's new fields, and what they are refused for

`formatVersion` is **2**. The reader refuses a field the format does not have, so a file carrying `commands`
could not call itself format 1; the three shipped scenario files and every test scenario say 2, and
`econ help --json` lists `"scenario file", 2`.

- **`slots`** (optional, at least 1, default 1): how many players give the world orders. Top level beside
  `ticks` rather than in `settings`, because it is the shape of the run and not a number to tune: the session
  is built with it, and an order of a slot the scenario has not is refused.
- **`commands`** (optional): `slot`, `afterTick`, `type` (`pack:name`) and `payload`. The names say what they
  are to someone writing one by hand: `afterTick` and not `tick` because the turn delay decides which tick
  applies it, which is the thing a scenario writer gets wrong otherwise.
- **`payload` is the bytes in hexadecimal**, two digits a byte, which questions.md A5 chose and goal.md
  allows as a stopgap: `m2-commands-events` ships no text form for a command payload. Documented as a
  stopgap in the format, with the follow-up below.
- **Which project feeds them in:** `Economicon.Cli`, beside the scenario runner (goal.md's default).
  `ScriptedCommands` resolves the orders against the world and submits them; the session and the transport
  know nothing of scenarios.

Refused by the reader (exit 2, naming the file and the entry): a slot outside `slots`, an `afterTick` under 0
or one whose tick plus the turn delay is past the run's last tick, a type that is not `pack:name`, a payload
that is not an even number of hexadecimal digits, and any of the four fields missing. Refused once the world
is built, before its first tick: a type no module of the scenario registers (the message lists the ones it
does, bounded by `pageSize`), and a payload that is not that type's input.

### Decision: the report's command section and its limit

```json
"commands": {
  "submitted": 2, "applied": 0, "rejected": 2, "rejectedLimit": 64, "rejectedListed": 2,
  "slots": [ { "slot": 0, "submitted": 1, "applied": 0, "rejected": 1 } ]
},
"rejectedCommands": [
  { "tick": 1, "slot": 0, "sequence": 0, "type": "engine:set-tunable", "reason": "engine:no-such-tunable" }
]
```

Shaped like the report's hitches - a counted object and a bounded list beside it - so a reader of one reads
the other. The limit is **64**, `CommandTally.DefaultRejectedLimit`, passed in by the run rather than read
inside the tally, and the same number the hitch limit defaults to: a page an agent or the owner can read,
with the total beside it (.claude/rules/visibility.md). It is not a scenario setting, because nothing in the
goal asks a scenario to set it. `econ run --json` carries `commands` with the three totals; which slot and
which order are in the report, as the claims and the errors already are.

**`report.json` stays format 1.** The two fields are added, not changed, and a reader of format 1 that does
not know them reads everything it did before - the same step T7 took with `run.commands`. The scenario
format had to move because its reader refuses an unknown field; nothing reads a report that way.

**Applied is counted, not inferred from the exit code.** The tally knows how many orders of each slot are in
the turn of the tick about to run, and takes that tick's refusals off the world when it closes: applied is
the rest. A run an engine error stops therefore counts the orders of the tick that failed as neither applied
nor refused, which is what happened.

### What the build added

- **`src/Economicon.Sim`**: `RejectedCommand` (public), `RejectedCommands` (internal, one tick's refusals),
  `World.RejectedCommandCount`, `World.GetRejectedCommand(int)`, `World.CommandPayloadReads(...)`,
  `CommandType.PayloadReads(...)`, and the one line in `CommandStep.Report` that notes the refusal for the
  host beside the event and the log line. `World.Advance` forgets the last tick's as each tick starts.
- **`src/Economicon.Cli`**: `ScenarioCommandJson`, `ScenarioCommand`, `ScenarioFile.Commands.cs` (the
  reader's refusals), `ScriptedCommands` (resolved against the world, submitted tick by tick in `afterTick`
  then file order), `CommandTally` and `SlotCommands` (the counts and the bounded list), `CommandCounts`
  (the `--json` summary's), `RunReport.Commands`, and `ScenarioRun.Orders.cs`.
- **`OnePlayerSession.Over`** now takes the player slots, so a scenario of four slots is played in one
  session over one peer; the three verbs that script nothing keep one slot.
- **`docs/formats/scenario-file.md`** (version 2, `slots`, `commands`, the hex stopgap, the two new refusals)
  and **`docs/formats/report-file.md`** (the command section, the refused orders, and both in what two runs
  may not differ in).

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 32.0s** (build, fast tests, guard scan).

- `ScriptedCommandTests` (new, 10): an order submitted after tick 1 applied in tick 2 and not in tick 1 (the
  scenario's own claims at both ticks); two slots counted apart; an order the mod's validation refuses giving
  exit 0 with every tick run and the refusal listed with `testmod:lane-full`; more refusals than the limit
  listed to the limit and counted in full; the `--json` summary's counts; both orders in the run folder's
  command log with the sequence numbers the session gave them; the two world-level refusals (exit 2, no
  report written); and two runs of one scenario refusing the same orders for the same reasons.
- `RunCommandTests`: eight new cases of the reader's refusals (a slot count under 1, a missing slot, a slot
  the scenario has not, a target tick past the run, an `afterTick` under 0, a type that is not `pack:name`,
  a payload that is not hexadecimal, a payload of an odd number of digits).
- `WorldRejectedCommandTests` (new, 4) and three new cases in `CommandPayloadTests`
  (`Economicon.Sim.Tests`): the refusals of the last tick with their type and reason, the list emptied as
  each tick starts, the index refusal, and the payload check agreeing with the tick on bytes that are and
  are not an input.
- Unchanged and green: every `RunReportTests`, `RunSessionTests`, `RunAllocationTests` (a run's and a
  sweep's ticks still allocate exactly 0), `SweepCommandTests`, `HitchCaptureTests`,
  `WorldAllocationTests` (a tick that rejects commands still allocates 0), and the whole fast suite.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| the command step notes the refusal with the command's type as its reason | `GetRejectedCommand_AfterATickThatRefusedCommands_NamesEachWithItsTypeAndReason` |
| the world keeps the last tick's refusals instead of forgetting them | `RejectedCommandCount_AfterATickThatRefusedNone_IsZero` |
| the run submits the scripted orders before the tick rather than after it | 3 of 10: the turn-delay claim, the per-slot counts and the command log's ticks |
| the tally reads no refusals off the world | 3 of 10: the per-slot counts, the refused listing and the `--json` counts |
| the tally lists every refusal rather than the limit | `Report_OfMoreRefusedCommandsThanTheLimit_ListsTheLimitAndSaysHowManyThereWere` |
| the reader does not bound a slot by the scenario's slot count | `Run_WithAScriptedCommandOfASlotTheScenarioHasNot_ExitsTwo` |
| the payload check is not made | `Run_WithAScriptedCommandWhosePayloadIsNotItsTypesInput_ExitsTwo` |
| the unknown-type refusal is not made | `Run_WithAScriptedCommandOfATypeTheModulesDoNotRegister_ExitsTwo` and `..._RunsNoTick` |

**Looked at it, not only the tests.** Release build, the owner's PC, a scenario of two slots each giving one
`engine:set-tunable` order to a world of `diag:load`, which registers no tunable, so both are refused:

```
$ econ run tmp/t8-look/set-tunable.json --runs tmp/t8-look/runs --json --threads 1     exit 0
{"scenario":"test:scripted-orders","pass":true,...,"ticksRun":4,"ticks":4,"systems":11,
 "assertions":{"total":0,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},
 "commands":{"submitted":2,"applied":0,"rejected":2}}

$ report.json
"commands": { "submitted": 2, "applied": 0, "rejected": 2, "rejectedLimit": 64, "rejectedListed": 2,
  "slots": [ { "slot": 0, "submitted": 1, "applied": 0, "rejected": 1 },
             { "slot": 1, "submitted": 1, "applied": 0, "rejected": 1 } ] },
"rejectedCommands": [
  { "tick": 1, "slot": 0, "sequence": 0, "type": "engine:set-tunable", "reason": "engine:no-such-tunable" },
  { "tick": 2, "slot": 1, "sequence": 0, "type": "engine:set-tunable", "reason": "engine:no-such-tunable" } ]

$ xxd runs/*/commands.ecmd | head -3        both orders recorded behind the header
00000000: 4543 4d44 0100 0400 0001 0000 0012 0000  ECMD............
00000010: 0065 6e67 696e 653a 7365 742d 7475 6e61  .engine:set-tuna
00000020: 626c 6501 0000 0000 0000 0000 0000 0000  ble.............

$ the four refusals, each exit 2
Cannot run '...': its order 'commands[0]' names a command type 'engine:nothing' no module of this scenario
  registers. It registers: engine:set-tunable.
Cannot run '...': its order 'commands[0]' carries a payload of 2 bytes that does not read as the input of
  command type 'engine:set-tunable'.
Cannot read '...' as a scenario: 'commands[0].slot' is 2, and the scenario's player slots are 0 to 1.
Cannot read '...' as a scenario: 'commands[0].afterTick' is 3, so the order would be applied in tick 4, and
  the run's ticks are 0 to 3.

$ econ sweep tmp/t8-look/set-tunable.json --seeds 1..2 --runs tmp/t8-look/sweeps2 --json --threads 1  exit 0
{'worlds': 2, 'passed': 2, ...}     each seed's own report: 2 submitted, 2 rejected, 2 listed

$ econ help --json
{ "name": "scenario file", "formatVersion": 2, "documented": "docs/formats/scenario-file.md" }
```

### Notes for review (the reason for each)

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `RejectedCommand` with its members, and `World`'s three new
  readings. The decision record above says why a host cannot read a refusal or check a payload without them.
- No test was removed, skipped or loosened. `scenarios/*.json`, `testmods/TestMod/scenarios/stockroom.json`
  and every test scenario say `"formatVersion": 2` because the format moved; the one case that asserts a
  format this engine does not read says 3, which is what it is for.
- `src/Economicon.Cli/ScenarioFile.Commands.cs`, `ScenarioRun.Orders.cs` and `ScenarioRun.Zones.cs` are
  partials split off `ScenarioFile.cs` and `ScenarioRun.cs`, which the guard scan's 400-line limit stopped
  at 410 and 414. Each is one responsibility: the reader's orders, the run's orders, and what a run records
  of itself.

### Follow-ups noticed

- **A scripted payload is written in hexadecimal.** The stopgap A5 chose. A later goal that gives command
  types a text form changes what the field holds, carried by `formatVersion`.
- **`econ run` without `--json` says nothing about refused orders.** A person reading the shell sees the
  claims that did not hold and the engine errors; the refusals are in `report.json` and in `--json`. One
  bounded line would match how the claims are printed.
- **The command log is not in `econ help --json`'s format list.** `report.json`, the scenario file and the
  sweep report are; `commands.ecmd` has a version in its header and a format document but no entry, because
  `CommandLogWriter` does not expose its version as a constant. One line each once it does.
- **A tick's own submission is outside the time the tick is measured over.** A scenario's script is the
  run's doing between two ticks, as a host's `Submit` is; the bench scenario (T6) measures the session tick
  with its turn. A game that wanted the host's own cost in the number would measure it itself.

## 2026-12-11 — T9: the four-slot scenario the engine ships, whose orders only work in one order

The repo now ships a synthetic world and a scenario file in which four player slots give orders, several of
one slot in one tick, orders of different slots in the same tick, and one order the world refuses. The
world's orders do not commute, so the scenario's claims hold only where the tick applied its turn in (player
slot, sequence) order: move two of its orders and the run fails and the world ends on another number.

### Decision: the module, its stores and its commands (T9, 2026-12-11)

**The shape the goal needs.** The scenario has to prove, from outside the sim, that a tick applies a turn in
(player slot, sequence) order. A world whose commands commute cannot: any order of them leaves the same
state and the same hash, so a scenario of such a world would pass however the turn was ordered. The engine's
other synthetic worlds are all of that kind - `command-load` adds an amount to a row (`CommandLoad.Apply`),
and addition commutes - so none of them could carry this proof.

**Options for what a command does:**
- (a) **One trail, one digit a command** (chosen): the world is one store, `engine:turn-order-trail`, of one
  row and two columns - the trail and how many marks were applied. A command carries a mark from 1 to 9 and
  the action writes it onto the end of the trail (`trail = trail * 10 + mark`, kept under `TrailBound`,
  ten to the twelfth). Writing a digit onto the end of a number does not commute, so the trail *reads* as
  the order the marks applied in: the shipped file's claim is `12345` at tick 1, and with two orders swapped
  the run says `21345`. A reader of `report.json` sees the order itself and not a hash that merely differs.
- (b) **A list of the marks as rows**, each command appending to the next free row. The same proof, but the
  state is as many rows as the run has commands, the claims are one per row, and the store has to be sized
  for the longest run - a scenario that cannot be made longer without resizing its world.
- (c) **A non-commuting sum** (`trail = trail * 3 + mark`): as strong a proof, and no digits to read: a
  failing claim says `expected 1234576, actual 2134576` in (a) and `expected 1186, actual 1222` here.
  Readability is the whole reason a synthetic world exists.

**Sources:** the shapes already in this repo - `CommandLoadModule` and `CommandLoad.Apply` (the commuting
load this could not reuse), `QueuedCommand.CompareTo` (the (tick, slot, sequence) order the proof is about),
`TestMod`'s `DispatchModule` (a mod's own command with a validation that refuses), and the scenario claim
form of `docs/formats/scenario-file.md`. No external source: this is a question about this engine's shapes.

- **Module:** `engine:turn-order` 1.0.0, in `Economicon.Sim` beside the other synthetic loads, and in the
  binary's own catalog (`ModuleCatalog.OfTheEngine`), so `econ run` takes the shipped file with nothing
  handed in.
- **Stores:** `engine:turn-order-trail`, one row, two `long` columns: column 0 the trail, column 1 the marks
  applied. Both are claimed by the shipped file through the ordinary selector form
  (`engine:turn-order-trail/0/0`), so an agent reads the world's whole state out of `report.json`.
- **Commands:** one type, `engine:turn-order-mark`, payload `TurnOrderMark(int Mark)`, four bytes. Its
  action refuses a mark the trail has no digit for, with the module's own reason
  `engine:turn-order-no-such-mark`; the scenario scripts one such order so a run of it carries a refusal.
- **Systems:** none. Everything the world does, a command does - which is also why its tick is the thinnest
  measurement of the session path there is.

### The scenario as shipped

`scenarios/turn-order.json`, format 2, 6 ticks, 4 slots, 10 orders. Tick 1 takes five: two of slot 0 and one
each of slots 1, 2 and 3, listed in the file in an order that is *not* slot order, so the file proves the
queue orders the turn and the session does not. Tick 3 takes two of two slots, tick 4 the refused one, tick 5
two more. The claims are the trail at ticks 0, 1, 3, 4 and 5 and the marks applied at tick 5.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 38.7s** (build, fast tests, guard scan).

- `TurnOrderModuleTests` (new, 6, `Economicon.Sim.Tests`): two marks of one slot left in sequence order; the
  same two with their sequences swapped leaving another trail; a mark of each of two slots left in slot order
  whatever order they were submitted in; a mark under the lowest and one over the highest each refused with
  the module's reason and the trail untouched; and more marks than the trail's digits keeping its latest.
- `TurnOrderScenarioTests` (new, 6, `Economicon.Cli.Tests`): the shipped file resolving against the binary's
  own catalog with its four slots; `econ run` on it exiting 0 and passing; every slot's orders counted with
  the refused one listed; the file with two orders of one slot in the other order failing a claim and ending
  on another hash; the same with two orders' slots swapped; and every mark in the run folder's command log
  with the tick and sequence the session gave it.
- `TurnOrderAllocationTests` (new, 1): a tick of the scenario with a mark from every slot allocating exactly
  0 bytes on the tick's thread and on the worker, over 200 measured ticks after 50 of warm-up
  (`Allocation.MeasureEveryThread` with `WorkerBytes`), covering submitting, sending over the loopback,
  gathering the turn, delivering, applying and recording the log. It runs the shipped module and the shipped
  claim form with a mark for all four slots in *every* tick; the shipped file's ten orders cover six ticks
  and a measurement needs a turn in each of 250, so the test writes that longer file itself.
- Unchanged and green: the whole fast suite, `RunAllocationTests`, `ScriptedCommandTests`, `RunReportTests`,
  `CoreLoadScenarioTests` and the catalog's own tests.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| the action adds the mark instead of writing it onto the end of the trail | 4 of 6 module tests and 3 of 7 scenario tests, the two swaps among them |
| the action accepts any mark over the lowest | `Advance_WithAMarkOverTheHighestOne_RejectsItAndLeavesTheTrail` |
| the module is left out of the binary's catalog | all 7 scenario and allocation tests |

**Looked at it, not only the tests.** The owner's PC, the shipped file:

```
$ econ run scenarios/turn-order.json --runs tmp/t9-look/runs --json --threads 1        exit 0
{"scenario":"engine:turn-order","pass":true,...,"ticksRun":6,"ticks":6,"systems":1,
 "assertions":{"total":6,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},
 "commands":{"submitted":10,"applied":9,"rejected":1}}

$ report.json
"commands": { "submitted": 10, "applied": 9, "rejected": 1, "rejectedLimit": 64, "rejectedListed": 1,
  "slots": [ { "slot": 0, "submitted": 3, "applied": 3, "rejected": 0 },
             { "slot": 1, "submitted": 2, "applied": 2, "rejected": 0 },
             { "slot": 2, "submitted": 3, "applied": 2, "rejected": 1 },
             { "slot": 3, "submitted": 2, "applied": 2, "rejected": 0 } ] },
"rejectedCommands": [
  { "tick": 4, "slot": 2, "sequence": 1, "type": "engine:turn-order-mark",
    "reason": "engine:turn-order-no-such-mark" } ]
"hashTrail" ends { "tick": 5, "hash": "db328d2d95c105c5" }
every claim passed: trail 0 at tick 0, 12345 at 1, 1234576 at 3 and 4, 123457689 at 5, 9 marks applied

$ the same file with the two orders of slot 0 in the other order                       exit 1
4 claims failed: tick 1 expected 12345, actual 21345; tick 5 expected 123457689, actual 213457689
"hashTrail" ends 0832619eb50988db

$ the same file with those two orders' slots swapped                                   exit 1
4 claims failed: tick 1 expected 12345, actual 23145; tick 5 expected 123457689, actual 231457689
"hashTrail" ends 4ebf34745380c854

$ econ sweep scenarios/turn-order.json --seeds 1..3 --runs tmp/t9-look/sweeps --json --threads 1   exit 0
3 worlds, 3 passed, each ending on db328d2d95c105c5     the world draws nothing, so the seed moves nothing

$ xxd the run folder's commands.ecmd | head -2        the marks behind the header
00000000: 4543 4d44 0100 0400 0002 0000 0016 0000  ECMD............
00000010: 0065 6e67 696e 653a 7475 726e 2d6f 7264  .engine:turn-ord
```

### Notes for review (the reason for each)

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `TurnOrderModule` and `TurnOrderMark` with their members.
  The module is in the binary's catalog and a mod or a game host may run the same world, as it may
  `command-load`; the decision record above says why the world had to be a new one.
- No test was removed, skipped or loosened, and no expected-output (`.verified.*`) file changed.

### Follow-ups noticed

- **The scenario has no claim about its own hash.** Its claims are about state, and the two swap tests
  compare the hashes the runs reported. A hash claim in the file would pin the trail on every machine, but a
  hash literal in a shipped file is a baseline, and `m2-multi-peer-checks` compares the hash of every
  scenario across the three operating systems anyway.
- **`econ` has no verb that reads a store directly.** The trail is read through the scenario's claims in
  `report.json`; a state query verb is `m2-queries-watches`' work.

## 2026-12-11 — T10: a mod gives its own orders, from a file of its own

The stand-in mod now ships a scenario file that gives its dispatch desk orders from two player slots: one
its own validation takes, one it refuses. The file names the mod's command type by the `pack:name` the mod
registered and writes the mod's payload as the bytes of the mod's own input type. Nothing of the engine was
touched: the whole task is the mod's data file and a test of it.

### Decision: a second file of the mod's own, not orders added to the one it already ships (T10, 2026-12-11)

**Options:**
- (a) **A file of its own, `testmods/TestMod/scenarios/dispatch.json`** (chosen). The mod's two shipped
  worlds are different worlds: `stockroom.json` is the mod's stores and its own system with no orders at
  all, and the orders belong to the mod's dispatch desk (`DispatchModule`), a module the stockroom file
  does not name. One file per world keeps each one's claims about that world alone, and the mod's csproj
  already publishes `scenarios/*.json`, so the second file travels beside the mod with no build change.
- (b) **Add the desk's module and its orders to `stockroom.json`.** One file, but it would then build a
  world of two of the mod's modules and carry the claims of both, and the three tests that read the
  stockroom run's systems and metrics would be reading a run of a world that is no longer the one they are
  about. A file nobody could read as "the mod's stockroom" any more.

**Sources:** the shapes in this repo - `testmods/TestMod/TestMod.csproj` (the `scenarios/*.json` glob that
publishes a mod's files under `testmod/`), `DispatchModule` (the mod's command type, its validation and its
own reason), `docs/formats/scenario-file.md` (the `commands` section and the hex payload stopgap, A5), and
`scenarios/turn-order.json` (the engine's own multi-slot file, T9). No external source: a question about
this repo's own layout.

### The file as shipped

`testmod/scenarios/dispatch.json`, format 2, `testmod:dispatch-desk-orders`, 4 ticks, 2 slots, 2 orders:

- slot 0 after tick 0: 4 crates down lane 1, taken, so the claim at tick 1 is 4 crates on that lane;
- slot 1 after tick 1: 7 more down the same lane, which is one over what the lane holds, so the mod refuses
  it for its own reason and the claim at the last tick is still 4.

The refused order's size is what the lane has left plus one, so the refusal is the mod's own check reading
the state the accepted order left - not a payload the mod could have refused on sight. A fourth claim reads
the lane the mod's own system fills (one crate a tick, 4 after four ticks), so the file shows the mod's
system and the mod's orders in one run.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 22.5s** (build 6.4s, fast tests 12.2s, guard scan
3.9s). No new "Notes for review" line: this task changed no setting, no declared public API and no expected
output.

`TestModScriptedCommandTests` (new, 5, `Economicon.Cli.Tests`):

- `TheModsScenarioOfItsOwnOrders_NamesTheModsModuleAndTwoPlayerSlots` - the shipped file resolves against a
  catalog holding the mod's module alone, with the two slots it scripts;
- `Run_WithTheModsScenarioOfItsOwnOrders_ExitsZeroAndPasses` - the run through the entry point exits 0 and
  reports `pass`;
- `..._PassesTheClaimOnWhatTheAcceptedOrderChanged` - the claim on the mod's store at the tick the turn
  delay pointed the order at holds, with 4 as both the expected and the actual value;
- `..._ListsTheRefusedOrderWithTheModsOwnCommandType` - 2 submitted, 1 applied, 1 rejected, and the refused
  one listed as tick 2, slot 1, sequence 0, `testmod:dispatch`, `testmod:lane-full`;
- `..._RecordsBothOrdersInTheRunsCommandLog` - the run folder's `commands.ecmd` read back holds both
  orders, the refused one included, with the ticks and the sequence numbers the session gave them and the
  mod's payload bytes whole.

**Proof the tests can fail** (each mutation made in the shipped file, run, and undone):

| Mutation | What went red |
|---|---|
| the second order asks for 6 crates, which the lane still has, so the mod takes it | 3 of 5: the run's claim at the last tick, the refusal in the report, the log's payload |
| both orders come from slot 0 | 2 of 5: the refusal's slot and the log's slots |
| the accepted order goes down the lane the mod's own system fills | 4 of 5 |

**No engine file names TestMod** (for the summary):

```
$ git grep -n -i -E "testmod" -- src/ scenarios/ quality/ docs/design/
(no match)
```

The name appears only in `testmods/`, in `tests/` and in the two format documents' examples
(`docs/formats/scenario-file.md`, `docs/formats/report-file.md`), where it illustrates the format a mod
writes its orders and its refusals in.

**Looked at it, not only the tests.** The owner's PC, the shipped file through a throwaway host under
git-ignored `tmp/` that hands the mod's module in (A2), since the `econ` binary's own catalog holds no mod
until the mod loader exists (M6):

```
$ look tmp/t10/runs --json                                                              exit 0
{"scenario":"testmod:dispatch-desk-orders","pass":true,...,"ticksRun":4,"ticks":4,"systems":2,
 "assertions":{"total":4,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},
 "commands":{"submitted":2,"applied":1,"rejected":1}}

$ report.json
"commands": { "submitted": 2, "applied": 1, "rejected": 1, "rejectedLimit": 64, "rejectedListed": 1,
  "slots": [ { "slot": 0, "submitted": 1, "applied": 1, "rejected": 0 },
             { "slot": 1, "submitted": 1, "applied": 0, "rejected": 1 } ] },
"rejectedCommands": [
  { "tick": 2, "slot": 1, "sequence": 0, "type": "testmod:dispatch", "reason": "testmod:lane-full" } ]
every claim passed: lane 1 holds 0 at tick 0, 4 at tick 1 and 4 at tick 3; the mod's own lane holds 4
"hashTrail" ends { "tick": 3, "hash": "d5339dee56f31073" }

$ log.jsonl
{"world":1,"tick":2,"system":"engine:apply-commands",...,"category":"engine:commands",
 "message":"Rejected command 'testmod:dispatch' from player slot 1 with sequence 0: testmod:lane-full"}

$ xxd the run folder's commands.ecmd | head -2        the mod's command type in the log's own header
00000000: 4543 4d44 0100 0400 0002 0000 0010 0000  ECMD............
00000010: 0074 6573 746d 6f64 3a64 6973 7061 7463  .testmod:dispatc
```

### Notes for review (the reason for each)

- Nothing. This task changed no setting, no analyzer, no declared public API, no expected-output
  (`.verified.*`) file and no test of anyone else's: it added one data file under `testmods/` and one test
  file.

### Follow-ups noticed

- **The format document names only one of the mod's two scenario files.**
  `docs/formats/scenario-file.md` says the stand-in mod's `stockroom.json` is published under the mod's own
  folder, as the example of a mod shipping a scenario. It is still true, and `dispatch.json` is published
  the same way; one more clause would name both.
- **A mod's scenario cannot be run from the shell.** Both of the mod's files run only in-process, through a
  host that hands the module in; the `econ` binary's catalog holds the engine's modules alone until the mod
  loader exists (M6). That is why this task's look used a throwaway host rather than `econ run`.
- **One fast test can reach the tier's 1 s under load.**
  `WorldSharedPoolTests.Advance_OfTwoWorldsOnOneSharedPoolFromTwoThreads_GivesEachTheTrailItsSeedGivesAlone`
  (from `m1-jobs`, already on `main`) took 1.0 s in a gate run that overlapped other work of this session
  and failed the fast tier; on its own it takes 108 ms, measured three times, and the same gate was green
  again at 23.7 s with nothing changed. It asks for 4 pool threads and 2 threads of its own while every
  other test fixture runs beside it, so its wall time is what the machine has left - and the workflow doc
  says a check that only holds on an idle PC is wrong. Halving its ticks or its rows would keep the proof
  (32 chunks a call, so every pool thread still takes chunks of both worlds) with room to spare. Not this
  goal's test and not a *Done when* item, so it is a follow-up, not a task.

## Adversary round 1 (2026-12-11)

**Verdict: FIX FIRST.** Its own `pwsh -NoProfile -File scripts/check.ps1 -Full` at 66c4dcf, in its own
detached worktree, was green in 841.3 s (build 76.3 s, tests 760.8 s, guard scan 4.2 s) with the same 7
notes for review this branch has had all along (one renamed test, six `PublicAPI.Unshipped.txt` files), each
with a reason already in progress.md. It confirmed the CI picture too: `econ help --json` lists the scenario
file at `formatVersion` 2, and `git grep` shows `World.Advance` outside tests is only `PlaySession` and the
bench scenarios.

### Findings, and what each became

1. **A turn that does not fit one message wedges the session for good (bug) → task T11.**
   `PlaySessionBuilder.DefaultGatheredPayloadByteCapacity` (65,536) equals
   `LoopbackNetwork.DefaultMessageByteLimit` (65,536), and a turn is 13 header bytes plus a 24-byte record
   header a command on top of the payloads, so a full pile can never be written as a turn. At the engine's
   own defaults (`Plays.Loopback`) 64 commands of the default 1,024-byte payload in one tick reach it:
   `ByteFormatException: At byte 65009, writing Block: needs 1028 bytes, the limit is 65536.` After the
   throw `DropTheCommandsOf` never runs, so every later `TryAdvance()` throws the same thing forever while
   `Tick` stays put and `WaitingOnTurnForTick` stays -1 - a host can neither see it nor recover. 2,000
   commands of a 16-byte payload reach it the same way. No test covers it, and
   `LoopbackNetwork.DefaultMessageByteLimit`'s own doc comment claims the opposite. The goal's own use
   reaches this (every `econ run` builds the session from these defaults) and the *Turns and the one-player
   session* item rests on a turn being gatherable and sendable, so it is a task, not a follow-up.
2. **A scenario with many orders in one tick crashes the run (bug) → task T12.**
   `ScriptedCommands.SubmitThoseAfter` is called from `ScenarioRun.AdvanceTick` outside any `catch`, so
   `PlaySession.Submit`'s documented `InvalidOperationException` escapes: 30,000 orders of
   `engine:turn-order-mark` after tick 0 gave an unhandled exception, a .NET stack trace and exit 127, with
   a run folder whose `report.json` had no `pass`, no `commands` and no `tickTimes`. 2,341 and 5,000 orders
   are handled, but as engine errors (exit 3) whose messages name an empty system and module. A scenario
   file is this goal's own input, so a stack trace and a half-written report is a task.
3. **File order deciding an order's sequence number has no test (untested) → task T13.**
   `Array.Sort` is stable only for 16 or fewer elements, which is why the comparator carries its
   `left.CompareTo(right)` tiebreak; every shipped and test scenario has at most 5 orders in a tick, so the
   adversary deleted the tiebreak and the whole suite stayed green (860 passed in `Economicon.Cli.Tests`,
   `Economicon.Session.Tests` green too) while a 20-order tick changed its trail from `912345678912` to
   `219876543212`. The scripted-command feature rests on this, so it is a task. T13 also closes the one
   *Done when* clause with no run-level test - "Running the same scenario twice gives byte-identical logs",
   which today is proved by a writer-level test plus a `report.json` comparison (the adversary checked the
   two `commands.ecmd` files by hand and they matched, md5 8920df15…).

### Its notes that became follow-ups, not tasks

- **`Economicon.Net`'s `Inbox` has no documented thread contract** beyond "no thread of its own" and no
  locking. Nothing in the repo sends from two threads, so the goal's own use does not reach it, but a game
  host submitting from an input thread while the sim polls would corrupt a peer's inbox silently. A one-line
  contract on the type, or a lock, belongs with the host work.
- **`m2-multi-peer-checks` will have to touch `OrderingPeer`.** `GatherAndSendTheTurnFor` gathers as soon as
  the local peer wants to run the tick, with no condition that every peer has sent its commands for it, and
  a late peer's command for an already-gathered tick raises `ByteFormatException` on the host
  (`targetTick <= LastGatheredTurnTick`). Both are additions to `OrderingPeer`/`PeerMessage`, not a rewrite,
  which is what this goal owed that child - but that is the one place it will change.
- **`CommandLogReader` takes a whole log as one span**, so `m2-replays` reading a 44 MB log will want a fed
  reader. Already a logged follow-up.
- **`scenario.slots` has no upper bound**, so `"slots": 2000000000` is an out-of-memory crash. That is how
  `ticks` and `settings.maximumEntities` are bounded today, so it is a repo-wide convention rather than this
  goal's.
- **No `econ` verb reads a command log** and `commands.ecmd` is not in `econ help --json`'s format list, so
  inspecting one needs C#. goal.md's *Visibility* asks for "a documented layout and a reader", which shipped;
  already a logged follow-up.
- **`econ run` without `--json` prints nothing about refused orders.** Already a logged follow-up.

### Probes of its that held (evidence the goal does work)

- `econ run scenarios/turn-order.json` twice gave byte-identical `commands.ecmd`, identical hash trails and
  identical command counts; `--threads 1` against `--threads 8` matched too; every seed folder of
  `econ sweep --seeds 1..3` held a log identical to the standalone run's.
- A 20,000-tick, 80,000-order run at 1 and 8 threads: identical trail, identical `commands` section,
  byte-identical log. Median tick 0.8-1.5 µs with four orders a tick and the log recording, against 0.3 µs
  with none.
- 20,000 played ticks with an order from every slot, through the session and the command log: **exactly 0
  bytes** allocated on the calling thread.
- Turn delay k = 3: an order submitted after tick 9 applies in tick 12. Two sessions over two worlds played
  turn about in one process each leave the trail they leave alone.
- A session built through the public API alone, with its own peer count, k, slot count, message limit, inbox
  capacity, payload limit, pile capacities and command log, plays and records correctly: a game host or mod
  needs nothing internal.
- Mutations it killed: the turn sent only to the local peer; `CommandTally` not clearing the turn count (6
  tests); the target tick off by one (9 tests, both turn-delay cases); the rising-sequence refusal weakened
  (killed by the explicit test and by the CsCheck fuzz test, which is what A8 claimed).

### The local gate in this session: this goal's own spike had disarmed the analyzer tests

`scripts/check.ps1 -Full` in the goal worktree failed its test step twice, with 14 then 2 failures, every one
of them in `Economicon.Quality.Tests`' build-based tests (`FloatingPointInTierLBuildTests`,
`UnorderedEnumerationBuildTests`, `SimBannedCallTests`, `EveryDeterminismRuleBuildTests` and the rest). Each
reported that the temp project it builds "Build succeeded. 0 Warning(s) 0 Error(s)": the determinism rules
were not in that build at all. The adversary's run of the same commit in its own fresh worktree was green,
and so was CI, which was the clue.

The cause was this goal's own T1 spike. `ScratchFolder` writes every fixture project into a new folder under
the repo's git-ignored scratch folder, precisely so it is "built with the repo's own Directory.Build.props,
package versions and global.json" - and T1's spike had left an untracked `Directory.Build.props` in that
scratch folder whose own comment says it "stops MSBuild's walk to the repo's own Directory.Build.props, so
the spike is not held to the engine's analyzers". It stopped that walk for the fixture projects too, so they
built with no analyzers and every test that expects an analyzer error saw a clean build. Nothing under
`src/`, `tests/`, `quality/` or `scripts/` was involved: `git diff origin/main...HEAD` touches none of them.

Removed in this session: that stray `Directory.Build.props` and the three throwaway folders beside it that
needed it (T1's spike and the two look programs from T3 and T4), all git-ignored and all this goal's own,
their numbers already recorded above (questions.md A2: the spike is throwaway, only its numbers are kept).
The fixture tests' own scratch folder and T1's recorded "before" gate log were left.

**Follow-up: a stray `Directory.Build.props` in the scratch folder silently disarms the analyzer tests.**
`ScratchFolder`'s doc comment promises the repo's own props, and any session that leaves such a file there
breaks that promise with no sign but a passing fixture build - a local red that looks like this goal's and is
not, and worse, a local green that would hide a real analyzer regression. `ScratchFolder` is from an earlier
goal and CI is unaffected, so this is a follow-up, not a task: the fixture could be built where that folder
does not reach, or one test could assert the rules loaded (a fixture that breaks a rule must fail to build).

### CI on this branch, seen at the end of T3

T2's push (run 48650863029) was **red on macOS only**: `Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`
in `tests/Economicon.Sim.Tests` measured 240 bytes where it asserts 0. The three other jobs (Ubuntu, Windows,
NativeAOT) were green. It is not this goal's code: the test and the path it measures came with
`m2-commands-events` and are on `main`, and nothing in T2 or T3 touches a failed tick. It does not reproduce
on the owner's PC (`dotnet test tests/Economicon.Sim.Tests --filter
"FullyQualifiedName~Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating"`: passed in 45 ms), so it is
either a macOS-only allocation on that path or a runner flake.

It matters to this goal only through its last *Done when* item ("CI on the goal branch is green"). Watched
rather than acted on for now, as the workflow doc says to do while a newer run is in progress; if T3's run
(48657873661) is red on macOS the same way, it is a finding for the epic, not a task of this goal, and
`finish-goal` carries it to the owner.

## T4 — Hold back a turn, fuzz the messages a peer sends, and show a session tick costs 0 bytes (2026-12-10)

A session now says which tick's turn it is waiting on, reads a turn whole before any of it reaches the world,
refuses two more things no peer could have sent, and is held to exactly 0 bytes a tick by a test.

### Decision: how the session says it is waiting on a turn (T4, 2026-12-10)

**Options:**
- (a) `WaitingOnTurnForTick`, the tick whose turn the session polled for and did not find, and -1 when it
  waits on nothing. One number answers both "is it waiting" and "on what".
- (b) A `bool IsWaitingOnATurn` beside `Tick`. Two reads that can disagree: between them the tick can run, so
  a host can read `true` and the tick after it.
- (c) An enum returned by `TryAdvance` (`Advanced` / `WaitingOnTheTurn`). It puts the answer where only the
  caller of that one call can see it, and changes the shape of the call every host makes for a state most
  hosts read somewhere else.
- (d) A callback or event when a turn is late. A seam with no consumer, which the code-quality rule forbids,
  and the session would have to decide what "late" is, which needs a clock it may not read (design section 5).

**Sources:** the engine's own shape for "state a host reads between ticks" is a property on the type that
holds it (`World.Tick`, `World.QueuedCommandCount`, `PlaySession.LastGatheredTurnTick`), and goal.md's
*Visibility* says the session's state is "readable through its public API", listing "the turn it is waiting
on" beside the per-slot sequence numbers and the last gathered turn - three values of one kind.

**Chosen:** (a). `m2-control-api` reads session state to answer a query, which is a read of a property and not
the return value of a call it did not make; and -1 for "waiting on nothing" is the value
`LastGatheredTurnTick` already uses for "none yet", so the two read alike. `TryAdvance` keeps its `bool`: the
caller that only wants to know whether to draw a frame needs nothing more.

### Decision: an empty turn is a message (T1, confirmed by measurement in T4)

T1 chose to send a turn message every tick, even with no commands, because nothing on the wire cannot gate a
tick. The build keeps that, and T4 measures it: `TryAdvance_OfATickWithNoCommandsAfterWarmUp_AllocatesNothing...`
runs 1,100 ticks of empty turns through the real session and reads **0 bytes** on the tick thread and 0 on the
workers, and the spike's timing of the same path (T1, above) was 0.034 µs a tick over `World.Advance`. A tick
is gated by its turn either way, which
`TryAdvance_OfATickWithNoCommands_SendsThatTicksTurnAsAnEmptyMessage` reads off a second peer's transport: one
message, 13 bytes, for tick 0, with 0 commands.

### What the build added

- **`PlaySession.WaitingOnTurnForTick`** (public, declared in `PublicAPI.Unshipped.txt`). Set to the tick when
  a poll finds no turn, back to -1 when a tick runs. `TryAdvance` returns rather than waiting, so a host polls,
  draws, takes a command and comes back.
- **A turn is read twice: once to judge it, once to submit it.** Before T4 a bad record mid-turn left the
  records before it in the world's command queue and the turn itself in the session's buffer, so the next poll
  read the same bad bytes again, forever. Now `RefuseATurnNoPeerSent` reads every record first and
  `SubmitTheTurn` only runs if it passed, and the turn is taken off the session before either, so a refused
  message is a message that has been delivered and judged. Two reads of bytes already in hand, nothing
  allocated either time. Tests: `TryAdvance_AfterAPeerSentATurnWhoseLastRecordIsWrong_QueuesNoneOfIt` and
  `TryAdvance_AfterTheTurnItRefused_ReadsTheNextTurnInsteadOfThoseBytesAgain`.
- **A turn lists one slot's commands with rising sequences** (`RefuseASequenceThatDoesNotRise`). A slot's
  commands reach the peer that gathers in the order that slot sent them - a transport keeps a sender's order
  (T2) and `Submit` hands out rising sequence numbers - so a record that stands still or goes back on its slot
  is a message no peer sent. It is the check that closes T3's first follow-up: a turn with two records of one
  (player slot, sequence) was an `ArgumentException` out of `World.Submit`, which T4's fuzz forbids. O(1) a
  record over one `long` a slot, taken once at build.
- **A command cannot target a tick further out than the turn delay reaches** (`OrderingPeer`). The furthest is
  `LastGatheredTurnTick + 1 + k`, which is what a peer one tick ahead of the turn that comes next would send.
  Without it a peer could fill the pile with commands for a tick that never comes, and `CountFor` and
  `DropTheCommandsOf` would walk over them every tick for the rest of the run: the bound is what keeps the
  pile proportional to the ticks in flight and not to the run. Test:
  `TryAdvance_AfterAPeerSentACommandForATickFurtherOutThanTheTurnDelayReaches_NamesThatTick`.
- **A command submitted while the session waits on a turn it has gathered goes into the next tick that can
  carry it** (`TargetTick`, questions.md A7). The tick the turn delay points at has had its turn gathered
  already, so a command for it would be refused as a command for a tick already gathered; `long.Max` with
  the tick after the gathered one puts it in the first tick that can take it. With no wait,
  `LastGatheredTurnTick` is always one behind `World.Tick` and the delay alone decides, so k means what it
  says and every T3 test is untouched. Test:
  `Submit_WhileTheSessionWaitsOnATurnItHasGathered_HasTheCommandAppliedInTheNextTick`.
- **`PlaySession` split in two** (`PlaySession.cs` and `PlaySession.Messages.cs`), the way `World` splits off
  `World.Commands.cs`: the public surface and the numbers it is built with in one file, and how it reads what a
  peer sends in the other. The guard scan's 400-line limit is what asked for the split; the line it drew is
  the one the design already draws between a session and untrusted input.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 30.2s** (build 20.3s, fast tests 8.1s, guard scan 1.8s).
`dotnet test tests/Economicon.Session.Tests`: 45 tests, all passing (33 at the end of T3). The slow tier in
Release: `dotnet test tests/Economicon.Session.Tests -c Release --filter "Category=Slow"` passed in 1 s.

- **The wait** (`PlaySessionWaitingTests`, five tests): a turn held back at the transport leaves the tick
  unrun with `WaitingOnTurnForTick` on that tick and `HashTrail.Count` at 0, two polls in a row say the same
  and neither waits, the delivered turn runs the tick and clears the wait, and a run that holds every one of
  11 turns once leaves the same hash trail, entry by entry, and the same ledger as the same run with no hold.
  The fake (`HeldTransport`) holds back turn messages only and delivers commands, which is what "the
  loopback's turn held back" means: the session gathers, sends and reads its turns for real.
- **The fuzz** (`PeerMessageFuzzTests`): random bytes, command messages and turn messages of 0 to 4 records,
  written for the tick the session has yet to run and then left whole, bit-flipped, cut short, or with bytes
  added or lost. Any exception but `ByteFormatException` fails the sample. The fast tier runs 2,000 cases in
  9 ms, the slow tier 100,000 in 424 ms - both far inside the gate's second, so the slow one is kept for the
  size goal.md asks for rather than for the time it takes. Of the 100,000 cases, 98,090 were refused and 1,910
  read whole; of the 2,000, 1,918 and 82. The test asserts a fiftieth of each, so neither claim is vacuous.
- **0 bytes a tick** (`PlaySessionAllocationTests`, `Allocation.MeasureEveryThread` with
  `WorkerBytes`): 100 warm-up ticks then 1,000 measured, with an empty turn and with a command from every one
  of 4 slots, at **0 bytes on the tick thread and 0 on the workers** in both. The second test covers
  submitting, sending over loopback, gathering the turn, delivering and applying.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| `TargetTick` back to `World.Tick - 1 + k` (T3's rule) | the submit-while-waiting test: `ByteFormatException`, "targets tick 0, and the turn for tick 0 was gathered already" |
| the rising-sequence check loosened to `last > sequence` | **both fuzz tiers**: `ArgumentException`, "a command from that player slot with that sequence is already queued for that tick" |
| a copy of one `long[]` a turn (`Clone`) in the turn's read | both allocation tests: `Expected: 0, But was: 56000` (56 bytes a tick) |

The second is the one that matters: the fuzz test exists to catch exactly the exception the loosened check
lets through, and it caught it in 9 ms at the fast size as well as at the full one. Two other mutations were
refused by the analyzers before a test could see them (dropping the sequence check left an unused member,
`_turn[..turnBytes]` for `AsSpan` is CA1832), which is the build doing the same job.

**Looked at it, not only the tests.** No `econ run` yet (`m2-run-reports`), so a throwaway console program on
the public API alone (git-ignored `tmp/t4-look/`, questions.md A2) drove a four-slot session whose turns a
host holds back:

```
slots=4 turn delay=1 tick=0 waiting on=-1
poll with the turn held back: ran=False tick=0 waiting on turn for tick 0
poll again:                   ran=False tick=0 waiting on turn for tick 0
the turn arrives:             ran=True tick=1 waiting on=-1
the next tick:                ran=True tick=2 ledger=0,5,0,0 posted-in=0,1,0,0
what a peer cannot say:
  a command for a tick far ahead: A command peer 1 sent targets tick 42, and the furthest tick a command can
    reach is 3: a turn delay of 1 ticks past tick 2, the tick the turn that comes next is for.
  a command of a type no module registered: A command peer 1 sent names the command type key 99, which no
    command type of this session has.
  a turn listing one slot's sequence twice: The turn that reached peer 0 lists a command of player slot 1 with
    sequence 3 after one with sequence 3, and a slot's commands come in the order it sent them.
  random bytes: Peer 1 sent peer 0 a message of kind 7, which is neither a command nor a turn.
the session goes on after each: tick=3 ran=True tick=4
a turn with a bad last record: Player slot 9 is not one of the 4 slots this session holds.
  queued commands after it: 0, tick still True
20000 ticks of 4 commands: 0 bytes on the tick thread
next sequences=22000,22000,22000,22000 tick=22000
```

The command the host submitted while the session was waiting posted to row 1 in tick 1, the next tick that
could carry it. Every refusal names the number it refused and what the session holds, and the session ran its
next tick after each of them. 20,000 ticks of four commands each cost 0 bytes outside the test harness too.

### Notes for review (the reason for each)

The task added none of its own. `src/Economicon.Session/PublicAPI.Unshipped.txt` gained one line
(`WaitingOnTurnForTick`), which is the public state this task's acceptance asks for; the other two lines of
the check's notes (`Economicon.Net`, `Economicon.Testing`) are T2's, with their reasons in T2's entry.

`tests/Economicon.Session.Tests/Economicon.Session.Tests.csproj` gained three things, each one the work needs:
a `CsCheck` reference (the fuzz target of this task; the version is already in `quality/Packages.props`, so no
new dependency), a reference to `Economicon.Testing` (for `Allocation.MeasureEveryThread`), and
`ConcurrentGarbageCollection` false (an allocation test reads bytes nobody allocated while a background
collection runs - the same line `Economicon.Sim.Tests` and `Economicon.Net.Tests` carry).

### Follow-ups noticed

- **The session cannot check the world's own command limits when it is built.** `World` exposes neither its
  command capacity nor its payload byte limit (only `WorldBuilder` does), so a host that gives a session a
  payload limit above the world's, or lets a turn carry more records than the world's queue holds, meets an
  `ArgumentException` or an `InvalidOperationException` from `World.Submit` in the middle of a run rather than
  a refusal when it builds the session. Every caller in this goal passes the same numbers to both. A fix is
  either three properties on `World` or one `World.RefuseASessionItCannotServe`; T7, which builds both from
  one place, is where it would pay off.
- **The four damage functions a fuzz corpus is built from now exist in three test projects**
  (`Economicon.Core.Tests`' `FuzzInputs`, `Economicon.Sim.Tests`' `CommandPayloadFuzzTests`, and this task's
  `MessageDamage`). One file linked into the three, the way `Economicon.Cli.Tests` links
  `WhileTheCultureIs.cs`, would do; it touches two other projects' tests, so it is not this task's.
- **A failing fuzz case prints the message that was in flight, not the whole of what made it fail.** One
  session takes every case, so the session's state carries from case to case and CsCheck's shrinking narrows
  the message rather than the history. The seed it prints beside the case runs the same cases in the same
  order, which is what reproduces a failure; it is written in the test's own remarks. A session per case would
  make the print exact and cost a world per case (about 100,000 worlds at the slow size).

### The fast tier's one-second limit on a busy PC (seen at the end of T4, 2026-12-10)

With a clean tree and T4 committed, `scripts/check.ps1` came back green in 53.0s, then red twice, then green
again in 37.4s. Each red was a different pair of fast tests breaching the gate's 1 s a test, none of them in a
project this goal touches and none of them failing an assertion:

| Run | What breached the second |
|---|---|
| 1 | `Advance_OfTwoWorldsOnOneSharedPoolFromTwoThreads_...` (1.0s), `Run_TimesTheMeasuredTicks_...` (1.9s) |
| 2 | `On_ASmallTarget_ReportsTheFenceWaitMethodAndBothTimes...` (1.1s), `On_ASmallTarget_ReportsTheSdl...` (1.0s) |
| 3 | none: green |

The machine was carrying a QEMU virtual machine, Steam, a game and Docker at the time, and the build stage
itself went from 17s to 104s across the same runs. The goal's own 45 tests passed in every run, and the three
tests that breached are timing-sensitive ones of other children (two worlds on one job pool, the bench
harness's own timing, and the two render-target reports). It is the case the workflow doc warns about - "a
check that only holds on an idle PC is wrong" - but the fix is either to make those three tests cheaper or to
raise the gate's limit, and both belong to whoever owns them: raising a limit is the owner's call, and the
tests are not this goal's. Recorded here so `finish-goal` carries it to the owner with the rest.

## T5 — Record the command log: a versioned layout, a writer that flushes in bounded pieces, and a reader (2026-12-10)

Every command of every turn, the rejected ones included, is now written to a versioned log in the order its
tick applies it, through a writer whose memory does not grow with the run and a reader that refuses anything
a run did not write.

### Decision: the command log's layout and its file name (T5, 2026-12-10)

**Options:**
- (a) **A turn frame a tick, as the lockstep engines that were read do it.** 0 A.D.'s `CReplayLogger::Turn`
  writes `turn <n> <length>`, a line per command and an `end` line; Murk's binary frame is `tick_id` (u64),
  `command_count` (u32), the commands, then a `snapshot_hash` (u64). Both frame per tick because both keep a
  per-tick hash or turn length beside the commands. This engine keeps neither in the log: the hash trail is
  the world's own and goes to the report (`HashTrail`), and a turn's length is not a thing here. So a frame
  would carry a tick and a count and nothing else, and every tick with no commands would cost 12 or 13 bytes
  of nothing - 200,000 ticks of `core-load` would be 2.6 MB of empty frames.
- (b) **One self-describing record a command, to the end of the file** (chosen). A record carries its own
  tick, so the log says what every tick applied without a frame for the ticks that applied nothing, and a
  tick with no commands writes nothing at all. The end of the log is the end of its last record, which is
  Murk's rule as well ("EOF is detected by a clean zero-byte read at a frame boundary"), and a record cut
  short is the format refusal rather than an end.
- (c) **The payload's text form**, as 0 A.D. does (`cmd <player> <JSON>`). `m2-commands-events` ships no text
  form for command payloads (questions.md, A5) and reflection is banned, so there is none to write.

**Sources:** 0 A.D.'s replay recorder, read in this session
(sources.debian.org/src/0ad/0.28.0-3/source/ps/Replay.cpp and
sources.debian.org/src/0ad/0.0.23.1-5/source/ps/Replay.h): `CReplayLogger::Turn` writes the turn header, a
`cmd` line a command and an `end` terminator, `CReplayLogger::StartGame` writes one `start` line whose JSON
holds `engine_serialization_version`, and `CReplayLogger::Hash` interleaves state hashes in the same file.
Murk's replay format (tachyon-beep.github.io/murk/replay-format.html): magic `b"MURK"`, a u8 version
(currently 3), little-endian throughout, per-frame `tick_id`/`command_count`/commands/`snapshot_hash`, no
frame count in the header, and a partial frame header is a `MalformedFrame` error rather than a clean end.
Design section 4.7 (a command is `{ CommandType, PlayerId, TargetTick, Sequence, payload }`) and section 6
(a replay is a snapshot or seed, the command log and checkpoint hashes).

**Chosen:** (b), with a header taken from Murk's shape: the four bytes `ECMD`, a u8 version (1), the most
payload bytes a command of the run carried, and the command types the run carried as `pack:name`. The file
is `commands.ecmd`. Both engines read prove the parts worth copying - a magic, a version, little-endian
numbers, length-prefixed strings, no frame count in the header - and the part worth leaving out is the frame,
because this log's sibling data (the hash trail) is not in it.

Why the header carries what it does:
- **The version**, so a later layout is told from this one rather than guessed at (`m2-replays` reads this
  log; design section 6 says a replay is valid only on the engine version that recorded it).
- **The payload limit**, so a reader bounds a record's payload by what the run that wrote it allowed rather
  than by a constant of the build reading it. A length a damaged byte made huge is refused against the log's
  own number.
- **The command types as `pack:name`**, because a record names its type by `NamespacedId`'s key, a number;
  the moddability rule says what is written out "carries the string ID, or the table that maps the integers
  back to string IDs". With the table in the file, a tool, a mod's type and a later replay all name a type
  without the run's module list. The key itself is written in each record rather than an index into the
  table: `NamespacedId.Key` is the same number in every process, so the writer needs no lookup on the tick
  path at all, and a record is still readable if a tool only wants its numbers. It costs 4 bytes a record.

### Decision: how the writer flushes, and whether empty turns are logged (T5, 2026-12-10)

**Options:**
- (a) **One buffer of a fixed size, put in the stream on the tick's own thread when the next record would
  not fit** (chosen). What the writer holds is below the buffer it was built with, whatever the run's length;
  a record is never split; the bytes are byte-identical in two runs because nothing about timing reaches
  them. 0 A.D. does the same on its own simulation thread, and more often: `m_Stream->flush()` at the end of
  every turn.
- (b) **Full buffers handed to a thread of the writer's own**, as `Economicon.Core`'s `LogStreamWriter` does
  for the JSON lines log (16 buffers of 64 KiB, a thread a log). No tick ever waits for a file. It costs a
  thread and a monitor a log, and the engine already carries one such writer whose cost M0 measured; the
  measurement below says a tick does not need it.
- (c) **No buffer: a stream write a record.** .NET's own `FileStream` buffers at 4,096 bytes by default
  ("The default buffer size is 4096") and the .NET 6 file-I/O work says buffering is what "combine[s] small
  logical read and write requests into fewer-larger physical disk I/O requests", so this would push the
  buffering down into the stream and give up the writer's own bound on what it holds.

**Sources:** 0 A.D.'s `CReplayLogger::Turn` (above), which flushes once a turn on the game's own thread;
`src/Economicon.Core/LogStreamWriter.cs` and work/m1-jobs/progress.md (T6), the engine's own measured
hand-over writer, where 64 KiB is the buffer size M0 measured and "a write to the stream per line or per tick
costs more than the lines themselves"; Microsoft Learn on `FileStreamOptions.BufferSize` ("The default buffer
size is 4096", "0 or 1 means that buffering should be disabled") and the .NET 6 file-I/O post
(devblogs.microsoft.com/dotnet/file-io-improvements-in-dotnet-6/, "Buffering is also applied to all
`Write*()` methods. That is why calling `Write*()` doesn't guarantee that the data is immediately saved to
the file and we need to call `Flush*()` to flush the buffer").

**Chosen:** (a), with the buffer's size passed in (`DefaultBufferByteCapacity`, 64 KiB, the size M0 measured
for the other log's buffers). The measurement that settles it, on the owner's PC in Release through the
public API alone (throwaway `tmp/t5-look`, questions.md A2), 200,000 ticks of a four-slot session after 2,000
warm-up ticks, the log on a real file:

| | median a tick | 99th | max |
|---|---|---|---|
| with the log recording | 1.000 µs | 1.000 µs | 110.4 µs |
| the same run with no log | 0.900 µs | 1.000 µs | 96.1 µs |
| **the log adds** | **0.100 µs** | **0.000 µs** | **14.3 µs** |

A tick costs 0.1 µs more with four commands recorded, which is a five-hundredth of the 50 µs the goal's
*Performance* allows the whole session path, and the 99th percentile is unchanged: the flushes do not land
where a tick can feel them (the run wrote 35.5 MB, so the buffer was filled and emptied some 540
times). The maxima are 110 µs against 96 µs on a PC carrying other work; a tick that long happens without the log too, so it is the machine and not the writer. T6 measures the
same thing on `core-load` against a baseline.

**Empty turns are not logged.** A record carries its own tick, so a tick with no commands needs nothing
written for the log to say what every tick applied; and `econ run` of a scenario with no scripted commands
then writes a header and no records at all rather than 12 bytes a tick. The tick is still gated by its turn
either way, which is the transport's business and not the log's (T1, T4). Test:
`TryAdvance_OfTicksWithNoCommands_RecordsNoRecordsAtAll`.

**Can `m2-run-reports`' flushing writer be reused?** (goal.md, *Risks*; questions.md, A3.) Not yet: that
child is not on `main` and has no plan, so there is no writer to look at. What this one needs from a
replacement is small and worth writing down for T7: a stream it does not own, a buffer whose size the caller
passes, a `Flush` the host calls at the end of a run, and a count of the bytes it is holding
(`BufferedByteCount`) for the bounded-memory test. If `m2-run-reports` brings a writer with those, T7 swaps
it in behind `CommandLogWriter.Record` and neither the layout nor the reader changes.

### What the build added

- **`Economicon.Persistence`** holds the log: `CommandLogWriter`, `CommandLogReader` and the layout
  (`CommandLogFormat`, internal). It is the project design section 3 gives "snapshots, saves, replays, hash
  trail, versioning", it is below `Economicon.Net` and `Economicon.Session` in the dependency rule, and it
  came to `main` while T4 was being built (merged `origin/main` at the start of this task). `Economicon.Session`
  now references it, which `LayerDependencyTests` allows and checks.
- **`PlaySessionBuilder.CommandLog`**, a `CommandLogWriter?`: null for a session that records none (the
  session's own tests, a world stepped for a benchmark). The session records a tick's commands between
  submitting its turn and running the tick.
- **The log is read off the world's own queue, not off the turn.** `World.GetQueuedCommand` gives the queued
  commands "by target tick, then player slot, then sequence", which is the order the tick applies them; a
  turn lists them in the order the peers sent them. Reading the queue is what makes the log's order the
  applied order with no sort of its own, and the rejected commands are in it because the queue holds every
  command submitted and a rejection is a no-op inside the tick (design section 4.7). Test:
  `TryAdvance_WithACommandLog_RecordsATicksCommandsInTheOrderThatTickAppliesThem`, which submits slot 1's
  command between slot 0's two and reads the log back in (slot, sequence) order.
- **A session is refused at build if its log carries less payload than it does**, so a command over the log's
  limit cannot be refused in the middle of a run. It is the same shape of check as T4's follow-up asked for
  against the world's own limits.
- **`ByteWriter` gained a second constructor** (`ByteWriter(int limit, int firstCapacity)`): a writer whose
  buffer is taken at full size from the start rather than grown into. The growth itself is what an allocation
  test caught - a 64 KiB buffer reached by doubling allocates 98,304 bytes along the way, and with a log
  recording four commands a tick that growth happens after any sane warm-up. The one-argument constructor is
  unchanged and still grows lazily, which is right for a message writer that stays small.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 31.5s** (build 20.7s, fast tests 8.7s, guard scan 2.1s).
`dotnet test tests/Economicon.Persistence.Tests`: 21 tests, all passing. `dotnet test
tests/Economicon.Session.Tests`: 54 tests (45 at the end of T4). The slow tier in Release:
`dotnet test tests/Economicon.Persistence.Tests -c Release --filter "Category=Slow"` passed in 531 ms.

- **Read back** (`CommandLogTests`): a log of three commands reads back as the three that were recorded, tick,
  slot, sequence, type and payload each; a log of none reads back as no commands, with its version, its
  payload limit and the types the run carried; `Record_OfOneCommand_WritesTheDocumentedBytes` writes the
  header and one record out by hand and compares every byte, so a change to the layout fails rather than
  hides; a payload of no bytes reads back as one.
- **Identical runs**: `Record_OfTheSameCommandsTwice_GivesByteIdenticalLogs`.
- **Bounded memory** (`CommandLogWriterCostTests`): over 1,000,000 commands the writer never held
  `BufferByteCapacity` bytes or more, and `stream bytes + buffered bytes` came to exactly the header plus
  1,000,000 records - every record but the ones still buffered was in the stream already, so a run of any
  length costs the writer the same. A second test at a 4 KiB buffer shows the bound is the buffer the writer
  was built with and not a constant, and that it came within one record of filling it.
- **0 bytes a tick**: `Record_OfATicksCommandsAfterWarmUp_AllocatesNothing` (`Allocation.Measure`, 100 warm-up
  and 1,000 measured runs of four commands) reads 0 bytes with the flushes inside the measured window, and
  `TryAdvance_OfATickWhoseCommandsTheLogRecordsAfterWarmUp_AllocatesNothingOnAnyThread`
  (`Allocation.MeasureEveryThread`) reads 0 on the tick thread and 0 on the workers for a whole session tick
  with the log recording.
- **Bad logs** (`BadCommandLogTests`): bytes that are not a command log (an ELF header), a version this build
  does not read, a header saying a command carries no payload bytes, a header naming one type twice, a record
  naming a type the header does not, and a record whose payload is longer than the log allows - each a
  `ByteFormatException` naming the number it refused. `ReadingALogCutShortAtAnyLength_...` cuts a two-command
  log at every length from none of it to all of it and finds exactly three that read back whole: the end of the header and
  the end of each record. Nothing else was read as a log that ended.
- **The fuzz** (`CommandLogFuzzTests`): random bytes and logs of up to four commands with a bit flipped, the
  end cut off, or bytes added or lost. Any exception but `ByteFormatException` fails the sample. The fast tier
  runs 2,000 cases in 93 ms, the slow tier 100,000 in 227 ms.
- **The same trail**: `TryAdvance_WithACommandLog_LeavesTheSameHashTrailAsARunWithNoLog` - recording changes
  nothing about what the world does.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| record the queue backwards (the turn's order rather than the applied one) | the applied-order test: the three records came back reversed |
| never flush when the buffer is full | both bound tests and the allocation test: `ByteFormatException`, "At byte 65532, writing Int64: needs 8 bytes, the limit is 65536" |
| swap a record's player slot and sequence | the documented-bytes test and both round-trip tests |
| let the reader take any format version | the version test |
| the unknown-type refusal thrown as `InvalidOperationException` | **both fuzz tiers**, the fast one in 93 ms |
| `ByteWriter(limit)` for the log's buffer instead of the full-size one | both allocation tests: `Expected: 0, But was: 98352` |

The last two are the ones that matter: the fuzz exists to catch exactly an exception that is not the format's
own, and the allocation test caught a buffer that grows - which is how the second `ByteWriter` constructor
came to be written.

**Looked at it, not only the tests.** No `econ run` yet (`m2-run-reports`), so a throwaway console program on
the public API alone (git-ignored `tmp/t5-look/`, questions.md A2) ran a four-slot session with its log on a
real file and read the file back with the reader:

```
a short run: tick=3 recorded=4 buffered=0
ledger=1,3,7,0
the log: 202 bytes, version 1, payload limit 1024, types play:post
  tick 0 slot 0 sequence 0 play:post row 0 amount 1
  tick 0 slot 0 sequence 1 play:post row 4 amount 9
  tick 0 slot 1 sequence 0 play:post row 1 amount 3
  tick 2 slot 2 sequence 0 play:post row 2 amount 7
...
the log on disk  35,552,026 bytes for 800,000 commands
read back        808,000 commands
```

Tick 0's three commands are in (slot, sequence) order although slot 1's was submitted first, and the second
of them is the one the module's own check rejected (row 4 of a four-row ledger): it changed nothing - the
ledger reads 1,3,7,0 - and it is in the log, which is what "rejected ones included" means. Tick 1 took no
commands and wrote nothing; tick 2's command follows tick 0's with no frame between them. The long run's file
is 808,000 records of 44 bytes plus a 26-byte header, to the byte, and reading it back gives 808,000 commands
(800,000 measured ticks' worth and the 2,000 warm-up ticks', which the log records too).

### Notes for review (the reason for each)

- `src/Economicon.Core/PublicAPI.Unshipped.txt`: one line, the second `ByteWriter` constructor, which a
  writer on a tick path needs so its buffer does not grow into its limit (above). The other PublicAPI lines
  are `Economicon.Persistence`'s new types (this task's acceptance asks for them declared) and
  `Economicon.Session`'s `CommandLog`; the `Economicon.Net` and `Economicon.Testing` entries are T2's.
- `tests/Economicon.Core.Tests/MessageDamage.cs` is T4's `tests/Economicon.Session.Tests/MessageDamage.cs`,
  moved: this task fuzzes a second kind of bytes and needs the same four damages, and the repo's way to share
  a test file is to keep it in the lowest test project that uses it and link it (as `Economicon.Cli.Tests`
  links `WhileTheCultureIs.cs`). No test changed; the two fuzz fixtures that use it are unchanged.
- `tests/Economicon.Session.Tests/Economicon.Session.Tests.csproj` and
  `tests/Economicon.Persistence.Tests/Economicon.Persistence.Tests.csproj` link that file, and the session's
  one also links `CountedBytes.cs` (a stream that counts bytes and keeps none, so an allocation test can see
  the log reach a stream without a buffer that grows). Persistence's gained `CsCheck` (this task's fuzz
  target; the version is already in `quality/Packages.props`), `Economicon.Testing` (for
  `Allocation.Measure`) and `ConcurrentGarbageCollection` false (the line every allocation-testing project
  carries).

### Follow-ups noticed

- **`FuzzInputs` in `Economicon.Core.Tests` still has its own copies of the four damage functions**, now
  beside the shared `MessageDamage` in the same project. Folding them together is a change to a test of
  another child (`m2-binary-format`), so it stays a follow-up; the duplication is down from three copies to
  two.
- **A log is read from a span, so reading one means holding the whole file.** A 35 MB log of 800,000 commands
  is read as one array here. `m2-replays` reads a log while it runs a world, and may want the reader to take
  its bytes a piece at a time; the layout does not change for it - a record is self-describing - but
  `CommandLogReader` would gain a way to be fed.
- **Nothing yet writes a log into a run folder**, which is T7's clause of the same *Done when* item
  (questions.md, A3). The file name chosen here is `commands.ecmd`.

## 2026-12-11 — T6: the bench scenario, `core-load` played inside a one-player session

`econ bench engine` has a new scenario, **`engine:core-load-in-session`**: the `core-load` world played the
way a multiplayer game plays it - one player slot over a loopback transport at a turn delay of one tick, with
the command log recording - instead of stepped with `World.Advance`. It runs in the same pass as plain
`core-load`, straight after `command-load`, and its promise is the difference between the two medians of that
one pass: the session path may add 50 µs to a tick of that world (goal.md, *Performance*).

### Decision: the scenario's name, and what it measures (T6, 2026-12-11)

**Options:**
- (a) **`engine:core-load-in-session`** (chosen), core-load's world verbatim with the session over it. The
  suite already names a variant of a scenario after what was changed about it
  (`core-load-8-worlds-capture-off`, `jobs-load-8-threads`), and the name says both halves of the pair a
  reader is asked to subtract. `session-load` was the other candidate and was dropped: it reads as a load of
  sessions, which is `m2-multi-peer-checks`' work and not this.
- (b) **core-load's world with commands submitted through the session every tick.** It would measure the
  recording path with records to write, but its median would then differ from core-load's by the commands as
  well as by the session, and that is `command-load`'s own measurement (a thousand commands a tick, one
  millisecond allowed). goal.md's *Performance* row asks for "`core-load` in a one-player loopback session
  vs. stepped directly", so the world stays core-load's.

**Chosen:** (a). core-load's world registers no command type, so the turns of this scenario are empty and the
log records nothing: what a tick pays here is the turn - gathering it, writing it to the transport, polling it
back, reading it under the payload limit - and the log's look at the tick's commands. A tick with commands
from every slot is T9's multi-slot scenario, whose allocation test covers submitting, sending, gathering,
delivering, applying and recording together.

### A world that registers no command type is now played too

`PlaySession` refused a session with no command type ("A session carries at least one command type"). That
refusal was wrong for the thing this goal is for: *every* world of a run is played inside a session (T7), and
the engine's own benchmark worlds - core-load among them - register no command type at all. The refusal is
gone; such a session carries no command, so `Submit` refuses every type ("it carries none") and so does a
command message off the transport, which is the same path a type the session does not carry already took.
Nothing was weakened to get green: no test asserted the refusal, and two new ones pin the new behaviour
(`TryAdvance_OfASessionCarryingNoCommandType_RunsItsTicks`,
`Submit_ToASessionCarryingNoCommandType_SaysItCarriesNone`). Recorded as questions.md A9.

### The numbers, on the owner's PC in Release

Command: `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json` (and `--record` for the
five runs of the baseline). Machine: AMD Ryzen 9 9950X3D 16-Core, x64, windows, 16 logical processors, the
agent job's cores 16-31 (`allowedProcessors: 16-31 (mask 0xFFFF0000)`). Times in microseconds.

| Pass | `core-load` median | in-session median | the session adds | in-session 99th | in-session max | hitches |
|---|---|---|---|---|---|---|
| 1 | 1669.9 | 1713.3 | +43.4 | 3924.3 | 15582.1 | 1 |
| 2 | 1677.6 | 1682.6 | +5.0 | 1888.3 | 2080.6 | 0 |
| 3 | 1670.8 | 1675.0 | +4.2 | 1835.8 | 2052.5 | 0 |
| 4 | 1672.0 | 2069.2 | +397.2 | 30125.6 | 66766.4 | 43 |
| 5 | 1827.9 | 1693.1 | -134.8 | 1866.9 | 1981.0 | 0 |
| 6 | 1703.9 | 2017.3 | +313.4 | 18146.0 | 34261.3 | 18 |
| 7 | 1677.6 | 1686.8 | +9.2 | 1866.8 | 2227.1 | 0 |
| 8 | 1707.6 | 1719.6 | +12.0 | 1911.3 | 2137.1 | 0 |
| 9 | 1680.1 | 1681.5 | +1.4 | 1887.7 | 2096.1 | 0 |
| 10 | 1679.9 | 1678.5 | -1.4 | 1847.6 | 1977.3 | 0 |
| 11 | 1689.9 | 1679.3 | -10.6 | 1867.8 | 2029.8 | 0 |
| the five `--record` runs | 1694.2 to 1714.2 | 1700.6 to 1720.1 | -13.6 to +21.0 | 1874.2 to 1898.4 | 1960.6 to 2387.1 | 0 |
| the run after the baseline | 1671.7 | 1680.1 | **+8.4** | 1893.1 | 2099.4 | 0 |

**The budget holds with room to spare.** Over the fourteen passes with no hitch the session adds **-13.6 to
+21.0 µs** to a 1.7 ms tick, against the 50 µs goal.md allows: the cost of playing a tick rather than stepping
it is below what two medians of one pass can tell apart on this machine, and three of the fourteen measured it
as faster than stepping. **Bytes a tick: exactly 0**, on the tick thread and on the eight workers, in every
pass, with the command log attached (`allocatedBytes: 0`, `bytesAllowed: 0`).

Passes 1, 4 and 6 are the machine and not the work: 1, 43 and 18 hitches and worst ticks of 15.6, 66.8 and
34.3 ms, where every quiet pass came in at 1.98 to 2.39 ms. goal.md's *Performance* says a miss measured while
other lanes run is re-measured on a quieter PC before it counts, and the eleven quiet passes around them are
that re-measure. The budget is **not tightened**: the figure the owner's epic set is a promise about the
frame, and what these numbers bound is not the session's cost but this comparison's noise floor (±21 µs), so
tightening to it would fail runs that are only the machine.

**The baseline**, newly committed for this PC and the only line added to `benchmarks/baselines.jsonl` (a
stored baseline is never written over, and the engine stores only a run inside its own budget that allocated
nothing):

```
{"scenario":"engine:core-load-in-session","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64",
 "os":"windows","logicalProcessors":16,"medianNanoseconds":1704300,"percentile99Nanoseconds":1878700,
 "maximumNanoseconds":2086000}
```

Its own budget is core-load's plus the 50 µs: median 4.05 ms, 99th percentile 6.95 ms, slowest tick 13.95 ms.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 40.8s** (build 30.5s, fast tests 8.4s, guard scan 1.9s).
`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`: **exit 0**, with the new
scenario listed, judged and compared against its baseline.

- `Scenarios_TheEnginesSuite_HoldCoreLoadInASessionAtItsSizeWithTheGoalsAllowanceOverIt` (fast): the
  scenario's warm-up and measured ticks are core-load's, its allowance is `AddedCostLimit(engine:core-load,
  50 µs)`, its three times are core-load's budget plus that 50 µs, its chunks and pool are core-load's, and
  before a pass it has gathered no turn, recorded no command and holds no slot or delay.
- `BenchJson_TheEnginesSuite_RunsCoreLoadInASessionAfterCoreLoad_AndLeavesTheSameStateHash`
  (`[Category("Slow")]`, 55 s): the pair handed to the verb together. A turn for every one of the pass's 1,301
  ticks, no command recorded, one player slot at a turn delay of 1, the difference read against 50,000 ns, and
  `allocatedBytes` 0. Its world ends at **core-load's own final state hash** - playing a world inside a
  session changes nothing about what that world does, which is the scenario-level shape of T7's proof.
- `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` (slow, 2 m 48 s) runs the
  whole suite: it gained the new scenario's baseline line, which is why that test changed.
- `RecordsCommands_OfASessionBuiltWithNoCommandLog_IsFalse` and the two session tests named above;
  `dotnet test tests/Economicon.Session.Tests`: 59 tests, all passing, the slow tier in Release too.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| step the world with `World.Advance` instead of `session.TryAdvance` (the tick method deleted with it: the build refuses it unused) | the pass test: `turnsGathered` 0 against 1,301 |
| count the turns as `LastGatheredTurnTick + 1` | the pass test: 1,401 against 1,301 - the 100 fill ticks are the world's setup and were stepped, not played, so a pass's turns are counted from the tick the session took the world over |
| the 50 µs written as a share of core-load's median (`PercentOfItsMedian: 3`) | the shape test: `AddedCostLimit` not equal |
| the command log left off the session (`CommandLog = commandLog` deleted) | **nothing, at first.** `commandsRecorded` is 0 either way for a world with no command type, so the scenario would have stopped measuring a recording run with no test to say so. That is what `PlaySession.RecordsCommands` was added for - one line, read by the scenario's report and by the pass test - and the mutation now fails the pass test (`Expected: True, But was: False`) |

**Looked at it, not only the tests.** The text report of a Release pass, which is what the owner reads:

```
ok      engine:core-load-in-session: median 1690300 ns, 99th percentile 1857100 ns, maximum 2059900 ns, hitches 0, bytes 0
        engine:core-load-in-session: the median of 1690300 ns is -0.8 % against its baseline of 1704300 ns.
        engine:core-load-in-session: the 99th percentile of 1857100 ns is -1.1 % against its baseline of 1878700 ns.
        engine:core-load-in-session: it adds median 3900 ns, 99th percentile 600 ns, maximum 103400 ns over engine:core-load; its median may add 50000 ns.
        counted commandsRecorded 0
        counted turnsGathered 1301
        systems 13, slowest by median: engine:core-load-visit-0 (Update) 136900 ns, ...
        final state hash 0x6CF0D71E08FB928E, stores 6
```

and the same pass's two final state hashes, read out of `--json`: `engine:core-load 0x6CF0D71E08FB928E` and
`engine:core-load-in-session 0x6CF0D71E08FB928E`, six stores each.

### Notes for review (the reason for each)

- `src/Economicon.Session/PublicAPI.Unshipped.txt`: one line, `PlaySession.RecordsCommands`, which a host
  reads to see that a run is recording and which is what makes "with the command log recording" provable
  for a world that has no command to record (the mutation table above). The other four
  `PublicAPI.Unshipped.txt` entries the check lists are T2 to T5's; `Economicon.Cli` is the binary and has
  no such file, so the new scenario declared nothing.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the whole-suite pass test gained one line, the new
  scenario's baseline of zeros, because that test records a baseline for every scenario of the suite; its
  expectations are otherwise untouched. The two lists of scenario names in it gained the new name for the
  same reason.
- `src/Economicon.Cli/EngineSuite.CoreLoad.cs`: core-load's world build moved into
  `ACoreLoadWorldFilledToSize`, so that the session scenario plays the same world and the two medians of one
  pass differ by the session alone. Nothing about the world changed; its baseline is untouched and the pass
  above reads -18.7 % against it, as it did before.
- `src/Economicon.Cli/EngineSuite.CoreLoadInSession.cs` holds its own size and budget rather than
  `EngineSuite.Budgets.cs`: that file is at the 400 lines the guard scan allows, and the eight-world
  variants' ticks are in their own file for the same reason. The budget is read where it is used rather than
  held in a static field, because a static field of one file of a partial class may not be built from one of
  another file (MA0195).

### Follow-ups noticed

- **This scenario's log records nothing**, because core-load's world has no command type. The recording path
  it measures is the per-tick look at the world's queue and the writer's flush check, not records being
  written. T9's multi-slot scenario measures a tick that records four commands, and T5 measured the writer
  itself at 0.1 µs a tick for four records; neither gap is in this goal's *Done when*.
- **The comparison's noise floor is ±21 µs on this PC**, a hundredth of core-load's tick. A difference the
  epic wants read to a few microseconds would need the two scenarios measured in one interleaved pass rather
  than one after the other; nothing in this goal needs that.

### CI on this branch: two hosted-runner flakes in another child's tests

The three pushes of this session ran as 48675419246 (**all jobs green**), 48677835129 and 48681035283. The
two later runs failed the same way, in tests that are on `main` and that nothing in this goal touches:

- `Economicon.Content.Tests.DefSetFuzzTests.Of_AnyDefFileAtAll_...` and `Of_ADefFilePastALimit_...` on
  `check (windows-latest)`: their per-case watchdog (`PerCase`, 1 s) fired - "the load took 00:00:01.65",
  and 00:00:17.79 on the earlier run - on reading one def file, which is well under a millisecond here. The
  test came to `main` with `m2-binary-format`'s content work (5057a9c) and reads a wall clock on a shared
  runner.
- `Economicon.Sim.Tests.WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` on
  `check (macos-latest)` in run 48677835129 only, at -240 bytes: an exact allocation test, and it was green
  again in the next run.
- `compare-trails` fails downstream of either: it wants four trails and the job that failed uploaded none.

Reproduced with the failing filter as the skill asks: `dotnet test tests/Economicon.Content.Tests -c Release
--filter "FullyQualifiedName~DefSetFuzzTests"` passes here, 3 tests in 39 s, and the whole fast and slow gate
is green on this machine. Neither test reaches the transport, the session, the command log or the bench, so
there is nothing of this task to fix in them. Left for `finish-goal`, whose *Gates* item wants CI green: both
are time-and-allocation assertions on hosted runners, and whether they need the owner (a watchdog that only
holds on a quiet runner) is that session's call with the whole branch in front of it.

The local gate also went red three times in this session, at 70.0 s, 137.0 s and 56.3 s, between runs that
were green at 22.9, 30.9, 37.3 and 24.0 s. Every failure was the same: fast tests over the gate's 1 s limit -
27 of them in the longest run - and no assertion anywhere. They are the multi-threaded tests of
`Economicon.Core.Tests` (the job scheduler, the profiler's zones, the log's writer), `Economicon.Sim.Tests`
and `Economicon.Content.Tests`, all on `main`, and in that run the build itself took 102.6 s against its usual
13 s. Two other lanes were running whole-solution test runs on this PC at the time
(`economicon--m3-rules-division` in Release and `economicon--m2-snapshots` in Debug: 193 `dotnet` processes,
16 test hosts), and the gate was green again at 24.0 s on the next try with no change made. Worth knowing -
the gate's per-test limit is what a busy PC trips first, and the tests it trips are the ones that start eight
threads - and not worth a task here: nothing this task added is timed in the fast tier, and the limit is the
gate's own (`scripts/`, the owner's).

## Merge hygiene (orchestrator note, 2026-12-11T03:01Z)

Three lanes merge into main in parallel. Put any new benchmark scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` partial, and keep edits to shared lists (engine suite scenario list, PublicAPI files, baselines.jsonl, .github/macos-gate.slnf) to appended lines. Main merged in at this point (run reports, division change, flaky-test fixes); EngineSuite.Dispose split to stay under the complexity limit.

## 2026-12-11 — T7: every world of a run and a sweep is played inside a session

`econ run` and `econ sweep` no longer step a world. Every world of either is played inside a one-player
session over a loopback transport at a turn delay of one tick, and every run leaves its record of orders -
`commands.ecmd` - in its own folder, a sweep's worlds each in theirs. `econ diag` and `econ hash-trail` play
their worlds the same way, so the only thing in the binary that still steps a world with `World.Advance` is
`econ bench`, whose scenarios are what the session's own scenario is measured against.

### Where `World.Advance` is called now (the goal's `git grep`)

`git grep -n "\.Advance()" -- src/ testmods/ | grep -v "^src/Economicon.Sim/"`:

```
src/Economicon.Cli/CoreLoadWorlds.cs:154            bench: the eight-world core-load variants
src/Economicon.Cli/EngineSuite.CommandLoad.cs:88    bench: command-load's fill ticks
src/Economicon.Cli/EngineSuite.CommandLoad.cs:158   bench: command-load's measured tick
src/Economicon.Cli/EngineSuite.CoreLoad.cs:84       bench: core-load's measured tick
src/Economicon.Cli/EngineSuite.CoreLoad.cs:118      bench: core-load's fill ticks
src/Economicon.Cli/EngineSuite.EntityLoad.cs:79     bench: entity-load's fill ticks
src/Economicon.Cli/EngineSuite.EntityLoad.cs:90     bench: entity-load's measured tick
src/Economicon.Cli/EngineSuite.ScheduleLoad.cs:78   bench: schedule-load's measured tick
src/Economicon.Cli/EngineSuite.cs:290               bench: the suite's own world scenario
src/Economicon.Session/PlaySession.cs:208           the session
testmods/TestMod/NightShiftBenchmark.cs:147,158     the stand-in mod's own bench scenario
```

Outside tests, that is the session and `econ bench`'s own scenarios, which is what goal.md's *Every run
inside a session* asks for. The two scenario files under `scenarios/` and the one under
`testmods/TestMod/scenarios/` all run through `ScenarioRun`, so they are played.

### Decision: `econ diag` and `econ hash-trail` are played too, not only `econ run` and `econ sweep`

**Options:**
- (a) **Play every world the binary runs but a benchmark scenario's** (chosen). goal.md's *Done when* asks
  that outside tests `World.Advance` be called "only by the session and by `econ bench`'s own scenarios", and
  `econ diag` (a diagnostics run folder) and `econ hash-trail` (the cross-machine determinism trail) are
  neither. Both are a world ticked by a verb, which principle 6 says runs inside a session. It is ten lines
  each through the one helper `econ run` uses.
- (b) **Move `econ run` and `econ sweep` alone**, which is what *Scope* lists, and record the two verbs that
  still step a world. The *Done when* clause would then be unmet by its own words, and the next agent to read
  the grep would have to decide the same question again with less in front of it.

**Sources:** the clause itself (goal.md, *Done when*, *Every run inside a session*); principle 6 and design
section 8; the measurement below, which is what made (a) safe for the trail.

**Chosen:** (a), after proving the trail does not move. `econ hash-trail` is the file CI compares between
Windows, Linux, macOS ARM64 and the native build, so its bytes were checked rather than argued about: the
engine trail written by this branch and the one written by a Release build of `6e5193a` in a throwaway
worktree are **byte-identical**, 458,945 bytes, every section's fingerprint equal, `engine:core-load`
`54dfc6b39af92ff1` both ways. `econ diag`'s `log.jsonl` and `metrics.json` are byte-identical across the same
two builds as well. Playing a world rather than stepping it changes nothing the world does, which is also
what T6 measured (the same final state hash) and what the hash-trail test below proves for a scenario.

### A bug this found: a session's first tick allocated 280 bytes

`PlaySession._command` and `OrderingPeer._turn` were built with `new ByteWriter(limit)`, whose buffer starts
empty and grows on the first write (`ByteWriter.FirstCapacity`, 256 bytes, plus 24 for the array header). So
the **first tick of every session allocated 280 bytes** and every tick after it none. T4's allocation tests
did not see it: `Allocation.Measure` warms up on the session it then measures, so a session's first tick is
never inside the measurement. The sweep's own check caught it - `SweepRun.BytesAllocatedInTicks` counts from
the first tick of each world and is asserted to be exactly zero - and it failed at 280 the moment a run's
world was played.

Fixed by giving both writers their room up front, which is what `ByteWriter`'s second constructor is for
("what a writer on a tick path is built with, where a buffer that grows is a tick that allocates"): the
command writer gets `PeerMessage.CommandHeaderBytes + CommandPayloadByteLimit`, the largest command message
a session can write, and the turn writer the transport's whole message limit, since only that limit bounds a
turn's size. Pinned by a new test, `TryAdvance_OfTheFirstTickOfASession_AllocatesNothingOnTheThreadThatRunsIt`,
measured by hand for the reason above. Nothing was weakened: the fix is in the engine, not in the check.

This matters beyond the gate: the first tick of a world is a tick, and a game that builds a session during
loading would pay a collection in its opening second (.claude/rules/performance.md).

### What the build added

- **`src/Economicon.Cli/OnePlayerSession.cs`**: the session every world of the binary is played inside - one
  peer, one player slot, a turn delay of one tick, the transport's own default limits - with
  `CommandTypesOf(world)` for the types a session carries and a log's header names, and `PlayOneTick`, which
  refuses a turn that did not arrive from a peer that gathers its own. Four call sites use it: `ScenarioRun`,
  `DiagRun`, `CoreLoadTrail` and the bench's session scenario, whose own copy of the tick helper is gone.
- **`src/Economicon.Cli/PlayedWorld.cs`**: one run's world played inside a session with its command log on a
  file of the run folder - the session, the writer and the file, which end together. `ScenarioRun` holds one
  and plays a tick through it. In a type of its own because `ScenarioRun.cs` was at 398 of the 400 lines the
  guard scan allows; the hash trail went into `ScenarioRun.Hashes.cs` for the same reason, a partial of the
  same class, as `EngineSuite` is split.
- **`World.CommandTypeCount` and `World.GetCommandType(int)`** (`Economicon.Sim`): the command types a
  world's modules registered, the engine's own `engine:set-tunable` among them, in registration order, which
  is the modules' dependency order and so the same list in every process. A session needs them to carry a
  type at all, and the log's header needs them so a record naming its type by a key resolves to `pack:name`
  without the run's module list (.claude/rules/moddability.md). T8 reads them again to refuse a scripted
  command naming a type the run's modules do not register.
- **`RunFiles.Commands`** (`commands.ecmd`, the name T5 chose) and the `"commands"` field of `report.json`'s
  `run` object, always written: every world of a run is played, so every run records, and a run nobody gave
  an order to leaves the header alone.
- **`docs/formats/command-log-file.md`**: the log's layout, its header and why it carries what it does, how
  to read one back and what it promises. `docs/formats/report-file.md` and `sweep-report-file.md` name the
  new file and say every world of a run is played inside a session.
- **`ScenarioRun.Session`**: the run's session, so a host can see its slots, its turn delay, the turn it last
  gathered and the tick it waits on (.claude/rules/visibility.md).

**Could `m2-run-reports`' flushing writer replace T5's?** (goal.md, *Risks*; questions.md, A3; T5's note.)
**No**, and the question is settled now that the child is on `main`: what it brings is `RunReport` and
`SweepReport`, `Utf8JsonWriter`s over a stream that flush when their pending bytes pass 4,096
(`RunReport.BytesBeforeAFlush`), and `HitchCapture`'s `JsonLinesWriter`. All three write JSON, none writes
records of bytes, and none takes a buffer size from its caller. `CommandLogWriter` stays as T5 built it. What
the two do share is the shape T5 asked for - a stream they do not own, a flush the host calls when the run
ends, and a reading of the bytes they hold - and `ScenarioRun` now closes all of them the same way.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 27.7s** (build 14.2s, fast tests 11.4s, guard scan 2.1s).

- `Run_OfAScenarioThatScriptsNoCommand_GivesTheHashTrailOfTheSameWorldSteppedDirectly`: twenty ticks of
  `diag:load` hashed on every tick, played inside the session, against the same world built with the same
  seed and stepped with `World.Advance` - the same trail fold and the same final hash.
- `Run_OfEveryTickOfAScenario_GathersATurnForEachOfThem`: the run's session gathered the turn of all twenty
  ticks, holds one player slot at a turn delay of one, and is recording.
- `Run_OfAnyScenario_LeavesTheCommandLogTheSessionGatheredInItsRunFolder`: the log read back out of the run
  folder with `CommandLogReader` - no records, because nothing was scripted, and a header naming
  `engine:set-tunable`.
- `Run_OfAModsWorld_NamesTheModsCommandTypeInTheCommandLogsHeader`: a run of the stand-in mod's dispatch
  desk names `testmod:dispatch` in its log's header.
- `CommandTypes_OfAWorld_AreTheOnesItsModulesRegisteredAndTheEnginesOwn` and
  `GetCommandType_OfAnOrderTheWorldHasNot_IsRefused` (`Economicon.Sim.Tests`).
- `TryAdvance_OfTheFirstTickOfASession_AllocatesNothingOnTheThreadThatRunsIt` (`Economicon.Session.Tests`).
- Unchanged and green: `SweptWorld_OfASeed_LeavesTheTrailFoldOfThatSeedRunAlone_AndItsTicksAllocateNothing`
  (the swept world's ticks allocate exactly 0 again, and its trail fold still equals the same seed run
  alone's), `AdvanceTick_AfterWarmUp_AllocatesNothingOnTheThreadThatRunsTheTick`, every `RunReportTests`,
  `HitchCaptureTests`, `SweepCommandTests`, `DiagCommandTests` and `CoreLoadTrailTests`.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| step the run's tick with `World.Advance` instead of playing it | `Run_OfEveryTickOfAScenario_GathersATurnForEachOfThem`: the turn last gathered is -1 against 19 - no tick was gated by a turn. The hash-trail test stayed green, which is its job: a stepped world and a played one reach the same state, and that is what it is there to say |
| the two `ByteWriter`s left as they were (`new ByteWriter(limit)`) | `TryAdvance_OfTheFirstTickOfASession_AllocatesNothingOnTheThreadThatRunsIt` at 280 bytes, and the sweep's own `SweptWorld_OfASeed_..._AndItsTicksAllocateNothing` at 280 - which is how the bug was found |
| the command log left off the session (`CommandLog = null`) | `Run_OfEveryTickOfAScenario_GathersATurnForEachOfThem`: the run says it is not recording |

**Looked at it, not only the tests.** Release build, the owner's PC:

```
$ econ run scenarios/diag-load.json --runs tmp/t7-look/runs --json      exit 0
{"scenario":"engine:diag-load","pass":true,"runId":"20261211-033519-57433b", ... "ticksRun":10, ...}

$ ls runs/20261211-033519-57433b/
commands.ecmd  log.jsonl  report.json

$ report.json, the run object
{ "id": "20261211-033519-57433b", "folder": "...", "log": "log.jsonl",
  "report": "report.json", "commands": "commands.ecmd", "trace": null }

$ xxd commands.ecmd
00000000: 4543 4d44 0100 0400 0001 0000 0012 0000  ECMD............
00000010: 0065 6e67 696e 653a 7365 742d 7475 6e61  .engine:set-tuna
00000020: 626c 65                                  ble
```

35 bytes: the four bytes `ECMD`, version 1, the 1,024 payload bytes a command of this run could carry, the
one command type the run carried, and its `pack:name`. No record, because nothing gave this world an order -
T8 scripts the first ones.

```
$ econ sweep scenarios/diag-load.json --seeds 1..3 --runs tmp/t7-look/sweeps --json    exit 0
{... "totals":{"worlds":3,"passed":3,...}}
$ find . -name commands.ecmd
  .../seed-1/commands.ecmd  .../seed-2/commands.ecmd  .../seed-3/commands.ecmd

$ econ diag --runs tmp/t7-look/diag --json          exit 0, log.jsonl and metrics.json byte-identical to 6e5193a's
$ econ hash-trail engine --out tmp/t7-look/trail.txt --json   exit 0, byte-identical to 6e5193a's trail
{"trail":"engine","sections":[ ... {"section":"engine:core-load","lines":768,"fingerprint":"54dfc6b39af92ff1"}]}
```

### Notes for review (the reason for each)

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: two lines, `World.CommandTypeCount` and
  `World.GetCommandType(int)`. A session cannot carry a world's command types without them, and a log that
  did not name them would write type keys no reader could resolve - the lie A9 refused to put in the one
  file a replay reads. The other `PublicAPI.Unshipped.txt` entries the check lists are T2 to T6's and
  `main`'s.
- `tests : test removed or renamed: Run_OfAScenarioThatPasses_LeavesAFolderOfItsOwnHoldingTheReportAndTheLog`:
  renamed to `..._HoldingTheReportTheLogAndTheCommands`, because that is now what a passing run leaves. Its
  expectation changed in the one way goal.md allows ("Only expected outputs may change, and only to add the
  fields this goal adds"): the list of the run folder's files gained `commands.ecmd`. The same one-line
  change to the two other lists that name those files (`RunReportTests`' trace list and `HitchCaptureTests`'
  list) and to `RunsFolder`, the test helper that refuses to delete a folder holding a file it does not know.
  No test was deleted, skipped or loosened, and no `.verified.*` file changed: the report has none.

### Follow-ups noticed

- **`econ diag` records no command log.** Its folder holds the three files its format names, and the verb
  gives its world no order. A later goal that wants a replay of a diagnostics run would add one; nothing in
  this goal's *Done when* asks for it.
- **The session is built with the transport's default limits** (64 KiB a message, 1 MiB an inbox, 1 KiB a
  payload) wherever a verb plays a world. A scenario cannot yet say otherwise; T8 gives scenarios a slot
  count and the limits could follow the same way if a game ever needs them.
- **The turn writer now takes the whole message limit up front** (64 KiB a session). That is in line with
  what a session already holds - the received buffer and the kept turn are each the message limit - but a
  host that builds many sessions in one process pays it per session. A turn's largest size could be computed
  from the gathered-command capacity instead; nothing in this goal needs it.

## 2026-12-11 — T8: a scenario gives its world orders, and the report says what became of them

A scenario file can now list the orders its players give, and `econ run` and `econ sweep` submit each to the
session its world is played inside: the file gives a player slot, the tick the order is submitted after, the
command type and the payload bytes, and the session gives it that slot's next sequence number and the tick
its turn delay points at. What the file alone cannot be right about is refused before any tick runs, with
exit code 2. An order the world's own checks refuse is play rather than a broken run: the run exits on its
claims, and `report.json` says which order was refused and why.

### Decision: how a host reads which orders a tick refused, and whether bytes are an order's input

The report has to name a refused order's command type and its reason as `pack:name`
(.claude/rules/moddability.md: what is written out carries the string ID or the table that maps the integers
back). Nothing outside the sim could:

- the engine's rejection event (`engine:command-rejected`, `CommandRejected`) carries both as
  `NamespacedId.Key`, because a sim event's payload is an `unmanaged` value a tick copies. A key is FNV-1a
  plus Moremur over the text: it resolves to nothing, and a reason's text is nowhere else in the world. A
  reason is an action's own ID and no registry holds the set of them, so the CLI could not build a table of
  its own either;
- reading the event at all needs a module (`ModuleBuilder.GetEventType`), and a host has none. A module the
  CLI slipped into every scenario's world would also change the module list and the registration order every
  world hash is taken over - the thing T7 proved had not moved.

**Options for the refusals:**
- (a) **Two readings on `World`, filled by the command step** (chosen): `World.RejectedCommandCount` and
  `World.GetRejectedCommand(int)` over a new public `RejectedCommand` (tick, player slot, sequence, type,
  reason as IDs), held in `RejectedCommands` - one array taken at the command queue's capacity, which is the
  most refusals a tick can have, forgotten as each tick starts. The step already has both IDs in hand where
  it publishes the event and the log line; writing a struct of two string references into a taken array
  allocates nothing, which `WorldAllocationTests`' tick with rejections still proves.
- (b) **A text form for every rejection reason**, declared by each action at registration
  (`ActionDeclaration.Rejects`). Every mod would then have to list its reasons, and a reason an action
  returned but did not declare would be unreportable: a moddability trade-off for a reporting problem, and
  outside this goal's size.
- (c) **Leave the report with the keys** and let a reader guess. That is the lie the moddability rule names:
  a hash in the one file a replay and the owner read.

**Options for the payload check** (goal.md's refusal "its payload does not read as its type's payload"):
- (a) **`World.CommandPayloadReads(type, payload)`** (chosen), which runs the command type's own reader and
  nothing else - the same `TryRead` the tick uses, so the check and the tick cannot disagree. A type the
  world has not is an `ArgumentException`, because that is a question about the world and the caller asks
  `CommandTypeCount` first.
- (b) **Submit the order and watch for `engine:unreadable-payload`**: the refusal would then come from tick
  k rather than before tick 0, against the goal's "refused before any tick runs", and a scenario of twenty
  bad orders would run to the end and pass.
- (c) **Read the payload in the CLI**: a command type's input is a mod's struct and reflection is banned
  (principle 8), so the CLI cannot know its shape.

**Sources:** the three paths a refusal already takes (`CommandStep.Report`), `WorldEvent<T>`'s `unmanaged`
constraint, `NamespacedId.Key` (one-way by construction, work/m1-rng-ids/progress.md T3), and the rules named
above. No external source: this is a question about this engine's own shapes.

### Decision: the scenario format's new fields, and what they are refused for

`formatVersion` is **2**. The reader refuses a field the format does not have, so a file carrying `commands`
could not call itself format 1; the three shipped scenario files and every test scenario say 2, and
`econ help --json` lists `"scenario file", 2`.

- **`slots`** (optional, at least 1, default 1): how many players give the world orders. Top level beside
  `ticks` rather than in `settings`, because it is the shape of the run and not a number to tune: the session
  is built with it, and an order of a slot the scenario has not is refused.
- **`commands`** (optional): `slot`, `afterTick`, `type` (`pack:name`) and `payload`. The names say what they
  are to someone writing one by hand: `afterTick` and not `tick` because the turn delay decides which tick
  applies it, which is the thing a scenario writer gets wrong otherwise.
- **`payload` is the bytes in hexadecimal**, two digits a byte, which questions.md A5 chose and goal.md
  allows as a stopgap: `m2-commands-events` ships no text form for a command payload. Documented as a
  stopgap in the format, with the follow-up below.
- **Which project feeds them in:** `Economicon.Cli`, beside the scenario runner (goal.md's default).
  `ScriptedCommands` resolves the orders against the world and submits them; the session and the transport
  know nothing of scenarios.

Refused by the reader (exit 2, naming the file and the entry): a slot outside `slots`, an `afterTick` under 0
or one whose tick plus the turn delay is past the run's last tick, a type that is not `pack:name`, a payload
that is not an even number of hexadecimal digits, and any of the four fields missing. Refused once the world
is built, before its first tick: a type no module of the scenario registers (the message lists the ones it
does, bounded by `pageSize`), and a payload that is not that type's input.

### Decision: the report's command section and its limit

```json
"commands": {
  "submitted": 2, "applied": 0, "rejected": 2, "rejectedLimit": 64, "rejectedListed": 2,
  "slots": [ { "slot": 0, "submitted": 1, "applied": 0, "rejected": 1 } ]
},
"rejectedCommands": [
  { "tick": 1, "slot": 0, "sequence": 0, "type": "engine:set-tunable", "reason": "engine:no-such-tunable" }
]
```

Shaped like the report's hitches - a counted object and a bounded list beside it - so a reader of one reads
the other. The limit is **64**, `CommandTally.DefaultRejectedLimit`, passed in by the run rather than read
inside the tally, and the same number the hitch limit defaults to: a page an agent or the owner can read,
with the total beside it (.claude/rules/visibility.md). It is not a scenario setting, because nothing in the
goal asks a scenario to set it. `econ run --json` carries `commands` with the three totals; which slot and
which order are in the report, as the claims and the errors already are.

**`report.json` stays format 1.** The two fields are added, not changed, and a reader of format 1 that does
not know them reads everything it did before - the same step T7 took with `run.commands`. The scenario
format had to move because its reader refuses an unknown field; nothing reads a report that way.

**Applied is counted, not inferred from the exit code.** The tally knows how many orders of each slot are in
the turn of the tick about to run, and takes that tick's refusals off the world when it closes: applied is
the rest. A run an engine error stops therefore counts the orders of the tick that failed as neither applied
nor refused, which is what happened.

### What the build added

- **`src/Economicon.Sim`**: `RejectedCommand` (public), `RejectedCommands` (internal, one tick's refusals),
  `World.RejectedCommandCount`, `World.GetRejectedCommand(int)`, `World.CommandPayloadReads(...)`,
  `CommandType.PayloadReads(...)`, and the one line in `CommandStep.Report` that notes the refusal for the
  host beside the event and the log line. `World.Advance` forgets the last tick's as each tick starts.
- **`src/Economicon.Cli`**: `ScenarioCommandJson`, `ScenarioCommand`, `ScenarioFile.Commands.cs` (the
  reader's refusals), `ScriptedCommands` (resolved against the world, submitted tick by tick in `afterTick`
  then file order), `CommandTally` and `SlotCommands` (the counts and the bounded list), `CommandCounts`
  (the `--json` summary's), `RunReport.Commands`, and `ScenarioRun.Orders.cs`.
- **`OnePlayerSession.Over`** now takes the player slots, so a scenario of four slots is played in one
  session over one peer; the three verbs that script nothing keep one slot.
- **`docs/formats/scenario-file.md`** (version 2, `slots`, `commands`, the hex stopgap, the two new refusals)
  and **`docs/formats/report-file.md`** (the command section, the refused orders, and both in what two runs
  may not differ in).

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 32.0s** (build, fast tests, guard scan).

- `ScriptedCommandTests` (new, 10): an order submitted after tick 1 applied in tick 2 and not in tick 1 (the
  scenario's own claims at both ticks); two slots counted apart; an order the mod's validation refuses giving
  exit 0 with every tick run and the refusal listed with `testmod:lane-full`; more refusals than the limit
  listed to the limit and counted in full; the `--json` summary's counts; both orders in the run folder's
  command log with the sequence numbers the session gave them; the two world-level refusals (exit 2, no
  report written); and two runs of one scenario refusing the same orders for the same reasons.
- `RunCommandTests`: eight new cases of the reader's refusals (a slot count under 1, a missing slot, a slot
  the scenario has not, a target tick past the run, an `afterTick` under 0, a type that is not `pack:name`,
  a payload that is not hexadecimal, a payload of an odd number of digits).
- `WorldRejectedCommandTests` (new, 4) and three new cases in `CommandPayloadTests`
  (`Economicon.Sim.Tests`): the refusals of the last tick with their type and reason, the list emptied as
  each tick starts, the index refusal, and the payload check agreeing with the tick on bytes that are and
  are not an input.
- Unchanged and green: every `RunReportTests`, `RunSessionTests`, `RunAllocationTests` (a run's and a
  sweep's ticks still allocate exactly 0), `SweepCommandTests`, `HitchCaptureTests`,
  `WorldAllocationTests` (a tick that rejects commands still allocates 0), and the whole fast suite.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| the command step notes the refusal with the command's type as its reason | `GetRejectedCommand_AfterATickThatRefusedCommands_NamesEachWithItsTypeAndReason` |
| the world keeps the last tick's refusals instead of forgetting them | `RejectedCommandCount_AfterATickThatRefusedNone_IsZero` |
| the run submits the scripted orders before the tick rather than after it | 3 of 10: the turn-delay claim, the per-slot counts and the command log's ticks |
| the tally reads no refusals off the world | 3 of 10: the per-slot counts, the refused listing and the `--json` counts |
| the tally lists every refusal rather than the limit | `Report_OfMoreRefusedCommandsThanTheLimit_ListsTheLimitAndSaysHowManyThereWere` |
| the reader does not bound a slot by the scenario's slot count | `Run_WithAScriptedCommandOfASlotTheScenarioHasNot_ExitsTwo` |
| the payload check is not made | `Run_WithAScriptedCommandWhosePayloadIsNotItsTypesInput_ExitsTwo` |
| the unknown-type refusal is not made | `Run_WithAScriptedCommandOfATypeTheModulesDoNotRegister_ExitsTwo` and `..._RunsNoTick` |

**Looked at it, not only the tests.** Release build, the owner's PC, a scenario of two slots each giving one
`engine:set-tunable` order to a world of `diag:load`, which registers no tunable, so both are refused:

```
$ econ run tmp/t8-look/set-tunable.json --runs tmp/t8-look/runs --json --threads 1     exit 0
{"scenario":"test:scripted-orders","pass":true,...,"ticksRun":4,"ticks":4,"systems":11,
 "assertions":{"total":0,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},
 "commands":{"submitted":2,"applied":0,"rejected":2}}

$ report.json
"commands": { "submitted": 2, "applied": 0, "rejected": 2, "rejectedLimit": 64, "rejectedListed": 2,
  "slots": [ { "slot": 0, "submitted": 1, "applied": 0, "rejected": 1 },
             { "slot": 1, "submitted": 1, "applied": 0, "rejected": 1 } ] },
"rejectedCommands": [
  { "tick": 1, "slot": 0, "sequence": 0, "type": "engine:set-tunable", "reason": "engine:no-such-tunable" },
  { "tick": 2, "slot": 1, "sequence": 0, "type": "engine:set-tunable", "reason": "engine:no-such-tunable" } ]

$ xxd runs/*/commands.ecmd | head -3        both orders recorded behind the header
00000000: 4543 4d44 0100 0400 0001 0000 0012 0000  ECMD............
00000010: 0065 6e67 696e 653a 7365 742d 7475 6e61  .engine:set-tuna
00000020: 626c 6501 0000 0000 0000 0000 0000 0000  ble.............

$ the four refusals, each exit 2
Cannot run '...': its order 'commands[0]' names a command type 'engine:nothing' no module of this scenario
  registers. It registers: engine:set-tunable.
Cannot run '...': its order 'commands[0]' carries a payload of 2 bytes that does not read as the input of
  command type 'engine:set-tunable'.
Cannot read '...' as a scenario: 'commands[0].slot' is 2, and the scenario's player slots are 0 to 1.
Cannot read '...' as a scenario: 'commands[0].afterTick' is 3, so the order would be applied in tick 4, and
  the run's ticks are 0 to 3.

$ econ sweep tmp/t8-look/set-tunable.json --seeds 1..2 --runs tmp/t8-look/sweeps2 --json --threads 1  exit 0
{'worlds': 2, 'passed': 2, ...}     each seed's own report: 2 submitted, 2 rejected, 2 listed

$ econ help --json
{ "name": "scenario file", "formatVersion": 2, "documented": "docs/formats/scenario-file.md" }
```

### Notes for review (the reason for each)

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `RejectedCommand` with its members, and `World`'s three new
  readings. The decision record above says why a host cannot read a refusal or check a payload without them.
- No test was removed, skipped or loosened. `scenarios/*.json`, `testmods/TestMod/scenarios/stockroom.json`
  and every test scenario say `"formatVersion": 2` because the format moved; the one case that asserts a
  format this engine does not read says 3, which is what it is for.
- `src/Economicon.Cli/ScenarioFile.Commands.cs`, `ScenarioRun.Orders.cs` and `ScenarioRun.Zones.cs` are
  partials split off `ScenarioFile.cs` and `ScenarioRun.cs`, which the guard scan's 400-line limit stopped
  at 410 and 414. Each is one responsibility: the reader's orders, the run's orders, and what a run records
  of itself.

### Follow-ups noticed

- **A scripted payload is written in hexadecimal.** The stopgap A5 chose. A later goal that gives command
  types a text form changes what the field holds, carried by `formatVersion`.
- **`econ run` without `--json` says nothing about refused orders.** A person reading the shell sees the
  claims that did not hold and the engine errors; the refusals are in `report.json` and in `--json`. One
  bounded line would match how the claims are printed.
- **The command log is not in `econ help --json`'s format list.** `report.json`, the scenario file and the
  sweep report are; `commands.ecmd` has a version in its header and a format document but no entry, because
  `CommandLogWriter` does not expose its version as a constant. One line each once it does.
- **A tick's own submission is outside the time the tick is measured over.** A scenario's script is the
  run's doing between two ticks, as a host's `Submit` is; the bench scenario (T6) measures the session tick
  with its turn. A game that wanted the host's own cost in the number would measure it itself.

## 2026-12-11 — T9: the four-slot scenario the engine ships, whose orders only work in one order

The repo now ships a synthetic world and a scenario file in which four player slots give orders, several of
one slot in one tick, orders of different slots in the same tick, and one order the world refuses. The
world's orders do not commute, so the scenario's claims hold only where the tick applied its turn in (player
slot, sequence) order: move two of its orders and the run fails and the world ends on another number.

### Decision: the module, its stores and its commands (T9, 2026-12-11)

**The shape the goal needs.** The scenario has to prove, from outside the sim, that a tick applies a turn in
(player slot, sequence) order. A world whose commands commute cannot: any order of them leaves the same
state and the same hash, so a scenario of such a world would pass however the turn was ordered. The engine's
other synthetic worlds are all of that kind - `command-load` adds an amount to a row (`CommandLoad.Apply`),
and addition commutes - so none of them could carry this proof.

**Options for what a command does:**
- (a) **One trail, one digit a command** (chosen): the world is one store, `engine:turn-order-trail`, of one
  row and two columns - the trail and how many marks were applied. A command carries a mark from 1 to 9 and
  the action writes it onto the end of the trail (`trail = trail * 10 + mark`, kept under `TrailBound`,
  ten to the twelfth). Writing a digit onto the end of a number does not commute, so the trail *reads* as
  the order the marks applied in: the shipped file's claim is `12345` at tick 1, and with two orders swapped
  the run says `21345`. A reader of `report.json` sees the order itself and not a hash that merely differs.
- (b) **A list of the marks as rows**, each command appending to the next free row. The same proof, but the
  state is as many rows as the run has commands, the claims are one per row, and the store has to be sized
  for the longest run - a scenario that cannot be made longer without resizing its world.
- (c) **A non-commuting sum** (`trail = trail * 3 + mark`): as strong a proof, and no digits to read: a
  failing claim says `expected 1234576, actual 2134576` in (a) and `expected 1186, actual 1222` here.
  Readability is the whole reason a synthetic world exists.

**Sources:** the shapes already in this repo - `CommandLoadModule` and `CommandLoad.Apply` (the commuting
load this could not reuse), `QueuedCommand.CompareTo` (the (tick, slot, sequence) order the proof is about),
`TestMod`'s `DispatchModule` (a mod's own command with a validation that refuses), and the scenario claim
form of `docs/formats/scenario-file.md`. No external source: this is a question about this engine's shapes.

- **Module:** `engine:turn-order` 1.0.0, in `Economicon.Sim` beside the other synthetic loads, and in the
  binary's own catalog (`ModuleCatalog.OfTheEngine`), so `econ run` takes the shipped file with nothing
  handed in.
- **Stores:** `engine:turn-order-trail`, one row, two `long` columns: column 0 the trail, column 1 the marks
  applied. Both are claimed by the shipped file through the ordinary selector form
  (`engine:turn-order-trail/0/0`), so an agent reads the world's whole state out of `report.json`.
- **Commands:** one type, `engine:turn-order-mark`, payload `TurnOrderMark(int Mark)`, four bytes. Its
  action refuses a mark the trail has no digit for, with the module's own reason
  `engine:turn-order-no-such-mark`; the scenario scripts one such order so a run of it carries a refusal.
- **Systems:** none. Everything the world does, a command does - which is also why its tick is the thinnest
  measurement of the session path there is.

### The scenario as shipped

`scenarios/turn-order.json`, format 2, 6 ticks, 4 slots, 10 orders. Tick 1 takes five: two of slot 0 and one
each of slots 1, 2 and 3, listed in the file in an order that is *not* slot order, so the file proves the
queue orders the turn and the session does not. Tick 3 takes two of two slots, tick 4 the refused one, tick 5
two more. The claims are the trail at ticks 0, 1, 3, 4 and 5 and the marks applied at tick 5.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 38.7s** (build, fast tests, guard scan).

- `TurnOrderModuleTests` (new, 6, `Economicon.Sim.Tests`): two marks of one slot left in sequence order; the
  same two with their sequences swapped leaving another trail; a mark of each of two slots left in slot order
  whatever order they were submitted in; a mark under the lowest and one over the highest each refused with
  the module's reason and the trail untouched; and more marks than the trail's digits keeping its latest.
- `TurnOrderScenarioTests` (new, 6, `Economicon.Cli.Tests`): the shipped file resolving against the binary's
  own catalog with its four slots; `econ run` on it exiting 0 and passing; every slot's orders counted with
  the refused one listed; the file with two orders of one slot in the other order failing a claim and ending
  on another hash; the same with two orders' slots swapped; and every mark in the run folder's command log
  with the tick and sequence the session gave it.
- `TurnOrderAllocationTests` (new, 1): a tick of the scenario with a mark from every slot allocating exactly
  0 bytes on the tick's thread and on the worker, over 200 measured ticks after 50 of warm-up
  (`Allocation.MeasureEveryThread` with `WorkerBytes`), covering submitting, sending over the loopback,
  gathering the turn, delivering, applying and recording the log. It runs the shipped module and the shipped
  claim form with a mark for all four slots in *every* tick; the shipped file's ten orders cover six ticks
  and a measurement needs a turn in each of 250, so the test writes that longer file itself.
- Unchanged and green: the whole fast suite, `RunAllocationTests`, `ScriptedCommandTests`, `RunReportTests`,
  `CoreLoadScenarioTests` and the catalog's own tests.

**Proof the tests can fail** (each mutation made, run, and undone):

| Mutation | What went red |
|---|---|
| the action adds the mark instead of writing it onto the end of the trail | 4 of 6 module tests and 3 of 7 scenario tests, the two swaps among them |
| the action accepts any mark over the lowest | `Advance_WithAMarkOverTheHighestOne_RejectsItAndLeavesTheTrail` |
| the module is left out of the binary's catalog | all 7 scenario and allocation tests |

**Looked at it, not only the tests.** The owner's PC, the shipped file:

```
$ econ run scenarios/turn-order.json --runs tmp/t9-look/runs --json --threads 1        exit 0
{"scenario":"engine:turn-order","pass":true,...,"ticksRun":6,"ticks":6,"systems":1,
 "assertions":{"total":6,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},
 "commands":{"submitted":10,"applied":9,"rejected":1}}

$ report.json
"commands": { "submitted": 10, "applied": 9, "rejected": 1, "rejectedLimit": 64, "rejectedListed": 1,
  "slots": [ { "slot": 0, "submitted": 3, "applied": 3, "rejected": 0 },
             { "slot": 1, "submitted": 2, "applied": 2, "rejected": 0 },
             { "slot": 2, "submitted": 3, "applied": 2, "rejected": 1 },
             { "slot": 3, "submitted": 2, "applied": 2, "rejected": 0 } ] },
"rejectedCommands": [
  { "tick": 4, "slot": 2, "sequence": 1, "type": "engine:turn-order-mark",
    "reason": "engine:turn-order-no-such-mark" } ]
"hashTrail" ends { "tick": 5, "hash": "db328d2d95c105c5" }
every claim passed: trail 0 at tick 0, 12345 at 1, 1234576 at 3 and 4, 123457689 at 5, 9 marks applied

$ the same file with the two orders of slot 0 in the other order                       exit 1
4 claims failed: tick 1 expected 12345, actual 21345; tick 5 expected 123457689, actual 213457689
"hashTrail" ends 0832619eb50988db

$ the same file with those two orders' slots swapped                                   exit 1
4 claims failed: tick 1 expected 12345, actual 23145; tick 5 expected 123457689, actual 231457689
"hashTrail" ends 4ebf34745380c854

$ econ sweep scenarios/turn-order.json --seeds 1..3 --runs tmp/t9-look/sweeps --json --threads 1   exit 0
3 worlds, 3 passed, each ending on db328d2d95c105c5     the world draws nothing, so the seed moves nothing

$ xxd the run folder's commands.ecmd | head -2        the marks behind the header
00000000: 4543 4d44 0100 0400 0002 0000 0016 0000  ECMD............
00000010: 0065 6e67 696e 653a 7475 726e 2d6f 7264  .engine:turn-ord
```

### Notes for review (the reason for each)

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `TurnOrderModule` and `TurnOrderMark` with their members.
  The module is in the binary's catalog and a mod or a game host may run the same world, as it may
  `command-load`; the decision record above says why the world had to be a new one.
- No test was removed, skipped or loosened, and no expected-output (`.verified.*`) file changed.

### Follow-ups noticed

- **The scenario has no claim about its own hash.** Its claims are about state, and the two swap tests
  compare the hashes the runs reported. A hash claim in the file would pin the trail on every machine, but a
  hash literal in a shipped file is a baseline, and `m2-multi-peer-checks` compares the hash of every
  scenario across the three operating systems anyway.
- **`econ` has no verb that reads a store directly.** The trail is read through the scenario's claims in
  `report.json`; a state query verb is `m2-queries-watches`' work.

## 2026-12-11 — T10: a mod gives its own orders, from a file of its own

The stand-in mod now ships a scenario file that gives its dispatch desk orders from two player slots: one
its own validation takes, one it refuses. The file names the mod's command type by the `pack:name` the mod
registered and writes the mod's payload as the bytes of the mod's own input type. Nothing of the engine was
touched: the whole task is the mod's data file and a test of it.

### Decision: a second file of the mod's own, not orders added to the one it already ships (T10, 2026-12-11)

**Options:**
- (a) **A file of its own, `testmods/TestMod/scenarios/dispatch.json`** (chosen). The mod's two shipped
  worlds are different worlds: `stockroom.json` is the mod's stores and its own system with no orders at
  all, and the orders belong to the mod's dispatch desk (`DispatchModule`), a module the stockroom file
  does not name. One file per world keeps each one's claims about that world alone, and the mod's csproj
  already publishes `scenarios/*.json`, so the second file travels beside the mod with no build change.
- (b) **Add the desk's module and its orders to `stockroom.json`.** One file, but it would then build a
  world of two of the mod's modules and carry the claims of both, and the three tests that read the
  stockroom run's systems and metrics would be reading a run of a world that is no longer the one they are
  about. A file nobody could read as "the mod's stockroom" any more.

**Sources:** the shapes in this repo - `testmods/TestMod/TestMod.csproj` (the `scenarios/*.json` glob that
publishes a mod's files under `testmod/`), `DispatchModule` (the mod's command type, its validation and its
own reason), `docs/formats/scenario-file.md` (the `commands` section and the hex payload stopgap, A5), and
`scenarios/turn-order.json` (the engine's own multi-slot file, T9). No external source: a question about
this repo's own layout.

### The file as shipped

`testmod/scenarios/dispatch.json`, format 2, `testmod:dispatch-desk-orders`, 4 ticks, 2 slots, 2 orders:

- slot 0 after tick 0: 4 crates down lane 1, taken, so the claim at tick 1 is 4 crates on that lane;
- slot 1 after tick 1: 7 more down the same lane, which is one over what the lane holds, so the mod refuses
  it for its own reason and the claim at the last tick is still 4.

The refused order's size is what the lane has left plus one, so the refusal is the mod's own check reading
the state the accepted order left - not a payload the mod could have refused on sight. A fourth claim reads
the lane the mod's own system fills (one crate a tick, 4 after four ticks), so the file shows the mod's
system and the mod's orders in one run.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 22.5s** (build 6.4s, fast tests 12.2s, guard scan
3.9s). No new "Notes for review" line: this task changed no setting, no declared public API and no expected
output.

`TestModScriptedCommandTests` (new, 5, `Economicon.Cli.Tests`):

- `TheModsScenarioOfItsOwnOrders_NamesTheModsModuleAndTwoPlayerSlots` - the shipped file resolves against a
  catalog holding the mod's module alone, with the two slots it scripts;
- `Run_WithTheModsScenarioOfItsOwnOrders_ExitsZeroAndPasses` - the run through the entry point exits 0 and
  reports `pass`;
- `..._PassesTheClaimOnWhatTheAcceptedOrderChanged` - the claim on the mod's store at the tick the turn
  delay pointed the order at holds, with 4 as both the expected and the actual value;
- `..._ListsTheRefusedOrderWithTheModsOwnCommandType` - 2 submitted, 1 applied, 1 rejected, and the refused
  one listed as tick 2, slot 1, sequence 0, `testmod:dispatch`, `testmod:lane-full`;
- `..._RecordsBothOrdersInTheRunsCommandLog` - the run folder's `commands.ecmd` read back holds both
  orders, the refused one included, with the ticks and the sequence numbers the session gave them and the
  mod's payload bytes whole.

**Proof the tests can fail** (each mutation made in the shipped file, run, and undone):

| Mutation | What went red |
|---|---|
| the second order asks for 6 crates, which the lane still has, so the mod takes it | 3 of 5: the run's claim at the last tick, the refusal in the report, the log's payload |
| both orders come from slot 0 | 2 of 5: the refusal's slot and the log's slots |
| the accepted order goes down the lane the mod's own system fills | 4 of 5 |

**No engine file names TestMod** (for the summary):

```
$ git grep -n -i -E "testmod" -- src/ scenarios/ quality/ docs/design/
(no match)
```

The name appears only in `testmods/`, in `tests/` and in the two format documents' examples
(`docs/formats/scenario-file.md`, `docs/formats/report-file.md`), where it illustrates the format a mod
writes its orders and its refusals in.

**Looked at it, not only the tests.** The owner's PC, the shipped file through a throwaway host under
git-ignored `tmp/` that hands the mod's module in (A2), since the `econ` binary's own catalog holds no mod
until the mod loader exists (M6):

```
$ look tmp/t10/runs --json                                                              exit 0
{"scenario":"testmod:dispatch-desk-orders","pass":true,...,"ticksRun":4,"ticks":4,"systems":2,
 "assertions":{"total":4,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},
 "commands":{"submitted":2,"applied":1,"rejected":1}}

$ report.json
"commands": { "submitted": 2, "applied": 1, "rejected": 1, "rejectedLimit": 64, "rejectedListed": 1,
  "slots": [ { "slot": 0, "submitted": 1, "applied": 1, "rejected": 0 },
             { "slot": 1, "submitted": 1, "applied": 0, "rejected": 1 } ] },
"rejectedCommands": [
  { "tick": 2, "slot": 1, "sequence": 0, "type": "testmod:dispatch", "reason": "testmod:lane-full" } ]
every claim passed: lane 1 holds 0 at tick 0, 4 at tick 1 and 4 at tick 3; the mod's own lane holds 4
"hashTrail" ends { "tick": 3, "hash": "d5339dee56f31073" }

$ log.jsonl
{"world":1,"tick":2,"system":"engine:apply-commands",...,"category":"engine:commands",
 "message":"Rejected command 'testmod:dispatch' from player slot 1 with sequence 0: testmod:lane-full"}

$ xxd the run folder's commands.ecmd | head -2        the mod's command type in the log's own header
00000000: 4543 4d44 0100 0400 0002 0000 0010 0000  ECMD............
00000010: 0074 6573 746d 6f64 3a64 6973 7061 7463  .testmod:dispatc
```

### Notes for review (the reason for each)

- Nothing. This task changed no setting, no analyzer, no declared public API, no expected-output
  (`.verified.*`) file and no test of anyone else's: it added one data file under `testmods/` and one test
  file.

### Follow-ups noticed

- **The format document names only one of the mod's two scenario files.**
  `docs/formats/scenario-file.md` says the stand-in mod's `stockroom.json` is published under the mod's own
  folder, as the example of a mod shipping a scenario. It is still true, and `dispatch.json` is published
  the same way; one more clause would name both.
- **A mod's scenario cannot be run from the shell.** Both of the mod's files run only in-process, through a
  host that hands the module in; the `econ` binary's catalog holds the engine's modules alone until the mod
  loader exists (M6). That is why this task's look used a throwaway host rather than `econ run`.
- **One fast test can reach the tier's 1 s under load.**
  `WorldSharedPoolTests.Advance_OfTwoWorldsOnOneSharedPoolFromTwoThreads_GivesEachTheTrailItsSeedGivesAlone`
  (from `m1-jobs`, already on `main`) took 1.0 s in a gate run that overlapped other work of this session
  and failed the fast tier; on its own it takes 108 ms, measured three times, and the same gate was green
  again at 23.7 s with nothing changed. It asks for 4 pool threads and 2 threads of its own while every
  other test fixture runs beside it, so its wall time is what the machine has left - and the workflow doc
  says a check that only holds on an idle PC is wrong. Halving its ticks or its rows would keep the proof
  (32 chunks a call, so every pool thread still takes chunks of both worlds) with room to spare. Not this
  goal's test and not a *Done when* item, so it is a follow-up, not a task.

## Adversary round 1 (2026-12-11)

**Verdict: FIX FIRST.** Its own `pwsh -NoProfile -File scripts/check.ps1 -Full` at 66c4dcf, in its own
detached worktree, was green in 841.3 s (build 76.3 s, tests 760.8 s, guard scan 4.2 s) with the same 7
notes for review this branch has had all along (one renamed test, six `PublicAPI.Unshipped.txt` files), each
with a reason already in progress.md. It confirmed the CI picture too: `econ help --json` lists the scenario
file at `formatVersion` 2, and `git grep` shows `World.Advance` outside tests is only `PlaySession` and the
bench scenarios.

### Findings, and what each became

1. **A turn that does not fit one message wedges the session for good (bug) → task T11.**
   `PlaySessionBuilder.DefaultGatheredPayloadByteCapacity` (65,536) equals
   `LoopbackNetwork.DefaultMessageByteLimit` (65,536), and a turn is 13 header bytes plus a 24-byte record
   header a command on top of the payloads, so a full pile can never be written as a turn. At the engine's
   own defaults (`Plays.Loopback`) 64 commands of the default 1,024-byte payload in one tick reach it:
   `ByteFormatException: At byte 65009, writing Block: needs 1028 bytes, the limit is 65536.` After the
   throw `DropTheCommandsOf` never runs, so every later `TryAdvance()` throws the same thing forever while
   `Tick` stays put and `WaitingOnTurnForTick` stays -1 - a host can neither see it nor recover. 2,000
   commands of a 16-byte payload reach it the same way. No test covers it, and
   `LoopbackNetwork.DefaultMessageByteLimit`'s own doc comment claims the opposite. The goal's own use
   reaches this (every `econ run` builds the session from these defaults) and the *Turns and the one-player
   session* item rests on a turn being gatherable and sendable, so it is a task, not a follow-up.
2. **A scenario with many orders in one tick crashes the run (bug) → task T12.**
   `ScriptedCommands.SubmitThoseAfter` is called from `ScenarioRun.AdvanceTick` outside any `catch`, so
   `PlaySession.Submit`'s documented `InvalidOperationException` escapes: 30,000 orders of
   `engine:turn-order-mark` after tick 0 gave an unhandled exception, a .NET stack trace and exit 127, with
   a run folder whose `report.json` had no `pass`, no `commands` and no `tickTimes`. 2,341 and 5,000 orders
   are handled, but as engine errors (exit 3) whose messages name an empty system and module. A scenario
   file is this goal's own input, so a stack trace and a half-written report is a task.
3. **File order deciding an order's sequence number has no test (untested) → task T13.**
   `Array.Sort` is stable only for 16 or fewer elements, which is why the comparator carries its
   `left.CompareTo(right)` tiebreak; every shipped and test scenario has at most 5 orders in a tick, so the
   adversary deleted the tiebreak and the whole suite stayed green (860 passed in `Economicon.Cli.Tests`,
   `Economicon.Session.Tests` green too) while a 20-order tick changed its trail from `912345678912` to
   `219876543212`. The scripted-command feature rests on this, so it is a task. T13 also closes the one
   *Done when* clause with no run-level test - "Running the same scenario twice gives byte-identical logs",
   which today is proved by a writer-level test plus a `report.json` comparison (the adversary checked the
   two `commands.ecmd` files by hand and they matched, md5 8920df15…).

### Its notes that became follow-ups, not tasks

- **`Economicon.Net`'s `Inbox` has no documented thread contract** beyond "no thread of its own" and no
  locking. Nothing in the repo sends from two threads, so the goal's own use does not reach it, but a game
  host submitting from an input thread while the sim polls would corrupt a peer's inbox silently. A one-line
  contract on the type, or a lock, belongs with the host work.
- **`m2-multi-peer-checks` will have to touch `OrderingPeer`.** `GatherAndSendTheTurnFor` gathers as soon as
  the local peer wants to run the tick, with no condition that every peer has sent its commands for it, and
  a late peer's command for an already-gathered tick raises `ByteFormatException` on the host
  (`targetTick <= LastGatheredTurnTick`). Both are additions to `OrderingPeer`/`PeerMessage`, not a rewrite,
  which is what this goal owed that child - but that is the one place it will change.
- **`CommandLogReader` takes a whole log as one span**, so `m2-replays` reading a 44 MB log will want a fed
  reader. Already a logged follow-up.
- **`scenario.slots` has no upper bound**, so `"slots": 2000000000` is an out-of-memory crash. That is how
  `ticks` and `settings.maximumEntities` are bounded today, so it is a repo-wide convention rather than this
  goal's.
- **No `econ` verb reads a command log** and `commands.ecmd` is not in `econ help --json`'s format list, so
  inspecting one needs C#. goal.md's *Visibility* asks for "a documented layout and a reader", which shipped;
  already a logged follow-up.
- **`econ run` without `--json` prints nothing about refused orders.** Already a logged follow-up.

### Probes of its that held (evidence the goal does work)

- `econ run scenarios/turn-order.json` twice gave byte-identical `commands.ecmd`, identical hash trails and
  identical command counts; `--threads 1` against `--threads 8` matched too; every seed folder of
  `econ sweep --seeds 1..3` held a log identical to the standalone run's.
- A 20,000-tick, 80,000-order run at 1 and 8 threads: identical trail, identical `commands` section,
  byte-identical log. Median tick 0.8-1.5 µs with four orders a tick and the log recording, against 0.3 µs
  with none.
- 20,000 played ticks with an order from every slot, through the session and the command log: **exactly 0
  bytes** allocated on the calling thread.
- Turn delay k = 3: an order submitted after tick 9 applies in tick 12. Two sessions over two worlds played
  turn about in one process each leave the trail they leave alone.
- A session built through the public API alone, with its own peer count, k, slot count, message limit, inbox
  capacity, payload limit, pile capacities and command log, plays and records correctly: a game host or mod
  needs nothing internal.
- Mutations it killed: the turn sent only to the local peer; `CommandTally` not clearing the turn count (6
  tests); the target tick off by one (9 tests, both turn-delay cases); the rising-sequence refusal weakened
  (killed by the explicit test and by the CsCheck fuzz test, which is what A8 claimed).

### The local gate in this session

`scripts/check.ps1 -Full` in the goal worktree failed its test step the first time, with 14 failures all in
`Economicon.Quality.Tests` - the build-based analyzer tests, each reporting that the temp project it builds
"Build succeeded. 0 Warning(s) 0 Error(s)", i.e. the analyzers never loaded into that build at all. It ran
while the adversary's own `-Full` ran in another worktree, and the adversary's run of the same commit was
green; it was re-run alone and its result is recorded with the gate line below. Nothing under `src/` or
`tests/` changed between the two runs.

### CI

Green at the branch head 66c4dcf (run 48716560642): `check (ubuntu-latest)`, `check (windows-latest)`,
`check (macos-latest)`, `native-aot` and `compare-trails` all succeeded. The *Gates* item's CI clause is met;
its `../tradegame-game` clause is still unrun and stays for the next finish session.

## T11 (2026-12-11): A turn that cannot be sent is now a session that cannot be built

### Decision: how a turn that does not fit one message stops being a wedge (T11, 2026-12-11)
**Options:**
- **(a) One number for the pile and the message, judged when the session is built.** The ordering peer may
  hold `GatheredCommandCapacity` commands and `GatheredPayloadByteCapacity` payload bytes for ticks to come,
  and every one of them may target one tick, so the largest turn it can gather is
  `TurnHeaderBytes + capacity * SmallestRecordBytes + payloadByteCapacity` - 13 + 4,096 x 24 + 65,536 =
  163,853 bytes at the engine's defaults. `PlaySession.RefuseWhatOneMessageCannotCarry` (called from
  `RefuseCapacitiesNoSessionCanHave`) refuses a session whose transport carries less than that, and
  `PlaySessionBuilder.DefaultMessageByteLimit` is that number, so the engine's own runs are consistent by
  construction. Nothing can be refused in the middle of a tick, because a pile that fits is checked before a
  command is ever kept. Prior art agrees that a turn carries whatever the players ordered and the transport
  frames it: Pyrogenesis schedules commands for turn N + 2 and a client simply waits for every peer's
  commands for a turn, and the Age of Empires design tags each message with its turn and sequence and
  discards one that arrives for a past turn - neither truncates a turn or drops an order because the turn
  grew (sources below).
- **(b) `OrderingPeer.Keep` refuses the command that would make that tick's turn too big.** Keeps the 64 KiB
  default and a datagram-sized message, and needs a per-tick byte tally (the ticks in flight are bounded by
  k + 1, so a ring of k + 1 counters keeps it O(1) a command). But a player's legitimate order would be
  dropped for a reason that has nothing to do with the order, mid-run, after `Submit` already gave it a
  sequence number; the refusal would reach the host as an exception out of `TryAdvance` per command, which is
  the shape that crashes a run today (finding 2, task T12); and the pile would stay deliberately bigger than
  anything a turn can carry, which is the inconsistency that caused the bug.

**Sources:** a web search of lockstep turn handling, read in this session: the Pyrogenesis `TurnManager`
documentation (https://docs.wildfiregames.com/pyrogenesis/TurnManager_8h.html) - commands are scheduled for
turn N + 2, a client does not simulate a turn until it has every other client's commands for it, and freezes
if it reaches `CURRENT_TURN + COMMAND_DELAY - 1`; and "1500 Archers on a 28.8" on the Age of Empires
communications turn and its per-message turn number and sequence
(https://www.gamedeveloper.com/view/feature/3094/1500_archers_on_a_288_network_.php). Measurement of our own:
the arithmetic above, and the two runs below.

**Chosen:** (a). It makes the invariant the goal rests on - a gathered turn can always be sent - true by
construction and checkable once, at build, with the numbers in the message. The cost is memory: the session's
received and turn buffers and the ordering peer's writer go from 64 KiB to 163,853 bytes each, about 300 KiB
more a session, which is setup memory and not a tick's. The ordering peer's writer is now sized by its own
pile rather than by the transport's limit, so a host with a large transport and a small pile pays less than
before. `ByteWriter.Clear` is `_length = 0`, so the bigger buffer costs a tick nothing.

### What changed

- `PlaySessionBuilder.DefaultMessageByteLimit` (163,853) is the engine's message limit, derived from the turn
  layout and the pile defaults; `OnePlayerSession.Over` and the session tests' `Plays.Network` use it.
- `LoopbackNetwork.DefaultMessageByteLimit` (65,536) is deleted. Its doc comment claimed one turn could carry
  a command queue's worth of commands, which was the false claim behind the bug, and no value a transport
  picks on its own can be right for a session: the session publishes the number it needs. Nothing in
  `../tradegame-game` names it (`git grep` there: no hit).
- `PeerMessage.LargestTurnBytesOfAPileOf` computes the largest turn of a pile in `long`, so capacities a host
  passes in cannot overflow the comparison.
- `PlaySession.TryAdvance` now documents the `InvalidOperationException` a peer's command past the pile's room
  raises, which is the one refusal left on that path and leaves the session playable.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 32.6s** (build 15.9s, tests 14.0s, guard scan 2.8s),
  with the same seven notes for review this branch has had all along.
- Red first: with the old 64 KiB limit,
  `TryAdvance_OfATickOfAsManyLargestPayloadCommandsAsThePileHolds_CarriesThemAllAndPlaysOn` and
  `TryAdvance_OfATickOfTwoThousandCommands_AppliesThemAllInThatTick` both failed with
  `ByteFormatException: At byte 65533, writing UInt64: needs 8 bytes, the limit is 65536`, and
  `Build_WhereAFullPileWouldNotFitOneTurn_NamesThePileTheTurnAndTheLimit` failed because nothing refused it.
  All four pass now (`Economicon.Session.Tests`: 64 passed).
- New tests (`tests/Economicon.Session.Tests/PlaySessionTurnSizeTests.cs`): the build refusal naming the pile
  (4,096 commands, 65,536 payload bytes), the turn (163,853) and the limit (163,852); 64 commands of the
  default 1,024-byte payload in one tick, all 64 carried into the world inside tick 0's turn (the world
  refused each as a payload that does not read as an order) with the session going on to tick 2; 2,000
  commands of a 12-byte payload in one tick, all 2,000 applied, no rejection, the ledger row showing the
  twelve digits they posted; and a session whose pile has no room for two of the six commands sent to it,
  which refuses those two, runs the tick with the four it kept and goes on with `Tick` at 2 and
  `WaitingOnTurnForTick` at -1.
- Looked at it through the binary. A scratch scenario of 2,500 orders of `engine:turn-order-mark` in one
  tick (a turn of 70,013 bytes, which is what used to fail): `econ run ... --json` gives
  `"pass":true, "ticksRun":3, "commands":{"submitted":2500,"applied":2500,"rejected":0}`. The shipped
  `scenarios/turn-order.json` is unchanged: `"pass":true`, 10 submitted, 9 applied, 1 rejected.

### Notes for review (the reason for each)

- `src/Economicon.Net/PublicAPI.Unshipped.txt`: the deleted `LoopbackNetwork.DefaultMessageByteLimit`, whose
  claim was the bug (above).
- `src/Economicon.Session/PublicAPI.Unshipped.txt`: the new `PlaySessionBuilder.DefaultMessageByteLimit`.
- No test was removed, renamed or skipped by this task; the one note about a renamed test is T7's, already
  explained.

### Follow-ups noticed

- **A turn lost to a full inbox is still a wait a session cannot leave.**
  `OrderingPeer.GatherAndSendTheTurnFor` drops the tick's commands and moves `LastGatheredTurnTick` before it
  sends, so if `Send` were refused (a receiving peer's inbox full) the turn would never be gathered again and
  the session would wait on that tick for good - truthfully reported by `WaitingOnTurnForTick`, but with no
  way out. The engine's own numbers keep it out of reach (one peer, drained before gathering, and a 1 MiB
  inbox against a 163,853-byte turn), and sending before dropping would make a retry send some peers the same
  turn twice. It belongs with the multi-peer work, which is where a peer's inbox can really fill.
- **A per-tick order limit a scenario can be judged against.** With the pile consistent, what bounds the
  orders of one tick is the pile (4,096 commands) and the peer's inbox (1 MiB, about 23,000 of the smallest
  command messages). T12 needs one number to name in its refusal; these are the two it comes from. A 5,000
  order tick today gives a run error naming the pile ("The ordering peer holds the 4096 commands for ticks to
  come that it has room for, and peer 0 sent another") with `"pass":false` and one tick run, which is the
  shape T12 turns into a read-time refusal.

## T12 (2026-12-11): A tick with more orders than it can carry is refused when the file is read

### Decision: where a scenario tick with too many orders is refused (T12, 2026-12-11)
**Options:**
- **(a) When the file is read, against the number one tick really carries.** `ScenarioFile.CommandsOf`
  counts each `afterTick`'s orders and their payload bytes as it reads them and refuses the order that goes
  over, with the rest of the file's refusals: exit 2, no world built, no run folder. The number is the
  session's own: `OnePlayerSession.OrdersOfOneTick` (4,096) and `PayloadBytesOfOneTick` (65,536), which are
  the ordering peer's pile and - the same two numbers - the world's command queue, because a turn delay of
  one tick puts every order of a tick in the pile and then in the queue together.
- **(b) Catch the refusal where it happens and turn it into a run error.** `ScenarioRun.AdvanceTick` would
  wrap `ScriptedCommands.SubmitThoseAfter` in a `catch`, giving exit 3 and a report that says the run did not
  pass. It leaves the run folder half written by design (a tick already under way, its orders half
  submitted), reports a file's own mistake as an engine error, and says nothing about how many orders a tick
  can take - and the message that reaches the shell is the pile's, naming an empty system and module, which
  is the shape the adversary found unreadable.

**Sources:** the engine's own numbers and three runs of its binary, taken in this session (below):
`PlaySessionBuilder.DefaultGatheredCommandCapacity` 4,096 and `DefaultGatheredPayloadByteCapacity` 65,536
against `WorldBuilder`'s own 4,096 and 65,536; `LoopbackNetwork.DefaultInboxByteCapacity` 1 MiB against the
4,096 command messages of 37 bytes a full tick puts in it (151,552 bytes, and 233,472 at the largest payloads
a full pile allows), so the inbox the adversary filled at 30,000 orders is never the bound once the count is.
**Chosen:** (a). A file is external data and everything else wrong with it is refused the same way (its
documented list, `docs/formats/scenario-file.md`), the limit is a number a scenario writer can be told, and
nothing of the run has happened when it is refused. The format version stays 2: no field changed, and a file
this refuses could never run.

### What changed

- `OnePlayerSession.OrdersOfOneTick` and `PayloadBytesOfOneTick` name what one tick of a run carries, taken
  from the session's pile capacities rather than written again.
- `ScenarioFile.CommandsOf` counts the orders and payload bytes of each `afterTick` as it reads them, and
  `RefuseMoreThanOneTickCarries` refuses the entry that goes over either, naming the entry and the limit.
  The payload bytes are counted in a `long`: what a file lists is bounded by nothing the engine chose.
- `docs/formats/scenario-file.md` states the two limits under `commands` and adds them to the list of what a
  file is refused for (reason 6, the read-time group).

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 30.5s** (build 14.8s, tests 12.3s, guard scan 3.4s),
  with the same seven notes for review this branch has had all along and no new one.
- Red first: `Run_WithMoreOrdersAfterOneTickThanATickCarries_ExitsTwo_NamingTheEntryAndTheLimit`,
  `Run_WithMoreOrderPayloadBytesAfterOneTickThanATickCarries_ExitsTwo_NamingTheEntryAndTheLimit` and
  `Run_WithMoreOrdersAfterOneTickThanATickCarries_LeavesNoRunFolder` all failed before the refusal existed
  (the third found a run folder with a report in it);
  `Run_WithAsManyOrdersAfterOneTickAsATickCarries_ExitsZero_AndSubmitsThemAll` passed before and after.
  `Economicon.Cli.Tests` `ScriptedCommandTests`: 19 passed, 267 ms, the boundary run 169 ms of it (fast tier).
- Mutation: refusing one order early (`>` to `>=`) is killed by two of them - the boundary run and the
  refusal's own count in the message.
- Looked at it through the binary (Release, this PC, `econ run ... --json`, scratch scenarios of one tick of
  `engine:turn-order-mark` under git-ignored `tmp/`):
  - 4,096 orders: `"pass":true, "ticksRun":3, "commands":{"submitted":4096,"applied":4096,"rejected":0}`.
  - 4,097, 5,000 and 30,000 orders: exit 2 and
    `Cannot read '...' as a scenario: 'commands[4096]' is order 4097 submitted after tick 0, and one tick of
    a run carries 4096 orders.` - one message for all three sizes, and `tmp/t12/runs` held no folder for any
    of them.
  - 65 orders of the largest payload a command may carry: exit 2 and `'commands[64]' takes the orders
    submitted after tick 0 to 66560 payload bytes, and one tick of a run carries 65536.`
  - 2,341 orders, the smallest size the adversary saw fail: `"pass":true`, 2,341 applied. T11's consistent
    message limit is what fixed that one; T12's refusal never reaches it. So of the adversary's three sizes,
    two now take the read-time refusal and the third simply runs.

### Notes for review (the reason for each)

- No new note. Nothing public changed (`OnePlayerSession` is internal), no test was removed, renamed or
  skipped, and no setting moved.

### Follow-ups noticed

- **A host other than a scenario can still be refused mid-tick.** `PlaySession.Submit` documents its
  refusals and a game that submits past the pile has to answer them; the engine's own run no longer can
  reach one, but nothing in the engine proves that for a host that tunes the capacities. It belongs with the
  multi-peer work, where the pile is shared.
- **The limits are the engine's defaults, not a scenario's setting.** A scenario cannot ask for a bigger
  pile, so a scenario that wants 10,000 orders in a tick cannot be written. Nothing in the goal needs one;
  if a later goal does, the capacities go into `settings` and the refusal reads them from there.

## T13 (2026-12-11): The two claims the suite did not protect, each with a mutation that kills its test

### What changed

Tests only; no source file moved. Both live in `tests/Economicon.Cli.Tests/TurnOrderScenarioTests.cs`, beside
the multi-slot scenario whose trail reads as the order a tick applied its orders in.

- `Run_WithTwentyOrdersOfOneSlotInOneTick_SequencesThemInTheOrderTheFileListsThem` writes a `turn-order`
  scenario of twenty marks of slot 0 submitted after tick 0 (marks 1 to 9 twice over), claims the trail that
  order implies (912,345,678,912, the last twelve digits the trail keeps) and the twenty marks applied, and
  reads the run's own `commands.ecmd` back to assert the marks were recorded in the file's order. Twenty is
  the point: `Array.Sort` sorts sixteen or fewer elements with an insertion sort, which is stable, so every
  other scenario of the suite (at most five orders in a tick) would pass with the comparator's
  `left.CompareTo(right)` tiebreak deleted.
- `Run_TwiceOfTheShippedTurnOrderScenario_GivesByteIdenticalCommandLogs` runs the shipped scenario twice and
  compares the two `commands.ecmd` files' bytes, which is the *Done when* clause "Running the same scenario
  twice gives byte-identical logs" at the run level. `CommandLogTests.Record_OfTheSameCommandsTwice_...` only
  covers a writer given fixed input, and `Run_TwiceOfAScenarioWithOrders_...` only compares `report.json`.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 27.9s** (build 12.3s, tests 12.3s, guard scan 2.9s),
  with the same seven notes for review this branch has had all along and no new one.
- `Economicon.Cli.Tests` `TurnOrderScenarioTests`: 8 passed, 197 ms for the class, both new tests in the fast
  tier.
- Mutation of the submit order (the comparator cut to `commands[left].AfterTick.CompareTo(commands[right].AfterTick)`,
  the tiebreak deleted): the new test is the **only** test of the whole fast suite that fails
  (`check.ps1` RED in 59.1s, one failure named). It fails on all three of its assertions - exit code 1
  instead of 0, the trail claim among the failed claims, and the recorded marks differing from index 1 on.
  The trail each way, taken from the binary on the same file: **file order 912,345,678,912**, **mutated
  219,876,543,212** (`"assertions":{"total":2,"failed":1,"listed":[{"select":"engine:turn-order-trail/0/0",
  "tick":1,"expected":"912345678912","actual":"219876543212"}]}`). With the tiebreak back:
  `"pass":true, "ticksRun":2, "commands":{"submitted":20,"applied":20,"rejected":0}`.
- Sensitivity of the byte comparison, through the binary (`econ run ... --json`, three runs under git-ignored
  `tmp/`): two runs of `scenarios/turn-order.json` a few seconds apart, with different run ids
  (`20261211-061909-ba6336`, `20261211-061914-24b02f`), left 421-byte logs of the same MD5
  (`8920df15...`); a third run of the same file with two orders' slots exchanged left a 421-byte log of a
  different MD5 (`0a58ee56...`). So the assertion is blind to the run's id and the moment and sees the
  orders themselves.
- The nondeterministic-header class of bug the second test guards is also caught at build time: adding
  `header.WriteUInt32((uint)_output.GetHashCode())` to `CommandLogWriter.WriteTheHeader` does not compile -
  `error ECON0104: The hash code of Stream, an object, is taken, which tier L simulation logic must not do`.
  The test is what covers the rest (a time, a path, a run's id, an order a second run would not repeat).

### Notes for review (the reason for each)

- No new note. Tests only: nothing public changed, no test was removed, renamed or skipped, and no setting
  moved.

### Follow-ups noticed

- **The run-level identical-logs test cannot see a clock leak.** Both runs are given the same `FakeClock`
  time, so a wall-clock value written into the log would be the same in both. The run id differs between
  them, which is what the test does catch; a clock in the log would have to be caught by the hash-comparison
  job or by a test that runs the verb with two clocks.
