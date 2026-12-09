# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC, the build server or the game repo is recorded output
**Question:** Parts of four *Done when* items cannot be proven by a test in the suite: `rules-load` against its
budget and baseline on the owner's PC (item 7), the fingerprint constant on the three CI machines and in the
NativeAOT job (item 6), and the gates in `../tradegame-game` and on CI. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T2 for
the spike, T7 for the bench and the cross-machine run, T9 for the finished branch), as `m1-fixed-math` (its A1)
and `m1-determinism-analyzers` (its A1) did. (b) Tests in the suite that shell out to another repo, to the
owner's hardware or to the CI API: they would fail or be skipped on any other machine, and a skipped test is a
weakened check.
**Chosen:** (a). The recorded output names the machine, the command and the run, which is what the owner's own
check reads (goal.md *How the owner will check it*). The fingerprint itself is an ordinary test with a constant;
only "green on all three machines" is a recorded link.
**To change it later:** nothing in the engine; the evidence would move from progress.md into a test project
that needs the owner's hardware.

## A2 (plan, 2026-12-09): The speed trial is throwaway code, and the speed baseline is recorded once, at the end
**Question:** goal.md's *Approach* has a spike time a hand-built flat form before the compiler exists and says
its scenario skeleton becomes the bench. Is the spike's code committed, and when is `rules-load`'s baseline
recorded?
**Options:** (a) The prototype lives under git-ignored `tmp/t2/` and is not committed; T2's record in
progress.md carries what later tasks need (the measured evaluator loop's source, the synthetic formula and
condition, the value layout, the fold, the tick counts). The scenario joins `econ bench` in T7, built on the
real compiler, and its first baseline is recorded there. (b) Commit the hand-built form as the scenario in T2
and record a baseline then: the real compiler would later replace what the baseline measured, and re-recording
a baseline is the owner's decision; a scenario with no baseline makes `econ bench` exit 1 in between. (c)
Commit the prototype as real flat-form types in `Economicon.Content`: that builds the evaluator before the
type checker and compiler that decide its inputs, and T5 would rewrite it.
**Chosen:** (a), as `m1-fixed-math` did with its multiply spike (its A2 and A6). Nothing is re-recorded, and no
work exists only in one folder because the record holds the loop and the scenario's definition.
**To change it later:** nothing; the prototype can be rebuilt from the record in minutes.

## A3 (plan, 2026-12-09): Until content files can carry rules, tests build them in code and fractions wait
**Question:** Items 2 to 8 are built before `m3-content-packs` and `m3-defs-binding` reach `main`. What do the
type checker and compiler do with the two things that need them: a modifier or effect entry, which a def file
would carry, and a literal with a fraction, which needs `m3-defs-binding`'s exact decimal parser?
**Options:** (a) The type checker is handed a modifier's or effect's parts (target, kind, value rule, gating
condition) the way T1's syntax separates them, built in C# by the tests; T8 reads them out of a def. The parser
recognises a fractional literal and the type checker types it, but compiling one fails with a clear message
and a test until T8 converts it. (b) Build a small JSON reader and a decimal parser here: both duplicate what
the two other goals ship, and goal.md puts the decimal parser out of scope. (c) Leave modifiers and effects
unchecked until T8: goal.md's *Scope* asks for every invalid rule to be caught in this goal, and item 3 lists
their errors.
**Chosen:** (a). It follows goal.md's *Approach* step 0 ("the tests of items 2 to 7 use integer literals and
values built in C#; converting fractional literals is task 7's") and keeps one decimal parser in the engine.
**To change it later:** T8 removes the interim refusal and rewrites its one test; nothing else depends on it.
