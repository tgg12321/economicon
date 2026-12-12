# Multiplayer checks on one PC: several in-process peers over loopback, the checkpoint hash comparison, the session-start refusals, `econ run --peers`, the multi-peer CI job and `peers-load`

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-12, drafted by Claude under the owner's approval of 2026-12-12 (he reviews decisions after the fact), from the approved epic's Breakdown (child 6). The epic names no choice for this child for the owner in advance, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails only
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Multiplayer checks on one PC
**Summary:** Every test world also runs as 2 and as 4 players on one PC, each with its own copy of the world, and the copies are compared at every check. A copy that drifts is caught at the moment and place it went wrong, and a setup that could not stay in step is refused.
**You'll get:**
- Every test world checked as 2 and 4 players on Windows, Linux and Mac
- A drifting copy caught at the exact moment and place it went wrong
- Players with different mod versions refused, naming the mod
- Mods' own test worlds checked as several players too

## Why
Principle 6 asks that from M2 every sample scenario also runs as several in-process peers, so a change that
would block multiplayer fails at once instead of in a game years later. Design §8 describes lockstep: each peer
sends its commands for tick T+k, the host orders them into the turn and sends it to every peer, and peers
compare state hashes at checkpoints; it also lists the session-start refusals (tier A systems, a differing
module list). The epic's **Many peers** item asks for all of it, run on all three operating systems on every
push.

`m2-play-sessions` already built the pieces for one peer: `ITransport` and `LoopbackNetwork` (any number of
peers in one process, no thread of its own) in `Economicon.Net`, and `PlaySession`, `PlaySessionBuilder` (slot
count, turn delay k, the ordering peer) and the internal `OrderingPeer` in `Economicon.Session`. Every run
already plays as a one-player session at k = 1. Nothing yet runs several peers each with its own world,
compares their hashes, or refuses a session that cannot stay in step.

`m3-schema-session-checks` builds on this goal: its session-start fingerprint refusal sits beside this goal's
module-list refusal, and its sample content scenario must be picked up by this goal's CI job.

## Done when
No item here waits on work outside `main`: everything this goal uses is there (all of M1, `m2-binary-format`,
`m2-commands-events`, `m2-run-reports`, `m2-play-sessions`, `m2-snapshots` with the `autosave-load` scenario).
Scenario files later goals ship (the desync demo's three files from `m2-diff-bisect`, the sample content
scenario from `m3-schema-session-checks`) join the check by being shipped, with no change to this goal's work.
- [ ] **Several peers in one process.** A public call in `Economicon.Session` builds N peers over one loopback
      transport, each with its own world built from the same scenario and seed, with peer 0 ordering every
      turn and k passed in by the caller. Each peer submits the scenario's commands for the player slots it
      owns for tick T+k; peer 0 orders each turn by (player slot, sequence) and sends it to every peer; no
      peer simulates a tick before its turn arrives. Tests with k = 2 and N = 2 and 4 on `core-load`,
      `autosave-load` and `scenarios/turn-order.json` show every peer applying the same commands, rejected
      ones included, in the same order, and the scenario's assertions passing on every peer.
- [ ] **Hashes compared at every checkpoint.** At every checkpoint of the scenario all peers' state hashes are
      compared. A test that alters one value in one table store of one peer's world (and one that alters one
      entity component's value) makes the check fail at that checkpoint, naming the tick, the peer and the
      store by `pack:name`; peers that do not differ never report a mismatch.
- [ ] **Session-start refusals.** Before any tick is simulated:
      - a session whose world has a tier A system is refused with an error naming that system;
      - a peer whose module list differs is refused with an error naming the module and both versions (a
        module present on one peer and missing on another names the module and the one version);
      - each refusal is tested, and a session that passes both checks starts normally.
- [ ] **`econ run --peers N`.** `econ run <scenario> --peers N` runs the scenario as N in-process peers at
      k = 2 and exits 0 when every checkpoint agrees and the assertions pass, 1 on a hash mismatch or a failed
      assertion (naming tick, peer and store), 3 on a session-start refusal or engine error, 2 for an N below
      2 or above the limit the goal sets. `--json` prints the peer count, k, the number of checkpoints
      compared and their result, and any mismatch or refusal with its fields. The verb's entry in
      `econ help --json` lists the option. Without `--peers` `econ run` behaves as today.
- [ ] **The multi-peer CI job.** A new CI job runs every scenario file the repo ships under `scenarios/` as 2
      and as 4 peers with `econ run --peers` on Windows x64, Linux x64 and macOS ARM64 on every push. The job
      finds the files itself, so a scenario file added later joins with no change to the workflow; it fails
      if any run exits non-zero or if it finds no scenario file. The slow test tier runs the same set
      in-process, TestMod's scenarios included (see **A mod can use it**).
- [ ] **The `peers-load` budget.** `econ bench` has `peers-load` (see *Performance*). On the owner's PC in
      Release it exits 0 within budget, with a newly committed baseline for that PC; the numbers are in
      progress.md. Every per-tick path allocates exactly zero bytes after warm-up on the sim thread and the
      tick workers of every peer (allocation tests). The scenario joins the nightly CI benchmark job.
- [ ] **Peer messages are untrusted input.** Every message this goal adds that crosses the transport (for
      example a session-start message carrying the module list, or checkpoint hashes, if they travel as bytes)
      is read with the bounds-checked reader under a size limit; truncated, oversized and corrupted messages
      are refused with the format exception and never throw anything else; a CsCheck fuzz test of each runs
      100,000+ cases in the slow tier.
- [ ] **A mod can use it.** Tests run in-process with TestMod in the module catalog, through the public API
      alone, and show:
      - each of TestMod's shipped scenarios runs as 2 and as 4 peers with equal hashes at every checkpoint,
        its scripted commands from two player slots applied identically on every peer;
      - a peer whose catalog holds TestMod at another version is refused, naming TestMod and both versions.

      No engine file names TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job, the hash comparison job and the new multi-peer job.

## Scope
**In:**
- N in-process peers over `LoopbackNetwork`, each with its own world, peer 0 ordering turns for tick T+k.
- Player-slot ownership across peers, the checkpoint hash comparison and its mismatch report.
- The session-start refusals M2 can check: tier A systems and the module list (design §8).
- `econ run --peers N`, its `--json` output and its `econ help --json` entry.
- The multi-peer CI job; the in-process slow-tier run of every shipped scenario, TestMod's included.
- `peers-load` in `econ bench`, its first baseline and the nightly job.

**Out:**
- Network multiplayer: TCP, relays, join in progress, resync, encryption (epic *Out*).
- The content fingerprint at session start (`m3-schema-session-checks`); until M3 the module list with
  versions is the only thing compared.
- Replaying a recording as several peers. `m2-replays` lists it as this goal's, but the epic's Breakdown and
  *Done when* do not ask for it; it is a follow-up.
- Tier A worlds in a multi-peer session in any form other than refusal.
- Any change to `tradegame-game`.

## Decisions already made
- **Turns** (epic, Claude 2026-12-09, from design §8): peer 0 acts as the host; each peer sends commands for
  tick T+k; the host orders them into the turn and sends it to every peer; no peer simulates a tick before its
  turn arrives. k is passed in by whoever builds the session; the check runs with k = 2.
- **Order within a tick** is (player slot, sequence); an invalid command is a deterministic no-op plus a
  rejection event (epic, design §4.7).
- **Every world runs inside a session**; a world with tier A systems is refused for a multi-peer session
  (epic, principle 6, design §8).
- **Module versions match exactly** (`m2-run-reports`, Claude 2026-12-09): the same rule scenarios, replays
  and multi-peer sessions apply.
- **Code goes in `Economicon.Net` and `Economicon.Session`** (tier L); Net sets no tier (epic).
- **Anything a peer sends is untrusted input**: bounds-checked, size-limited, fuzzed (epic, design §8).
- **No new packages.** CsCheck is already a listed test tool.
- **CI time**: every shipped scenario × 2 and 4 peers × 3 operating systems; CI sizes stay small. Multi-peer
  runs in tests go in the slow tier. CI proves equality, not speed (epic).

## Approach
0. **Blocking rule.**
   - Everything this goal needs is on `main`, so no task waits.
   - A task that needs work another goal lands later merges `origin/main` first. A blocked task is not an owner
     question; the orchestrating session restarts the autopilot when the work lands.
1. **N peers in one process**: the public call, slot ownership, each peer's world, k = 2; the commands-equal
   test on the three scenarios.
2. **Checkpoint hash comparison**: the compare, the mismatch report naming tick, peer and store; the altered
   store and altered component tests.
3. **Session-start refusals**: tier A systems (with a tier A test assembly), the module list with both versions.
4. **Peer messages**: any new message's bounded reader and its fuzz test.
5. **`econ run --peers N`**: exit codes, `--json`, the help entry, golden files.
6. **The multi-peer CI job** and the slow-tier in-process run of every shipped scenario.
7. **TestMod**: its scenarios as 2 and 4 peers; another TestMod version refused.
8. **`peers-load`**: the bench scenario, the allocation tests, the first baseline, the nightly job.

About 8 tasks.

**Rejected:**
- **A fixed list of scenario files in the CI job.** Later goals ship scenarios the check must cover (the desync
  demo, the sample content scenario); a list would silently miss them.
- **One shared world stepped once for all peers.** Proves nothing about peers staying in step; each peer
  needs its own world.
- **Threads or real sockets per peer.** The loopback transport has no thread by design; real transports are
  out of M2.

## Performance
| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `peers-load`: `core-load` as 4 in-process peers, k = 2, one pool of 8 workers, 100 ticks | total time ≤ 1.1 × four solo worlds on the same pool; 0 bytes per tick on every peer's sim thread and tick workers after warm-up | the epic, provisional |

The budget is measured early (task 8 may run before the CI work if a miss would change the design). A met
budget stands and is tightened, never loosened; a miss is parked as an owner question with the numbers. The
first baseline for the owner's PC is committed; no existing baseline is re-recorded. Fast tests stay within the
gate's per-test limit; multi-peer runs go in the slow tier.

## Moddability
A scenario file names its modules by ID; a mod's scenarios run under the multi-peer check once its module is in
the catalog (epic *Moddability*). TestMod proves it in-process: its scenarios pass as several peers and a
version difference is refused by name. The multi-peer call is public, so a game or mod can build its own
in-process peers through the same API.

## Visibility
`econ run --peers N --json` prints the peer count, k, the checkpoints compared and their result, and any
mismatch (tick, peer, store by `pack:name`) or refusal (the system, or the module and both versions). Exit codes
follow design §9. The option is listed in `econ help --json`.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- how player slots map to peers when a scenario has more slots than peers (for example slot s on peer
  s mod N), so that every peer submits only its own slots' commands;
- whether checkpoint hashes cross the transport as messages or are read from each peer's world in-process,
  within design §8 and the fuzz item;
- where the module-list check runs (for example a session-start message to peer 0), placed so a later content
  fingerprint check can sit beside it with no second refusal for one difference;
- how a system's tier is read at run time (the assembly's tier stamp, or what `econ info` already uses);
- the largest N `--peers` accepts, the exit code of a refusal within design §9, and `--json` field names;
- what a session does when a turn cannot arrive (a full inbox, the `m2-play-sessions` follow-up), if the
  goal's runs reach it;
- internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check (a scenario left out of the multi-peer job, a CI step allowed to fail);
- any departure from the design, such as a peer that simulates before its turn arrives.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the multi-peer call and its result in `Economicon.Session`, and any
  transport member added to `Economicon.Net`.
- `benchmarks/baselines.jsonl`: the first baseline of `peers-load` for the owner's PC only.
- `.verified.*` golden files for `econ run --peers --json` and the `econ help --json` listing.
- `.github/workflows/ci.yml` and `nightly.yml`: the new multi-peer job and `peers-load` in the nightly job. No
  existing step is removed or allowed to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1 (`core-load`, table stores and hashing, jobs, the bench harness from
  `m1-acceptance`), `m2-binary-format`, `m2-commands-events`, `m2-run-reports`, `m2-play-sessions` (transport,
  loopback, play session, ordering peer, `scenarios/turn-order.json`) and `m2-snapshots` (`autosave-load`).
- **Not on `main`, not needed:** `m2-replays` and `m2-diff-bisect`. Their scenario files join the CI job when
  they ship.
- **Waiting on this goal:**
  - `m3-schema-session-checks`' session-start fingerprint refusal and its sample content scenario as 2 and 4
    peers in CI;
  - `m2-tooling-acceptance`.

## Risks and unknowns
- **A turn that never arrives.** `m2-play-sessions` left "a turn lost to a full inbox is still a wait a session
  cannot leave" for this goal. Four peers fill inboxes faster; if a shipped scenario reaches it, it is fixed here
  (the session fails naming the peer and tick instead of waiting), with a test.
- **CI time grows with every scenario shipped.** Each file runs 6 times per push. The job reports each run's
  time; if it grows past minutes the sizes, not the coverage, are reduced.
- **A tier A system to refuse.** The engine's samples are all tier L; the refusal test needs a test assembly
  stamped tier A, built under that tier's analyzer rules.
- **The 1.1 × budget** leaves little room for per-peer overhead on one pool of 8 workers; the bench reports the
  solo and multi-peer times so a miss shows where.
- **Context size.** Plan the peers, the comparison, the refusals, the verb and the CI job as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- run scenarios/turn-order.json --peers 4 --json`: exit code 0,
   4 peers, every checkpoint equal.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with `peers-load` listed with its two times, their ratio (1.1 or under), its baseline and its bytes
   per tick (0).
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job, the hash comparison and the new
   multi-peer job, all green.
