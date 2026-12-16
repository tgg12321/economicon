# Claude at the controls: `econ serve` hosts the local control API on a paused world, and `econ call` drives it

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-15 with the owner
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Claude drives a running world
**Summary:** You or Claude can start a world that waits, paused, for instructions, then step it, look inside it, change settings and send orders from any terminal. Only programs on this PC that know that run's secret code can connect.
**You'll get:**
- A world Claude can step, inspect and change while it runs
- One command to talk to it, with answers you can read
- Repeatable sessions: the same requests always give the same world
- Nothing reachable from outside this PC

## Why
Earlier M2 children added commands, snapshots, state queries, field images and watches, but each works only on
a run that has finished or been saved: nothing lets an agent work a world while it runs. Design §9 (*Live
control*, `econ serve`) and the M2 acceptance line ("Claude can step a headless world, query it and get a field
image") ask for exactly that. This goal adds `econ serve` as the first host of the control API and `econ call`
as its client (epic Breakdown child 13).

## Done when
- [ ] **Claude at the controls.** A test (debug checks on) drives `econ serve` only through `econ call`, as
      the epic's item describes: start a sample scenario; step 1 tick; run to tick 100; query a table store and
      an entity as JSON (default page, total, next page); get a field image of a grid store as a PNG whose
      pixels match the store's values under the documented colour mapping; watch one entity's field and, in a
      later `econ call`, see its next change with tick and system; set a tunable and submit a command and see
      both take effect on the next tick; take a snapshot and query it with `econ inspect`, getting the same
      JSON as the live query at that tick.
- [ ] **Starts paused.** After `econ serve` starts, the world stays at tick 0 until a step or run-to request
      (a test reads the tick after a wait). Two sessions sending the same request sequence end with the same
      state hash.
- [ ] **Several clients.** Two clients connected at once send interleaved requests; each gets its own correct
      responses; requests execute one at a time in arrival order, and the final state hash equals the same
      requests sent in that order by one client.
- [ ] **Locked down.** A request with a missing or wrong token is refused and changes nothing. The listener
      binds only to loopback, or to a named pipe limited to the current user (on an OS where that cannot be
      done, loopback only, with the reason recorded). Nothing listens unless a host starts it. An oversized or
      malformed request is refused without a crash, and a fuzz run of the request parser finds no crash.
- [ ] **Replays stay true.** Tunable changes and commands sent over the API are in the run's command log, and
      `econ replay` of that run gives the same state hash.
- [ ] **Mods.** `testmods/TestMod`'s tunable is set through `econ call` and takes effect on the next tick.
- [ ] **Speed.** `core-load` under `econ serve` with no client connected stays within the M1 regression budget
      with zero allocations per tick; a `step` request's round trip, excluding the tick, has a median ≤ 5 ms
      over 1,000 requests (99th percentile and maximum reported).
- [ ] **Visible.** `econ help --json` lists `serve` and `call`; `econ call` lists every method it supports.

## Scope
**In:** the listener in `Economicon.Net` (loopback socket and a named pipe limited to the current user); the
JSON-RPC request parser in `Economicon.Session` (size-limited, fuzzed, token checked on every request);
`econ serve` (makes the token, runs the world on a background worker, starts paused, accepts any number of
clients); `econ call`; methods step, run to tick, query, watch, field image, snapshot, set tunable, submit
command, list methods, stop; the serve budget; TestMod's tunable set over the API.
**Out (possible later goals):** a Claude tool add-on (MCP server) over the same API; a world that runs on its
own at a set speed; the game's `--control` flag (attaching to the build the owner plays); screenshots, the UI
tree and UI input (M4/M5); connections from other machines; saving and loading through the API (`m2-saves`);
request history or undo; mods adding their own API methods.

## Decisions already made
- **JSON-RPC over loopback or a named pipe only, off by default, a per-run token** (design §9; the epic's
  *Decisions already made*). Built on System.Text.Json; no outside library.
- **Placement** (epic): the listener lives in `Economicon.Net`; request parsing and methods live in
  `Economicon.Session` and run on the host's thread between ticks; the host makes the token.
- **One mutation path** (principle 5): set tunable and submit command go through the command path, so replays
  stay faithful.
- **Paused start** (owner, 2026-12-15): the world advances only on step or run-to.
- **Any number of clients, one request at a time in arrival order** (owner, 2026-12-15).
- **`econ call` is the client** (owner, 2026-12-15); an MCP add-on is a possible later goal.
- **Watches belong to the world, not the connection**, so separate `econ call`s can set a watch and read it.
- **API requests are untrusted input** (epic): size-limited and refused cleanly when bad.

## Approach
- **Discovery:** `econ serve` writes a connection file (address and token) into the run folder, readable only
  by the current user; `econ call` uses the newest running world or one named by run folder. Rejected: passing
  the token on every command line (clumsy, lands in shell history); a fixed well-known address (two worlds
  collide, anything on the PC can find it).
- **Order:** request parser and security tests first, then the methods, then `econ call`, then the speed
  checks.

## Performance
`core-load` under `econ serve` with no client: within the M1 regression budget, zero allocations per tick
(the listener adds no per-tick work). One `step` round trip excluding the tick: median ≤ 5 ms over 1,000
requests, 99th percentile and maximum reported (epic Performance row 13, provisional). Proved by the *Speed*
item, measured in the engine suite.

## Moddability
A mod's tunables and command types are reached through the API by their usual namespaced IDs, with no extra
registration. `testmods/TestMod`'s tunable proves it (the *Mods* item). Mods adding API methods is out of scope.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** JSON-RPC method names and message shapes, the connection
file's format and location, socket and named-pipe access settings per OS, request size limits, token
generation and constant-time comparison, the fuzzing method, how the background worker hands requests to the
host thread, file layout, test structure.
**Owner decides (park in questions.md):** the guardrails only: loosening the budget, new packages, process
files, weakened checks, departures from the design.

## Risks and unknowns
- Limiting a named pipe to the current user on Windows, Linux and macOS, constant-time token checks and
  fuzzing the parser need research and tests: the first task. Fallback where a pipe cannot be limited:
  loopback only on that OS, reason recorded.
- The 5 ms round trip on a busy PC: measure under the agent job; a miss is re-measured on a quieter PC before
  it counts (epic rule).

## How the owner will check it
The owner does not run commands himself. At finish, the finishing session runs, and records in summary.md
under Details with their output: `econ serve` on a sample scenario; `econ call step`, `run-to 100`, a store
query and a field image (the PNG attached to the run folder and linked); a call with a wrong token (refused);
`econ call stop`. The owner reads that record and the adversary's verdict on the phone board.
