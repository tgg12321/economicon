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
**Owner reversed (2026-12-10):** / now always gives a fraction; // is whole-number division rounding down (Python 3 / Lua 5.3 convention).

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

## A13 (T5, 2026-12-09): The 10,000 rules that prove results match everywhere are built once, in one place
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

## A16 (T7, 2026-12-09): The speed check's formula reads its three fixed numbers as values, not as written numbers
**Question:** `rules-load`'s formula was drawn up as `clamp(a * (1.0 + b) - c * d, 0.0, e) + max(f, 0.5)`, but a
rule cannot hold a number with a fraction until T8 converts one exactly (A3). What does the scenario evaluate,
given that its baseline is recorded once, here?
**Options:** (a) The same 16 nodes with the three numbers as values that hold the same number on every row
(`one`, `zero`, `half`): `clamp(a * (one + b) - c * d, zero, e) + max(f, half)`. It compiles today, it is the
shape T5 and T6 timed, and the condition still has a written number (`n > 0`). It reads three more columns a
tick than written numbers would, so it is the slightly harder case. (b) Wait for T8 and record the baseline
then: T7 could not finish before T8, and T8 waits on two other goals. (c) Record now with values and switch to
written numbers after T8: the baseline would then measure something else, and re-recording one is the owner's.
**Chosen:** (a), and the scenario stays this way after T8. Its fold over a pass is `0x21FE8D3646E90A14`, the
number T2's hand-built evaluators and hand-written C# reached for the formula with written numbers, so it
computes the same results.
**To change it later:** the formula's text in `RulesLoad`, three columns of its table, and a new baseline for
the owner's PC, which only the owner re-records.

## A17 (T7, 2026-12-09): A new command prints one check number for the rule maths, the same from every build
**Question:** Where does the NativeAOT job evaluate the 10,000 generated rules, and how does it fail unless it
reaches the tests' constant?
**Options:** (a) A verb, `econ rules samples [--json]`: the binary compiles and evaluates the samples itself
and prints `{"samples":10000,"rows":82800,"rowsThatFail":23676,"fingerprint":"0x6B7EAA2172098DAB"}`; the job
runs it on the regular and the NativeAOT build, looks for the constant in the native output and compares the
two outputs byte for byte, as it does for `info --json`. (b) A bench scenario whose produced value is the
fingerprint: `econ bench` exits 1 on a machine with no baseline for the scenario, which a hosted runner never
has, and compiling 10,000 rules is load-time work with no tick to budget. (c) A field in `info --json`: every
`econ info` would compile and evaluate 10,000 rules.
**Chosen:** (a). The constant is written twice, in `RuleSamplesTests` and in `.github/workflows/ci.yml`; a
test holds the verb's output to the tests' constant, so the two can only part if the workflow file is left
behind, and then the NativeAOT job is red.
**To change it later:** the verb's two lines in `Program`, `RuleSamplesReport`, its tests and three steps of
the workflow. Nothing in the engine's libraries depends on it.

## A18 (T7, 2026-12-09): The speed check for rules must now finish in 2.9 ms, a little tighter than the 3 asked
**Question:** goal.md's budget for `rules-load` is provisional (a median of at most 3 ms) and may be tightened
from measurements, never loosened. What is it, and what are the limits goal.md does not name (the 99th
percentile and the slowest tick)?
**Options:** (a) The rule the suite's other budgets follow: the median at 1.9 times the slowest median of five
Release runs on the owner's PC, the 99th percentile at 2.5 times the worst, the slowest tick at one frame
(6.9 ms). From medians of 1.530 to 1.540 ms and 99th percentiles to 1.635 ms: 2.9 ms, 4.1 ms, 6.9 ms. (b) Keep
3 ms and give the other two the frame: looser than the measurement supports. (c) Tighten to just above the
measurement (say 1.7 ms): the owner's own game beside a run would fail it; passes with the PC 23 to 64 % busy
measured 1.69 to 2.81 ms.
**Chosen:** (a).
**To change it later:** three numbers in `RulesLoad.Budget` and the test that holds them. Tightening further
is free; loosening any of them is the owner's.

## A19 (T8, 2026-12-10): A content file says what a rule gives by which kind of rule field it is written in
**Question:** How does a content file carry a formula, a condition, a modifier and an effect, and how does the
engine know what result a formula must give?

**Options:** (a) A kind of field for each: a field declared as a fixed-point formula, a whole-number formula
or a condition holds one line of rule text, and a field declared as a modifier or an effect holds a small
record of a target, a kind, a value and an optional condition. What the field was declared as is what says
the result its rule must give. (b) One kind of rule field for all of them, with the result said somewhere
else (a mark beside the field, a name convention): the engine would have to be told twice what a field holds,
and the two could disagree. (c) Work the result out from how the rule is used: nothing uses it yet, and a
rule with no stated result cannot be checked at load, which is the whole point of checking it there.

**Chosen:** (a). It also means the engine refuses, when a game or a mod declares its content types, a rule
field it could not check: a modifier's value outside a modifier, and a rule inside a nested record (a rule
belongs to the thing that carries it, which is what its own fields and its errors name).

**To change it later:** the five field kinds, the table that reads a field's kind, the one stage that walks a
def's rules and the errors each refusal gives. A content file written against this would have to be rewritten.

## A20 (T8, 2026-12-10): A rule reading one of its own def's numbers has that number baked in when it compiles
**Question:** A rule may read the fields of the def that carries it. Does the compiled rule hold the field's
value, or ask for it when it runs?

**Options:** (a) Baked in when the rule compiles: a def's fields never change once its content is loaded, so
the value is a number in the compiled rule and the simulation is never asked for it. Costs nothing when the
rule runs, and a game binding rules to its world has nothing to supply for them. (b) Asked for when the rule
runs, through the same path as a value a module registered: every def would need a place of its own in that
list, so the list would grow with the content rather than with the game's own values, and every rule would
pay a lookup for a number that cannot change.

**Chosen:** (a).

**To change it later:** two places that fold the value in (the type checker and the compiler) and the small
table of one def's fields. Nothing a content file writes changes.

## A21 (T8, 2026-12-10): A mistake in a rule points at the character itself, even past a written-out character
**Question:** A rule sits inside a text value, where a character may be written out as a code (six characters
for one). Which of the two does an error count?

**Options:** (a) The file's own characters: the rule is read as the characters it means, and each one
remembers how many of the file's characters it was written as, so an error points at the character a person
sees in the file. (b) The rule's characters: simpler, but an error after a written-out character points
several characters short of the mistake, which is the one thing these errors exist to get right. (c) Refuse a
written-out character in a rule: a rule needs none, but a file is allowed them everywhere else, so it would
be a rule of its own to learn.

**Chosen:** (a). A rule with no written-out character, which is every rule anyone would write by hand, costs
nothing: the count is only built when one is there.

**To change it later:** the small table of counts, the one line of the parser that makes a position, and the
reader of rule fields that builds the table.

## A22 (T8, 2026-12-10): A modifier says 'add' or 'multiply' exactly, in lower case
**Question:** A modifier's and an effect's kind is written as text (`add`, `multiply`, `set`). Is it matched
exactly?

**Options:** (a) Exactly, as everything else a content file names is: `Add` is a mistake, reported at the
line it is on with the two words it could have been. (b) Ignoring case: a kinder file to write, but then two
spellings of one thing exist and every other name in a content file is matched exactly, so a modder would
have to learn where that holds and where it does not.

**Chosen:** (a).

**To change it later:** two comparisons and their tests.
