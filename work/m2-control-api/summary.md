# Claude drives a running world

## For the owner
**What changed for you:**
- Claude can start a world, drive it and look inside while it runs
- It stays off until you ask for it, and only your own machine can reach it
- Pictures, saves and exact numbers come back from a world as it runs

**Before you merge:**
- Decide if the save-reading speed check should stop failing on a busy PC

## Details

### What was built

A control API for a running world, off unless asked for. `econ serve <scenario>` builds the scenario's world
exactly as `econ run` does, then hosts it **paused** at tick 0 instead of running its ticks: a listener on a
Windows named pipe (`PipeOptions.CurrentUserOnly`, the current user the only rule in its access list) or, on
Linux and macOS, a loopback socket the OS picks a port for. It publishes `control.json` in the run folder with
the address and a 32-byte per-run token, and withdraws that file as the run ends. Every request carries the
token in its header and is compared with `FixedTimeEquals`; a request without it is refused `-32001` before any
of its JSON is parsed.

`econ call <method>` is the client. Twelve methods are served: `host:stop`, `world:field-image`, `world:query`,
`world:run-to`, `world:set-tunable`, `world:snapshot`, `world:state-hash`, `world:step`, `world:submit-command`,
`world:tick`, `world:watch`, `world:watched`. Requests are JSON-RPC 2.0 over a `Content-Length` header block
(limits: 256 header bytes, 65,536 content bytes, JSON 16 deep), served one at a time in arrival order on the
host thread, so a drive over the API produces the same state hash and the same replay as `econ run`. Orders and
tunable sets go down the run's own command path, so they are recorded in `commands.ecmd` and replay. Several
clients may be connected at once; each gets its own connection and its answers in order.

Cost on this PC: a step round trip of 162,815 ns with the tick (803 ns) taken out, against a 5,000,000 ns
budget, and zero bytes allocated per tick with no client attached.

### Seeing it work

The finishing session drove a real `econ serve` on `scenarios/autosave-load.json` from separate `econ call`
processes (output verbatim):

```
$ econ serve scenarios/autosave-load.json --runs <runs>
Serving 'engine:autosave-load' at pipe://economicon-20261215-231944-01da16
Run 20261215-231944-01da16 at ...\runs\20261215-231944-01da16

$ econ call world:tick
{"jsonrpc":"2.0","id":1,"result":{"tick":0}}

$ econ call world:step
{"jsonrpc":"2.0","id":1,"result":{"tick":1}}

$ econ call world:run-to --tick 100
{"jsonrpc":"2.0","id":1,"result":{"tick":100}}

$ econ call world:query --query engine:autosave-grid --limit 3
{"jsonrpc":"2.0","id":1,"result":{"tick":100,"state":{"query":"engine:autosave-grid","shape":"store",
 "store":"engine:autosave-grid","columns":["long","long","long","long"],"total":1000000,"from":0,
 "rows":[[0,1,2,3],[7,8,9,10],[14,15,16,17]],"next":3}}}

$ econ call world:field-image --store engine:autosave-grid --column 0
{"jsonrpc":"2.0","id":1,"result":{"tick":100,"path":"...\\field-1-engine-autosave-grid-0-tick100.png",
 "bytes":9614,"image":{"store":"engine:autosave-grid","column":0,"width":1000,"height":1000,
 "elementType":"long","minimum":0,"maximum":6999993,"mapping":"viridis-9", ...}}}

$ econ call world:tick                      # control.json's token tampered with
{"jsonrpc":"2.0","id":null,"error":{"code":-32001,"message":"the request carried no token, or not this run's token."}}
The world refused the request (-32001): the request carried no token, or not this run's token.
exit 3

$ econ call world:run-to --tick 200
{"jsonrpc":"2.0","id":1,"result":{"tick":200}}

$ econ call host:stop
{"jsonrpc":"2.0","id":1,"result":{"tick":200}}
exit 0

serve: Served 'engine:autosave-load' to tick 200. Pass.
report.json: pass true, all four of the scenario's assertions held at tick 199
run folder: commands.ecmd, field-1-engine-autosave-grid-0-tick100.png, log.jsonl, replay.erpl, report.json
            (control.json withdrawn with the run)
```

The field image that drive produced is attached to this goal folder:
[field-image-autosave-grid-tick100.png](field-image-autosave-grid-tick100.png) (1000x1000, 9,614 bytes).

To repeat it: `dotnet run --project src/Economicon.Cli -- serve scenarios/autosave-load.json` in one shell,
`dotnet run --project src/Economicon.Cli -- call <method> [args]` in another; `econ call` with no method lists
all twelve with their arguments, and `econ help --json` documents both verbs and their exit codes. A run must
be advanced to the tick *after* a scenario's last claim (here 200) for its claims to be judged — a claim pinned
to tick 199 is judged by the advance that leaves the world at 200, as in `econ run`.

### Adversary review

**Round 1 (commit `a0ecf057`): FIX FIRST** — five findings plus two CI-only failures, all accepted, no
disagreements; they became tasks T10-T16 and all seven now pass. **Round 2 (commit `34c3fe9f`): SHIP** — no
findings. Every round-1 fix was confirmed with a revert probe that goes red when the fix is removed (the
baseline-loop `continue`, the verb-list order, the patient connection-file withdrawal, the header-limit
off-by-one, the socket drain, Nagle off on both ends, `CurrentUserOnly`'s single access rule, and the client's
share mode). Its weakening sweep of `a0ecf057..HEAD` found nothing suppressed, skipped, removed or loosened.
No disagreements in either round.

### Assumptions made (questions.md, any of them reversible)

- **A1** How a request is framed, and where the token travels: a `Content-Length` + `Token` header block, blank line, then content.
- **A2** Whether the host reads on after a refusal: it answers the refusal (`"id": null` when no id was read) and closes; a client reconnects.
- **A3** Which of JSON-RPC 2.0 is served: one request object per frame, never a batch or a notification; `jsonrpc`, `method` and `id` required.
- **A4** How big and how deep a request may be: 65,536 content bytes, 256 header bytes, JSON nested at most 16 deep.
- **A5** What happens when a method throws: answered `-32603` with the exception's message, and the client stays connected.
- **A6** Which world `econ call` finds with no run named: the newest run folder holding a connection file; `--run` picks exactly.
- **A7** Where an unknown method is refused: against the client's own list before anything connects, exit 2, naming the methods there are.
- **A8** A missing or wrong-kind argument: answered like any other failure, with a message naming the argument, rather than a new error code.
- **A9** How a tunable's value travels: the whole number the tunable stores, with the request naming the kind (`whole` or `rate`).
- **A10** Which player slot an order comes from: the first one, named in the answer beside the sequence number.
- **A11** What the round-trip measurement covers: the client's clock around send-then-receive, with the tick taken out by the host's own measurement.
- **A12** Reading state and watching a field: three methods (`world:query`, `world:watch`, `world:watched`), not one request with a flag.
- **A13** How watched changes are numbered: from the world's first change, with `from` and `limit` optional.
- **A14** How the limits fuzz test proves its reach: it asserts coverage of both edges on every run (300 cases fast, 5,000 slow) instead of pinning a seed.

### Decisions (progress.md, with sources and measurements)

- How a local listener is limited to the current user on each OS (T1): a `CurrentUserOnly` named pipe on Windows, a loopback socket on Linux and macOS, because .NET through 10 does not chmod the Unix socket file.
- How a request is framed on the stream (T2): the header block, so an oversized request is refused before it is read and an agent can hand-write one.
- How the connection file is published and read (T3): written to a temporary name and renamed into place, with a reader that waits out the rename and unlink moments (measured: 2,267 of 20,000 reads hit that moment).
- Whether the state hash is its own method (T3): its own method, because hashing walks every store and a step must stay cheap.
- What the round trip's clock covers and how the tick is taken out (T7): the client's clock, the tick taken out by the host's own `tickTimes`; the tick is a thousandth of the round trip.
- How patient the withdrawal is (T11): one second, separate from the read side, because the serve has nothing left to do but exit.
- Why a step round trip cost 84 ms on ubuntu and 10.6 ms on macOS against 0.17 ms here (T14): Nagle's algorithm on the loopback socket on Linux, and on macOS the loaded runner rather than the control path (101,792 ns when the same test ran alone in the same job).
- How a client stops blocking the withdrawal (T16): the client shares the file's deletion, rather than the serve holding it `DeleteOnClose` (which would refuse `cat` and `Get-Content` the file).

### Notes for review (not failures), with their reasons

- `src/Economicon.Net/PublicAPI.Unshipped.txt` — declares the control listener's and `ControlListener.Drain`'s public surface (T1, T13); a new public type must be declared there.
- `src/Economicon.Session/PublicAPI.Unshipped.txt` — declares the request parser, the refusal and `PlaySession.Submit`'s new overload (T2, T7).
- `.github/workflows/ci.yml` — one step that runs the round-trip test again with its output turned on, because the gate judges the budget but reports a passing test's numbers nowhere and the goal asks for the 99th percentile and maximum on all three platforms. It only prints; the gate still fails the job on the budget.

### Questions still parked

None. Q1 (merge the looking-inside work first) was answered and resolved: `m2-queries-watches` is on `main`
and `main` is merged into this branch.

### Follow-ups (not tasks)

- That `SnapshotQueryCostTests` budget (`m2-queries-watches` code already on `main`) is on the *slowest* of the measured queries, so the gate's own parallel tests can push it over on a shared PC; it wants judging on something load cannot stretch. **This is the one thing for the owner to decide.**
- `world:run-to` with a far tick holds the host thread for the whole range and `host:stop` queues behind it; worth a bound or a cancellable loop.
- Per-request allocation with a client attached is unmeasured; only a tick with no client is proved zero.
- A Windows named pipe is reachable over SMB by the same user from another machine: `CurrentUserOnly` restricts the SID, not the transport. Untested against a same-user remote open.
- The method list lives in the client (A7); once a mod can register a control method it must come from the served world (`host:methods`). No mod can add one today, so nothing is unreachable.
- Argument faults come back as `-32603` (A8), so a client tells a bad argument from a host fault by the message, not the code.
- `world:set-tunable` on a world with no tunables answers "...: it has ." — an empty list renders as the empty string. Wording only.
- `ControlListener.Drain`'s call site has no deterministic Windows test (a Windows pipe keeps its buffer through a close); Linux and macOS CI cover it.
- The client reads a response header one byte at a time, and both ends frame a message as two writes. Tens of microseconds against a 5 ms budget; obvious wins if it ever gets tight.
- A run's report shows `"watches": null` for watches set over the API (it counts the scenario file's own); `world:watched` is how a client reads them.
- `world:field-image` draws the world as it stands and uses the rasterizer's default mapping; `world:snapshot` always writes a file.
- `NoTestFileButTheSampleDataPacksOwn_NamesOne` sits right at the 3 s fast-tier cap on a loaded PC (sample-pack I/O, nothing this goal reaches).
- The fast tier's 3 s per-test cap does not survive two agent sessions testing on this PC at once, which is now normal.

### Fixed after the review, at the finish

The fast gate went red on `ServeCommandTests.Serve_WritesAConnectionFileNamingTheAddressItListensOnAndThisRunsToken`
with `control.json ... is being used by another process` — the T3 race on the read side: the test harness took
`File.Exists` for "a client can read the connection file", so a loaded gate let it read the file in the moment
the publishing rename takes. `Serving.TheServedFolderIn` now waits for a file that *opens*, as a client does.
Test harness only; no production code and no test's claim changed. Fast gate green (31.8s), and CI on that
commit (`08396d11`, run 49678853047) green on every job again, `compare-trails` included.

### The check

**CI on the branch head (`90c42302`, run 49671997948): green on every job** — `native-aot`, the full gate on
windows-latest, ubuntu-latest and macos-latest, and `compare-trails`, which compares the four platforms' run
trails and so proves the same world gives the same result on every machine.

**The local full gate at `34c3fe9f`: `RED in 833.1s` on one test** —
`SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`
(108.3 ms against a 100 ms budget). That is `m2-queries-watches` code already on `main`, not this goal's; it
passes alone in Release (396 ms) and passed CI's full gate on all three platforms for this branch. Not touched,
because a budget is the owner's. It is the follow-up listed first above.

All 16 tasks in plan.json pass.
