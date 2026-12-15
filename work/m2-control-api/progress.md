# Progress

## 2026-12-15 - Planned 9 tasks
Planned `work/m2-control-api/plan.json` from goal.md: 8 outcomes copied verbatim from *Done when*, 9 tasks.

Nine rather than the usual six to eight because the goal's headline item is one end-to-end drive of a served
world through `econ call` alone, which needs every method in scope; it is a session of its own (T9) rather than
folded into the task that finishes last. Two of its methods (query, watch) and its `econ inspect` cross-check
wait on `m2-queries-watches` reaching `main`, so they are their own task (T8) instead of being spread through
T5 and T6 where a block would stall unrelated work.

**Order** follows goal.md's *Approach* (parser and security first, then the methods, then `econ call`, then the
speed checks), with one change: `econ call` comes before the methods (T4 before T5-T8), because every method's
acceptance is written as an `econ call` request and the client is what proves it without a bespoke test harness.

**Risks first.** *Risks and unknowns* names per-OS access limits, constant-time token checks and fuzzing. T1
researches and proves the access limits (its first criterion is the decision record), and T2 covers the token
comparison and the fuzz run; both come before any method exists. The 5 ms round trip is measured in T7 under
the agent job, with the epic's quieter-PC rule available if it misses.

**What already exists on `main`**, so no task rebuilds it: `ScenarioRun` (`src/Economicon.Cli/ScenarioRun.cs:20`)
hosts a world with `AdvanceTick`, `World` and `PlaySession`; `RunFolder` makes the per-run folder the connection
file goes in; `PlaySession.Submit` is the one mutation path for commands and `engine:set-tunable`
(`src/Economicon.Sim/SetTunable.cs`, keyed by `new NamespacedId(id).Key`); `GridStoreImage` and
`FieldRasterizer` draw a grid store's column to a PNG with its scale; `WorldSnapshot` and `econ replay` are
there; `Economicon.Net` sets no sim tier, so the listener's threads and sockets are legal there, while
`Economicon.Session` is tier L (`Stopwatch` and `Console` banned), so the round-trip clock in T7 lives outside
it. The fuzz tests in `tests/Economicon.Content.Tests/*FuzzTests.cs` are the in-repo pattern T2 follows, so no
new package.

**Parked:** Q1 (T8, T9) - `m2-queries-watches` is not on `main`, so state queries, watches and `econ inspect`
are not available to this branch. T1-T7 are unblocked and cover the other six *Done when* items.

**Files tasks will change that `check.ps1` notes for review:** `PublicAPI.Unshipped.txt` in `Economicon.Net`
(T1) and `Economicon.Session` (T2) for the listener and parser surfaces, and the bench baselines file in T7 for
the new `core-load` under `econ serve` scenario's first baseline. Each gets its one-line reason in progress.md.

## 2026-12-15 - T1: the listener, limited to the current user

`ControlListener` (`src/Economicon.Net/ControlListener.cs`) is the address the control API answers on. `Start`
opens a named pipe on Windows and a loopback socket on every other OS; `Endpoint` reads back as
`pipe://<name>` or `tcp://127.0.0.1:<port>`; `LimitedToCurrentUser` says whether the endpoint's own access
rules do the limiting, and `AccessRuleIdentities` lists who they name. `AcceptAsync` gives one `Stream` per
client, which the caller owns. `Dispose` gives the address back. Nothing listens before `Start`.

**Evidence:** `GREEN in 67.5s` (build 23.7s, fast tests 40.0s, guard scan 3.7s). The nine tests in
`tests/Economicon.Net.Tests/ControlListenerTests.cs` run in 1.9s; one per acceptance item:
`Start_BindsAnEndpointNoOtherMachineCanReach` and
`StartOnLoopback_BindsALoopbackAddressAndReportsItIsNotLimitedToTheCurrentUser` read the bound endpoint back
from the OS (item 2); `Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly`
reads the pipe's access rules back and finds exactly one, naming `WindowsIdentity.GetCurrent().Name` - no
SYSTEM and no Administrators ACE (item 3); `Connect_BeforeAHostStartsAListener_Fails` and
`Start_AfterAListenerOfTheSameNameWasClosed_TakesTheSameEndpointAndServesAgain` cover item 4.

**Looked at it, not only the tests:** `econ serve` arrives in T3, so a throwaway console app referencing only
the built `Economicon.Net.dll` (outside the assembly, so without the test project's `InternalsVisibleTo`)
started a listener, printed `endpoint: pipe://economicon-look`, `limitedToCurrentUser: True`,
`accessRuleIdentities: [DESKTOP-IG3NH9D\Trenton]`, and carried three bytes from a client. That also confirms
the declared public surface is enough to use the listener from another assembly. T3 adds the `econ` verb and
the JSON view of the same facts.

### Decision: how a local listener is limited to the current user on each OS (T1, 2026-12-15)
**Question:** can the endpoint itself admit the current user and nobody else on Windows, Linux and macOS, or
does some OS need the loopback-only fallback the goal's *Risks and unknowns* names?
**Options:** (a) a named pipe with `PipeOptions.CurrentUserOnly` everywhere. On Windows that flag makes .NET
build a security descriptor "assigned to the current Windows user as its only owner with full control of the
pipe", so no `NamedPipeServerStreamAcl` and no extra package is needed to create one - and
`System.IO.Pipes.AccessControl.dll` is already in the shared framework (checked under
`C:\Program Files\dotnet\shared\Microsoft.NETCore.App\10.*`), so reading the rules back needs no package
either. On Linux and macOS a named pipe is a Unix-domain socket, and through .NET 10 "the socket file ... was
created with whatever permissions the process umask allowed (commonly 0644 or 0755)" and "specifying
PipeOptions.CurrentUserOnly didn't change the on-disk file mode"; .NET 11 is the release that chmods it to
0600 after bind. (b) a loopback socket on a port the OS picks: no per-user rules at all, but no address
another machine can reach either.
**Sources:** https://learn.microsoft.com/en-us/dotnet/api/system.io.pipes.pipeoptions,
https://learn.microsoft.com/en-us/dotnet/api/system.io.pipes.namedpipeserverstreamacl.create,
https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/11/namedpipeserverstream-unix-permissions,
https://source.dot.net/System.IO.Pipes/System/IO/Pipes/NamedPipeServerStream.Unix.cs.html, plus the passing
test named above as the measurement that Windows really yields exactly one rule.
**Chosen:** (a) on Windows, (b) on Linux and macOS, which is the fallback the goal names. Recorded for whoever
reads this later: .NET on Unix does check the connecting peer's uid against the server's at accept and throws
`UnauthorizedAccessException` on a mismatch, which is arguably stronger than loopback; the goal's acceptance
asks for loopback-only there, the per-run token (T2) is the real authenticator on every OS, and moving Unix to
a pipe later is a change inside `Start` alone.

**Routine choices:** byte mode over message mode, because a Unix-domain socket carries no message boundaries,
so T2's parser frames its own requests and both OSes take one path. One waiting pipe instance at a time with
`MaxAllowedServerInstances`, so the name exists from `Start` with no cap over the host's life; a client
arriving between instances gets "pipe busy" and retries, which is what `NamedPipeClientStream.ConnectAsync`
already does. `AcceptAsync` therefore serves one waiting client at a time, which is what T3 needs anyway
(requests are served one at a time in arrival order); its doc comment says so.

**Notes for review:** `src/Economicon.Net/PublicAPI.Unshipped.txt` declares `ControlListener`'s public surface,
which is this task's own fifth acceptance item.

**Follow-ups (not tasks):**
- `src/Economicon.Net/Economicon.Net.csproj` gained `InternalsVisibleTo` for the test project, because the
  loopback path is taken on Linux and macOS only and a test on Windows reaches it through
  `StartOnLoopback`. The repo already does this for Cli, Content, Core, Platform, Render and Sim.
- The fast gate went red four times with a different pre-existing test each time, at 3.1s to 6.5s against the
  3s per-test limit (`On_ASmallTarget_ReportsWithEachCheckTheSha256OfThePixelsItReadBack`,
  `Load_AFontFileTheRasterizerRejects_...`, `HoldingTheBoundKey_SubmitsNoMoreCommands_...`,
  `UseCamera_FrameAfterFrameWithACameraThatMoves_AllocatesNothing`,
  `Draw_AFontAModReplaces_...`), none of them touched by this branch and each tens of milliseconds when run
  alone (57ms, 65ms). The cause was another goal's session running its own tests in the
  `economicon--m2-queries-watches` worktree on the same machine (one testhost at 2767s of CPU over 11 minutes);
  the gate came back `GREEN in 42.3s` the moment that run finished, with no code change. So the 3s per-test
  limit does not survive two agent sessions testing at once, which is now normal. Worth deciding later whether
  the limit should be measured per machine-load or the sessions should hold a lock while testing; not changed
  here, since loosening a check is the owner's call.
- Two hosts can `Start` the same pipe name at once without either failing, because the pipe is opened with
  `MaxAllowedServerInstances` (needed so the name keeps existing while an accepted client is still held), and
  clients would then reach whichever instance Windows hands them. Nothing in the repo reaches this: T3 gives
  each run its own name and the per-run token refuses a client that reaches the wrong host. T3 should keep the
  name per run (the run folder's id) rather than a fixed one.
- A scratch folder `tmp/t1-look` (gitignored) holds the throwaway console app; a safety check blocked deleting
  it from this session.

## 2026-12-15 - T2: the parser, the token check and the dispatch

A client's bytes become a request, or a refusal, in `src/Economicon.Session/`:

- `ControlRequestReader.cs` frames and admits (`TryRead`, `Refusal`, `ContentByteLimit` = 65,536,
  `HeaderByteLimit` = 256); `ControlRequestReader.Json.cs` reads the JSON-RPC 2.0 content of a request that
  got past both. The two files are one `partial` class, split when the guard scan called the single file too
  long (499 lines against the 400 limit): framing is about how much to read and from whom, the JSON half about
  what the content says, which are the two different things a malformed request can be wrong about.
- `ControlRequest.cs` is what a well-formed request became: method, id and arguments as ranges into the
  reader's own buffer, so nothing is copied per request. `ControlRefusal.cs` is the error a refused one
  becomes, with the JSON-RPC codes and `Unauthorized` = -32001.
- `ControlMethod.cs` is the one seam a host registers behaviour through: `(in ControlRequest, Utf8JsonWriter)`.
- `ControlConnection.cs` serves one client: read, run the named method, write a response carrying the
  request's own id, repeat; a method that throws becomes -32603 and the connection goes on; a refusal is
  answered with `"id": null` and ends the connection.

**Evidence:** `GREEN in 63.7s` (build 20.3s, fast tests 39.6s, guard scan 3.5s). 54 tests under
`tests/Economicon.Session.Tests` named `Control*`: `ControlRequestReaderTests` (42) covers the acceptance
items on framing, the token, the byte limit and malformed input; `ControlConnectionTests` (10) covers the id,
the arguments, arrival order, an unknown method, a throwing method, and that a wrong token leaves `world.Tick`
and `StateHashNow()` untouched while the right one advances the world;
`ControlRequestFuzzTests.Serve_RandomWholeAndLyingRequests_AnswersOrRefusesEachWithoutCrashing` is the fuzz
run. `tests/Economicon.Quality.Tests/ConstantTimeControlTokenTests` (5) is the constant-time half of item 3.

### Decision: how a request is framed on the stream (T2, 2026-12-15)
**Question:** how does a reader know where one request ends and the next begins, given that the transport is a
byte stream (T1 chose byte mode so a pipe and a Unix socket take one path) and that an oversized request must
be refused without reading the rest of it?
**Options:** (a) LSP-style ASCII headers: `Content-Length: <n>`, a carriage return and newline, a blank line,
then the UTF-8 content. StreamJsonRpc's default handler is exactly this, and its own header parsing caps the
header text and returns "null" at a clean end of stream rather than throwing, which is the behaviour this
reader copies. The length arrives before the content, so a `Content-Length` over the limit is refused after
257 bytes. ASCII headers also mean an agent can hand-write a request into a pipe, which the visibility rule
asks for. (b) a 32-bit length prefix: smallest and simplest to parse, but nothing in the ecosystem speaks it,
and it cannot be typed by hand or read in a log. (c) newline-delimited JSON: no length at all, so an oversized
request can only be refused by reading until the newline, which is what item 3 forbids, and a newline inside a
string has to be escaped by every client.
**Sources:** https://microsoft.github.io/language-server-protocol/specifications/lsp/3.17/specification/
(base protocol: the header part is ASCII, the content part UTF-8, `Content-Length` is required and the
specification sets no maximum, which is why the limits here are this engine's),
https://microsoft.github.io/vs-streamjsonrpc/docs/extensibility.html and
https://raw.githubusercontent.com/microsoft/vs-streamjsonrpc/main/src/StreamJsonRpc/HeaderDelimitedMessageHandler.cs
(the default `HeaderDelimitedMessageHandler`, its header buffer cap and its clean-end-of-stream behaviour),
https://www.jsonrpc.org/specification (sections 4 and 5: the reserved -32768..-32000 range, -32700 parse
error, -32600 invalid request, -32601 method not found, -32603 internal error, -32000..-32099 left to the
server, and `"id": null` when the id could not be detected).
**Chosen:** (a), with the run's token as a second header. The token in the header block is what lets the reader
check it before any attacker-chosen JSON is parsed, and it never reaches a method.

**Routine choices:** a refusal ends the connection, because bytes the reader could not read leave it unsure
where the next request starts. `CryptographicOperations.FixedTimeEquals` for the token, which is what the
framework offers for the job. Depth 16 for the JSON reader, enough for any request this API defines and far
under what would make the walk expensive.

**What was looked at (not only tests):** `econ serve` and `econ call` are T3 and T4, so a throwaway console
app in `tmp/t2-look/` (gitignored) hosts a paused world behind a real `ControlListener` and sends it
hand-typed request frames from a second pipe client. It printed
`endpoint: pipe://econ-t2-look-61964`, `limited to current user: True`, and these answers in order:
`{"jsonrpc":"2.0","id":1,"result":0}`, `{"jsonrpc":"2.0","id":2,"result":"e4f564b215f1ab88"}`,
`{"jsonrpc":"2.0","id":"a-7","result":1}`, `{"jsonrpc":"2.0","id":4,"result":"e4f564b215f1ab88"}`,
`{"jsonrpc":"2.0","id":5,"error":{"code":-32601,"message":"this host serves no method named world:nope."}}`,
`{"jsonrpc":"2.0","id":6,"error":{"code":-32603,"message":"the ledger has no row 9."}}`,
`{"jsonrpc":"2.0","id":7,"result":1}` and, for a request whose last token byte was wrong,
`{"jsonrpc":"2.0","id":null,"error":{"code":-32001,"message":"the request carried no token, or not this
run's token."}}`, after which the host closed and the process printed `tick after the run: 1`. So the
world advanced once, for the one request that asked with the right token, and not for the one that did not.
Two things that only a real run shows: the responses carry `'` for an apostrophe, because
`Utf8JsonWriter`'s default encoder escapes it (kept, rather than switching to the relaxed encoder, since a
client decodes it and nothing in the repo uses the relaxed one); and a client that writes requests while
reading responses on the same pipe handle must open it with `PipeOptions.Asynchronous`, or Windows serializes
the two and both sides block. T3's client should do that, and its doc should say so.

**Fuzz numbers:** 100,000 slow cases answered 19,192 requests and refused 80,663; 2,000 fast cases answered 420
and refused 1,578. No crash, no hang, no unhandled exception. The test asserts both counts stay over a two
hundredth of the cases, so neither half can go vacuous.

**Notes for review:** `src/Economicon.Session/PublicAPI.Unshipped.txt` declares the parser, the refusal, the
request, the method delegate and the connection, which is this task's own sixth acceptance item. (The
`src/Economicon.Net/PublicAPI.Unshipped.txt` note is T1's, already explained in its entry.)
`tests/Economicon.Quality.Tests/CoreSources.cs` became `EngineSources.cs` and took a project name, so the
constant-time scan can read `Economicon.Session`'s sources the way the existing scans read
`Economicon.Core`'s; its three callers changed with it and their tests still pass.

**Follow-ups (not tasks):**
- `ControlMethod` has no way to refuse: a method that dislikes its arguments can only throw, which becomes
  -32603 rather than -32602 invalid params. Give the delegate a refusal channel when T5 or T6 needs one.
- Content of length 0 is refused as -32600 through the "must be one JSON object" branch rather than as a parse
  error saying the content is empty. The code is right either way and the test row accepts both.
- The fast gate failed once on this session's first run and once mid-task with
  `NoTestFileButTheSampleDataPacksOwn_NamesOne` at 4.2s and 3.2s against the 3s per-test limit; alone it takes
  125ms. Same machine-load flake T1 recorded, no code change, green on the next run.

## 2026-12-15 - T3: a paused world hosted by econ serve

`econ serve <scenario>` builds the scenario's world exactly as `econ run` does and then, instead of running
its ticks, hosts it: `ServeCommand` starts a `ControlListener`, writes the run's connection file, and runs
every request that arrives on one thread, in arrival order, until a client asks it to stop
(`src/Economicon.Cli/ServeCommand.cs`, `ServedWorld.cs`, `ServedWorld.Methods.cs`, `ConnectionFile.cs`,
`docs/formats/connection-file.md`). The world stands at tick 0 until a request moves it. The methods it
serves so far are `world:tick`, `world:step`, `world:state-hash` and `host:stop`; `world:run-to` and the
rest arrive with T5 and T6.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 35.1s` (build 7.9s, tests (fast) 24.8s,
guard scan 2.4s). Ten tests in `ServeCommandTests` carry the task's five acceptance items:
`Serve_WritesAConnectionFileNamingTheAddressItListensOnAndThisRunsToken`,
`Serve_WritesAConnectionFileNobodyButTheCurrentUserCanRead`,
`Serve_TwiceOfTheSameScenario_GivesTheTwoRunsDifferentTokens`,
`Serve_WithNoRequestSent_LeavesTheWorldAtTickZero`,
`Step_AdvancesTheWorldOneTick_AndAnswersTheTickItIsNowAt`,
`StateHash_AnswersTheTickTheWorldIsAt_AndTheHashOfTheStateThere`,
`TwoClientsAtOnce_WithRequestsInFlightFromBoth_AreEachAnsweredTheirOwn_OneRequestAtATime`,
`TwoClientsAtOnce_TakingTurns_AreAnsweredTheTicksInTheOrderTheirRequestsArrived`,
`StateHash_AfterInterleavedRequestsFromTwoClients_EqualsTheHashOfTheSameRequestsFromOneClient` and
`Stop_EndsTheServe_ClosesTheAddress_AndLeavesTheRunFolderAsARunThatEnded`.

**What was looked at (not only tests):** `dotnet run --project src/Economicon.Cli -- serve tmp/t3/diag.json
--runs tmp/t3/runs3 --threads 1` printed `Serving 'test:diag-load' at pipe://economicon-20261215-092554-1e5b51`
and the run path. The run folder held a whole `control.json`
(`{"formatVersion":1,"runId":"20261215-092554-1e5b51","endpoint":"pipe://economicon-...","token":"oMndrB..."}`)
and no half-written leftover. A PowerShell client of its own then got `world:step` -> `{"tick":1}`,
`world:state-hash` -> `{"tick":1,"stateHash":"e4f564b215f1ab88"}`, `world:tick` -> `{"tick":1}` and
`host:stop` -> `{"tick":1}`; after the stop the folder held `commands.ecmd`, `log.jsonl`, `replay.erpl` and
`report.json` (hash trail, pass true) and no `control.json`, and no `econ` process was left behind. Driving
the same scenario to ticks 0, 1 and 2 answered the same hash `e4f564b215f1ab88` every time, which is what
sent the hash-equality test to a scenario whose state actually moves (see the decision below).

### Decision: how the connection file is published and read (T3, 2026-12-15)
**Options:** (a) create `control.json` and fill it in place - a client that reads it the moment it appears
finds an empty, exclusively held file; (b) write `control.json.writing` and rename it into place - the final
name never names a half-written file, and the Windows ACL and the Unix mode both travel with a rename;
(c) a lock file beside it, which every client would have to know about.
**Sources:** the fast gate failed twice with `The process cannot access the file '...\control.json' because it
is being used by another process` while a test read the file a serve was publishing. Experiment
(`tmp/t3/delete-race.ps1`, this machine): one thread creating `control.json.writing`, renaming it onto
`control.json` and deleting it again, 20,000 times, against a second thread reading `control.json` - 9,043
reads, 8,690 "file not found", and **2,267 reads refused with "used by another process"**. So the rename and
the unlink each have a moment in which the name is there and opening it fails.
**Chosen:** (b) plus a reader that waits that moment out. `ConnectionFile.Write` renames the file into place,
and a client reading it treats an `IOException` as "not published yet" and retries until its patience runs
out (`ControlCaller.ConnectionFileIn`). Neither side can be made atomic for the other on Windows; the retry
is what makes "the run folder holds a connection file a client can read" true under a real race.

### Decision: whether the state hash is its own method (T3, 2026-12-15)
**Options:** (a) answer the hash alongside the tick in `world:tick` and `world:step`, so every answer says
where the world is and what it holds; (b) a `world:state-hash` method a client asks for when it wants it.
**Sources:** `World.StateHashNow()` walks every store, so its cost grows with world size, while T7's budget
is a step answered in under a millisecond on a world of the goal's size; `econ run` itself hashes on a
cadence rather than every tick (`BenchWorldHashCadenceTests`) for the same reason.
**Chosen:** (b). A step stays cheap, and an agent that wants to compare two runs asks for the hash when it
wants it. It answers for the world as it stands between ticks, not for the tick a run last closed, so it can
be asked of a paused world.

**Other choices made here, each cheap to change:** the pipe name is `economicon-<runId>`, so two serves on one
machine never collide; `control.json` is format 1 and is deleted as the serve ends, so a run folder holding
one is a world being served now; the token is 32 random bytes as 43 base64url characters; requests are handed
from the connection threads to the host thread through a `BlockingCollection` and each connection reuses one
handover, so arrival order is the queue's order; a method that throws becomes -32603 with its message, rethrown
on the client's thread through `ExceptionDispatchInfo`; a serve that loses its listener before a client stops
it exits 3 (engine error), while a stop exits with the run's own code; and `econ serve` ignores the `ticks` its
scenario names, because a served world runs the ticks it is asked for.

**Why the pipe instances now take buffer sizes:** `NamedPipeServerStream`'s five-argument constructor leaves
both buffers at 0, and a pipe with no buffer makes every write wait for the other side to read it. A client
with two requests in flight then deadlocks against its own answer, which is exactly what the two-client test
needs to do. 4,096 bytes each is room for a handful of requests or answers of this API's size
(`src/Economicon.Net/ControlListener.cs`).

**Notes for review:** `tests/Economicon.Cli.Tests/HelpCommandTests.cs` gained a row for `control.json` in the
list of formats the CLI documents, because this task adds that format - the test is the list, so a new format
is a new row. `tests/Economicon.Cli.Tests/RunsFolder.cs` allows `control.json` among the files a run folder
may hold, for the same reason. (The two `PublicAPI.Unshipped.txt` notes are T1's and T2's.)

**Follow-ups (not tasks):**
- Nothing here is allocation-tested yet; a request runs through `BlockingCollection`, a `Utf8JsonWriter` and
  a pooled buffer, and T7 is where the per-request budget and its allocation test belong.
- Pipelining beyond the transport's buffer needs a client that reads while it writes; the tests' client sends
  at most a handful of small requests before reading, which fits inside 4,096 bytes.
- `econ call` (T4) will need the same patient read of the connection file that `ControlCaller` now does;
  move it into `ConnectionFile` when the real client exists rather than duplicating it.
- `ServedWorld.Serve` writes the connection file after the listener is open, so a client that finds no file
  cannot tell a serve that is still starting from one that failed. A `state` field in the file would say,
  if a client ever needs more than "it is there or it is not".

**CI after T3 (2026-12-15):** the full check on the T2-then-T3 push was red in two places. One was the
`Serve_TwiceOfTheSameScenario_GivesTheTwoRunsDifferentTokens` failure fixed in this task (on Linux it surfaced
as an empty connection file rather than a sharing violation, which the atomic publication now rules out
there too); it also failed the nested gates `PublicApiGateTests` runs, which is why that test appeared to
fail. The other was `EconProcessTests.UnknownVerb_ExitsTwo_...`, which spells the verb list out and so had to
gain `serve`: a legitimate test change, since this task adds the verb (the test is the usage line). It is a
slow test, so only CI and `-Full` run it; fixed in `test: expect serve in the usage line`.

## 2026-12-15 — T4: econ call, the client of the control API

`econ call <method>` finds the world an `econ serve` is holding, asks it one thing and prints the response as
the host wrote it. New: `src/Economicon.Cli/ControlClient.cs` (the shipped client: connects to a
`pipe://` endpoint or a loopback port, frames `Content-Length` and `Token`, reads one response),
`CallCommand.cs`, `CallOptions.cs`, `ServedMethod.cs`, `ServedMethods.cs` (the one home of each method name)
and `MethodListing.cs`. `ConnectionFile` gained `ReadFrom` and `NewestServedIn`; `Verbs` gained the `call`
entry, so `econ help` and `econ help --json` document it out of the same table `Program` dispatches from; and
`ServedWorld.Methods.cs` now names its methods out of `ServedMethods`, so the printed list and the served
table cannot drift.

**Evidence:** fast check green in 30.7 s (build 7.9 s incremental, fast tests 20.7 s, guard scan 2.0 s); the whole
`Economicon.Cli.Tests` project including the slow tier passed 1,244 of 1,244 in 10 m 19 s. New tests:
`CallCommandTests` (15, among them `Call_WithNoRunNamed_CallsTheNewestWorldBeingServed`,
`Call_OfAMethodItLists_IsAnsweredByAServedWorld` over all four methods,
`Call_WithNoMethod_ListsEveryMethodAServedWorldAnswersAndWhatEachTakes`,
`Call_OfAMethodNoServedWorldAnswers_NamesTheMethodsThereAre_AndExitsWithTheUsageCode`,
`Call_WhenTheMethodFailsInTheWorld_PrintsTheRefusalAndExitsWithTheEngineCode`) and
`HelpCommandTests.Help_WithJson_GivesTheServeAndCallVerbsEveryOptionTheyTake`.

**What I looked at, not only the tests:** an `econ serve` of a diag scenario in a scratch run folder, driven
from another shell. `call world:tick` → `{"jsonrpc":"2.0","id":1,"result":{"tick":0}}`, `call world:step` →
tick 1, `call world:state-hash` → `{"tick":1,"stateHash":"e4f564b215f1ab88"}`, `call world:tock` → the four
method names and exit 2, `call world:tick` against a runs folder with nothing in it → "No world is being
served out of any run in '...'" and exit 3, `call host:stop` → the serve ended with its own code and the next
call found no world. `econ call` with no method printed the four methods with what each takes.

**Decisions:** the two with a real choice behind them are A6 (finding the newest served run) and A7 (an
unknown method is refused locally with the usage code) in questions.md. Routine choices: the response is
printed through `JsonAnswer.Write` exactly as it arrived rather than parsed and re-serialized, so a tool
reading the output sees what the host wrote; a response carrying `error` is still printed to output and the
code and message go to stderr, with exit 3, because the answer is the JSON a tool reads; connect patience is
1 s and a response is bounded at 1 MiB with a 256-byte header, matching the host's own limits (A4); every
transport failure the client meets surfaces as one `IOException` so the verb has one thing to catch.

**Notes for review:** none added by this task. (The two `PublicAPI.Unshipped.txt` notes are T1's and T2's: the
control listener and the request reader are new public API, declared as the analyzer requires.) The test
refactor that is not a note but is worth a line: `tests/Economicon.Cli.Tests/ControlCaller.cs` was a second,
hand-written client; it is now a façade that reads the connection file and hands the endpoint and token to
`ControlClient`, and `Serving` moved out of `ServeCommandTests` into its own file so the call tests share it.
The serve tests now exercise the client that ships rather than a stand-in.

**A flake the gate caught, and what was wrong:** `Call_OfAMethodItLists_IsAnsweredByAServedWorld("host:stop")`
failed in two runs of three. The verb was right: the test asks the world to stop, the world stops. `Serving`
(the test helper) then tried to stop it again from `Dispose`, found the connection file already gone and threw
out of clean-up. It now treats nothing being there to reach as a serve already ending, says so through the
test's output and joins the thread. Fifteen of fifteen call tests passed three runs in a row afterwards.

**Follow-ups (not tasks):**
- A method takes no arguments yet: `ServedMethod.Takes` is null for all four, and `econ call` has no `--arg`.
  T5's `world:run-to` needs a tick, so that is where argument passing belongs.
- The method list lives in the client (A7). Once a module or a mod can register a control method, the list has
  to come from the served world instead - a `host:methods` request the verb asks before it prints or checks.
  Until then no mod can add one, so nothing is unreachable today.
- `ConnectionFile.ReadFrom` waits 250 ms for a file that is not there at all, which is the same wait as for
  one being renamed into place. A client told "no world is being served" pays it; it is imperceptible next to
  process start, but a `state` field (the T3 follow-up) would let it answer at once.

## 2026-12-15 — T5: stepping, running on, snapshots and pictures over the API

`world:run-to`, `world:snapshot` and `world:field-image` join the three methods T3 served, and a request can
now carry arguments. `econ call` takes them as `--<name> <value>` and checks them against the method's own
declaration before it connects, so a typo never costs a connection; the host reads them through
`ControlArguments`, which fails with a message naming the argument and what it is for.

- `world:run-to` takes `--tick` and runs the world on to it, answering that tick. The tick it is already at
  answers at once and runs nothing; a tick it has gone past is refused with both ticks in the message and the
  world is left where it was (a world runs forward only).
- `world:snapshot` writes the world as it stands into the run folder and answers the tick, the path, the
  file's size, how many stores it holds and how many commands were queued. The copy is taken on the host
  thread between ticks, the only place a world may be copied, and read back by `SavedWorld.ReadFrom` like a
  replay's snapshots.
- `world:field-image` draws one column of a grid store into the run folder as a PNG and answers the picture's
  scale beside it: the store, the column, the size, the element type, the lowest and highest value, the
  mapping's name and its stops. The scale is written by `Economicon.Core`'s own `FieldImageJson`, so a picture
  out of a serve carries exactly the scale every other field image does.
- A store the world has not, one that is no grid, or a column it has not, is answered as an error naming the
  store; the serve goes on and nothing is drawn.

**Evidence:** `scripts/check.ps1` GREEN in 43.9s, guard scan ok. The whole CLI suite: 1268 passed, 0 failed
(8 m 54 s, the slow tier included, on the owner's PC while it was busy). The tests that hold this task up are
`RunTo_ATickAheadOfTheWorld_RunsItOnToThatTickAndAnswersIt`, `RunTo_TheTickTheWorldIsAt_...`,
`RunTo_ATickTheWorldIsPast_IsRefused_AndLeavesTheWorldWhereItWas`, `RunTo_WithNoTickNamed_IsRefused_...`,
`Snapshot_WritesTheWorldIntoTheRunFolder_AndAnswersWhereItIsAndWhatItHolds`,
`Snapshot_TakenAtTwoTicks_WritesTheTwoWorldsToTwoFiles`,
`FieldImage_OfAGridStoresColumn_DrawsItsCellsIntoTheRunFolder_AndAnswersTheScaleBesideIt` (every pixel of the
picture compared against the store's own values through `FieldRamp.ColourOf`),
`FieldImage_OfAStoreTheWorldHasNot_IsRefused_AndDrawsNothing`, and
`TheSameSequenceOfRequests_SentToTwoServes_LeavesBothWorldsAtTheSameStateHash`, which is the goal's fifth
acceptance item: two serves of one scenario, each sent step, snapshot, run-to, picture, step, snapshot, end on
the same hash, and that hash differs from the one before any request (so the agreement says something). On the
`econ call` side, `Call_OfAMethodItLists_IsAnsweredByAServedWorld` now runs over every one of the seven
methods, each with a real value for each argument it declares.

**Looked at by hand, not only through tests:** served `scenarios/autosave-load.json` (a 1000×1000 grid store)
and drove it with the real CLI: `econ call` with no method printed all seven with their arguments and what
each is for; `world:run-to --tick 5` answered tick 5; `world:field-image --store engine:autosave-grid --column
2` wrote a 9,614-byte PNG and answered the viridis-9 scale from 2 to 6,999,995; `world:snapshot` wrote a
6,567,729-byte file of 8 stores; `world:state-hash` answered `ba141d190da8192d`. I opened the PNG: a 1000×1000
vertical gradient, dark at row 0 and bright at the last row, which is what a store filled with `row * 7 +
column` looks like.

**Decisions:** A8 in questions.md (an argument that is missing or of the wrong kind is answered like any other
failure, with no `-32602`). Routine choices, each one line:
- Arguments are declared once, on `ServedMethod.Takes`, and the listing, the client's command line and the
  host's reader all read that declaration: chose one declaration over three parallel lists, because the three
  would drift and the listing is what a client reads.
- `econ call` checks arguments before connecting, like it already checks the method name (A7).
- Snapshots are written with 256 KiB chunks, the size `ReplayFormat.SnapshotChunkSizeBytes` already uses, so a
  snapshot out of a serve reads back like any other.
- A serve keeps one `WorldSnapshot` and calls `TakeAgain()` for later ones: chose reusing its buffers over a
  new snapshot each time, which is what that method exists for.
- Files a client asks for are numbered in the order it asked (`snapshot-2-tick5.esnap`,
  `field-1-engine-autosave-grid-2-tick5.png`): chose numbering over naming by tick alone, because a run folder
  never writes over a file it already holds (`RunFolder.CreateFile`), so two snapshots at one tick would
  otherwise fail the second time. A `pack:name` has characters a file name may not, so every character that is
  not a letter, a digit or a dash becomes one.
- The scale goes in the answer, not in a file beside the picture: a client that asked for the picture already
  has the answer, and a second file would be one more thing to clean up.

**Notes for review:** none added by this task; the two `PublicAPI.Unshipped.txt` notes are still T1's and T2's.
Two test-side changes with their reasons: `tests/Economicon.Cli.Tests/RunsFolder.cs` (the helper that refuses
to delete a runs folder holding anything it does not recognise) now recognises `snapshot-*.esnap` and
`field-*.png`, because a run folder may hold any number of them under names a literal list cannot spell out;
and `Call_OfAMethodItLists_IsAnsweredByAServedWorld` now serves the stand-in mod's floor instead of the
chunked sum, because a picture needs a grid store and that scenario has none. Neither loosens an assertion.

**Follow-ups (not tasks):**
- A picture is drawn from the world as it stands; there is no way to ask for one at a tick in the past without
  running a second world from a snapshot. Nothing in the goal needs it.
- `world:snapshot` always writes a file. A client that only wants the summary (stores, queued commands) pays a
  write; a `--summary-only` argument would be a line, but no caller wants it yet.
- The two colour mappings a field image can use are not selectable over the API: the request draws with the
  rasterizer's default. When a mod can register a mapping, the request should take its name.

## 2026-12-15 — T6: setting a tunable and submitting a command over the API

Two requests that change a served world, both down the one command path the run already records:

- `world:set-tunable --tunable <pack:name> --type whole|rate --value <n>` builds the engine's own
  `engine:set-tunable` command (`SetTunable.Of`) and submits it, so the next tick applies it before the systems
  that read the tunable run.
- `world:submit-command --command <pack:name> --payload <hex>` submits one command of a type the world
  registered, with its payload in the same hexadecimal a scenario file writes one in.
- Both answer `{"tick", "queuedForTick", "slot", "sequence"}`: where the world is, the tick that will apply the
  order, and the slot and sequence the run's report and its refusals name it by. `tick` keeps meaning "where the
  world is", as every other served method uses it.
- Both refuse up front, in the engine's own words: an unknown tunable (`engine:no-such-tunable`), the wrong kind
  of value (`engine:tunable-wrong-type`), a value outside the range (`engine:tunable-out-of-range`), a command
  type no module registered, bytes that are not that type's input, and text that is not hexadecimal. A command
  rejected inside a tick is a silent no-op, so a request the world would reject a tick later is answered now.
- `ScenarioRun.Submit` is the one way an outside order reaches the run: it submits through the session and
  counts the order in the run's tally, so `report.json`'s `commands.submitted` stays right whoever sent it.
  `PlaySession.Submit` now returns the tick it sent for, rather than the serve duplicating its private
  `TargetTick()`.
- `WhatTheWorldRegistered` holds the registration lookups the scenario file's scripted orders and the control
  client's requests both need (`ScriptedCommands`' private copies are deleted). Its two list methods are
  bounded by the scenario's page size and say how many there are in all.

**Evidence.** `GREEN in 36.1s` (build 11.1s, tests (fast) 22.5s, guard scan 2.5s). New tests in
`tests/Economicon.Cli.Tests/ServedOrdersTests.cs` (9, all passing):
`SetTunable_OfTheModsTunable_ChangesWhatTheNextTickDoes`,
`SetTunable_OfWhatTheWorldWouldRefuse_IsRefusedWithTheEnginesOwnReason` (3 cases),
`SubmitCommand_OfTheModsCommandType_LandsInTheNextTick_WhichAppliesIt`,
`SubmitCommand_OfWhatTheWorldCannotApply_IsRefused_AndNothingIsQueued` (3 cases), and
`TheOrdersAClientSends_AreInTheRunsRecording_WhichPlaysBackToTheSameState`, which sets the mod's tunable,
submits its dispatch, steps, asks for the state hash, then replays the run's recording and compares `finalHash`
to it.

**Looked at it, not only the tests.** Served `engine:autosave-load` and `engine:turn-order` from a real
`econ serve` (the two engine modules that register a tunable and a command type; `testmods/TestMod` is reachable
only from a test catalog until the mod loader exists, M6) and drove the real `econ call`:

- `world:set-tunable --tunable engine:autosave-fill-step --type whole --value 13` →
  `{"tick":0,"queuedForTick":0,"slot":0,"sequence":0}`, exit 0.
- the three refusals → exit 3 each, e.g. `9999999 is outside tunable 'engine:autosave-fill-step', which holds 1
  to 1000000 (engine:tunable-out-of-range).`
- `world:submit-command --command engine:turn-order-mark --payload 03000000` →
  `{"tick":0,"queuedForTick":0,"slot":0,"sequence":1}`; an unknown type names what the world does register
  (`engine:turn-order-mark, engine:set-tunable`), `0300` is refused as 2 bytes, `zz` as not hexadecimal.
- `world:step` → tick 1, `world:state-hash` → `f9b666bd289c80f6`, `report.json`'s tally
  `submitted: 2, applied: 2, rejected: 0`, and `econ replay replay.erpl --threads 1 --json` →
  `"pass": true, "finalHash": "f9b666bd289c80f6"`. The serve and the replay of its own recording agree.

**Routine choices.** Chose a hexadecimal payload over a JSON object per command type: a scenario file already
writes one that way (`ScenarioFile.Commands`), and nothing can read a type's fields until command types carry a
text form. Chose refusing up front over queuing and letting the tick reject: a queued order's rejection reaches
the run's report, not the client that asked. Chose growing `ScenarioRun.Submit` over exposing its command tally:
the tally stays inside the run, so no caller can submit without being counted.

**Notes for review.** `src/Economicon.Session/PublicAPI.Unshipped.txt` changed because `PlaySession.Submit`
now returns the tick it sent for, which is what the answer tells the client; existing callers are unaffected.
`tests/Economicon.Cli.Tests/CallCommandTests.cs` changed because its one serve asks every listed method, so its
world now also loads the dispatch desk, the module with a tunable and a command type the two new methods need.
(`src/Economicon.Net/PublicAPI.Unshipped.txt` is T1's, already explained in its entry.)

**Follow-ups.**

- A `rate` tunable can be set, but no module in the repo registers one, so only the wrong-kind refusal is
  tested. When one exists, add the happy path. The client sends a rate as its raw fixed-point number (A9).
- Orders always come from the first player slot (A10). A serve that hosts more than one client needs `--slot`.
- `ScenarioRun.cs` was one line under the 400-line guard, so `Submit` and `PageSize` went into
  `ScenarioRun.Orders.cs` with the run's other order code. The main partial is at 399 lines: the next thing
  added to it has to split it.

## 2026-12-15 — T7: what a served world costs, and what a client waits for

**What changed.** Two measurements of `econ serve`, and the seam the first one needed.

- `ServedWorld.Serve()` was split so a host other than the shell can drive the ticks: `OpenTheServe()` writes
  the connection file and starts the listener thread, the queue loop stays in `Serve()`, and
  `EndTheServe(Thread)` closes what was opened. `ClientCount` answers how many clients are connected.
  Nothing about the shell's own path changed: `Serve()` is those three in order, as it was.
- `src/Economicon.Cli/EngineSuite.Served.cs` adds the `engine:core-load-served` scenario: core-load's world,
  ticking while a serve is open over it and nobody is connected. It reports `clientsConnected` and fails the
  pass if the serve stopped listening while the pass ran (`Faults`).
- `tests/Economicon.Cli.Tests/ServedAllocationTests.cs` proves the tick allocates nothing on the thread that
  runs it while the serve is open with no client.
- `tests/Economicon.Cli.Tests/ServedRoundTripTests.cs` measures what a client waits for when it steps.

### Decision: what the round trip's clock covers and how the tick is taken out of it (T7, 2026-12-15)

**Options:**

1. *Clock the whole call on the client and subtract the host's own median tick.* `ControlClient.Send` then
   `Receive`, with the clock around the pair, so the measurement holds exactly what a client waits for:
   building the header, the pipe in both directions, the host's queue, the tick, and reading the answer back.
   The tick comes out by the host's own measurement of it — the run's `report.json` writes `tickTimes` from
   `ScenarioRun.WholeTickTimes`, measured inside the host over the same requests — so what is left is the
   control path and nothing else. Needs the serve given the machine's clock, not a standing one.
2. *Use a request that does not tick as the control.* Time `world:tick` round trips beside `world:step` ones
   and call the difference the tick. Measures two paths and attributes their difference to the tick, which is
   only true if the rest of the two paths cost the same; `world:tick` also answers a shorter body, so the
   framing differs.
3. *Have the host report what each request cost.* Exact per request, but it would mean a measurement field in
   every answer that no client asked for, and the engine timing its own answers in the shipping path.

**Sources:** the host's existing measurement (`src/Economicon.Cli/ScenarioRun.cs:231-253`, which times a whole
tick between two `TimeProvider` timestamps and adds it to `WholeTickTimes`), what the report writes from it
(`src/Economicon.Cli/RunReport.cs:169-178`), and the histogram both sides use (`src/Economicon.Cli/TickTimes.cs`).
Measured: with option 1 the tick is a thousandth of the round trip on this machine (median 803 ns against
162,815 ns), so which of the three the tick is taken out by cannot change the verdict by more than 0.5 %.

**Chosen:** option 1. It times the thing the goal names — what a client waits for — with no measurement code
in the shipping path, and it takes the tick out by the number the engine already publishes for it rather than
by a second path's cost. Both sides use `TickTimes`, so the round trip's percentiles are read the same way as
every other time this repo reports.

**Routine choice.** `engine:core-load-served`'s added cost is read against `engine:core-load`
(`WithinTheRegressionTolerancesOfCoreLoad`: 10 % of its median, 25 % of its 99th percentile), the M1
regression budget the goal names, because the two scenarios are the same world and the same work and differ
only in the serve being open. Its own budget stays core-load's `TickBudget` (4 ms / 6.9 ms / 13.9 ms).

**This machine's numbers** (AMD Ryzen 9 9950X3D, 16 logical processors, Windows, under the agent job, Release):

- *The round trip,* `ServedRoundTripTests`, 1,000 `world:step` requests over one connection after 100 that are
  not counted: median **162,815 ns**, 99th percentile **217,087 ns**, maximum **667,300 ns**. The host's own
  tick over the same 1,100 ticks: median 803 ns. Round trip less the median tick: **162,012 ns**, that is
  **0.16 ms against the goal's 5 ms**, 31 times under it. (Debug, for comparison: 183,295 / 252,927 / 424,500 ns,
  tick median 1,807 ns.)
- *The tick under a serve nobody is on,* `engine:core-load-served` in a judged `econ bench engine --json` pass
  where all 32 scenarios passed: median **1,280,300 ns**, 99th percentile **1,554,600 ns**, maximum
  **1,714,100 ns**, 0 hitches, **0 bytes**, `clientsConnected` 0, `ticksRecorded` 1301, final state hash
  `0x6CF0D71E08FB928E` — core-load's own hash, so the serve changes nothing about what the world computes.
  Over `engine:core-load` in that pass (1,263,300 / 1,416,800 / 2,844,300) it adds **17,000 ns** of median
  against the 126,330 ns it may add, and 137,800 ns of 99th percentile against 364,600 ns. Hosting a serve
  nobody is on costs about 1.3 % of a tick.
- *Its first baseline,* the median of five accepted `--record` runs: 1,398,500 / 1,633,600 / 1,909,500 ns. The
  pass above reads −8.5 % of median and −4.8 % of 99th percentile against it.

**Evidence.** `GREEN in 48.9s` (build 26.1s, tests (fast) 20.4s, guard scan 2.4s). New tests:
`AdvanceTick_WhileTheWorldIsServedToNobody_AllocatesNothingOnTheThreadThatRunsTheTick` (fast, 120 ms),
`Scenarios_TheEnginesSuite_HoldCoreLoadUnderAServeNobodyIsOnAtTheRegressionAllowance` (fast),
`BenchJson_TheServedScenario_HostsEveryTickAtNoAllocationAndReadsAgainstCoreLoad` (slow, 50 s) and
`Step_OverAThousandRequests_WaitsNoLongerThanTheBudgetOnceItsTickIsTakenOut` (slow, 287 ms). The last one was
seen red by holding it to 100,000 ns, which failed on the measured 181,488 ns, before the goal's 5 ms went in.

**Looked at it, not only the tests.** Ran the real `econ bench engine --json` from the Release build twice. The
second pass is the one above: 32 passed, 0 failed. The first pass failed 8 scenarios, and which 8 is the
answer to whether that was my work: every scenario that touches disk or runs a second thread hitched
(`command-load` 3 hitches, `core-load-in-session` 40, `core-load-run-report` 1, `core-load-served` 18,
`core-load-replay` 34, `publish-load` 2, `autosave-load` 17, `sweep-load`), while every pure-compute scenario
in the same pass, `core-load` included, was clean at 0 hitches. That is an I/O stall on the machine, not a
regression: the goal's own rule is that a miss on a busy PC is re-measured before it counts, and the clean
pass is recorded above.

**Notes for review.** `benchmarks/baselines.jsonl` gained one line: the first baseline for the new
`engine:core-load-served` scenario, recorded by `econ bench engine --record` from five accepted runs. No
existing baseline was written over, and `git diff --stat` on it reads one insertion.

**Follow-ups.**

- `Economicon.Sim.Tests.PublicationAllocationTests.Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread`
  failed once during this task's gate on `Assert.That(reader.Takes, Is.GreaterThan(0))` and passed when run
  alone straight after. Its reader thread has to be scheduled at least once inside the measured ticks, which a
  loaded machine does not guarantee; it is another goal's test and was not touched. The same assertion is the
  likeliest cause of CI run 49528715291's failure on an older commit.
- The suite holds each scenario's worlds until the whole suite is disposed, so memory grows across a pass.
  Pre-existing, and the reason a pass's later scenarios feel a busy machine first.

## 2026-12-15 — T8: a client reads a served world's state and its watches

**What changed.** Three methods on a served world, each one thing a client asks for:

- `world:query --query <what> [--from] [--limit]` answers a page of the world's state as it stands, written
  by `WorldStateJson` itself into a buffer and handed over whole, so a page out of a serve is byte for byte
  the page `econ inspect` reads of the same state. The answer is `{"tick":<n>,"state":{...}}`: the tick the
  world sits at, and the engine's own bounded answer (query, shape, columns, total, from, rows or components
  or samples, next) nested under it, so a client always knows which tick a page is of.
- `world:watch --query <one value>` has the world watch one value for the rest of the run and answers which
  change `world:watched` starts at to read only what this watch sees. The watch belongs to the world, not to
  the connection (goal.md, *Decided*), so the call that sets it ends and a later call reads it.
- `world:watched [--from] [--limit]` answers a page of what the world's watches have seen, each change with
  its tick, the system and module that made it, the value watched, the value that changed, and what it was
  and became (both null when the watched entity is gone, which is what says it went).

`econ call` grew optional arguments for this (`ServedArgument.Optional`): it prints them in brackets in the
method list and passes them on only when given, so a client that wants the default page writes nothing.
`ControlArguments.WholeNumberOrNone` is the reader behind that, and `ControlArguments.Text`/`WholeNumber`
now share one `TryMoveToTheValueOf` rather than two scanners of the same JSON. `ServedWorld.Methods.cs` went
over the guard's 400-line limit when the three landed, so the reading methods moved to a partial of their
own, `ServedWorld.Queries.cs` (the guard scan named the file and the limit; nothing was loosened).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 23.1s / [ok] tests (fast) 20.6s /
[ok] guard scan 2.5s / GREEN in 46.2s`. Eleven new tests in `ServedQueryTests`, one per acceptance item and
one per refusal: `Query_OfATableStore_AnswersItsRowsWithTheTotal`,
`Query_OfATableStoreAtALimit_AnswersThatPageAndWhereTheNextStarts` (a page, then the page its `next` names),
`Query_OfAnEntity_AnswersTheComponentsItHolds`,
`Query_OfWhatTheWorldCannotAnswer_IsRefusedSayingWhatWasWrong` (an unknown store, a row the store has not
got, text that is no query; each refused with exit 3 and the serve still answering),
`Watch_SetInOneCall_IsReadByALaterCallWithItsTickAndItsSystem`,
`Watched_FromWhereTheWatchWasSet_SkipsWhatCameBeforeIt`,
`Watch_OfAWholeStore_IsRefusedSayingItCannotBeWatched`, `Watched_WithNoChangeYet_AnswersAPageOfNone` and
`Snapshot_QueriedWithInspect_GivesWhatTheLiveQueryGave`, which compares `econ inspect`'s bytes with the live
query's `state` at that tick. `CallCommandTests.Call_OfAMethodItLists_IsAnsweredByAServedWorld` now runs over
all twelve methods, the three new ones included.

**Looked at it, not only the tests.** Served `scenarios/turn-order.json` from a real `econ serve` in a scratch
run folder and drove the real `econ call` (the mod's own world is reachable only from a test catalog until the
mod loader lands, M6):

- `econ call` with no method printed all twelve with their arguments, the optional ones in brackets
  (`world:query takes --query, [--from], [--limit]`, `world:watched takes [--from], [--limit]`).
- `world:query --query engine:turn-order-trail` →
  `{"tick":0,"state":{"query":"engine:turn-order-trail","shape":"store",...,"total":1,"from":0,"rows":[[0,0]],"next":null}}`.
- `world:watch --query engine:turn-order-trail/0/0` → `{"tick":0,"watched":"engine:turn-order-trail/0/0","from":0}`;
  `world:run-to --tick 5` then `world:watched` → two changes, at the engine's ticks 1 and 3, each
  `"system":"engine:apply-commands","module":"engine:commands"`, `"was":"0","now":"12345"` and
  `"was":"12345","now":"1234576"` — the commands the scenario queued, seen from a call that did not set the
  watch. `--from 1 --limit 1` answered the page from there.
- `world:snapshot` at tick 5 → `snapshot-1-tick5.esnap`, and
  `econ inspect <that file> engine:turn-order-trail --json` printed exactly the `state` the live query had
  just given, `rows: [[1234576,7]]` and all.
- Paging and its edges on `scenarios/autosave-load.json` (a 1,000,000-row grid store): the default page is the
  scenario's own 20 rows of 1,000,000; `--limit 2` → `"next":2`; `--from 999998 --limit 2` → the last two rows
  and `"next":null`; `--limit 5000` → refused, `a limit of 5000 is outside the 1 to 1000 this host answers at
  once`; `--from -1` → refused, `-1 is nowhere to start at: ...`.

That look found the one bug fixed afterwards: a refusal the engine threw as an `ArgumentException` reached the
client with .NET's own `(Parameter 'query')` stuck on the end of it. `TheRefusalIn` now cuts the message at
that suffix, and both refusal tests assert the answer holds no "Parameter".

**Decisions.** Two assumptions in questions.md: A12 (reading, watching and reading what was watched are three
methods, not one request with a flag) and A13 (changes are numbered from the world's first one, not from the
oldest it still holds, and `from`/`limit` are optional, defaulting to the scenario's own page size).

**Routine choices.** Chose nesting the engine's answer under `state` over writing the page's fields beside the
tick: the page is written by `WorldStateJson` as one value, so nesting keeps it the same bytes `econ inspect`
prints. Chose `InspectCommand.LargestLimit` (1,000) as this host's ceiling over a limit of its own: one reader
of this engine's state should not answer at a different size from another.

**Notes for review.** The two `PublicAPI.Unshipped.txt` notes are T1's and T2's, already reasoned in their
entries; this task changed no public API and added no note.

**Follow-ups (not tasks).**
- A run's report still shows `"watches": null` for a scenario whose watches were set over the API: the report
  counts the scenario file's own watch queries. Nothing in the goal reads it, and `world:watched` is how a
  client reads them.
- `world:query` cannot read a metric series out of a serve yet in practice: the form parses, but no engine
  module registers one to try it against. The test mod's stores cover the store and entity shapes.


## 2026-12-15 — T9: drive a served world end to end through `econ call` only

**What changed.** `tests/Economicon.Cli.Tests/DrivingAServedWorldTests.cs`: one test,
`AWorldDrivenThroughCallAlone_AnswersEachStepOfTheDrive`, starts the test mod's four-module world under
`econ serve` with debug checks on (`checkpointInterval` past the last tick, `maximumEntities` 16, seed 11) and
drives it through fifteen `econ call` invocations and one `econ inspect`, touching nothing else: read the tick
(0, paused), set `testmod:crates-a-tick`, submit `testmod:dispatch` for lane 1, step one tick, read the desk
table (both took effect), read entity `0#1`, watch `testmod:order/0#1/0`, run to tick 100, read the watch's
one change (tick 2, `engine:apply-structural-changes`, `engine:entities`, `now` null because the order is
gone), page `testmod:stock` (total 4, then `--limit 2` giving `next` 2), draw a field image of
`testmod:floor` and compare every pixel against `FloorModule.WarmthAfter(100)`, take a snapshot and read it
back with `econ inspect --json`, then `host:stop` and read `invariants.interval` from `report.json` to prove
the run really checked every tick. Each of the fifteen answers is collected first and asserted inside one
`Assert.Multiple`, so a step that stops working names itself rather than hiding behind the final state.

The tunable, the command and the first step come **before** running to tick 100 on purpose: after tick 100 the
desk's lane 0 sits at its ten-crate cap and a later dispatch would be rejected, which would test the cap, not
the drive.

**A bug the drive found.** `world:field-image` of a store no picture can be drawn of answered with .NET's
`(Parameter 'store')` suffix — the same leak T8 fixed for `world:query`. Found by driving the real CLI, not by
a test. `ServedWorld.Methods.cs` now routes `GridStoreImage.Of` through `TheImageOf`, which rethrows through
T8's `TheRefusalIn`, and `ServedQueryTests` has the two cases that were red before it
(`FieldImage_OfAStoreNoPictureCanBeDrawnOf_IsRefusedSayingWhatWasWrong`: a table store with no grid shape, and
a store that is no table at all).

**Evidence.** `check.ps1`: `GREEN in 32.4s` (build 7.6s, fast tests 22.3s, guard scan 2.5s), with only T1's and
T2's two pre-existing `PublicAPI.Unshipped.txt` notes. `dotnet test --filter FullyQualifiedName~FieldImage`:
14/14. Three probes, each reverted with `git checkout --`, show the drive fails for the right reason and not
only at the end:
- `Step` without its tick: four failures at once — tick 1 → 0, the desk's two lanes → 0, and entity `0#1` not
  alive in a world with 0 alive.
- `Watched` paging from one change later: "the change the watch saw while the world ran on — Expected: 1, But
  was: 0".
- `FieldRamp.ColourOf(values[cell] + 1, …)`: "every cell of the floor — Values differ at index [1], Expected:
  1, But was: 2".

**What I looked at.** Served `scenarios/core-load.json` by hand with `--threads 1` and drove it only through
`econ call`: tick 0 → step → 1; `world:watch engine:core-load-field/0/0` → `{"tick":1,"watched":…,"from":0}`;
run to 100; `world:watched --limit 2` → total 99, two changes from `engine:core-load-fold` with `was`/`now`
Fixed64 values and `next` 2; `world:query engine:core-load-field` → total 65,536, 20 rows, `next` 20, and
`--from 20 --limit 3` → from 20, 3 rows, `next` 23; `world:snapshot` → 1,281,172 bytes over 6 stores, and
`econ inspect <snapshot> engine:core-load-field --json` byte-identical to the live query's `state`;
`host:stop` → tick 100, the serve logging "Served 'engine:core-load' to tick 100. Pass." That hand-drive is
what turned up the field-image leak.

**Routine choices.** The drive stays in the fast tier: measured under the parallel fast suite it takes 1.42s,
the third slowest fast test behind `Call_OfAMethodItLists_IsAnsweredByAServedWorld("host:stop")` at 1.57s,
against the 3s limit. It first came in at 3.0s with the scenario checkpointing every 50 ticks, which wrote two
saves inside the drive; moving `checkpointInterval` past the last tick (the drive tests the API, not
checkpointing) brought it to 1.42s. Chose one test over one per step: the drive's point is that the steps
compose in order against one live world, which separate tests would not show.

**Follow-ups (not tasks).**
- `world:set-tunable` on a world with no tunables answers "…: it has ." — `WhatTheWorldRegistered.Page`
  renders an empty list as the empty string. Wording only; the message still names the tunable and the reason
  code.

## 2026-12-15 — Adversary round 1

**Verdict: FIX FIRST.** Five findings, all accepted; no disagreements. The adversary's own
`check.ps1 -Full` at `a0ecf057` came back `RED in 1,096.6s`, and so did this session's
(`RED in 1,120.4s`), and so did CI run 49564118384 on all three platforms. The goal was handed to
review on the fast check alone, which runs neither of the two slow-tier tests this goal broke. That is
the root process miss of this goal: `-Full` was last run before T7, and T7 and T4 each added something
only the slow tier sees.

**Findings and what each became.**

1. *Guardrail — the full gate is red on two failures this goal introduced.* `EngineSuiteTests`
   (`Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`) records a zero
   baseline for the fake machine for every suite scenario and never gained a line for
   `engine:core-load-served`, which T7 added, so the suite reports "39 scenarios: 38 passed, 1 failed".
   `EconProcessTests.UnknownVerb_ExitsTwo_…` holds the verb list as a literal; T3 added `serve` to it and
   T4 added the `call` verb without updating it again. Both fail on all three CI platforms. → **T10**.
2. *Bug — withdrawing the connection file can lose the whole run.* `ConnectionFile.Remove`
   (`ConnectionFile.cs:111`) calls `File.Delete` with no patience, so a reader holding `control.json` open
   makes it throw; the exception escapes `EndTheServe` → `Serve` → `Main`, which nothing on that path
   catches. The serve dies before `run.Finish()`: exit 127, a `report.json` holding only the
   start-of-run skeleton, and a stale `control.json` that makes the run folder look served forever, while
   the stopping client is told `{"result":{"tick":0}}`. `ConnectionFile.TheFileIfItOpens` (line 118) is the
   mirror on the reading side: its spin tolerates only `IOException`, and `CallCommand` catches only
   `JsonException` and `IOException`, so an `UnauthorizedAccessException` on the same race crashes the
   verb instead of exiting 3 — the adversary's `-Full` saw exactly that take down `PublicApiGateTests`.
   T3's acceptance ("leaves the run folder complete, with the documented exit code") is not met. → **T11**.
3. *Bug — a maximal request is thrown on, not refused.* `ControlRequestReader`'s buffer is
   `HeaderByteLimit + ContentByteLimit`, but `HeaderBlockLength()` accepts a header block of exactly
   `HeaderByteLimit` bytes, so a 257-byte header with `Content-Length: 65536` makes `Fill` read past the
   array and throw `ArgumentOutOfRangeException` (`ControlRequestReader.cs:285`). In a serve
   `ServeOneClient` swallows it and the client gets no answer at all. This contradicts *Locked down*
   ("an oversized or malformed request is refused without a crash") and the class's own contract that
   `TryRead` never throws. The CsCheck fuzz caps its byte strings at 64 bytes and never approaches either
   limit. → **T12**.
4. *Bug — a refusal never reaches a client in another process.* `ControlConnection.Serve` writes the error
   and `ServeOneClient` disposes the pipe at once (`ServedWorld.cs:217`); nothing drains it, so the bytes
   go nowhere and the caller sees `Pipe is broken`. A wrong token — one of the owner's own check items —
   is indistinguishable from a dead host (5 of 5 attempts with four tampered tokens). Every refusal test
   uses a `MemoryStream`, where the bytes survive, so nothing covers the real transport. This session's
   gate failed `ServedQueryTests` "a store that is no table of columns" on the same shape ("The served
   world closed the connection before it answered", stop exit 3), which is the same defect reaching a
   refusal the goal does raise. → **T13**.
5. *CI, found by neither the adversary nor the local gate.* Two more failures on the hosted runners:
   - `Step_OverAThousandRequests_WaitsNoLongerThanTheBudgetOnceItsTickIsTakenOut` — 84,382,720 ns on
     ubuntu and 10,592,768 ns on macOS against the 5,000,000 ns budget. T7 measured 167,935 ns here and
     the adversary reproduced that at 5× the size, so the budget holds on Windows named pipes and not on
     the Unix path. *Speed* is a *Done when* item. → **T14**.
   - `Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly` — on the
     Windows runner the pipe's access rules read `BUILTIN\Administrators`, not `runnervm97w80\runneradmin`.
     The test asks the pipe to name the current user by name, which is not what Windows writes when the
     process runs as an administrator. *Locked down* is a *Done when* item. → **T15**.

**The goal has grown past its plan.** Six tasks added to nine is more than half, so from here only a
*Done when* item that is not met earns another task (workflow doc, *Keep the goal the size it was
approved at*).

**Notes for review.** Both entries are the two `PublicAPI.Unshipped.txt` files, reasoned at T1, T2 and T7;
the adversary confirmed each has its line and hides nothing, and that the new `benchmarks/baselines.jsonl`
line is a first baseline rather than a re-record (reasoned at progress.md:597).

**Probes that held** (recorded so a later session does not redo them): the one-request-at-a-time
guarantee (running each method on the client's thread instead of the host's fails 45 of 56 serve/call
tests); dropping `PipeOptions.CurrentUserOnly` fails the access-rule test; wrong, short, empty and
4,000-character tokens against a live serve all refused with the world unmoved and the run folder
unchanged; eight clients at once over 40,000 requests with no lost, duplicated or misrouted answer;
`econ help --json` and the twelve-method listing; the token compared with `FixedTimeEquals` before the
content length is parsed and before any body byte is read.

**Follow-ups the round added (not tasks).**
- `world:run-to` with a far tick holds the host thread for the whole range and `host:stop` queues behind
  it, so a mistyped tick has to be killed. Worth a bound or a cancellable loop later.
- Argument faults come back as `-32603` internal error (A8), so a client cannot tell a bad argument from a
  host fault by code alone; the message says which.
- Allocation is proved only for a tick with no client connected. Per-request allocation with a client
  attached is unmeasured, and a long-lived agent session is the expected use.
- A Windows named pipe is reachable over SMB by the same user from another machine; `CurrentUserOnly`
  restricts the SID, not the transport. Untested against a same-user remote open.
- The suite holds each scenario's worlds until the whole suite is disposed (already logged at T7).

## 2026-12-15 — T10: the suite's baselines and the verb list come from their own tables

**What changed.** Both failures the adversary found were a list of names written down a second time in a
test, next to the table the code reads.

- `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` recorded
  the fake machine's zero baseline with 39 hand-written `Record` lines, so `engine:core-load-served` (added
  at T7) arrived with no baseline and the pass reported "39 scenarios: 38 passed, 1 failed". It now records
  one per scenario of `engine.Scenarios()`, the suite's own list, so a scenario added to the suite arrives
  with a baseline. The `using var engine = new EngineSuite();` moved up to before the loop; no constant was
  orphaned (every scenario-name constant is still used by the other tests in the file).
- `EconProcessTests.UnknownVerb_ExitsTwo_WithTheUsageMessageOnStandardError_AndNothingOnStandardOutput` held
  the verb list as a literal that T3's `serve` and T4's `call` were never added to. It now interpolates
  `Cli.Verbs.Names`, the one table `Program.Dispatch` and `HelpCommand` both read. That needed
  `<InternalsVisibleTo Include="Economicon.Quality.Tests" />` in `src/Economicon.Cli/Economicon.Cli.csproj`
  beside the line Cli.Tests already has (Verbs is internal); the alternative, making `Verbs` public, would
  have put the whole table in the engine's declared API for one test's sake.
- New: `HelpCommandTests.Help_WithJson_ListsTheVerbsInOrdinalOrderOfTheirNames` holds the table itself to the
  ordinal order its own doc comment claims ("the same on every machine and in every culture"). Nothing tested
  that before: every other test over the list derives from `Verbs.All`, so a verb put in out of place would
  have changed help's output and the unknown-verb message with no test failing. This is the acceptance's
  "test that adds no verb and still sees the table's own order".

**Evidence.**

- Red first: `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` failed with
  "39 scenarios: 38 passed, 1 failed" (5 m 50 s); green after, 1 passed in 7 m 32 s.
- `UnknownVerb_ExitsTwo_WithTheUsageMessageOnStandardError_AndNothingOnStandardOutput`: 1 passed, 122 ms.
- The order test fails when reverted: renaming the table's first verb `bench` to `zbench` makes it fail
  (1 failed, 44 ms); `Verbs.cs` was restored and `git diff` on it is empty.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 45.7s`.
- **`pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 733.7s`** (build 38.1 s, tests (all) 692.2 s,
  guard scan 3.4 s). The local half of the third acceptance item is met: the two slow-tier failures this goal
  introduced are gone, and nothing else on this machine is red. Neither of the `ConnectionFile` races the
  adversary's `-Full` hit (`PublicApiGateTests`, `ServedQueryTests`) came back in this pass — they are
  intermittent and T11 and T13 own them.
- Looked at it, not only at the tests: `econ frobnicate` prints `Unknown command 'frobnicate'. Commands:
  bench, call, content, diag, hash-trail, help, info, inspect, replay, rules, run, serve, sweep` and exits 2,
  and `econ help --json` lists those thirteen names in that same order, which `sorted(names) == names` holds
  for.

**The third acceptance item's CI half carries to T14 and T15.** "CI on the branch head is green on all three
platforms" cannot be reached by T10 alone: the ubuntu and macOS step-budget failure is T14's and the
administrator access-rule failure on the Windows runner is T15's. T10 fixed the two failures that were red on
all three platforms; `finish-goal` confirms the whole gate.

**Notes for review this change added.** None new. `src/Economicon.Cli/Economicon.Cli.csproj` is not a file
the guard scan lists, and the two `PublicAPI.Unshipped.txt` notes are the ones reasoned at T1, T2 and T7.

**Follow-ups noticed (not tasks).**
- The engine suite's scenario list is still only read, never asserted against anything: nothing would notice a
  scenario dropped from it. The count assertion in the suite pass derives from the same list, so it cannot.

## 2026-12-15 — T11: the connection file is withdrawn patiently and read without crashing the client

**What changed.** `ConnectionFile.Remove` no longer deletes the file in one try. It spins over a delete that
tolerates `IOException` and `UnauthorizedAccessException` for one second and then gives up quietly, so a
client still reading `control.json` cannot take down the serve that is ending: the run reaches `Finish()`,
writes its report and exits with the documented code. `ConnectionFile.TheFileIfItOpens` now also treats
`UnauthorizedAccessException` as "not readable yet", because a file Windows is unlinking is open to nobody —
the open is denied rather than reported in use — so `econ call` says no world is being served and exits 3
instead of printing a stack trace. The two-process test needed a program that is started and left running:
`Command`'s process plumbing moved into `RunningCommand` (start, wait, stop with its children on dispose) and
`Command.RunAsync` is now three lines over it; no behavior there changed.

**Evidence.**
- Red first, all three on the unfixed code: `ConnectionFileTests` (2) and
  `Call_WhereTheConnectionFileCannotBeRead_SaysNoWorldIsServed_AndExitsWithTheEngineCode` — 3 failed, 0
  passed, 64 ms. The first two threw `IOException` out of `Remove`, the third `UnauthorizedAccessException`
  out of the verb. Green after: 3 passed, 1 s.
- `Stop_WhileAClientHoldsTheConnectionFileOpen_FinishesTheRun_AndTakesTheFileWithIt` (new, slow tier, two
  processes over the real CLI): 1 passed, 645 ms. Reverted to the pre-fix `ConnectionFile.cs` it fails with
  the serve's exit `-532462766` and `Unhandled exception. System.IO.IOException: The process cannot access
  the file ... control.json because it is being used by another process` — the bug the adversary found,
  reproduced end to end.
- `EconProcessTests`: 6 passed, 13 s. `DotnetBuildTests` and `ChildProcessTimeoutTests`, the other users of
  the moved process plumbing: 11 passed, 10 s.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 64.1s`.
- Looked at it, not only at the tests: started `econ serve scenarios/diag-load.json --runs tmp/t11-look`, held
  `control.json` open from another process, and ran `econ call host:stop --run <run>` against it. The call
  answered `{"jsonrpc":"2.0","id":1,"result":{"tick":0}}` and exited 0, the file was still there 300 ms later
  while the hold lasted, and gone half a second after letting go; the serve printed `Served 'engine:diag-load'
  to tick 0. Pass.` and exited 0, and `report.json` holds `"pass": true`. Then, with `control.json` made
  unreadable, `econ call host:stop --run <run>` printed `No world is being served out of '<run>'.` and exited
  3, with no stack trace.

### Decision: how patient the withdrawal is (T11, 2026-12-15)
**Options:** the reader's own 250 ms (`WhileAServeHoldsIt`, measured at T3 as what a publish or unlink takes to
pass), or a longer wait of its own. Both end the same way — give up and leave the file — and differ only in
what they cost: a reader that waits is a client being kept waiting for an answer it could have at once, while
the withdrawal waits after the world has stopped, with nothing left to do but exit, so waiting costs nothing
that anybody sees.
**Sources:** the T3 measurement in this file (2,267 of 20,000 reads of a file renamed into place and deleted
again hit the moment); no new experiment, the two options differ by a constant.
**Chosen:** one second, as `WhileAClientReadsIt`, separate from the read side. It covers a client read that a
loaded machine stretched well past the measured moment, and it lets the end-to-end test hold the file 300 ms
past the stop and still see the file withdrawn — a margin that only gets safer on a busy PC, since load makes
the serve slower to reach the delete, never slower to let go. Cheap to reverse: one constant.

**Notes for review this change added.** None new; the two `PublicAPI.Unshipped.txt` notes are the ones
reasoned at T1, T2 and T7.

**Follow-ups noticed (not tasks).**
- `CallCommand.AskIt` catches only `IOException` around connecting to the pipe and calling over it. A pipe
  owned by another user would deny the connect with `UnauthorizedAccessException` and `econ call` would print
  a stack trace. Nothing the repo reaches does that today (T15 covers who may open the pipe), and T11 is
  scoped to the connection file, not the connection.

## 2026-12-15 — T12: a maximal request is answered and an oversized header block is refused

**What changed.** `ControlRequestReader.HeaderBlockLength` refused a header block only when a *fill* had
brought in more than `HeaderByteLimit` bytes without finding a blank line, and it filled up to
`HeaderByteLimit + 1` (257) bytes, so a block whose blank line ended at exactly 257 was accepted. The buffer is
`HeaderByteLimit + ContentByteLimit` (65792) bytes, so a 257-byte block with content at the 65536-byte limit
made `TryFillContent` ask `Stream.Read` for bytes at offset 65793 — an `ArgumentOutOfRangeException` thrown out
of `TryRead`, whose documented contract is that it never throws. The check now tests where the block *ends*
(`blankLine > HeaderByteLimit`, or no end at all within the limit), before accepting it, so the longest block
the reader will accept is 256 bytes and no read can run past the buffer. A refusal names the limit, as the
content-length refusal beside it does.

**Evidence.**
- Red first: `TryRead_AHeaderBlockOneByteOverItsLimit_IsRefusedByName` failed with
  `System.ArgumentOutOfRangeException (Parameter 'count')` from `MemoryStream.Read` ← `Fill` ← `TryFillContent`
  ← `TryRead`; `TryRead_AHeaderBlockAndContentBothAtTheirLimits_IsRead` (header block 256, content 65536)
  passed already, and both pass now. 46 `ControlRequest*` tests green in 563 ms.
- `Serve_OfRequestsAtTheHeaderAndContentLimits_AnswersEachInsideThemAndRefusesEachPast` (fast, 300 cases) and
  its `Slow` twin (5,000 cases) serve each drawn request through a real `ControlConnection`: header block in
  [254, 258] bytes, content in [65534, 65538] bytes, a wrong `Content-Length` one case in five, and the shared
  `MessageDamage` on top. Each case must be answered or refused, exactly one response, `result` only inside both
  limits. Both green (139 ms and, with the other slow fuzz test, 1 s).
- The fuzz test fails against the reverted fix: CsCheck shrank to exactly `header block 257, content 65535,
  length error 0, as framed True`, seed `axNVADTvTl21` (`-e CsCheck_Seed=axNVADTvTl21`); with the fix back, the
  same seed passes in 94 ms.
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 53.9s (build 12.5s, fast tests 32.9s, guard scan 8.4s),
  with the two `PublicAPI.Unshipped.txt` notes reasoned at T1, T2 and T7 and nothing new.

**Looked at it, not only the tests.** Served `scenarios/diag-load.json` over a real named pipe and sent three
requests straight down the pipe (`world:set-tunable` with a padded tunable name), reading each answer:
header block 256 + content 65536 (65792 bytes, the largest request there is) was answered with a 65628-byte
response; header block 257 came back `{"jsonrpc":"2.0","id":null,"error":{"code":-32600,"message":"the header
block is over its limit of 256 bytes."` and content 65537 came back with the matching content refusal. The
serve logged `Lost a control client: Pipe is broken.` for the two refused ones, because the host refuses on the
first 257 bytes and closes while the client is still writing the rest — the refusal reached the client first.
`econ call host:stop` then ended the run with `Pass`.

**Notes for review this change added.** None.

**The end-to-end drive moved to the slow tier.** `AWorldDrivenThroughCallAlone_AnswersEachStepOfTheDrive`
failed the 3 s fast-test cap twice while this task was finishing (3.2 s, then 3.1 s), which made the gate red;
alone it runs in 224 to 533 ms. It drives one live serve with fourteen pipe round trips, so it is the one fast
test whose cost is a loaded PC's to decide, and the gate's own message offers the two remedies: speed it up or
mark it `[Category("Slow")]`. Trimming steps would cost exactly the coverage the test exists for (every control
method in the order an agent sends them, over a single serve), so it is now `Slow`: unchanged assertions, run
by `check.ps1 -Full` and by CI at every push, just not between TDD steps. Reason for the review note on a test
whose category changed: it is an end-to-end integration test that no longer fits the fast tier's budget on a
busy machine, not a test weakened to get green. Fast gate GREEN in 38.6s afterwards.

**Follow-ups noticed (not tasks).**
- None.

## 2026-12-15 — T13: a refusal reaches a client in another process before the connection closes

**What changed.** `ControlListener.Drain(Stream)` sends what the host wrote on its way before the host closes a
client's connection, and `ServedWorld.ServeOneClient` calls it after `ControlConnection.Serve` returns and
before the `using (client)` block disposes the transport (`ServedWorld.cs:229`). On a named pipe the drain is
`WaitForPipeDrain`; on a loopback socket it shuts the sending half down and reads out what the client is still
sending, bounded at 250 ms, so the close that follows finds nothing unread.

**The diagnosis above was half right, and the measurement says which half.** Round 1 finding 4 (line 786)
blamed the pipe: "nothing drains it, so the bytes go nowhere and the caller sees `Pipe is broken`". Measured
with a no-op `Drain` (just `Flush`) in place of the real one, the pipe test passes (122 ms) and the loopback
test fails (120 ms). `NamedPipeServerStream.Dispose` calls `CloseHandle`, which leaves what is in the pipe's
buffer readable by a client that reads it later; the data-loss warning in the pipe documentation is about
`Disconnect`, which the listener never calls. A `NetworkStream` closed while bytes it received sit unread is
*reset*, and a reset throws away whatever the client had not read — that is the real defect, and it is the one
Linux and macOS hit, because `ControlListener.Start` binds loopback wherever pipes keep no access rules.
`Pipe is broken` in the earlier runs came from the client's *write* of a request the host had already refused
and stopped reading, not from the answer being lost.

**Evidence.**
- `Drain_OfALoopbackConnectionClosedBeforeTheClientRead_StillDeliversWhatTheHostWrote` fails when the socket
  arm of `Drain` is reverted to a bare `Flush` and passes with it (111 ms).
  `Drain_OfAConnectionClosedBeforeTheClientRead_StillDeliversWhatTheHostWrote` is the pipe's half of
  acceptance 3; it passes with the drain and, on Windows, also without it, for the reason above.
- `Call_CarryingATokenThatIsNotThisRuns_SaysTheTokenWasWhatWasWrong_AndExitsWithTheEngineCode` (new, in
  `CallCommandTests`): a real `econ` binary calling a live serve whose connection file carries a token that is
  not this run's gets exit 3 and the refusal naming the token, not a broken pipe. It passes on this machine
  with the host-side `Drain` call and without it, because a Windows pipe keeps its buffer through a close;
  no test here goes red on the host-side call alone. The measured red for the drain itself is the loopback
  `ControlListener` test above. Note that the CI run before this fix (49593476843) saw no `ServedQueryTests`
  failure on ubuntu either, so on a hosted Linux runner the client happens to read before the host closes;
  the loss is real (the loopback test proves it) but not reliably timed by the CLI tests.
- `ServedQueryTests` (acceptance 2 and 4): 14 tests in Release pass, including
  `FieldImage_OfAStoreNoPictureCanBeDrawnOf_IsRefusedSayingWhatWasWrong` for both "no grid shape" and "is not
  a table store"; 10 Release runs in a row before the fix was wired, all green, so the flake round 1 recorded
  was already gone with T11's connection-file patience.
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 32.7s (build 8.6s, fast tests 21.3s, guard scan 2.9s).

**Looked at it, not only the tests.** Ran the Release `econ.exe` as a real serve of `scenarios/core-load.json`
and called it from separate `econ call` processes. With this run's token, `world:tick` answered
`{"tick":0}`, exit 0. With a token overwritten in `control.json`, the call printed
`{"jsonrpc":"2.0","id":null,"error":{"code":-32001,"message":"the request carried no token, or not this run's
token."}}` and `The world refused the request (-32001)`, exit 3. Three more host-raised refusals arrived the
same way, each with its own message and exit 3: an unknown store (`-32603`, "The world has no store
'engine:nosuch'."), `world:field-image` of `engine:core-load-total` ("has no grid shape, so its 1 rows are no
grid"), and of `engine:entity-ids` ("is not a table store") — the last being exactly what `ServedQueryTests`
once saw as a closed connection. `econ call host:stop` ended the run.

**Chose a static `Drain` on the listener over a draining `Stream` wrapper** returned from `AcceptAsync`: the
wrapper would hide the concrete transport type every other part of the listener works with and add a layer of
indirection for one call site, while `Drain` is the transport knowledge the listener already owns. Cheap to
reverse either way.

**The timeout is a `const int`, not a `TimeSpan`.** `EconomiconNet_HoldsNoStaticStateANetworkCouldReachOrChange`
fails on any static field that is not a literal or a readonly primitive, and a `static readonly TimeSpan` is
neither, so the 250 ms bound is `WhileAClientIsStillSendingMs`.

**Notes for review this change added.** `src/Economicon.Net/PublicAPI.Unshipped.txt`: `ControlListener.Drain`
is declared, because the host that owns a connection needs a way to send what it wrote on its way before it
closes it, and the host lives in another assembly.

**Follow-ups noticed (not tasks).**
- The host-side `Drain` call has no test that goes red on Windows, because a Windows pipe keeps its buffer
  through a close. Making one would mean a way to ask `ServedWorld` for a loopback listener on Windows, which
  is production code added for a test; CI's Linux and macOS jobs cover it instead.

**CI at the push before this one (49593476843, the full gate) was red on T14 and T15, not on anything T13
touches.** ubuntu-latest failed only `Step_OverAThousandRequests_WaitsNoLongerThanTheBudgetOnceItsTickIsTakenOut`
(82,297,728 ns against a 5,000,000 ns budget), which is T14's whole subject. windows-latest failed only
`Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly`, where the runner's pipe
names `BUILTIN\Administrators` instead of `runnervm97w80\runneradmin` because the runner's user is an
administrator — T15's whole subject. `compare-trails` failed behind them. Both are planned tasks still to come,
so nothing there is for this task to fix.

## 2026-12-15 — T14: the step round trip on Linux and macOS

**What changed.** Both ends of a loopback control connection now send a write at once instead of holding it
back for an acknowledgement: `ControlListener.AcceptAsync` sets `NoDelay` on every socket it accepts
(`ControlListener.cs:155`) and `ControlClient.TheLoopbackPortAt` sets it on the one it connects
(`ControlClient.cs:178`). Nothing else about the transport, the framing or the host's loop changed.

### Decision: why a step round trip costs 84 ms on ubuntu and 10.6 ms on macOS against 0.17 ms here (T14, 2026-12-15)

**The question.** CI measured the control path at 82,297,728 ns on ubuntu-latest against a 5,000,000 ns budget,
and 10.6 ms on macOS, where this Windows PC measures 170,000 ns. Three platforms, three numbers, and the code
is the same on all three — so either the Unix transport does something the Windows named pipe does not, or
the budget is wrong for a hosted runner.

**Measured, not guessed.** Both sides of the protocol write a message as *two* writes — a header and then its
content (`ControlClient.Send`, `ControlConnection.cs:160-161`) — and on Linux and macOS the endpoint is a
loopback TCP socket (`ControlListener.StartOnLoopback`), where Nagle's algorithm is on by default. Nagle holds
a small write back until the write before it has been acknowledged, so the second write of each message waits
for the first to be acknowledged, and TCP's delayed acknowledgement does not send that acknowledgement for as
much as 40 ms on Linux. A request and its answer pay that once each.

I reproduced the exchange outside .NET to measure the kernel rather than the engine: a Python client and host
over loopback TCP, framing exactly as the control API does (header write, content write, the header read a
byte at a time), 300 round trips, run on this machine's WSL2 Ubuntu-24.04 (Linux 6.18.33.2) and on Windows
(`tmp/t14/pingpong.py`, not committed — scratch):

| | median | 99th | maximum |
|---|---|---|---|
| Linux, Nagle on, two writes a message | **87.998 ms** | 88.243 ms | 100.010 ms |
| Linux, Nagle on, one write a message | 0.138 ms | 0.297 ms | 0.343 ms |
| Linux, Nagle off, two writes a message | 0.153 ms | 0.271 ms | 0.415 ms |
| Linux, Nagle off, one write a message | 0.142 ms | 0.227 ms | 0.301 ms |
| Windows, Nagle on, two writes a message | 0.110 ms | 0.157 ms | 0.237 ms |
| Windows, Nagle off, two writes a message | 0.121 ms | 0.192 ms | 0.267 ms |

87.998 ms against CI's 82.3 ms, on the same shape of exchange, with Nagle the only thing between 88 ms and
0.15 ms. Turning it off on one end only leaves exactly half the cost, which is what one late acknowledgement
per direction predicts:

| Nagle off on | median | 99th | maximum |
|---|---|---|---|
| neither end | 87.998 ms | 88.531 ms | 92.033 ms |
| the client only | 43.997 ms | 44.375 ms | 44.876 ms |
| the host only | 43.999 ms | 44.331 ms | 47.974 ms |
| both ends | 0.155 ms | 0.293 ms | 0.308 ms |

So the answer to the acceptance item's question: **the Unix transport is TCP and the Windows one is not.**
A named pipe has no Nagle, no delayed acknowledgement and no congestion control — it is a kernel buffer, and
a write to it is readable at once, which is why this PC measures 0.17 ms and why the same two writes cost
nothing here. Windows loopback TCP does not stall either (0.110 ms above), so the wait is Linux's and macOS's
delayed-acknowledgement timers, not TCP as such: Linux's floor is 40 ms, macOS's is shorter, which is the
whole difference between 84 ms and 10.6 ms. Both are the same defect.

**Options.**
- *Turn Nagle off on both ends (`Socket.NoDelay`).* 0.155 ms measured. One line each side. It is what a
  request/response transport does — the exchange is one short message at a time, so there is never a second
  small write for Nagle to coalesce it with, and nothing to gain from waiting. It survives a protocol change:
  a later answer written in more than two pieces still sends at once.
- *Write each message as a single write.* 0.138 ms measured, equally good, and one syscall instead of two.
  But it leaves the trap armed: it fixes the symptom by never giving Nagle two writes, and the next change
  that frames an answer in two pieces (a longer header, a store listing written in chunks) brings the 88 ms
  back with nothing to point at. It also costs a copy on the host side, which builds its header into a stack
  buffer and its content into a separate writer (`ControlConnection.cs:155-161`).
- *Loosen the budget.* Not available, and not warranted: the evidence says the code was wrong, not the budget.
  The budget is met with 32 times its headroom once Nagle is off.

**Sources.** The measurements above, run in this session on this machine's Linux kernel and on Windows. The
mechanism is RFC 896 (Nagle) and RFC 1122 §4.2.3.2 (delayed acknowledgement, "must not be more than 0.5 s",
in practice 40 ms on Linux); no external source is cited for the numbers, because the numbers are mine.

**Chosen: Nagle off on both ends.** It is the one that stays correct when the framing changes, it is one line
on each side, and the measurement shows it reaches the same floor as the alternative. Cheap to reverse: delete
the two lines.

**The budget is not wrong, so nothing is parked (acceptance 3).** Linux and macOS reach 0.15 ms in the
reproduction and the budget is 5 ms. The miss was a defect in the transport, and it is fixed.

**Evidence.**
- `AcceptAsync_OfALoopbackConnection_GivesOneThatSendsWithoutWaitingToBeAcknowledged` (new, in
  `ControlListenerTests`): red before the fix (`Expected: True, But was: False`), green after. It catches the
  host end being left to hold its answer back.
- `ConnectTo_ALoopbackAddress_GivesAConnectionThatSendsWithoutWaitingToBeAcknowledged` (new, in
  `ControlClientConnectionTests`): the same for the client end. Two tests and not one because the one-sided
  measurement above shows either end alone still costs 44 ms, so a fix to one end is not the fix.
- `Step_OverAThousandRequests_WaitsNoLongerThanTheBudgetOnceItsTickIsTakenOut` in Release on this machine:
  control path median 206,168 ns, round trip median 207,871 ns, 99th 434,175 ns, maximum 860,100 ns over
  1,000 requests; tick median 1,703 ns. Windows takes the pipe, so this number is unchanged by the fix — the
  platforms it changes are the two CI measures.
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 40.2s (build 11.6s, fast tests 24.7s, guard scan 3.9s).

**Looked at it, not only the tests.** Ran the Release `econ.exe` as a real serve of `scenarios/core-load.json`
and drove it from separate `econ call` processes over the live connection file: the method list came back
whole, three `world:step` calls answered ticks 1, 2 and 3, `world:tick` answered 3 without moving it,
`world:state-hash` answered `f302d44c24176f8e`, and `host:stop` answered tick 3 and took `control.json` away
with it. So the socket option changed nothing about what a client sees but the wait. This PC takes the pipe,
though, so the path the fix is for is only measurable on CI; those numbers are what the new step below reports.

**Notes for review this change added.** `.github/workflows/ci.yml`: one step that runs the round-trip test
again with the output turned on, because the gate judges the budget but reports a passing test's numbers
nowhere, and the goal asks for the 99th percentile and maximum beside the median on all three platforms.
It only prints; the gate is still what fails the job on the budget.

**Chose `internal` for `ControlClient.TheLoopbackPortAt` over leaving it private**: on Windows the client takes
the pipe, so a test here reaches the loopback path no other way. It mirrors `ControlListener.StartOnLoopback`,
which is internal for the same reason.

**Follow-ups noticed (not tasks).**
- The client reads a response header one byte at a time (`ControlClient.OneByte` → `Stream.ReadByte`), which
  is a syscall a byte on a socket: about 22 for the usual header. It costs tens of microseconds against a 5 ms
  budget, so it earns no task, but a buffered read would be the obvious thing to do if the budget ever got
  tight.
- Both ends still frame a message as two writes. Nothing waits on that now, but one write would halve the
  syscalls per message.

### The second half: macOS was measuring the machine, not the control path (T14, 2026-12-15)

With Nagle off, CI run 49602057488 turned ubuntu green and left macOS red at 10,590,848 ns -- the same
10.6 ms it read before the fix, which looked at first like a second cause in the transport. It is not. The
new reporting step runs the same test again on its own in the same job, and there macOS read **101,792 ns**.
One job, one commit, the same test: 10.59 ms under the gate, 0.10 ms on its own.

**What the difference is.** `quality/TestAssemblyInfo.cs:4` makes every test assembly
`[assembly: Parallelizable(ParallelScope.Fixtures)]`, so this fixture was measuring a wait while however many
other fixtures held the machine -- 2,030 s of full suite on a three-core hosted macOS runner. Every other
measuring fixture in the repo is already `[NonParallelizable]` for exactly this reason, each saying so in a
comment above the attribute (`ServedAllocationTests`, `BenchAddedCostTests` and the rest); the one fixture
that measures a *latency* was the one that had been left out.

**Measured here too, to be sure it is the parallel fixtures and not macOS.** The same test, in the same
`dotnet test tests/Economicon.Cli.Tests -c Release` run of the whole assembly, before and after the attribute:

| | median | 99th | maximum |
|---|---|---|---|
| beside the assembly's other fixtures | 394,800 ns | 39,321,599 ns | 162,910,900 ns |
| `[NonParallelizable]`, same whole-assembly run | 205,864 ns | 491,519 ns | 764,600 ns |
| the fixture alone, for reference | 206,168 ns | 434,175 ns | 860,100 ns |

Twice the median and eighty times the 99th, on a PC with more cores than a hosted macOS runner. The budget
is on the median, which is why this PC still passed while a three-core runner did not.

**Chosen: `[NonParallelizable]` on the fixture.** It is the repo's own convention for a measuring fixture, it
costs nothing but the fixture's own two seconds of serial time, and it leaves the budget and the measurement
untouched -- the test still measures 1,000 real round trips against 5 ms. The alternative, raising the budget
until a runner under full load fits under it, is the owner's to make and is not warranted: the control path
is 0.10 ms on the very runner that read 10.59 ms.

**Numbers from CI run 49602057488** (commit 016b9ef8, the reporting step, each over 1,000 requests):

| platform | round trip median | 99th | maximum | control path (median less the median tick) |
|---|---|---|---|---|
| ubuntu-latest | 83,967 ns | 209,919 ns | 1,870,838 ns | **83,056 ns** |
| macos-latest | 103,423 ns | 354,303 ns | 1,418,875 ns | **101,792 ns** |
| windows-latest | 501,759 ns | 1,622,015 ns | 1,722,900 ns | **496,832 ns** |

All three are under the 5 ms the goal asks for, ubuntu by 60 times and macOS by 49. Before this task ubuntu
was 82,297,728 ns.

**What the rest of CI run 49602057488 was red on.** windows-latest failed two tests, neither of them the
budget: `Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly`, which is T15's
whole subject (the runner's pipe names `BUILTIN\Administrators`), and
`Stop_WhileAClientHoldsTheConnectionFileOpen_FinishesTheRun_AndTakesTheFileWithIt`, which left `control.json`
behind. The second one is new: it is the first completed run to carry T13's fix, and it is the same lesson as
this task's -- `ConnectionFile.Remove` waits one second for a reader to let go and then deliberately leaves
the file rather than take down a run that is ending, and a runner busy enough to stretch a 300 ms hold past a
second reaches that give-up path. A machine under load is an input this goal's own use reaches, so it is a
new task, **T16**, rather than a follow-up. `compare-trails` fails behind both, as it needs the gate's
artifacts.
**Green on all three, measured inside the full gate (CI run 49613161185, commit 18d35a6c).** The budget test
passed in all three `check` jobs, and the reporting step beside it read, each over 1,000 requests:

| platform | round trip median | 99th | maximum | control path (median less the median tick) |
|---|---|---|---|---|
| ubuntu-latest | 96,255 ns | 149,503 ns | 1,062,829 ns | **93,632 ns** |
| macos-latest | 75,775 ns | 199,679 ns | 687,125 ns | **74,648 ns** |
| windows-latest | 522,239 ns | 815,103 ns | 2,726,200 ns | **515,712 ns** |

Every median is under the 5 ms the goal asks for, and so is every 99th percentile and every maximum but
windows' 2.7 ms, which is still half the budget. ubuntu and macOS were 82.3 ms and 10.6 ms when this task
started. The third acceptance item does not apply: the evidence said the measurement was wrong, not the
budget, so nothing was loosened.

**What run 49613161185 is still red on** (ubuntu-latest, macos-latest and native-aot are green):
`Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly` on windows-latest, which
is T15's whole subject, and once in the nested gate `Call_CarryingATokenThatIsNotThisRuns_SaysTheTokenWasWhatWasWrong_AndExitsWithTheEngineCode`
 with `IOException: the process cannot access control.json because it is
being used by another process` -- the same busy-machine reader race as T16's, on the read side rather than the
withdrawal side, so T16's session should look at both. `Stop_WhileAClientHoldsTheConnectionFileOpen_...`,
red in the run before, passed this time: it is a race that a loaded runner loses only sometimes.
`compare-trails` fails behind windows, as it needs every job's artifact.

**Notes for review this change added.** None new; the `.github/workflows/ci.yml` and two
`PublicAPI.Unshipped.txt` notes are the ones reasoned above and at T1, T2 and T7.

## T15 - Prove the pipe is limited to the current user where that user is an administrator (2026-12-15)

`Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly` has been red on
windows-latest since T1 and nowhere else: the test expected the pipe's one access rule to name
`WindowsIdentity.GetCurrent().Name`, and on the runner it reads `BUILTIN\Administrators`
(CI run 49613161185: `Expected: < "runnervm97w80\runneradmin" > But was: < "BUILTIN\Administrators" >`,
one rule either way). The listener now reports the rules' **security identifiers** instead of their account
names, and the test expects the one identifier Windows itself matches a caller against.

**What Windows puts in the owner's place, and why the pipe is still this user's alone.** `PipeOptions.CurrentUserOnly`
is not a Win32 flag; .NET builds the descriptor itself. In `NamedPipeServerStream.Create`
(dotnet/runtime, release/10.0, `NamedPipeServerStream.Windows.cs`) it takes
`SecurityIdentifier identifier = currentIdentity.Owner!`, adds a single
`PipeAccessRule(identifier, PipeAccessRights.FullControl, AccessControlType.Allow)` and calls
`pipeSecurity.SetOwner(identifier)`. The matching client check,
`NamedPipeClientStream.ValidateRemotePipeUser`, reads the pipe's owner with `GetOwner` and throws
`UnauthorizedAccessException` unless it equals the client's own `currentIdentity.Owner`. Both sides use
`Owner`, never `User`: the identity a process *owns what it creates as*, which Windows sets to the account on
a standard login and to `BUILTIN\Administrators` on an elevated one.

So on the runner the rule names a group, and that still limits the pipe to this user:

- It is the same identity on both sides. A `CurrentUserOnly` client refuses any pipe whose owner is not its
  own `Owner`, so a serve and a call of the same login reach each other and a login with a different owner
  reaches neither the pipe nor the name.
- Where the owner is `BUILTIN\Administrators`, every process that could pass the rule is already elevated on
  this machine, and an elevated process does not need the pipe: it can take ownership of the connection file,
  read the token out of the serving process, or debug it. The rule is not what stands between them.
- A standard login is unaffected: its owner is its own account identifier, so the rule names that account
  alone, as it did before.
- The per-run token is a second gate on every request either way (T2), and the connection file carrying it
  is written for `me.User` - the account, not the owner - with inheritance dropped
  (`ConnectionFile.CreateAllowingOnlyTheCurrentWindowsUser`), which is why `ServeCommandTests` asks for the
  account name there and is green on the runner.

The alternative, hand-building a `PipeSecurity` naming `me.User` so the rule reads the account on an elevated
login too, was rejected: `CurrentUserOnly` throws if a `PipeSecurity` is also given, so taking that road means
dropping the option on both sides, and with it the client's owner check - the one thing that stops another
login from squatting the pipe name and answering in the host's place. A narrower-looking rule in exchange for
no check at all is a worse pipe.

**Measured: dropping the option fails the test, and why it fails on an elevated login too.** With
`PipeOptions.CurrentUserOnly` taken out of `NewPipeInstance`, the test read five identifiers instead of one
on this standard account:

| pipe | owner | rules |
|---|---|---|
| with `CurrentUserOnly` | the token owner | the token owner: `FullControl` |
| without it | the token owner | `S-1-1-0` (Everyone) and `S-1-5-7` (ANONYMOUS LOGON): `Read, Synchronize`; SYSTEM, `BUILTIN\Administrators` and the account: full |

The owner is the token's either way, so the owner alone does not tell a limited pipe from an open one - the
rules do, which is what the test reads. And the open reading cannot become a single rule on an elevated
login: `Everyone` and `ANONYMOUS LOGON` are not in the process token's own default rules (an event made in
the same process reads `SYSTEM`, the logon session and the account, measured beside it in `tmp/t15-look`), so
they come from the fixed descriptor Windows puts on a pipe created with no security attributes, which does
not vary with the account or its elevation. Dropping the option therefore leaves Everyone able to read the
pipe - exactly the goal's *Locked down* item - and leaves the test red on any Windows account.

**What was looked at.** `tmp/t1-look`, which starts the real listener and connects a `CurrentUserOnly` client
to it: `endpoint pipe://economicon-look`, `limitedToCurrentUser True`,
`accessRuleIdentities [S-1-5-21-192970086-642403924-522199059-1002]`, and the client's bytes arriving. The
reported value is now an identifier rather than `DESKTOP-IG3NH9D\Trenton`; nothing in `src/` reads the
property, so only the report changed.

Chose a failure message over a second test: the assertion now carries what Windows says this process is (name,
account identifier, owner identifier), because the same assertion is read differently on a standard login, an
elevated one and a build runner, and the next reader should not have to guess which machine wrote the
identifier. A Windows-only test proving the unprotected reading on the runner was considered and dropped:
`[Platform]` marks the test skipped elsewhere, and `check.ps1` is red on a skipped test (`scripts/check.ps1:119`)
and notes `[Platform]` as a review item (`scripts/check.ps1:180`).

Fast check green in 31.0s (build 8.4s, tests 19.8s, guard scan 2.8s). No new "Notes for review": the three
listed are the ones reasoned at T1, T2, T7 and T14.

CI on the branch head (run 49637028785, commit ddf3df3e) confirms the fix on an elevated runner:
`Start_NamesTheCurrentUserAndNobodyElseInItsAccessRulesOrElseReportsItIsLoopbackOnly` no longer appears among
the windows-latest failures, and neither does `Call_CarryingATokenThatIsNotThisRuns_SaysTheTokenWasWhatWasWrong_AndExitsWithTheEngineCode`,
which had raced on `control.json` in run 49613161185. ubuntu-latest and native-aot are green; macos-latest was
cancelled by the hosted queue. The one remaining windows-latest failure is T16's subject,
`Stop_WhileAClientHoldsTheConnectionFileOpen_FinishesTheRun_AndTakesTheFileWithIt`
(`control.json` still on disk after the run, `tests/Economicon.Quality.Tests/EconProcessTests.cs:159`), and
`compare-trails` fails only because it needs every job's artifact. So acceptance item 4 is met for this test and
the job turns green when T16 lands.

Follow-up noticed (not T15's): the fast check went red once on this loaded PC with
`NoTestFileButTheSampleDataPacksOwn_NamesOne` at 4.4s against the 3s fast-tier budget (the same run built in
89.8s against 10.3s when the machine was quiet, and the test passed in the re-run). The test reads the sample
packs off disk, so it is I/O-bound and will trip the budget again whenever the owner is playing; it belongs in
`[Category("Slow")]` or should stop touching disk. Nothing in this goal reaches it.

## 2026-12-15 — T16: a client cannot hold up the connection file's withdrawal

**What changed.** A client now opens `control.json` sharing its deletion
(`ConnectionFile.SharedSoTheServeCanWithdrawIt` = `FileShare.ReadWrite | FileShare.Delete`, used by
`TheFileIfItOpens`), so the serve's unlink takes at once however long the client holds the file, and the
client goes on reading the bytes it opened. The one-second patience stays, renamed
`WhileAnotherProgramHoldsIt`, for the only reader that can still block an unlink: a program that opened the
file some other way (an editor, a scanner, the owner reading it). `docs/formats/connection-file.md` records
the share mode as part of the contract, since any client in any language reading the file has to hold it that
way or leave the file behind.

**Why the one second was not enough, measured rather than guessed.** T11 chose the second on the reasoning
that "load makes the serve slower to reach the delete, never slower to let go". The second half is wrong: the
thing that has to let go is the *reader*, and a reader that means to hold the file for 300 ms holds it for as
long as the machine takes to run its continuation. `tmp/t16-look` measures exactly that — a reader opens the
file, `await Task.Delay(300 ms)`, closes it, while a thread beside it withdraws the file with the production
spin and patience, 20 rounds per row, on this 16-core PC with N busy tasks spinning:

| busy tasks | median hold | longest hold | holds past the second | `control.json` left behind |
|---|---|---|---|---|
| 0 | 311 ms | 326 ms | 0/20 | 0/20 |
| 16 | 357 ms | 658 ms | 0/20 | 0/20 |
| 32 | 695 ms | 863 ms | 0/20 | 0/20 |
| 64 | 770 ms | 1,049 ms | 2/20 | 0/20 |
| 128 | 813 ms | 1,163 ms | 2/20 | 1/20 |
| 256 | 821 ms | 1,541 ms | 6/20 | 3/20 |

That is the CI failure reproduced on this machine: a 300 ms hold stretched to 1,541 ms and the withdrawal gave
up with the file still there, which is what windows-latest reported in run 49602057488. No patience fixes it,
because the number it would have to cover is the reader's scheduling on a two-core runner under the whole
suite, not anything the serve knows. Raising it also makes the opposite case worse: the patience is exactly
how long a serve lingers when a reader never lets go at all.

**What the withdrawal waits for instead: nothing a client does.** Windows refuses `DeleteFile` on a file whose
readers did not share deletion, and allows it at once when they did — and since Windows 10 1709 the name
disappears with the call (NTFS POSIX delete) instead of lingering until the last handle closes. Measured here
(`Microsoft Windows NT 10.0.26300.0`, same harness):

| the reader holds it | delete while it is open | name gone at once | reader goes on reading |
|---|---|---|---|
| `FileShare.Read` | `IOException`, in use by another process | — | — |
| `FileShare.ReadWrite \| FileShare.Delete` | succeeds | yes | yes |

and under load, with the reader sharing deletion, 0 of 20 rounds left the file behind at 128 and 256 busy
tasks — including 13 of 20 rounds whose hold ran past the whole patience. The hold stops being a quantity the
serve has to beat. Unix never had the problem: `unlink` takes while readers hold the file open.

### Decision: how a client stops blocking the withdrawal (T16, 2026-12-15)
**Options:**
- *The client shares the file's deletion.* One share mode on the read side; the withdrawal is unconditional
  against any client, and the patience shrinks to its real job (another program's handle). Any program may
  still open and read `control.json` however it likes, including `Get-Content` and `cat` — it just blocks the
  unlink, as it does today.
- *The serve holds the file open with `FileOptions.DeleteOnClose` from the moment it publishes it.* Windows
  unlinks it when the serving process exits whatever any reader does, which also covers a serve that is
  killed. Rejected: the serve's handle then carries `DELETE` access, and Windows refuses any later open whose
  share mode does not include `FileShare.Delete` — so `Get-Content control.json`, `cat`, an editor and every
  client not written for this engine would be refused the file outright. That trades the visibility rule
  (`.claude/rules/visibility.md`: an agent sees what a developer sees) for a case the run folder already
  tolerates.
- *A longer patience.* Rejected on the measurement above: the number is the reader's, not the serve's, and it
  is also how long a serve lingers for a reader that never lets go.
**Sources:** `tmp/t16-look`, the two tables above, run on this PC in this session; .NET's own read path
(`File.ReadAllText` opens `FileShare.Read`) is what made the old reader block.
**Chosen:** the client shares the file's deletion. Cheap to reverse: one constant and the share mode it names.

**Tests.** The red step was the acceptance test made deterministic: holding the file 1,500 ms instead of
300 ms failed exactly as CI did (`control.json` left behind, `EconProcessTests.cs:159`). Green:
- `Stop_WhileAClientHoldsTheConnectionFileOpen_FinishesTheRun_AndTakesTheFileWithIt` now holds the file the
  way a client holds it, across the serve's whole shutdown, and asserts the file is gone *while the handle is
  still open* and that the client reads on through the withdrawal. There is no delay and no margin left in
  it, so no load can make it late. Five runs of the fixture with 24 busy spinners on this 16-core PC: green
  five times, 10 s per run against 1 s idle, so the machine was in fact loaded.
- `Stop_WhileAReaderNeverLetsGoOfTheConnectionFile_StillFinishesTheRun` (new) holds the file `FileShare.Read`
  through the serve's exit and asserts the run still ends with exit code 0 and a passing report. It asserts
  nothing about the file, which is platform-dependent; its claim is that the run is never lost to a reader.
- `Remove_WhileAClientHasTheFileOpenTheWayAClientReadsIt_TakesTheFileWithoutWaitingForIt` (new, unit) is the
  same property one level down; the two existing `Remove_` tests keep covering the other-program reader,
  waiting and then giving up.
The link between the share mode the tests hold the file with and the one the client uses is the one constant
both name, not an assertion: a client's read is microseconds long, so no test can catch a real `ReadFrom`
mid-read.

**What was looked at.** A real serve driven through the CLI (`tmp/t16-look/runs`): `econ serve
scenarios/diag-load.json`, the connection file opened the way a client opens it, `econ call host:stop --run`
answered `{"jsonrpc":"2.0","id":1,"result":{"tick":0}}` and exited 0, the serve printed `Served
'engine:diag-load' to tick 0. Pass.` and exited 0, `control.json` was already gone while the handle was still
open, the handle still read `{"formatVersion":1,"runI`, `report.json` says `pass: True`, and the run folder
holds `commands.ecmd, log.jsonl, replay.erpl, report.json` and nothing else.

**Notes for review this change added.** None new; the three listed (`ci.yml` and the two
`PublicAPI.Unshipped.txt`) are the ones reasoned at T1, T2, T7 and T14.

**CI on the fix (run 49647836329, 2026-12-15).** The subject test passed on all three systems; the run was
still red, in one place on windows-latest and macos-latest: the *nested* gate `PublicApiGateTests` runs
inside the full gate, whose fast tier failed on the sibling test
`Remove_WhileAReaderHoldsTheFileOpen_WaitsForTheReader_AndTakesTheFileOnceItLetsGo`
(`stillWaitingForTheReader` was false and the file was still there). That is this task's own defect in the
test rather than in the code, and the same mistake one level up: the test held the file, started the
withdrawal on the thread pool and gave it `removing.Wait(200 ms)` to prove it was still waiting.
`Task.Wait(timeout)` answers whether the task has finished *by the time the waiter is scheduled again*, so a
waiter that is 800 ms late on a two-core runner under the whole suite comes back to a withdrawal that has
already waited its second out and given up — false, and the reader is only released afterwards, so the file
stays. The test's own comment ("a busy machine only makes a withdrawal wait longer, never finish sooner, so
the margin is one way") was wrong for the reason T11's reasoning was wrong: the late clock is the observer's.
This is the intermittent `PublicApiGateTests` failure noted at T11 and T13 and seen again in the local
`-Full` at T13; it is not new, and T16 is where it is fixed. It also reproduced locally in the full
`Economicon.Quality.Tests` run for this task (1 failed, 192 passed, 10 m 34 s), with the same assertion.

**What replaced it.** The two tests for a program that holds the file became one,
`Remove_WhileAnotherProgramHoldsTheFileOpen_WaitsItsMomentOut_AndThenLeavesTheFile` (slow tier), which holds
the file `FileShare.Read` and calls `Remove` on its own thread: the only clock is the withdrawal's own, and
load can only lengthen it. It asserts the withdrawal waited (longer than an unlink of a free file by a wide
margin -- 500 ms against a 1 s patience and a microsecond unlink) and then left the file, both compared
against `AnOpenFileCannotBeUnlinkedHere` so Unix, which unlinks the name under the reader, asserts the
opposite. Red proven: with the patience at `TimeSpan.Zero` it fails on `waitedForTheProgram` (1 failed,
59 ms); restored, it passes. Three runs with 24 busy spinners on this 16-core PC: green three times.
What no test covers any more is a withdrawal that succeeds *after* a refusal -- a holder that lets go inside
the second. Proving that needs a state change during the call, which is exactly the race that cannot be timed
from outside; a withdrawal that never deletes is caught everywhere else (every serve test ends with no
`control.json`), and one that gives up at first refusal is caught above. Follow-up if it is ever worth it: a
seam that reports the withdrawal's attempts.

**Notes for review this change added.** The guard scan may list the renamed test
(`Remove_WhileAReaderHoldsTheFileOpen_WaitsForTheReader_AndTakesTheFileOnceItLetsGo` and
`Remove_WhileAReaderHoldsTheFileOpenThroughout_GivesUpWithoutThrowing` are now the one test above): the
reason is this entry -- T16 changes that behavior (a client no longer blocks the unlink, so the test's
subject is another program) and the structure it was written in cannot survive a busy machine, which is the
whole task.

**CI on the branch head (run 49656283684, commit `15586ee1`, 2026-12-15): windows-latest green**, and so are
ubuntu-latest and the NativeAOT job. The fourth acceptance item is met: the full gate, with the whole suite
beside it, took the connection file with it on the system where it had been left behind. macos-latest was
cancelled by the hosted queue, which `compare-trails` then had no fourth artifact to compare, as at T14 and
T15; nothing on it failed.

**Two local red runs that are not the branch's.** Both are worth writing down because they cost this session
time:
- `dotnet test tests/Economicon.Quality.Tests` run directly (not through the gate) fails
  `PublicApiGateTests` on this PC: `check.ps1` exports `ECON_GATE_NESTED=1` around the tests it runs, so a
  gate a test starts does not judge the 3 s fast-test limit; started from `dotnet test` the variable is not
  there, the nested gate judges it, and `NoTestFileButTheSampleDataPacksOwn_NamesOne` (3.3 s, the T15
  follow-up: it is I/O-bound) makes the nested gate red. 192 of 193 passed. The faithful local run of that
  project is `check.ps1 -Full`.
- `check.ps1 -Full`: `RED in 704.1s` on `SnapshotQueryCostTests.Write_TheLargeStoresDefaultPage...` --
  105.1 ms against its 100 ms budget. Not this goal's code (the snapshot query is `m2-queries-watches`, on
  main) and not reproducible: the test passes on its own (858 ms) and passed in the full
  `Economicon.Cli.Tests` run for this task (1,454 passed, 19 m 24 s) and on CI's full gate on both
  windows-latest and ubuntu-latest for this commit. The budget is on the *slowest* of the measured queries,
  so it is the one shape of budget the gate's own parallel tests can push over on a shared PC. Not touched
  (a budget is the owner's). **Follow-up:** that budget may want the same treatment as this task's tests --
  judged on something load cannot stretch, or measured with the rest of the suite held off.

## 2026-12-15 — Adversary round 2

**Verdict: SHIP.** No findings. Round 2 confirmed only round 1's seven fixes (T10-T16) against the commit
round 1 reviewed (`a0ecf057`); it swept nothing new, as the workflow doc's one-round-per-session rule asks.
Each fix was reverted in the adversary's own worktree and the covering test went red:

- **T10** — making the baseline loop skip `core-load-served` reproduced round 1's exact symptom
  (`39 scenarios: 38 passed, 1 failed`); renaming a verb in `Verbs.cs` failed the new ordinal-order test while
  `UnknownVerb_ExitsTwo_…` stayed green, so neither test can go stale when a scenario or verb is added.
- **T11** — a bare `File.Delete` lost the run again (`report.json` with no `pass` property); dropping the
  `UnauthorizedAccessException` catch crashed `econ call` out of `Program.Run`.
- **T12** — `git checkout a0ecf057 -- ControlRequestReader.cs` failed 3 of 48 with the
  `ArgumentOutOfRangeException` out of `TryRead`: the by-name refusal test and both boundary fuzz tests.
- **T13** — reverting the socket arm of `ControlListener.Drain` to a plain `Flush` failed the loopback drain
  test (the pipe arm passes either way, as the T13 entry records).
- **T14** — commenting out either `NoDelay = true` failed both no-wait tests. The budget audit is the part
  that mattered: `git log -p --follow` shows `BudgetNanoseconds = 5_000_000` introduced once and never
  changed, the assertion is still `LessThanOrEqualTo` over 1,000 requests, the only other change is
  `[NonParallelizable]`, the new CI step is print-only, and no baseline was re-recorded in `a0ecf057..HEAD`.
- **T15** — dropping `PipeOptions.CurrentUserOnly` still fails the access-rule test (five SIDs instead of
  one: Everyone, ANONYMOUS LOGON, SYSTEM, Administrators, the user), so the fix narrowed the lookup rather
  than widening what the test accepts.
- **T16** — widening the client's share mode back to `FileShare.Read` failed the fast-tier test, and setting
  the patience to `TimeSpan.Zero` still fails on `waitedForTheProgram`. The one case the T16 entry says it
  lost (a withdrawal that succeeds after a refusal) is bracketed by those two, so it does not matter.

**Weakening sweep of `a0ecf057..HEAD`:** no suppressions, no removed or skipped tests, no removed or
soft-failed CI step, no loosened budget, no re-recorded baseline. The only tier changes are three
`[Category("Slow")]`, two on new tests and one move reasoned in the T12 entry.

**Follow-ups the round added (not tasks).**
- `ControlListener.Drain`'s call site in `ServedWorld.ServeOneClient` has no deterministic Windows test: the
  unit test guards the mechanism, and a Windows pipe does not drop the buffer, so only Unix CI reaches the
  call site, and only by timing. Already admitted in the T13 entry.
- The client's share mode is tied to the tests only through the shared `SharedSoTheServeCanWithdrawIt`
  constant, not an assertion; reverting that one call site left 51 tests green. Reach is near-nil (the client
  closes its read handle before `host:stop`, and `Remove` retries within its second).
- `NoTestFileButTheSampleDataPacksOwn_NamesOne` sits right at the 3 s fast-tier cap on a loaded PC (3.0 s in
  the adversary's first run, 4.4 s under T15). Sample-pack I/O, nothing in this goal reaches it; already
  logged as a follow-up at T15.

**The local full gate at `34c3fe9f`: `RED in 833.1s` on one test**,
`SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`
(108.3 ms against a 100 ms budget) — the same load-sensitive budget as at T16, `m2-queries-watches` code
already on `main` and not this goal's. It passes alone in Release (396 ms) and passed CI's full gate on
windows-latest and ubuntu-latest for this branch. Not touched: a budget is the owner's. The follow-up logged
at T16 stands — that budget is on the *slowest* of the measured queries, so the gate's own parallel tests can
push it over on a shared PC, and it wants judging on something load cannot stretch.

## 2026-12-15 — The gate caught the read side of the connection-file race at finish

The fast gate went red at the end of the finishing session on
`ServeCommandTests.Serve_WritesAConnectionFileNamingTheAddressItListensOnAndThisRunsToken`:
`The process cannot access the file '...\control.json' because it is being used by another process`. It is the
race measured at T3, on the read side: `Serving.Start` took `File.Exists` for "a serve has published its
connection file", so a test read the file in the moment the publishing rename takes, when the name is there
and the open fails. T15's CI entry noted this side was still open and left it to T16, which fixed only the
withdrawal side. Alone the test passes (five runs, 88-99 ms); it needs the loaded gate to lose the race.

**Fix (test harness only):** `Serving.TheServedFolderIn` now waits for a connection file that *opens*, which
is what a client waits for (`ConnectionFile.ReadFrom`), instead of one that exists. Every test that reads the
file after `StartServing` is then past the rename; the unlink moment comes at stop, after those reads. No
production code changed, and no test's claim changed. Fast gate: `GREEN in 31.8s`; the serve and call
fixtures: 48 passed.

**Why no probe test:** the red step here was the gate itself. A deterministic probe would have to drive the
rename moment from a second thread, which tests the harness rather than the engine; the T3 decision record
already holds the measurement of that moment (2,267 reads of 20,000).
