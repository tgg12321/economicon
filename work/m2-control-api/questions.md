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
**Answer:** Wait for main (recommended), decided by the orchestrator 2026-12-15 under the owner's order to decide and log rather than wait on him. m2-queries-watches is finishing now; the orchestrator merges it to main and then merges main into this branch. Keep T8/T9 blocked until main has it; work the other tasks meanwhile.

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
