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
