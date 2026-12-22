# Questions for the owner

No question is parked. Every choice this goal faces at planning time is an agent's: library placement,
capture ownership and threading, screenshot method spelling and metadata, and handoff capacities. Each is a
first acceptance criterion of the task that makes it, recorded here afterwards as an assumption, with the
significant trade-offs headed `Owner review:`.

## A1 (T2, 2026-12-22): A game host answers "what tick are you on" under the name the client already knows
**Question:** What should the windowed host call the method that answers its tick, so the shipped client can
run it?
**Options:** A host-only name (`host:state`) reads well but `econ call` checks a method name against
`ServedMethods.Names` before it connects (`src/Economicon.Cli/CallCommand.cs:20-70`), so the shipped client
refused it locally with exit 2 and never reached the host. Widening that list to "anything the endpoint
accepts" would drop the local typo check for every method. Reusing `world:tick`, documented as "the tick the
world is sitting at", costs nothing: the host answers the same question, plus `framesDrawn` beside it.
**Chosen:** `world:tick`, answering `{"tick":…,"framesDrawn":…}`. The client reaches a game host with no list
of its own and no CLI change, which is acceptance item 3.
**To change it later:** rename the entry in `HostControl.MethodsFor` and add the new name to
`ServedMethods.Names`; nothing persisted carries the name.

## A2 (T2, 2026-12-22): The run folder's own name is the run id a client attaches by
**Question:** Where does a controlled host get its run id?
**Options:** Generate one like `econ serve` does (`20261222-075854-b98199`) and make the folder for it, or
take the id from the folder the host was told to serve in. A generated id means the caller cannot name the
folder it will find; the folder name means `econ call --run <folder>` works for a host the caller placed, and
a folder under `runs/` is still found by bare `econ call` through `ConnectionFile.NewestServedIn`.
**Chosen:** the folder name. `--control runs/host-check` gives run id `host-check` and endpoint
`pipe://economicon-host-check`.
**To change it later:** one line in `HostControl.AskedFor`; the id lives only in the connection file, which is
removed at shutdown.

## A3 (T2, 2026-12-22): A world answers sixteen control requests at once before it refuses
**Question:** How many requests may wait in the handoff between the reading threads and the frame thread?
**Options:** Unbounded (a slow or stopped frame loop grows the queue without limit, and a client that never
reads cannot be refused), or a fixed small bound. Sixteen is above anything the CLI or a screenshot client
sends (one request per connection, a handful of connections), and small enough that a stuck world refuses
quickly instead of holding work it will never run.
**Chosen:** `ControlServer.DefaultRequestCapacity = 16`, settable per server, refusing the seventeenth with
"this world is already answering as many requests as it takes at once (16)" while frames keep running.
**To change it later:** the constant, or the argument a caller passes; no format or API shape depends on it.

## A4 (T2, 2026-12-22): Client behaviour is proved where a client exists, the opt-in where the host is built
**Question:** Which test project proves which half of a controlled host?
**Options:** `Economicon.RenderSmoke.Tests` cannot make a framed request: `Economicon.Testing` references
neither `Economicon.Session` nor `Economicon.Net`, so there is no client there. Adding one would duplicate
`ControlClients` for a third time. Instead the transport, token, capacity and shutdown behaviour is proved in
`Economicon.Session.Tests`, where the test client lives, and `Economicon.RenderSmoke.Tests` proves the opt-in
itself (nothing created with control off), the connection file a host writes and the method table it answers.
**Chosen:** that split, with the end-to-end attach proved by hand through `econ call` (see the T2 progress
entry).
**To change it later:** nothing to undo; a shared test client (the T1 follow-up) would let the host-side tests
make real requests too.
