# Every game played the multiplayer way

## For the owner
**What changed for you:**
- Every world now plays the way a multiplayer game does
- Every order is written down, ready for exact replays later
- Test worlds can give orders from four players at once

**Before you merge:**
- One last problem found: an order dated at the largest number a file can hold is dropped
- Decide whether that one-line fix lands before this merges or as its own small piece
- Status: needs owner. Everything else is finished, green here and green on the build server

## Details

**Status: needs owner.** Every item of the goal is met and every gate is green, but the second (and last)
adversarial review found one real defect outside the three it was called to re-check. The finish rule says a
second round adds no task: the finding goes to the owner instead, with its fix. It is one line and one test.

### What was built

The engine now has the whole command path a multiplayer game uses, and every single-player run goes down it.

- **`Economicon.Net`:** a public `ITransport` carrying byte messages between numbered peers, and a loopback
  transport that connects any number of peers in one process with no thread of its own - a message arrives
  when its receiver polls. The message size limit and the inbox capacity are passed in. No static mutable
  state; two loopback transports in one process cannot see each other.
- **`Economicon.Session`:** a public `PlaySession` holding one world, its player slots and a turn delay k.
  Every command submitted gets its slot, the next sequence number for that slot and target tick T+k; it
  crosses the transport as bytes to the ordering peer, which gathers each tick's turn and sends it back; the
  world applies the turn through the command queue in `ApplyCommands`. The session reports the tick whose turn
  it is waiting on and never spins or blocks. Command and turn messages are read with the bounds-checked
  reader under a size limit and fuzzed with CsCheck (100,000+ cases in the slow tier).
- **The command log** (`commands.ecmd`): every command of every turn in applied order, rejected ones included,
  with tick, slot, sequence, type and payload bytes, written through the binary format with a version and a
  documented layout, a reader, and a writer that flushes in bounded pieces (1,000,000 commands never take the
  buffer past a fixed bound). A truncated or corrupted log is refused with the format exception.
- **Every run plays inside a session:** `econ run`, `econ sweep`, `econ diag` and `econ hash-trail` all build
  a one-player loopback session at k = 1, and each world's log lands in its run folder.
- **Scripted commands in the scenario file** (format version 2): slot, the tick it is submitted after, the
  type by `pack:name` and the payload in hex. Six read-time refusals at exit 2, and `report.json` plus
  `econ run --json` carry the commands submitted, applied and rejected for each slot with the rejected ones
  listed.
- **A synthetic four-slot scenario** (`scenarios/turn-order.json`) whose orders do not commute, so its claims
  pass only in (player slot, sequence) order, with one order its validation rejects.
- **TestMod scripts its own command** from two player slots through the public API alone, in its own
  `dispatch.json`. No engine file names TestMod.
- **A bench scenario** (`engine:core-load-in-session`) with a newly committed baseline for this PC.

### How to see it working

    pwsh -NoProfile -File scripts/check.ps1 -Full
    dotnet run --project src/Economicon.Cli -- run scenarios/turn-order.json --json
    dotnet run -c Release --project src/Economicon.Cli -- bench engine --json

The first is green. The second exits 0 with `"pass":true` and a `commands` section giving each of the four
slots its counts and listing the one rejected order; `runs/<id>/` holds `report.json` and `commands.ecmd`
beside it. The third lists `engine:core-load-in-session` with its number and its baseline.

### Speed and memory

On this PC in Release, playing `core-load` inside a session with the log recording costs **-13.6 to +21.0 µs**
on a 1.7 ms tick across fourteen quiet passes, against the 50 µs the goal allows - below what two medians of
one pass can tell apart here, and three of the fourteen measured it as faster than stepping the world
directly. **Bytes per tick: exactly 0**, on the tick thread and on all eight workers, with the log attached.
Three passes with 1, 43 and 18 hitches were the machine, not the work, and were re-measured quiet, as the
goal's rule requires. The budget was not tightened: what these numbers bound is the comparison's noise floor
(±21 µs), not the session's cost. One cost to know: each session now holds three buffers of about 160 KB
rather than 64 KB, about 500 KB of setup memory a session, which bought the guarantee below.

### The final review

**Round 2 verdict: FIX FIRST**, on the new finding alone. All three of round 1's findings are **genuinely
fixed**, each with a probe the old defect would have failed:

1. *A turn too big for one message wedged the session for good.* Round 2 re-derived the arithmetic, found the
   limits are inclusive, and drove the exact largest turn the engine's defaults can gather - 4,096 commands,
   65,536 payload bytes, 163,853 bytes on the wire, to the byte - which plays, reaches the world and leaves
   the session running. One command past the pile gives exactly one refusal, then the tick runs with what was
   kept and the session plays on. Turn delay 3 with a full pile: eight ticks, no refusal.
2. *A scenario with many orders in one tick crashed the run with a stack trace.* Eight probes, every one
   ending in exit 2 with a readable message and no run folder, or running cleanly - including 4,097 orders of
   one tick split and interleaved across the file, which is refused at the right entry, and 20,480 orders
   spread over five ticks, which runs.
3. *Nothing tested that file order decides an order's sequence number.* Round 2 re-ran the mutation and the
   new test is the only one in the suite that fails; its own mutation of the log writer is killed by three.

**No disagreement with either round.** Every finding of round 1 became a task (T11, T12, T13) and every one is
fixed; every note became a follow-up below.

**The new finding, which is what "needs owner" means here.** A scripted order with `"afterTick": 2147483647`
is accepted instead of refused, and then never submitted: the run exits 0 and reports `"pass":true` with one
fewer order than the file lists. `src/Economicon.Cli/ScenarioFile.Commands.cs:100` adds the turn delay to the
submit tick in `int`, so at `int.MaxValue` the sum wraps negative and passes the "past the run's ticks" test.
Its neighbour, 2147483646, is refused correctly. The fix is to widen that one sum to `long` plus one test
asserting exit 2 for that value; the same reader already counts payload bytes in `long` for exactly this
reason. It touches the goal's refusal clause at that clause's own boundary, which is why it is reported rather
than left as a follow-up.

### Assumptions made (reverse any of them)

- **A1** — Proof that needs this PC or the build server is recorded output, not a test: chose recording the
  command, the machine and the run link in progress.md.
- **A2** — The research spike's prototype: thrown away, only its numbers and its decision record kept.
- **A3** — The command log was built before run folders existed, so only its wiring waited on the run work.
- **A4** — The session's own proofs run on test-only worlds; the scenario-level proofs came with the runs.
- **A5** — A scripted order's payload is written in hex, the stopgap the goal allows, because no command type
  has a text form yet.
- **A6** — Four tasks waiting on another part of the same push is not an owner question.
- **A7** — An order given while the game waits on a turn lands in the next tick that can carry it, rather than
  being refused.
- **A8** — Two more things a peer may not send are refused: a turn listing one slot's commands out of sequence,
  and a command for a tick further ahead than the delay allows.
- **A9** — A world whose modules register no command type is played inside a session like any other; the
  session no longer refuses to be built for one.

### Decisions recorded

- `ITransport`'s shape and the loopback transport's: byte messages between numbered peers, delivered on poll
  into a caller's buffer, limits passed in (two options weighed, with sources on lockstep engines).
- The byte layout of a command message and of a turn message, read through the bounds-checked reader.
- An empty turn is sent as a message, confirmed by measurement; a tick is gated by its turn either way.
- The default message size limit and inbox capacity, and where the ordering peer lives.
- How the session says it is waiting on a turn.
- The command log's layout and file name, how its writer flushes, and that empty turns are not logged.
- The bench scenario's name and what it measures.
- `econ diag` and `econ hash-trail` are played inside a session too, not only `econ run` and `econ sweep`.
- How a host reads which orders a tick refused, and that bytes are an order's input.
- The scenario format's new fields and the six things a file is refused for.
- The report's command section and its default list limit.
- The four-slot module, its stores and its commands; a second scenario file of the mod's own.
- How a turn that does not fit one message stops being a wedge: the capacities are made consistent and a
  session that cannot send a full pile is refused when it is built (T11).
- Where a scenario tick with too many orders is refused: when the file is read, against the number one tick
  really carries (T12).

### Notes for review from the full check, with their reasons

Seven, the same seven this branch has carried throughout:

- *One test renamed* — `Run_OfAScenarioThatPasses_LeavesAFolderOfItsOwnHoldingTheReportAndTheLog` became
  `..._HoldingTheReportTheLogAndTheCommands`, because that is now what a passing run leaves. Its expectation
  changed only by gaining `commands.ecmd`, which is the one change the goal allows. No test was deleted,
  skipped or loosened, and no expected-output file changed.
- *Six declared public API files changed* (`Economicon.Core`, `Economicon.Net`, `Economicon.Persistence`,
  `Economicon.Session`, `Economicon.Sim`, `Economicon.Testing`) — each line is a type or member the goal's own
  acceptance asks to be declared: the transport and its loopback, the session with its state readings, the
  command log, a second byte-writer constructor a tick-path writer needs, and the world's command-type
  readings a log needs so it never writes a type key no reader could resolve. One line was *deleted*: the
  loopback's own message-limit default, whose doc comment carried the false claim behind round 1's first
  finding.

### Questions still parked

None. Nothing waits on an answer; the nine entries above are assumptions, not questions.

### Follow-ups

Carried for later goals, none of them reached by this goal's own use:

- Give command types a text form, so a scenario's payloads are readable by a person and not only by tools.
- A verb that reads a command log, and the log in the format list; `econ run` without `--json` says nothing
  about refused orders.
- A log is read from one span, so reading one holds the whole file; the replay work will want a fed reader.
- The "per tick" half of the per-tick order limit is not pinned by a test (round 2).
- The "no stack trace from a scenario file" promise rests on the read-time refusals being complete rather than
  on a catch; the new finding above is that kind of gap (round 2).
- The scenario reader does not bound one order's payload against the session's payload limit; engine command
  types save it today, a mod's variable-length payload would not be (round 2).
- The pile and the world's command queue are not checked against each other, and a turn lost to a full inbox
  is still a wait a session cannot leave. Both belong with the multi-peer work.
- The engine cannot be asked what message limit a tuned set of capacities needs; the number only comes out of
  the refusal (round 2).
- Two wall-clock tests inherited from earlier goals breach the fast tier's one second when the PC is loaded,
  and should be made to hold on a busy machine.
- The scenario format document names only one of the mod's two scenario files; a mod's scenario cannot yet be
  run from the shell; the four-slot scenario makes no claim about its own hash; a scenario cannot ask for a
  bigger order pile; and a leaked clock in the log would not be caught by the two-runs test.

### Gates

- `pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree: **GREEN in 736.0s** (build 44.9s, tests
  683.5s, guard scan 7.7s). The reviewer's own run of the same commit in its own worktree: **GREEN in 753.9s**.
- `../tradegame-game` on `main` at `89dfc51`, built against this worktree: **GREEN in 42.7s**, exit 0, and
  **no file in that repo changed**. It really was this engine: the game's copy of the core library is byte for
  byte this worktree's and differs from the main checkout's.
- CI at the branch head `066817d`: **all five jobs green** — Ubuntu, Windows, macOS, the ahead-of-time build
  and the hash comparison.
