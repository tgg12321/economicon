# Questions for the owner

Nothing is parked for the owner. Every choice this plan made is an assumption below; the owner reads the list
at the end of the goal and may reverse any of them. The four tasks marked blocked wait on another child of the
same epic reaching `main`, which goal.md's *Approach*, step 0 says is not an owner question (A6).

## A1 (plan, 2026-12-10): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* clauses cannot be proven by a test in the suite: the spike's timings, the
bench scenario's numbers and its committed baseline on the owner's PC, the gate in `../tradegame-game`, the
`git grep` outputs and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1,
T6, T7, T9, T10), as `m1-table-stores-hashing` (A1) and `m2-commands-events` (A1) did. (b) Tests that reach
into the sibling repo, call GitHub or assert a real time: they fail on CI runners and for anyone without that
checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-10): The spike's prototype is throwaway code; only its numbers and the record are kept
**Question:** goal.md's *Approach*, step 1 wants a research spike and an early measurement of the empty-turn
path before the real transport exists (*Risks*: "Measure the empty-turn path early on a test-only world").
Is the prototype committed?
**Options:** (a) Keep it under git-ignored `tmp/` and commit only the decision record and the numbers, as
`m2-commands-events` (A2) and `m1-table-stores-hashing` (A2) did. (b) Commit it under `src/` or a benchmark
project: code nothing uses once T2 and T3 build the real transport and session, which the code-quality rule
forbids, and a bench baseline that would have to be re-recorded when the real one replaces it.
**Chosen:** (a). T1 changes nothing under `src/`; the bench scenario and its one baseline come in T6.
**To change it later:** Nothing to redo; the prototype can be rewritten from the record.

## A3 (plan, 2026-12-10): The record of orders is built before run folders exist, so only its wiring waits
**Question:** goal.md marks *The command log* **[waits]** on `m2-run-reports`, which is not on `main` and not
yet planned. Its layout, its writer, its reader, its bounded buffering and its refusal of bad logs need only
`m2-commands-events` and `m2-binary-format`, both on `main`. Does all of the log wait?
**Options:** (a) Build the layout, writer, reader, the 1,000,000-command bound and the bad-log refusals in T5,
which is not blocked, and leave the clauses that need a run folder ("every `econ run` ... records its command
log in that world's run folder") to the blocked T7. Six of ten tasks can then start today instead of two, and
T6's bench scenario, which needs the log recording, is unblocked too. (b) Block the whole log on
`m2-run-reports`: T5 and T6 then wait on a child that has no plan yet, and the 50 µs budget of *Performance*
goes unmeasured until it lands, against *Risks* ("Measure the empty-turn path early").
**Chosen:** (a). No clause of the item loses a criterion; only the task that proves it moves.
**To change it later:** goal.md's *Risks* says to reuse `m2-run-reports`' flushing writer if it fits. T5
records whether it can and T7 swaps it in; the layout and the reader do not change either way.

## A4 (plan, 2026-12-10): The session's proofs run on test-only worlds until scenario files land
**Question:** *Turns and the one-player session* needs only `m2-commands-events`, which is on `main`, but
`econ run`, scenario files and the module catalog all come from `m2-run-reports`. What do T3, T4 and T5 run
their sessions on?
**Options:** (a) A test-only module and world of their own, as `m2-commands-events`' own tests do, with the
scenario-level proofs (the same hash trail as a direct advance for a *scenario*, the multi-slot scenario's
allocation test) staying in the blocked T7 and T9. (b) Wait for scenario files: T3 to T6 would block, and the
transport and session would reach `main` unmeasured.
**Chosen:** (a).
**To change it later:** Nothing to redo; the scenario-level tests are added, not rewritten.

## A5 (plan, 2026-12-10): A scripted order's payload is written in hex, the stopgap your goal allows
**Question:** goal.md's *Agents decide* says a scripted payload uses "the text form `m2-commands-events` gives
command payloads, if it gives one. Otherwise the payload's bytes in hex, documented as a stopgap with a
follow-up." Which applies?
**Options:** (a) Hex. `m2-commands-events`' shipped public API gives command payloads only as bytes
(`CommandPayloadReader<TInput>` and `CommandPayloadWriter<TInput>` over `ByteReader` and `ByteWriter`); there
is no text form, and reflection is banned (principle 8). (b) Add a text form for every command type in this
goal: a mechanism whose inputs cannot be listed, outside this goal's scope and its approved size.
**Chosen:** (a), with the stopgap documented in the scenario format and a follow-up line in progress.md.
**To change it later:** A later goal that gives command types a text form changes the scenario field's
contents, not the format's shape; the version number carries the change.

## A6 (plan, 2026-12-10): Four tasks wait on another part of the same push, which is not yours to answer
**Question:** Five *Done when* items need `m2-run-reports`, which is not on `main` and has only a goal.md.
Is that an owner question?
**Options:** (a) No. goal.md's *Approach*, step 0 says such a task is marked blocked with the reason "waits on
`<child>` reaching main", and the orchestrating session restarts the autopilot when the work lands. T7 to T10
carry that reason. (b) Park it: the owner would be asked to decide something the epic already decided.
**Chosen:** (a). T1 to T6 can be worked today; nothing is stuck.
**To change it later:** Nothing to redo.
