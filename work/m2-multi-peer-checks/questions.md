# Questions for the owner

Nothing is parked for the owner, and no task is blocked. Every choice this plan made is an assumption below;
the owner reads the list at the end of the goal and may reverse any of them. goal.md says of its own open
points that no choice here clears the owner's bar, and planning turned up none that does.

## A1 (plan, 2026-12-14): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* clauses cannot be proven by a test in the suite: the budget's numbers and its
committed baseline on the owner's PC, the gate in `../tradegame-game`, the `git grep` output and CI green on
the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T6, T7,
T8), as `m2-play-sessions` (A1) and `m1-table-stores-hashing` (A1) did. (b) Tests that reach into the sibling
repo, call GitHub or assert a real time: they fail on CI runners and for anyone without that checkout, and the
epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-14): A player slot belongs to the peer its number lands on when counted round the peers
**Question:** goal.md, *Agents decide*: which peer owns which player slot when there are more slots than peers.
`turn-order.json` has 4 slots and is run at 2 and at 4 peers, so the mapping must cover both.
**Options:** (a) Slot s belongs to peer s mod N, the example goal.md gives: every peer owns at least one slot
at N = 2 and N = 4, it needs no table, and it is a pure function of (slot, N) so every peer computes the same
answer without a message. (b) A caller-supplied map: an extra public parameter, a new thing to validate and
agree on across peers, with no caller in this goal that wants a different split.
**Chosen:** (a), recorded in T1's decision record with the measurement of what each peer ends up submitting.
**To change it later:** Cheap. The mapping is one function; (b) is adding a parameter that defaults to it.

## A3 (plan, 2026-12-14): Up to eight copies can be run at once, and asking for more is a mistake in the command
**Question:** goal.md, *Agents decide*: the largest N `econ run --peers` accepts, and the refusal's exit code
within design section 9.
**Options:** (a) 2 to 8, with anything outside it exit 2 (usage error, design section 9: "wrong arguments"),
and a session-start refusal exit 3 (engine error), which is what goal.md's own exit list says. 8 is twice the
4 the CI job and the budget use and matches the pool of 8 workers the performance table names, so the limit is
a guard against a typo rather than a design limit. (b) No upper limit: `--peers 10000` builds ten thousand
worlds and ends as an out-of-memory crash, which the visibility rule's "errors say where" forbids.
**Chosen:** (a).
**To change it later:** Cheap, and the goldens record it: raising the limit is one constant and one golden.

## A4 (plan, 2026-12-14): The budget compares against four separate games, a new measurement this goal adds
**Question:** goal.md, *Performance*, judges `peers-load` against "four solo worlds on the same pool", but the
only multi-world bench scenarios in the repo are eight-world variants. Where does the comparison come from?
**Options:** (a) T7 adds a four-solo-world scenario beside `peers-load` and sets the budget as the existing
added-cost limit of 10 percent on its median, the mechanism `core-load-in-session` already uses. Both numbers
are then measured on the same machine in the same run, which is what the 1.1 ratio needs. (b) Compare against
four times `core-load`'s own median: it ignores what sharing one pool of 8 workers costs, which is the thing
the ratio is meant to measure.
**Chosen:** (a). The new pair gets one baseline line each on the owner's PC (progress.md).
**To change it later:** The pair is a bench scenario; dropping it would mean dropping the budget's comparison.

## A5 (plan, 2026-12-14): A game that cannot pass a turn on is only fixed here if a shipped scenario reaches it
**Question:** goal.md, *Risks*, names a turn that never arrives (a full inbox) and says to fix it here only if
a scenario the repo ships reaches it; *Agents decide* says what a session does then is this goal's call.
**Options:** (a) T1 sizes the inbox for N = 4 and the largest turn a shipped scenario can produce and records
the numbers; T8's sweep runs every shipped scenario at 2 and 4 peers, so a scenario that reaches it fails
visibly, and a task is appended for the session failing with the peer and the tick named instead of waiting.
(b) Build the refusal now: `m2-play-sessions` already made an unsendable turn a survivable refusal, so without
a scenario that reaches the inbox limit there is no test that would fail first (test-driven rule).
**Chosen:** (a).
**To change it later:** Cheap; the appended task is the same work, done when something needs it.

## A6 (plan, 2026-12-14): The refusal for the wrong kind of system is proved with a new test-only piece of code
**Question:** T3 must refuse a session whose world has a tier A system, so a test needs such a system; no
assembly in the repo is stamped tier A today.
**Options:** (a) A new test-only assembly stamped tier A under that tier's analyzer rules, as goal.md's *Risks*
expects. (b) Re-stamp an existing project: it would change what the determinism rules let that project's code
do, for every other test that uses it.
**Chosen:** (a). The project file's tier line is a settings change the work needs, with its reason in
progress.md.
**To change it later:** Nothing depends on it but T3's test.

## A7 (plan, 2026-12-14): Two choices your goal leaves open are made by the work, not by this plan
**Question:** goal.md, *Agents decide*, leaves whether checkpoint hashes travel between copies as messages or
are read directly, and how a system's kind is read while the game runs. Should the plan pick them now?
**Options:** (a) Leave them to T2 and T3, whose first acceptance criterion is the decision record with the
options, the measurements and the choice (workflow doc, *Decide with evidence*). Both depend on what the code
can actually do: the one place a system's kind could be read today is the assembly its module came from, which
no part of a running world carries. (b) Pick now from reading alone: a guess with no measurement behind it,
and the plan would be the record instead of the task that proves it.
**Chosen:** (a). T4 covers the reader and the fuzz test for whatever T2's choice puts on the wire, so either
answer is already planned for.
**To change it later:** Nothing to redo; the records arrive with the tasks.

## A8 (T1, 2026-12-14): Peered runs submit a scenario's orders earlier so the same tick applies them
**Question:** A scenario writes each order as the tick it follows, and its claims expect the order to apply on
the tick after that. A command submitted while the world stands at tick W lands on tick W + k, so at k = 2 a
single-peer run's submission point would push every order one tick late and `turn-order.json`'s last two
orders past the end of its 6-tick run. Where should a peered run submit them?
**Options:** (a) Submit k - 1 ticks before the tick the file names, so an order applies on `afterTick + 1` at
k = 1 and at k = 2 alike, and refuse a turn delay above 2, where the first order would have to be submitted
before the run begins. (b) Change `scenarios/turn-order.json` to name later ticks: it would be a shipped file
rewritten to fit a test, and single-peer runs of it would then apply its orders a tick late. (c) Let the
orders land late at k = 2 and loosen the scenario's claims: weakening a check to get green, which is the
owner's call.
**Chosen:** (a). `ScenarioPeers.LongestTurnDelay` is 2 and a higher turn delay is refused with a message that
says why; `Start_ATurnDelayNoScriptedOrderCouldReach_RefusesTheRun` covers k = 0 and k = 3. The shift is one
line (`tick + turnDelay - LongestTurnDelay`) and reduces to exactly what single-peer runs already do at k = 1,
so `ScenarioRun` is untouched and `turn-order.json` is untouched.
**To change it later:** A peered run at k >= 3 would need the scenario format to say which tick an order
targets rather than which tick it follows - a format change, a golden and every shipped scenario file. Nothing
in this goal or its parent asks for k above 2 (goal.md runs k = 2).

## A9 (T3, 2026-12-15): Copies tell each other what they have loaded, rather than comparing it on the spot
**Question:** A session must refuse copies that do not run the same add-ons at the same versions. Should the
list travel as the start message goal.md suggests, or be compared directly, as T2's hash check reads the
worlds in process?
**Options:** (a) A session-start message carrying each add-on's ID and version, read back under the bounded
reader, compared by the copy that orders the turns. On a real network that is the only way it can know, T4
already plans to fuzz exactly this message, and `m3-schema-session-checks`' content fingerprint joins the same
message, so one mismatched build is refused once and not twice. (b) Compare the lists in process: simpler
today, but nothing of it carries over to a network session, and the fingerprint would then need its own check.
(c) Compare one number hashed from each list: smallest message, but a difference could not name the add-on or
the versions, which the goal asks for.
**Chosen:** (a). The message is `SessionStartClaim` (kind 3), bounded at 256 add-ons, the same bound a replay
reads its own list under.
**To change it later:** The comparison itself takes two lists and would be reused as it stands; only who sends
them would change.

## A10 (T3, 2026-12-15): A system's kind is read from the piece of code it was compiled into
**Question:** Nothing in a running world says which kind a system is. Where should the session read it from?
**Options:** (a) The attribute the build stamps on every piece of code that declares its kind, read off the
system's own assembly through a new `World.GetSystemTier(int order)`: one source, and the build is the thing
that put it there. (b) Have each add-on declare its systems' kind as data: it could then declare a kind its
code does not have, which no build step could catch, and every add-on author would have to fill the field in.
(c) Take every system of an add-on to be the add-on's kind: the same lie, one level up.
**Chosen:** (a). One attribute lookup per system at the start of a game, never during a tick. Code with no
stamp (test and command-line add-ons) reads as no kind and is allowed; only the authority kind is refused.
**To change it later:** A declared kind could be added beside it without removing the read, since the read is
what would check the declaration.

## A11 (T4, 2026-12-15): A game plays at most sixteen copies, the number whose start messages fit at once
**Question:** goal.md leaves the largest number of peers to the agents. What is it, and what sets it?
**Options:** (a) Bound it by what the ordering peer's inbox holds. Every other peer sends its start claim
before any claim is read, so they all wait in that one inbox: a 1 MiB inbox and a largest claim of 36,869
bytes plus an 8-byte record header leaves room for 28, and 16 peers (15 claims, about 553 KB) sits inside that
with room for the fingerprint `m3-schema-session-checks` adds to the same message. (b) Leave it unbounded: the
inbox throws `InvalidOperationException` when full, which is neither a refusal a peer can be named for nor a
message an agent can read, and the failure would appear only at the largest module lists. (c) Make the inbox
grow with the peer count: more moving parts, and the limit would still exist, only further out and harder to
test against.
**Chosen:** (a). `PeerGroup.MostPeers = 16`, refused in `PeerGroupBuilder` with a message that names it, and
two tests build a group of exactly that many peers each claiming the largest module list a claim can carry.
**To change it later:** One constant and the inbox capacity beside it. Raising it past 28 needs the claims to
be drained as they arrive rather than after all are sent, which the T5 handshake would do anyway.

## A12 (T5, 2026-12-15): A run of several copies answers on screen and writes no run folder
**Question:** goal.md leaves what a peered run answers with to the agents. What does `econ run --peers` write,
what happens to the options that name a run folder, and what fields does its JSON carry?
**Options:** (a) Answer only on the output stream and write no run folder: the point of the mode is comparing
the peers' state as they go, not keeping one peer's artefacts, and there is no honest single folder for N
worlds. `--runs` and `--hitches` then only name where a folder would go and are ignored, while `--trace` asks
for a file that folder would hold and is refused as a usage error (exit 2). (b) Write one run folder per peer:
N folders per run, a naming scheme to invent, and nothing in the goal reads them. (c) Write the ordering
peer's folder only: looks like a solo run's output but silently drops the other peers, which is exactly the
thing a peered run exists to show.
**Chosen:** (a). The JSON is `PeeredRunSummary`: scenario, pass, peers, turnDelay, seed, ticksRun, ticks,
systems, checkpointsCompared, checkpointsAgreed, mismatches (tick, peer, store, expected, found), claims (one
entry per peer holding the same `RunClaims` a solo run prints) and errors (the peer plus the tick, system,
module and message a solo run's error carries). A refused start prints `PeersRefused` instead, opening with
`pass: false`, as a refused playback does.
**To change it later:** Writing folders would need a folder layout for N peers and a name per peer; the JSON
is covered by one golden, so adding a field is a golden update, while renaming one would break tools that
already read it.

## A13 (T7, 2026-12-15): The four copies in the speed check play the same game, not four different ones

**Question:** Should the four worlds of the new pair of speed checks start from one seed, as peers of one
game do, or from four different seeds, as the existing eight-world variants do?
**Options:** (a) One seed on all four. Peers of one game are copies by definition, and the checkpoint
comparison only means something when they are: it is what lets both halves of the pair end on the same folded
state hash, which is the evidence that peering changed nothing. The cost is that the per-world rows of the
report all carry the same name (`world seed 1`), so a reader tells the worlds apart by the counts, not by the
rows. (b) Four seeds, as `engine:core-load-8-worlds-*` does. The rows would be distinct, but the peered half
could not be built at all: a peer group whose members simulate different games mismatches at the first
checkpoint, which is the refusal T2 added.
**Chosen:** (a), with the solo half built from the same four worlds so the two halves differ in nothing but
the peering. Both halves report the same `finalStateHash`, and the peered half's counts carry the
checkpoints compared and the mismatches found.
**To change it later:** Naming the rows per peer rather than per seed is a change to how the measurement
reports worlds, which every scenario that measures several worlds shares; the scenario itself would not
change.
