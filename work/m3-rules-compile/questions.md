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

## A4 (T1, 2026-12-09): Rules are short formulas in plain text, such as base * 1.5 + 2, typed into content files
**Question:** What syntax do modders write formulas, conditions, modifiers and effects in? (The one choice made
under the owner's 2026-12-09 delegation; the summary must list it for his review.)
**Options:** (a) Each formula and condition is one expression in a JSON string
(`"self.base * (1.0 + sample.level_bonus)"`, `"sample.stock >= self.minimum and not sample.closed"`); a modifier
or an effect is a small JSON object: `target`, `kind` (`add`/`multiply`, or `set`/`add`), `value` (an
expression) and an optional `when` (a condition). Text is what CEL in Kubernetes, Cataclysm: DDA's `math` and
Factorio's formulas use for hand-written rules inside data; the object keeps each part on its own line for
errors and lets a later pack patch only the condition or only the value. (b) A JSON operator tree as JsonLogic
writes it (`{"and":[{">":[{"var":"a"},1]}, ...]}`): positions come free from the JSON reader, but a 16-node
formula is 16 nested brackets by hand, and goal.md's parsing item presupposes rule text. (c) One text for
everything, statements included (`sample.stock += -self.upkeep`, Cataclysm: DDA's effect form): needs
assignment tokens and a place for the gating condition that the approved set does not have, and a mod could
only replace the whole text.
**Chosen:** (a). Within it: a whole number (`2`) is a `long` and a number with a point (`2.0`) is a `Fixed64`,
never converted (CEL's rule; mixing is a type error that says so); `and` and `or` stop early, left to right, so
a rule can guard a division (`sample.stock == 0 or sample.debt / sample.stock > 3`); `not` binds looser than
comparisons; comparisons do not chain; a def's own field is `self.<field>` and any other name is a registered
value; function names are lowercase (`sqrt`, `clamp`). The full grammar, examples and sources are in
progress.md, *Decision: the syntax modders write rules in*.
**To change it later:** the parser's token table and grammar (T3), the tests that hold rule texts, and every
rule written in content. Cheap while only test packs hold rules; costly once a game's content is written in
it. The compiled form, the evaluator and the type rules do not depend on the surface syntax.

## A5 (T1, 2026-12-09): Dividing whole numbers drops the remainder (7 / 2 is 3, -7 / 2 is -3)
**Question:** What does `/` do on `long` (rounding, sign, and the lowest value divided by -1)?
**Options:** (a) Truncate toward zero, as C#'s `/` (Microsoft's reference: "rounded toward zero"); a zero
divisor and the lowest value divided by -1 fail the evaluation. Sharing a whole amount out never gives out more
than there was (`(total / parts) * parts <= total` for positive values), and a rule gets what a C# module gets.
(b) Nearest, ties to even, as `Fixed64` rounds (owner, 2026-12-07): one rounding rule in the engine, but
`7 / 2` is `4`, so two shares of 4 come out of 7. (c) Floor: differs from (a) only below zero and would be a
third convention.
**Chosen:** (a). `Fixed64` division is unchanged (nearest, ties to even); a modder who wants a rounded result
divides `Fixed64` values and uses `round`.
**To change it later:** one operation in the evaluator and in the non-throwing Core addition (T6), the
fingerprint constant (T7), and any content rule that relied on the remainder being dropped.

## A6 (T2, 2026-12-09): Rules are worked out for many rows at a time, a step at a time, not row by row
**Question:** What flat form does a rule compile to, and how is it evaluated, so that 100,000 formula-and-
condition pairs fit in 3 ms at 0 bytes with every operation overflow-checked and no runtime code generation?
**Options:** (a) Postfix steps on a value stack, one row at a time: 31 to 57 ns a pair in a Release prototype
on the owner's PC, against the 30 the budget allows; misses even with unchecked indexing. (b) Steps that name
their operand slots, one row at a time (the form Lua 5.0 moved to): 32 to 59 ns a pair; misses. (c) The same
steps, each run over a batch of 256 rows before the next step starts (the "vectorized" execution of
MonetDB/X100 and DuckDB): 10 ns a pair on a quiet PC, the cost of the same rules written by hand in C#, and
14 to 26 ns with the PC up to 75 % busy; safe code, 0 bytes, no data-dependent branch. `and`/`or` need no
jump: both sides are evaluated, and a side that can fail is bracketed so its failure counts only for the rows
stopping early would have reached, which gives T1's semantics row for row (checked against (b) in the spike).
A failing row is marked in a failures column: 1.4 ns more than a succeeding one, against 1,664 ns and 648
bytes for catching Core's exception.
**Chosen:** (c). It is the only form that meets the budget. The consequences: the evaluate call takes a run of
rows, the value-access interface hands out a column of a value for a run of rows (64-bit values: a `Fixed64`'s
raw steps, a `long`, a `bool` as 0 or 1), the caller owns a scratch buffer sized from the rule, and a caller
with one row at a time pays 125 to 320 ns a pair. The measurements, sources and the measured evaluator are in
progress.md, *T2: the speed spike*.
**To change it later:** T5's compiler output and evaluator and the value-access interface (and whatever
`m3-rules-world` has bound to it by then); the parser, the type checker, the rule syntax and the non-throwing
Core forms do not depend on it. Adding a one-row path beside it later changes nothing that exists.

## A7 (T3, 2026-12-09): A rule may be up to 1,024 characters long and nest up to 32 levels deep
**Question:** What are the length and depth limits on rule text, which is untrusted input from packs?
**Options:** (a) 1,024 characters and 32 levels (a pair of parentheses, a `-` or `not` before a value, and a
call's arguments each count one). The longest rule in this goal is 52 characters; CEL asks implementations to
support 12 nested levels; measured, a level costs about 3.6 KB of stack in a Debug build and 1.6 KB in
Release, so 32 levels use under half of the smallest stack a thread gets (256 KB). (b) 64 levels, the default
depth of .NET's JSON reader: 73 levels overflow a 256 KB stack in Debug, so 64 leaves 12 %. (c) No depth
limit with a parser that keeps its own stack: no recursion to guard, but the technique does not reject all
invalid text and gives poorer error positions (progress.md, *Decision: the parser's technique*).
**Chosen:** (a). A rule over either limit is an error that names the limit, with pack, file, line and column.
**To change it later:** two constants in `RuleParser` and the tests that reach them. Raising a limit breaks
no pack; lowering one could.

## A8 (T3, 2026-12-09): A minus sign before a number is part of the number, with or without a space
**Question:** T1 says a `-` directly before a number token makes one negative literal. Does a space between
them matter, and does it apply after another value?
**Options:** (a) Wherever a value is expected, a `-` whose next token is a number is that number's sign,
spaces or not: `-5` and `- 5` are the literal -5, and `-9223372036854775808` (the lowest whole number) can be
written either way. After a value the `-` is a subtraction (`a -5` is `a - 5`), and `-(5)` is a negation.
(b) Only when the two touch: `- 5` would be a negation of 5, giving the same value everywhere except that
`- 9223372036854775808` would be out of range, an error that depends on a space.
**Chosen:** (a): spaces between tokens mean nothing anywhere else in the syntax.
**To change it later:** one condition in the parser and three test rows; no rule's value changes.

## A9 (T4, 2026-12-09): A rule with several separate mistakes gets an error for each one, in one go
**Question:** The parser reports the first syntax fault only. Does the type checker stop at its first fault
too, in a rule and in a modifier or effect with several parts?
**Options:** (a) Report every fault that stands on its own, in the order written, and nothing that follows
from another: a part with a fault has no type, so what holds it is not checked. The epic's rule for
validation is "every fault of a stage is reported ... no error is a follow-on of another", and a modder fixes
a rule in one pass. (b) The first fault only, as the parser does: after a syntax fault the rest of the text
cannot be trusted, but after a type fault the other parts of the tree can, so stopping only hides them.
**Chosen:** (a). `(1 + 1.5) * sqrt(true and 1)` gives two errors (the `+` and the `and`); a modifier with a
kind its target does not accept, a faulty value and a faulty gate gives three.
**To change it later:** the checks would return their first error only; the tests that count errors change.

## A10 (T4, 2026-12-09): A value allows nothing until its module says so: read, change, add to, multiply
**Question:** What does each permission in the value catalogue allow, and what is refused when it is built?
**Options:** (a) Four separate permissions, all off by default: readable (rules may read it), writable
(effects may set it, and add to it when it is a number), accepts add and accepts multiply (a modifier of that
kind may target it). A modifier needs only its own permission, not readable or writable. A catalogue refuses
a name no rule could write, a name given twice, and a true-or-false value that accepts add or multiply.
(b) Writable implying readable, or accepting a modifier implying readable: fewer combinations, but a module
could not expose a value that rules may push on without letting them read it.
**Chosen:** (a): goal.md lists the four separately, and off by default means a module's mistake is a refused
rule and never an unintended write.
**To change it later:** the checks in `RuleChecker` and `RuleValueCatalogue` and their tests;
`m3-rules-world` may change the catalogue when it fills it from modules.

## A11 (T5, 2026-12-09): A rule reads a value by its place in the list of values the game registered
**Question:** Through what does a compiled rule read the values it names, and how does it say which one?
**Options:** (a) `IRuleValues.Column(value, firstRow, count)`: a column of 64-bit values for a run of rows,
`value` being the value's place in `RuleValueCatalogue.Values` (the order the catalogue was built in). One
binder serves every rule with an array indexed by that number. (b) The `RuleValue` object as the key: a
table lookup on every step of every batch, keyed by object. (c) One row at a time: T2 measured 15 to 17 ns
more a formula-and-condition pair, against a 30 ns budget. (d) The caller hands in each rule's columns up
front: a copy or a `Memory` per value per call.
**Chosen:** (a). The number means nothing outside the run that built the catalogue; everything printed
carries the value's name.
**To change it later:** the interface, `RuleBatch.In`, the catalogue's `Values`, and whatever
`m3-rules-world` has bound to it; the compiler, the steps and the rule syntax do not depend on it.

## A12 (T5, 2026-12-09): Adding, comparing and the like are one operation for both kinds of number
**Question:** Does the compiled form have a `Fixed64` and a `long` version of every operation?
**Options:** (a) One operation where the arithmetic on a `Fixed64`'s raw steps is the arithmetic on a `long`
(`+`, `-`, unary `-`, `abs`, `sign`, `min`, `max`, `clamp`, the comparisons), two only for `*` and `/`: 33
operations, and one non-throwing form each for T6 to add to Core. (b) Two of everything, as T2's prototype
named them: 41 operations and twice the additions to Core, for the same bits.
**Chosen:** (a). Every operator and function is tested on both types against `Fixed64`'s own operators and
`DMath`'s own overloads, and the 10,000 generated rules compare both against a reference that calls those.
The printed form says `Add`, not `AddFixed`; a rule's type is on its first line.
**To change it later:** the operation list, the compiler's table and the printed names; no result changes.

## A13 (T5, 2026-12-09): The 10,000 generated test rules live in the command-line tool's project
**Question:** Where does the generator of the fingerprint's rules live, so the tests and the NativeAOT
check (T7) run the same set?
**Options:** (a) `RuleSamples` in `src/Economicon.Cli`, public, beside the benchmark loads: `econ` is the
binary the NativeAOT job publishes. (b) In a test project: the published binary cannot reach it. (c) In
`Economicon.Content`: test data in the engine's public API. (d) In `Economicon.Testing`: it carries NUnit.
**Chosen:** (a). The reference evaluator stays in the tests.
**To change it later:** three files move; the fingerprint constant does not change.

## A14 (T6, 2026-12-09): The engine's maths gained 11 versions that report a failure instead of stopping
**Question:** What is the smallest addition to `Economicon.Core` that lets the rule evaluator find an
overflow, a division by zero or a value a function does not accept without an exception?
**Options:** (a) A `bool TryX(operands, out result)` beside each throwing form the rules use (.NET's Try
pattern), the throwing form built on it so the two cannot differ: `DMath.TryAdd`, `TrySubtract`,
`TryMultiply`, `TryAbs`, `TryClamp`, `TrySqrt`, `TryExp`, `TryLog`, `TryPow`, `Fixed64.TryMultiply`,
`Fixed64.TryDivide`. (b) Forms that return a failure enum: a new public type in Core for the two members
that fail in more than one way. (c) Seven members, with the evaluator testing the plain preconditions of
`Abs`, `Clamp`, `Sqrt` and `Log` itself: the rule for when each fails written twice. (d) A test-then-call
pair: every row computed twice.
**Chosen:** (a). A failed form leaves zero. `long` division stays C#'s own operator in the rules code, with
its two failing operand pairs tested before it (A5). `engine:fixed-math` and `engine:dmath` did not move
(progress.md, T6).
**To change it later:** the 11 members are public API; removing or reshaping one means changing
`RuleUnaryOperations` and `RuleBinaryOperations` (one line each) and whatever a module has come to call. The
throwing forms' behaviour does not depend on the choice.

## A15 (T6, 2026-12-09): A rule that cannot be worked out for a row skips that row only and says why
**Question:** What does the caller of `CompiledRule.Evaluate` get for a row on which an operation fails?
**Options:** (a) One number a row in the caller's `failures` (0 when the row's result stands), which
`CompiledRule.FailureOf` reads as a `RuleFailure`: the kind (`Overflow`, `DivideByZero`, `OutOfDomain`, one
for each exception the same call throws from code), the operation's name as the printed form has it, and
its pack, file, line and column. (b) One failure for the whole call: the caller cannot tell which rows have
no result. (c) A full `RuleFailure` a row: ten times the memory, written on the path that must stay fast.
(d) An exception: 1,664 ns and 648 bytes each (T2).
**Chosen:** (a). A row reports the first operation that failed in the order the rule is read, and never one
on a side of `and`/`or` that stopping early skips. A failed row's result means nothing. What follows a
failure (skip, log, a default) is the evaluating system's, in `m3-rules-world`.
**To change it later:** `RuleStepFailures`, `FailureOf`, the fold of the generated rules' fingerprint and
whatever `m3-rules-world` has bound; a new kind is one enum member and the operation that reports it.
