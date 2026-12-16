# Questions for the owner

## Q1 (T8, 2026-12-15): Merge the finished looking-inside work before this goal needs it?
**Decision:** Shall the finished work that lets Claude look inside a world be merged before this goal reaches it?
**Why it matters:** Two of the things Claude must ask a running world for, reading its state and watching a value change, are finished but are not in the shared copy yet.
**Choices:**
- **Merge that finished work first** (recommended): the last two steps of this goal can be built, the whole promise is kept, and nothing is built twice.
- **Build this goal without those two requests**: Claude can start, step and change a world but cannot read its state or watch a value through the new command.
- **Build on a copy of the unmerged work**: work carries on now, but this goal's review would also cover work you have not approved yet.
**Recommendation:** That work is finished and passing on its own, so merging it costs nothing and keeps this goal whole. Everything else here is built meanwhile.
**Question:** The query and watch methods (T8) and the first *Done when* item's end-to-end drive (T9) need the state-query, watch and `econ inspect` code from `m2-queries-watches`, which is not on `main`. Should those two tasks wait for it on `main`, drop to what is on `main`, or merge `goal/m2-queries-watches` into this goal's branch?
**Context:** `src/Economicon.Cli/Verbs.cs:25` lists ten verbs and no `inspect`; `grep -rn "StoreQuery\|StateQuery" src/` finds nothing, and no watch type exists on this branch. Field images and snapshots *are* on `main` (`src/Economicon.Sim/GridStoreImage.cs`, `src/Economicon.Persistence/WorldSnapshot.cs`), so T5's field image and snapshot methods are unaffected. On `origin/goal/m2-queries-watches`, T1-T8 of that goal pass (queries, watches, `econ inspect`, snapshot queries, `--image`); only its bench baselines and mod proof are left, and it is itself parked on an owner question (`work/m2-queries-watches/status.md` there: Health `stuck`, 2026-12-12). The epic's sequencing line (`work/m2-commands-persistence/goal.md:536`) says this goal starts when the children it depends on are on `main`.
**Options:**
- **Wait for `main`** (recommended): the owner merges `goal/m2-queries-watches` (after answering its own parked question); T8 and T9 then merge `main` into this branch and build on reviewed code. Cost: T8 and T9 idle until then; T1-T7 cover the other six *Done when* items meanwhile.
- **Merge `goal/m2-queries-watches` into `goal/m2-control-api`**: unblocks immediately, but carries another goal's unreviewed, owner-unapproved work into this branch, so this goal's adversary round and pull request would cover both, and a later change to that work on `main` would have to be reconciled.
- **Drop query, watch and the `econ inspect` cross-check from this goal**: breaks the epic's item 13 and the goal's headline *Done when*, and the methods would need a follow-up goal. Not recommended.
**Answer:** Wait for main (recommended), decided by the orchestrator 2026-12-15 under the owner's order to decide and log rather than wait on him. m2-queries-watches is finishing now; the orchestrator merges it to main and then merges main into this branch. Keep T8/T9 blocked until main has it; work the other tasks meanwhile. **Resolved 2026-12-15:** m2-queries-watches is on main and main is merged into this branch; T8/T9 unblocked.

## A1 (T2, 2026-12-15): A request is framed by a length header, and carries its token there too
**Question:** what frames a request on the stream, and where does the run's token travel?
**Options:** an ASCII `Content-Length` header block then UTF-8 content, as the language server protocol and
.NET's StreamJsonRpc do; a 32-bit length prefix; newline-delimited JSON. Only the first lets an oversized
request be refused before it is read and lets an agent hand-write a request into a pipe. The token can travel
as a header or as a member of the request itself; as a header it is checked before any of the caller's JSON is
parsed and no method ever sees it.
**Chosen:** the header block, with `Content-Length` and `Token`, a blank line, then the content. Unknown or
repeated header names are refused. The full decision record, with sources, is in progress.md (T2).
**To change it later:** the framing lives in `ControlRequestReader.cs` alone and nothing outside it reads
headers, but every client (the CLI in T4, anything a modder writes) speaks it, so changing it after the goal
ships would break them.

## A2 (T2, 2026-12-15): A refused request is answered and then the connection closes
**Question:** after a refusal, does the host keep reading the same connection?
**Options:** carry on with the next request, or answer the refusal and close. Carrying on means guessing where
the next request starts, and the reader cannot know: a lying `Content-Length` or a truncated body leaves the
stream at a position nothing can trust, so a caller could make the host read its own next bytes as a header
block.
**Chosen:** answer with the refusal, `"id": null` when no id was read, and close. A client that wants to go on
reconnects, which costs a client nothing and keeps the reader honest.
**To change it later:** resynchronizing would need a frame marker the reader could search for, which the
chosen framing has no room for; it would be a change to the wire format, not to the reader alone.

## A3 (T2, 2026-12-15): What a request may be: one request, never a batch or a notification
**Question:** which parts of JSON-RPC 2.0 does this host serve?
**Options:** the whole specification (batches, notifications without an id, params by position), or the subset
an agent's control API uses. A batch would have to be run and answered as a unit, which is a second ordering
rule for no caller this engine has; a notification has no id, so nothing could tell whether it ran.
**Chosen:** one request object per frame, `jsonrpc`, `method` and `id` required, `params` optional and an
object when present, any other member refused rather than ignored, and a `rpc.`-prefixed or empty method name
refused. Everything else is -32600.
**To change it later:** batches would need a response writer that groups answers; the parser itself would
change little, since it already refuses the array it would then accept.

## A4 (T2, 2026-12-15): How big a request may be, and how deep its JSON may nest
**Question:** what are the limits, given that the specifications set none?
**Options:** no limit (a caller can make the host allocate as much as it likes), a generous one, or one sized
to what the API actually carries. A command batch or a mod id list is the biggest thing a request carries.
**Chosen:** 65,536 content bytes, 256 header bytes, and JSON nested at most 16 deep; the buffer is one array
of both sizes, allocated once per connection. A `Content-Length` above the limit is refused after 257 bytes.
**To change it later:** three constants, two of them public, so raising them is a public API change but not a
wire change; a client that never sends more than the old limit cannot tell.

## A5 (T2, 2026-12-15): A method that throws is answered as an internal error, and the client stays connected
**Question:** what happens when a registered method throws?
**Options:** let it end the host (an agent loses the run for a bug in one query), end the connection, or answer
-32603 and go on. The connection is the only thing that knows what else the agent wanted to ask.
**Chosen:** catch it at the connection, which is the host boundary, answer -32603 with the exception's message
and the request's id, and keep serving. The response is written into a second buffer, so a method that threw
halfway through writing its result leaves no half-written response on the wire.
**To change it later:** one `catch` in `ControlConnection.cs`.

## A6 (T4, 2026-12-15): Without a run folder named, the newest run being served is the one called
**Question:** how does `econ call` find a world when the command line names no run?
**Options:** the newest run folder that holds a connection file, the only one that holds a connection file
(refusing when there are two), or a file naming the current run. Run folders are named
`yyyyMMdd-HHmmss-<6 hex>`, so their names already sort by start time, and reading a directory listing costs
nothing next to the call itself. "The only one" would make two serves on one machine unusable from a shell.
**Chosen:** the greatest run-folder name by ordinal compare among the runs holding `control.json`, which is
the newest serve started; `--run <folder>` is the exact answer when that is not what was meant. Two serves
in the same second are told apart only by the folder's random digits, so `--run` is the honest way to pick
between them. The tests give two serves fake clocks an hour apart and expect the later one.
**To change it later:** `ConnectionFile.NewestServedIn`, one method; nothing on the wire depends on it.

## A7 (T4, 2026-12-15): A method name is checked against the client's own list before anything connects
**Question:** should an unknown method be refused locally or sent for the world to refuse (-32601)?
**Options:** send it (one list, the host's, and the error comes from the world that would have run it), or
check it against the list `econ call` prints and exit 2. Sending it means a typo costs a connection and comes
back as an engine error, which reads as "the world is broken" rather than "you typed it wrong"; and the list
the verb prints would then be documentation nobody checks.
**Chosen:** check locally, exit 2 (usage) and name the methods there are. The host's table takes its names
from that same list (`ServedMethods`), so the two cannot drift. `--json` with a method is accepted and shapes
nothing, because a method's answer is already JSON.
**To change it later:** one `if` in `CallCommand.Run`. It would have to go anyway once a mod can register a
method, since then only the world knows the list (follow-up in progress.md).

## A8 (T5, 2026-12-15): An argument that is missing or of the wrong kind is answered like any other failure
**Question:** should a request whose arguments are wrong be answered with JSON-RPC's own `-32602`
(invalid params), or with the internal error a throwing method already produces (A5)?
**Options:** add `ControlRefusal.InvalidParams` and a second path through the dispatch that classifies
argument failures before a method runs; or let the method's argument reader throw, which A5 already turns into
an error answer carrying the reader's message while the connection stays open. A separate code would let a
client branch on "my fault" without reading the message, but it buys that by splitting the one place where a
failed request is turned into an answer, and the dispatch would have to know which exceptions are the
client's.
**Chosen:** no new code. `ControlArguments` throws with a message that names the argument and what it is for
(`the request carries no 'tick'. The tick to run the world on to...`), and the client's own check means a
request sent by `econ call` never reaches the host with an argument missing in the first place.
**To change it later:** a refusal kind and a `catch` of a dedicated exception type in the dispatch; the
messages stay as they are. No stored data or file format depends on the code, so nothing has to be migrated.

## A9 (T6, 2026-12-15): A tunable is set by a whole number, and the client says which kind it is
**Question:** how does a request carry the value of a tunable, when a tunable holds either a whole number or
a rate, and the rate type has no text form of its own?
**Options:** take the value as a decimal and turn it into a rate here (a client writes `0.25` and never
thinks about the engine's fixed-point form); or take the whole number the engine stores, with the kind named
beside it. The engine's `Fixed64` has no public parse and no text form, so the first means writing a decimal
parser in the CLI, choosing its rounding and owning that choice for every future value a request carries;
and the number a client reads back out of a tunable (`TunableSetting.Value`, the state queries, the report)
is the stored whole number, so a request that took decimals would not take back what the world shows.
**Chosen:** the value is the whole number the tunable stores, in its own units, and the request names the
kind as `whole` or `rate`, the engine's own two words for the type byte of a set. Naming the kind is also
what makes the wrong-kind refusal reachable at all: a kind read off the world could never disagree with it.
**To change it later:** a decimal form would be a second accepted spelling of `--value`, not a change to this
one, so nothing written down (a replay, a report) would have to be read differently.

## A10 (T6, 2026-12-15): Orders a client sends come from the first player slot
**Question:** should a request name the player slot its order is submitted from?
**Options:** a `--slot` argument, or the first slot always. A serve hosts one client over one address with
one token, and `econ call` requires every argument a method declares, so a slot argument would be a number
every request must carry and that could only ever be 0 today; a scenario the serve hosts with more slots has
no second client to submit for them.
**Chosen:** the first slot, named in the answer beside the sequence number so a client can find its own order
in the run's report and its refusals.
**To change it later:** one more declared argument, which is the same work as declaring it now, and the
answer already says which slot the order went in as.

## A11 (T7, 2026-12-15): The wait for a step is timed at the client and the tick taken out by the host's own
**Question:** what should the measurement of a step's round trip cover, and how should the tick the step runs
be taken out of it?
**Options:** clock the call at the client, from the first byte sent to the last byte of the answer, and
subtract the median tick the host already measures and writes into the run's report; or time a request that
ticks nothing beside it and call the difference the tick; or have the host report what each request cost in
its answer. The second attributes the difference between two request paths to the tick, which only holds if
the paths are otherwise identical, and the two answers are of different lengths. The third is exact per
request but puts timing of the engine's own answers in the shipping path and a field in every answer nobody
asked for.
**Chosen:** the client's clock around send-then-receive, with the tick taken out by the host's own
`tickTimes` from the run's report. It is what a client actually waits for, it adds nothing to the shipping
path, and the choice barely matters in the end: the tick measured 803 ns against a 162,815 ns round trip on
this machine, a thousandth of it.
**To change it later:** the measurement is a test, so nothing shipped depends on it; a per-request cost in
the answer would be a new field and a new argument to ask for it.

## A12 (T8, 2026-12-15): Reading state and watching a field are three requests, not one
**Question:** should one request answer a state query and set a watch, or should reading, watching and
reading what was watched be separate methods?
**Options:** one `world:query` with a `--watch` flag, or three methods (`world:query`, `world:watch`,
`world:watched`). The flag keeps a client to one round trip, but makes one answer two shapes: a page of rows
and a place in the change log, and leaves no way to read a watch a request before it set. Three methods each
answer one thing, and `econ call` lists each with what it takes, so an agent sees the whole surface without
a flag's documentation.
**Chosen:** three methods. `world:query` answers a page of a store, an entity or a series; `world:watch`
registers the watch with the world and answers the change number its own watching starts at; `world:watched`
answers a page of the changes the world's watches have seen, each with its tick, system and module.
**To change it later:** a flag on `world:query` could be added beside them without changing either answer;
removing a method once a client script calls it is the part that costs.

## A13 (T8, 2026-12-15): Changes are numbered from the world's first one, and a page can be left out
**Question:** how should a client page through watched changes when the world holds only the most recent
ones, and what page size should a request with no limit get?
**Options:** index into what the world still holds (0 is the oldest held), or count from the first change the
world ever saw. The held index shifts under a client between two calls, so the number `world:watch` answered
would mean a different change by the time it asks. Counting from the first means the number stays that
change for the life of the run; a page that asks for one the world has dropped starts at the oldest it still
holds and says so in `from`, which is how a client tells it missed some.
**Chosen:** count from the world's first change. `from` and `limit` are optional arguments (`econ call`
prints them in brackets and passes them on only when given); with no limit, an answer carries the scenario's
own page size, the page `econ inspect` and a run's report read at, so the same query gives the same bytes
over the API as off a snapshot.
**To change it later:** the numbering is in the answers of two methods and in nothing stored, so it is a
change to this host alone; a client that remembered a number across the change would read the wrong page.


## A14 (T12, 2026-12-15): Every fuzz run proves it reached both edges, instead of trusting one fixed seed
**Question:** How does the limits fuzz test prove it actually reached the header and content boundaries, which
the task asks for "from fixed seeds"?
**Options:** (a) pin `CsCheck_Seed` to a seed observed to cover both edges, so the run is reproducible and the
coverage is whatever that seed happened to draw; (b) let CsCheck draw its own seeds and assert the coverage at
the end of the run: every header-block size in [254, 258] and every content size in [65534, 65538] drawn at
least once, at least one case answered and at least one refused. A pinned seed stops being evidence the moment
the generator changes — it would still pass while silently covering less — and it tests one sample of a
property test built to take many; the asserted coverage fails loudly instead, and a failure still prints the
seed that found it, so any failing case is reproducible on demand (`axNVADTvTl21` is the one that reproduces
the bug this task fixed, against the reverted fix).
**Chosen:** (b). 300 cases in the fast tier, 5,000 in the slow one; the coverage assertion holds on every run.
**To change it later:** add `CsCheck_Seed` to the test's `Sample` call and drop the coverage asserts; nothing
else depends on either.
