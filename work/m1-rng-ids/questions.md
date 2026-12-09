# Questions for the owner

## A1 (plan, 2026-12-08): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
committed baselines on the owner's PC, the gate in `../tradegame-game`, and CI green on the goal branch.
What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md
(T1, T10, T14, T15, T17, T18), as `m1-fixed-math` and both M0 goals did (their A1 and A2). (b) Tests that
reach into the sibling repo, call GitHub or assert a real time: they fail on CI runners and for anyone
without that checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-08): Research prototypes keep their notes and numbers; the throwaway code is not kept
**Question:** goal.md asks for each research spike and its implementation as separate tasks. What does a
spike leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed, as in `m1-fixed-math` (its A2), M0 and `m1-measurement`.
(b) Commit the prototypes: code nobody asked for, kept green from then on, and replaced within a task or two
by the real type's own tests.
**Chosen:** (a), for T1 and T10 and for any prototype a later task needs while choosing a method.
**To change it later:** Nothing to redo; a prototype can be rebuilt from its record.

## A3 (plan, 2026-12-08): The same-bits check keeps one fingerprint per piece, so a new piece adds a row
**Question:** goal.md asks for one fingerprint over the draws, the ID keys and the allocator's IDs, compared
with a constant in the test. The test lands with the draws (T8) and then grows with the allocator (T13). One
constant over everything would have to be changed by the later task, which is re-recording an expectation.
**Options:** (a) One fingerprint per piece - each draw kind, the ID keys, the allocator's IDs - each with its
own constant over the same generated key set: a later piece adds a row and changes no existing expectation,
and a failure names what moved. (b) One constant over everything: smaller, but T13 rewrites it and a failure
says only that something moved.
**Chosen:** (a), in T8, extended by T13. The goal's wording is met: at least 1,000,000 draws over generated
keys including the edges, every draw kind, the ID keys and the allocator's IDs are each folded into a
fingerprint compared with a constant in the test, and CI runs all of it on the three machines.
**To change it later:** The rows would be folded into one constant computed once; the key generation and the
test's shape stay.

## A4 (plan, 2026-12-08): One metric test's uppercase name becomes a legal name, keeping what it proves
**Question:** The ID rule goal.md defaults to allows lowercase only, and goal.md requires the engine's
existing name checks to move onto it and every existing name to pass. `MetricJsonTests` deliberately feeds
`B:widgets` beside `a:widgets` and `b:widgets` to prove the series are sorted ordinally and not by culture,
and an uppercase pack is exactly what the stricter rule rejects. What happens to that test?
**Options:** (a) Keep the rule strict and change that test's input to a legal name that sorts before `a`
ordinally but not under a culture-aware comparison (`_`, `.`, `-` and the digits all do), so the test keeps
proving the same thing with a name the engine would accept. (b) Let the rule allow uppercase, so no test
changes: but then two IDs differing only in case are different IDs forever, which is a trap for modders and
cannot be tightened later without breaking their names.
**Chosen:** (a), in T4. It is an input change, not a weaker expectation: the test still fails if the ordering
ever becomes culture-aware. The commit message says which test changed and why.
**To change it later:** If the rule ever allowed uppercase, the test could take its old input back; nothing
else would move.

## A5 (plan, 2026-12-08): A stream is keyed by an entity's plain number, so streams come before entity IDs
**Question:** goal.md's *Approach* builds the streams (step 3) before the entity ID type and its allocator
(step 4), but a stream is keyed by "entity ID or chunk index". What does the stream take before the entity ID
type exists?
**Options:** (a) The stream is keyed by a plain integer for the entity and a plain integer for the chunk, and
the entity ID type, when T11 lands it, keys a stream through its own value - which is also what a mod and the
job scheduler will do, since design section 4.3 keeps state in plain integer IDs anyway. (b) Build the entity
ID type first, against goal.md's order, which would put the layout spike (T10) and its measurements before
the draws that the fingerprint and the quality tests need.
**Chosen:** (a). T5 keys entity and chunk streams by integers and keeps them apart; T11 then proves an entity
ID keys an entity stream and that two different IDs give different draws.
**To change it later:** If the stream should only ever take the entity ID type, T5's entity overload would
narrow to it; the keying, the draws and every fingerprint over them stay as they are.

## A6 (T3, 2026-12-08): The culture tests run under three culture names, and a source scan is what has teeth
**Question:** goal.md asks for a test showing the same order and equality under the invariant, `en-US` and
`tr-TR` cultures. The engine builds with `InvariantGlobalization` on (`quality/Economicon.props`), where no
named culture can even be made and every culture compares like the invariant one. What can that test prove?
**Options:** (a) Run the cases under all three culture names - the test project asks for
`PredefinedCulturesOnly=false` so a named culture object can be made at all - and prove the order is really
ordinal where it can be proven: four pairs that a byte order and a language's order sort differently, a sort
with the expected answer written out, the Turkish dotless i and its capital rejected, and a source scan
(`CultureSensitiveTextUse`) that fails if `NamespacedId` ever names a culture, a case folding,
`string.Compare(` or a `StringComparison` that is not plain `Ordinal`. (b) Switch `InvariantGlobalization`
off for the test project so the cultures are real: it would make the test host behave unlike every shipping
build, needs ICU on three CI machines, and changes what the existing `Fixed64` display tests assume.
(c) Only the three culture names, with nothing behind them: proven useless - swapping the comparison for a
culture-aware one left every one of those cases green.
**Chosen:** (a). The mutation that (c) misses is caught by the source scan, and both are recorded in
progress.md under T3.
**To change it later:** if the engine ever ships with globalization on, the three culture cases become real
tests on their own and the source scan can go.

## A7 (T4, 2026-12-08): One metric test now proves the escaping cannot be needed, under its old name
**Question:** `MetricJsonTests.Write_NameWithCharactersJsonMustEscape_EscapesThem` fed a metric name full of
quotes, a backslash, a tab, a newline, a control character and an accent to prove the report escapes them.
The ID rule allows none of those characters, so no series can carry such a name any more and the writer's
escaping is unreachable through the public API. What happens to that test?
**Options:** (a) Keep the method and have it prove the boundary that replaced the old behaviour: the metric is
refused where it is made, and a name using every character the rule does allow is in the report's bytes as
itself with no escape anywhere - which is what a reader of the report and a diff of two reports stand on.
(b) Delete it: the escaping of a series name can no longer be reached, so nothing is left to prove - but it
also stops proving that the rule and the report's bytes agree. (c) Rename it to say what it now proves:
`check.ps1` treats a renamed test as a removed one and puts it to the owner, which would stop the gate.
**Chosen:** (a), in T4. The method name is the one it had when the escaping was reachable; the comment above it
says so. No expectation was loosened: the test is stricter about the legal name than it was and still fails if
a name JSON must escape were ever accepted.
**To change it later:** If the owner wants the name to match what it proves, the rename is one line here and
one in `quality/approved-exceptions.txt`.

## A8 (T9, 2026-12-08): The spread tests refuse a result too even for chance as well as one too lumpy
**Question:** goal.md asks each chi-squared case to stay below the 99.9th percentile of its distribution. Is
one end of the distribution the whole check?
**Options:** (a) The upper end alone, as goal.md words it. Measured here, that leaves most of the check
toothless: with the mixing rounds replaced by a plain bijection of the counter - no mixing at all - the
statistic for neighbouring entity numbers, ticks and seeds came out at 0.1, 0.0 and 0.2, far *below* the 255 a
random function scores, so three of the four directions goal.md names would have stayed green. A spread that
even is the sign of draws that are a relabelling of the key rather than independent of it. (b) Both ends: the
0.1th percentile (190.867) as well as the 99.9th (330.520). Every input is fixed in the test file and no draw
comes from the clock, so each statistic is a constant that comes out the same on every machine and in every
run - a two-sided band cannot fail by chance, and all five directions turn red on the lost mix.
**Chosen:** (b). The band is stricter than goal.md asks and no test's expectation was loosened to get it.
**To change it later:** dropping the lower bound is one constant and one line in the assertion; the measured
statistics and the five directions stay as they are.

## A9 (T10, 2026-12-09): A world states how many entities it may hold, so the limit is a real number
**Question:** The chosen entity ID layout carries two limits (live IDs, allocations of one slot) and T12 must
have a test that reaches each. The per-slot one is reachable in 7.7 s on this PC. The live one is not: the
slot index is a 32-bit field, so filling it would need 17 GB of slot arrays. Where does the live limit come
from?
**Options:** (a) The allocator is handed its maximum live count when it is made, at most 2,147,483,647, and
its arrays start small and double up to that bound. The limit is then an exact number the exception message
can name and a test reaches in microseconds, and a world says out loud how large it may get. (b) Leave it
implicit at the field's width: the message can still name 2,147,483,647, but no test can reach it, and what a
world would really hit first is an out-of-memory failure from the array doubling, which names nothing. A limit
no test can reach is not a check.
**Chosen:** (a), in T11 and T12. The maximum is a constructor argument; nothing in this goal defaults it,
because every caller here (the tests, the bench scenario, TestMod) has a size it means.
**To change it later:** If the owner would rather the allocator grew without a stated bound, the argument
goes and T12's live-limit test goes with it; no ID moves and the layout does not change.

## A10 (T11, 2026-12-09): A stream can be keyed by an entity's ID or by a plain number, and both stay
**Question:** Now that `EntityId` exists, should `RandomSource.ForEntity(WorldSeed, NamespacedId, long, long)`
narrow to the ID type, as A5 said it could?
**Options:** (a) Keep both: the `EntityId` overload is what a system and a mod hold in their hands and what
T14's scenario and TestMod use, while the plain-number form is what T5's cross-machine constants and the
quality and fingerprint tests are written against - they generate keys over number ranges, edges included
(entity -1, `long.MaxValue`), which no allocator would ever hand out. (b) Narrow to `EntityId` and give the
tests a way to make an ID from bits a caller chose, which would make the ID type forgeable through the public
API for the sake of a test. (c) Narrow to `EntityId` and rewrite T5's, T8's and T9's generated keys as
allocator output, which would stop them reaching the edges those tests exist to cover.
**Chosen:** (a). Two static factories on one type, three lines of code, no state and nothing a caller can get
wrong that the ID type would have caught; the fingerprint freezes both to the same numbers, since the ID
overload folds in exactly the 64 bits its slot and reuse counter make.
**To change it later:** Removing the plain-number form means moving the quality, fingerprint and cross-machine
tests onto IDs made from chosen bits; no draw moves, because the ID overload keys by those same bits.

## A11 (T14, 2026-12-09): The speed test for draws reports the one number that says every draw really ran
**Question:** Should `engine:rng-draws` report the sum its draws fold into, the way `engine:fixed-math`
reports the sum of its products, or report times alone the way `engine:dmath` does?
**Options:** (a) report it, as 16 hex digits - the report then names which pass ran, and the same number comes
out of a run on Windows, Linux or a Mac, so a difference between two machines can be seen from a report alone
without running the test suite; (b) report nothing, as `dmath` does, on the grounds that a fold of random bits
is not a value anyone reads. goal.md leaves this to agents ("whether the scenarios report extra numbers").
**Chosen:** (a). The sum is already computed, reading it costs nothing, and it is the one number that proves
no tick of the pass was skipped. It is printed invariantly (`0xD1E940238A00AE71`) and carried in the
`--json` report's `produced` field, which is where an agent looks without a window.
**To change it later:** Dropping it means dropping one assertion from the suite's pass test; no measurement
and no budget moves.
