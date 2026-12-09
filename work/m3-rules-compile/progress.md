# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the thirteen *Done when* items of goal.md (items 1 to 12 and Gates) as outcomes,
and 9 tasks whose acceptance criteria trace back to them. The tasks follow goal.md's *Approach* steps 1 to 8.

Why 9 and not 8: *Approach* step 6 holds two pieces that are each a session's work. The non-throwing forms in
`Economicon.Core` touch every operator and function the rules use and must match the throwing forms bit for
bit (T6); the cross-machine and NativeAOT fingerprint, the CI change, the 8-thread test and the bench with its
baseline are a second piece (T7). Every other step is one task.

Order and why:

1. **T1** chooses the syntax (item 1). It needs nothing in the repo, and it is the part modders see, so it
   comes first with evidence and goes to the owner as an assumption under the 2026-12-09 delegation.
2. **T2** is the speed spike goal.md asks for before the compiler: about 1.5 ns a node with every operation
   overflow-checked and no runtime code generation is the risk that could stop the goal. It also measures a
   failure reported without an exception, the second risk. Throwaway code; the record carries what T5 to T7
   build from (questions.md, A2).
3. **T3** parser with limits and the fuzz test (item 2). **T4** type checker and the value catalogue (item 3).
4. **T5** compiler, evaluator and printer (items 4 and 8); the fingerprint lands with it and grows.
5. **T6** failures and the Core addition (item 5). **T7** same bits everywhere, 8 threads, `rules-load` and its
   first baseline (items 4, 6, 7).
6. **T8** rules in def files and stage (d) errors (items 9, 10). **T9** the mod's rule, the CLI print and the
   gates (items 11, 12, Gates).

Where each outcome is proved: 1 in T1; 2 in T3; 3 in T4; 4 in T5 (bit-identical, 0 bytes), T6 (failing
expressions compared) and T7 (8 threads); 5 in T6 and T7; 6 in T5, T6 and T7; 7 in T2 (spike) and T7; 8 in T5;
9 and 10 in T8; 11 and 12 in T9; Gates in T7 (CI with the NativeAOT check) and T9.

Waiting on other goals (not owner questions): T8 and T9 need `m3-content-packs` and `m3-defs-binding` on
`main`. Neither is there today (`origin/main` is at `cb2ec8b`, both exist only as goal branches). The task that
reaches them merges `origin/main`, and if they are still missing sets `blocked_by` to goal.md's reason text and
stops; the orchestrating session restarts the autopilot when they land. T1 to T7 need only what is on `main`
now: the empty `Economicon.Content` project, `m1-fixed-math`, `m1-measurement` and `m1-determinism-analyzers`.

Open files the tasks change, each with its reason when it happens: `src/Economicon.Content/PublicAPI.Unshipped.txt`
(T3 to T5, T8), `src/Economicon.Core/PublicAPI.Unshipped.txt` (T6, the non-throwing forms only),
`.github/workflows/ci.yml` (T7, the rules fingerprint in the NativeAOT job), `benchmarks/baselines.jsonl` (T7,
a first entry for `rules-load`, nothing re-recorded). No task needs a process file or a package.

Assumptions made while planning are in questions.md (A1 to A3). No question is parked for the owner.

Before the first code lands, T3 records the fast and the full gate's wall time, so the summary can state the
gate's time before and after the goal (goal.md *Performance*).

## T1: the rules syntax (2026-12-09)

No code. The fast check was green before and after (`GREEN in 19.8s` before, `GREEN in 43.3s` after, the PC busier). The decision record below is the
task's output; the choice is in questions.md as A4 (syntax, under the 2026-12-09 delegation) and A5 (`long`
division). Nothing to look at through the CLI yet: the first thing that runs is T3's parser.

### Decision: the syntax modders write rules in (T1, 2026-12-09)

**Options:** three families of prior art, each opened in this session.

1. **A JSON operator tree** (JsonLogic). A rule is nested JSON, the operator always the single key:
   `{"and" : [ { ">" : [3,1] }, { "<" : [1,3] } ] }`, data read with `{"var" : "pie.filling"}`.
   - By hand in JSON: every node is an object and an array; a 16-node formula is 16 nested brackets. Hard to
     read and to balance by hand.
   - Error positions: free, because the position-carrying JSON reader already gives each node its line.
   - Operator set: closed by the table of keys. No interpreter needed (it compiles to the same flat form).
   - Tier L: JsonLogic itself coerces types (`==` "with type coercion", `{"+" : "3.14"}` casts) and its `and`
     and `or` return "the first falsy argument, or the last argument", so only the shape could be borrowed, not
     the semantics. A JSON number does not say whether it is a `long` or a `Fixed64` except by its fraction.
   - goal.md item 2 already asks for "rule text", a syntax tree, error positions "within the line" and a fuzz
     test over rule texts: a pure JSON tree has no rule text to parse.
2. **An expression written as text in a string field** (CEL as Kubernetes embeds it; Cataclysm: DDA's `math`;
   Factorio's `MathExpression`).
   - CEL: "short 'one-liners' that inline well into the string fields" (Kubernetes), e.g.
     `self.minReplicas <= self.replicas && self.replicas <= self.maxReplicas`. Typed, not Turing-complete.
     Literal form decides the type (`7` is `int`, `7.0` is `double`, `7u` is `uint`) and numeric types never mix
     ("`1 + 1u` is going to fail to dispatch"); integer overflow "raise[s] an error". Its grammar is the
     conventional ladder: or, and, relation, addition, multiplication, unary, member, primary. Its `&&` and
     `||` are deliberately *not* left-to-right short-circuit (either side may be evaluated and an error on one
     side is ignored if the other decides), which it calls out as a contrast to tradition.
   - Cataclysm: DDA: `"condition": { "math": [ "u_armor('bash', 'torso') >= 5" ] }` and, for an effect,
     `{ "math": [ "result = ( x + y ) * u_z" ] }` with `=`, `+=`, `-=`, `*=`, `/=` allowed "only ... at the top
     level". Scope is carried by name prefixes (`u_`, `n_`). Numbers are untyped (doubles), comparisons
     "evaluate as 1 for true and 0 for false". One text holds target, kind and value.
   - Factorio: `count_formula = "2^(L-6)*1000"`, `"(4e5 * (abs(speed) + 10.5)) / weight"`; `+ - * / ^`,
     parentheses, `abs`, `log2`, `sign`, `max`, `min`, lowercase function names, variables supplied by the
     property that carries the formula. Doubles; "BODMAS order".
   - By hand in JSON: reads like arithmetic. No quotes needed inside the text when there are no strings, so no
     JSON escapes in ordinary rules.
   - Error positions: the parser must count positions in the line itself (goal.md asks for this anyway), and T8
     must map them through JSON escapes.
   - Operator set and interpreter: a closed token table and a closed function list; compiles to a flat form.
   - Tier L: of the four, only CEL's rules (literal form gives the type, no mixing, overflow is an error) match
     the epic's; the two games use doubles and are evidence for the *shape* only.
3. **Everything in one text, statements included** (the Cataclysm: DDA effect form above): a modifier or an
   effect would be `sample.stock += -self.upkeep`. It needs assignment tokens the epic's set does not have, a
   fifth and sixth grammar entry point, and somewhere to put the gating condition (CEL and CDDA use `?:`, which
   is not in the set). A mod could only replace the whole text, never patch just the condition or the value.

The Paradox script wikis (Victoria 3 modifiers, CK3 script values) could not be opened in this session (a
client challenge page), so they are not used as evidence.

**Sources:**
- https://jsonlogic.com/ and https://jsonlogic.com/operations.html
- https://raw.githubusercontent.com/google/cel-spec/master/doc/langdef.md (grammar, precedence table, literals,
  no implicit conversion, overflow, `&&`/`||`)
- https://kubernetes.io/docs/reference/using-api/cel/ (CEL embedded in string fields; `self`; cost limits)
- https://raw.githubusercontent.com/CleverRaven/Cataclysm-DDA/master/doc/JSON/NPCs.md (section *Math*)
- https://lua-api.factorio.com/latest/types/MathExpression.html and
  https://lua-api.factorio.com/latest/types/TechnologyUnit.html
- https://docs.python.org/3/reference/expressions.html (where `or`, `and`, `not` and comparisons sit; `x and y`
  "first evaluates x; if x is false, its value is returned; otherwise, y is evaluated")
- https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/operators/arithmetic-operators (integer
  `/` is "the quotient of the two operands rounded toward zero", `-13 / 5` is `-2`; division by zero "always
  throws"; the lowest value divided by `-1` throws because "the result cannot be represented")
- In the repo: `src/Economicon.Core/Fixed64.Divide.cs` (nearest, ties to even), `DMath*.cs` (the overloads).

**Chosen:** option 2 for formulas and conditions, and a small JSON object for a modifier and an effect. A
formula and a condition are each one expression in a JSON string. A modifier and an effect are a JSON object
whose `target` and `kind` are plain JSON and whose `value` and optional `when` are expressions. Why:
- Text is what a person can write and read by hand; the tree form fails "written by hand inside JSON def
  files" for anything past two operators, and goal.md's item 2 presupposes rule text.
- One expression grammar with two expected result types (the target's type, or `bool`) is the whole parser.
  No assignment tokens, no statement forms, nothing added to the epic's set.
- The object form gives each part of a modifier or effect its own JSON value, so each has its own file line
  for errors, the schema export can list the kinds, and a later pack's field-level patch can change only the
  `when` or only the `value` of a base modifier (design §7, *Patching*). One text could only be replaced whole.
- Typing follows the one prior art whose arithmetic rules match tier L (CEL): the literal's form gives its
  type and nothing converts.

#### What a modder writes

Synthetic names with no game meaning. `self.<field>` is a field of the def that carries the rule; any other
name is a value a module registered. Here `sample.output_rate`, `self.base`, `self.bonus`, `self.area` and
`sample.level_bonus` are `Fixed64`; `sample.stock`, `sample.debt`, `self.minimum` and `self.upkeep` are `long`;
`sample.closed` is `bool`.

```jsonc
{
  // a formula (the def type declares the field as a formula and its result type)
  "output": "self.base * (1.0 + sample.level_bonus) + sqrt(self.area)",

  // a condition (always bool)
  "active": "sample.stock >= self.minimum and not sample.closed",

  // modifiers: add or multiply on a registered value, optionally gated
  "modifiers": [
    { "target": "sample.output_rate", "kind": "add", "value": "self.bonus" },
    { "target": "sample.output_rate", "kind": "multiply", "value": "1.25", "when": "sample.stock > 0" }
  ],

  // effects: set or add on a registered writable value, optionally gated
  "effects": [
    { "target": "sample.stock", "kind": "add", "value": "-self.upkeep" },
    { "target": "sample.closed", "kind": "set", "value": "true",
      "when": "sample.stock == 0 or sample.debt / sample.stock > 3" }
  ]
}
```

- A rule is always a JSON string, also when it is one literal (`"1.25"`, `"true"`): one path, one position
  rule. A JSON number or boolean where a rule is expected is T8's error.
- **A modifier or an effect is an object, not one text.** Its parts: `target` (a registered value's name, plain
  text, not an expression), `kind` (`add` or `multiply` for a modifier; `set` or `add` for an effect), `value`
  (an expression whose type must be the target's type), `when` (optional; an expression that must be `bool`).
  T4 is handed these four parts, each with its own source position, built in C# by its tests (A3); T8 reads
  them out of the def object. `add` and `multiply` need a number target; `set` takes any of the three types.
- When `when` is present it is evaluated first, and `value` only if it gave `true`. A gate is therefore also
  the way to guard a value that would fail (a division by a value that may be zero). Applying is
  `m3-rules-world`'s; the order is fixed here.

#### Literals and types

- **`long` literal:** digits only: `0`, `42`. **`Fixed64` literal:** digits, a point, digits: `0.5`, `2.0`.
  The form alone gives the type (as CEL's `7` and `7.0`); an integer literal is always `long`, whatever is next
  to it. `self.base * 2` with a `Fixed64` field is a type error ("operands of different types"; the message
  should suggest `2.0`). The alternative, an integer literal taking its type from context, was rejected: it
  makes the checker infer in both directions, `min(1, 2)` would have no type, and it is an implicit mix by
  another name.
- No exponent, no hex, no digit separators, no leading `+`, no `.5` and no `5.` (malformed number). Leading
  zeros are allowed and mean nothing (`007` is 7).
- A negative literal is unary minus on a literal. So that the lowest `long` can be written, a `-` directly
  before a number token makes one negative literal: `-9223372036854775808` is in range,
  `9223372036854775808` and `-(9223372036854775808)` are "integer literal out of range" (a syntax error, T3).
  The same folding gives T8 the signed text for the exact decimal parser; ties-to-even is symmetric about zero
  (`Fixed64.Divide.cs`), so it gives the bits negating would. A `Fixed64` literal out of range is T8's error.
- `true` and `false` are the `bool` literals.
- Operators by type, with no mixing: `+ - * /` and unary `-` take two `long` or two `Fixed64` and give the
  same type. `< <= > >=` take two `long` or two `Fixed64` and give `bool`. `== !=` take two values of the same
  type, any of the three, and give `bool`. `and or not` take and give `bool`.

#### `and` and `or` stop early

Left to right: `a and b` does not evaluate `b` when `a` is `false`; `a or b` does not evaluate `b` when `a` is
`true`. Fixed, and the same on every machine and thread count.
- Why: an evaluation that fails is abandoned (item 5), and the set has no `if`. Stopping early is the only way
  a modder can guard a failing operation inside one rule: `sample.stock == 0 or sample.debt / sample.stock > 3`.
  Evaluating both sides would fail that rule whenever the stock is zero.
- CEL's commutative form (an error on one side ignored if the other side decides) was rejected: it needs
  either both sides evaluated or an evaluation order that is not fixed, and "which failure is reported" must be
  one answer everywhere. Python's `and`/`or`, whose words the epic uses, stop early left to right.
- Consequence for T2: the flat form needs a forward jump (or an equivalent) for `and` and `or`.
- Everything else evaluates all its operands, left to right, and the first failure in that order is the one
  reported. Function arguments are evaluated left to right, all of them, before the function.

#### `/` on `long`

Truncates toward zero, as C#'s `/` on `long`: `7 / 2` is `3`, `-7 / 2` is `-3`. A zero divisor fails as a
division by zero. The lowest value divided by `-1` fails as an overflow (the result does not fit). Nothing
wraps. `Fixed64`'s `/` is unchanged: nearest, ties to even (owner, 2026-12-07, for `Fixed64`).
- Why truncation and not nearest-even like `Fixed64`: `long` is what whole units (money, counts) are held in.
  With truncation, `(total / parts) * parts` never exceeds `total` for positive values, so sharing something
  out never creates units; nearest-even gives `7 / 2 = 4` and hands out 8. It is also exactly what a C# module
  gets from `/`, so a rule and a module agree, and item 4's reference is the C# operator itself. Floor
  division differs only for negative results and would be a third convention in the engine.
- A modder who wants a rounded result divides `Fixed64` values and uses `round`.

#### The grammar T3 implements

Lowest precedence first. The whole text must be one `rule`; anything left over is a syntax error at that
position.

```
rule        = or ;
or          = and  { "or"  and } ;                                  left to right
and         = not  { "and" not } ;                                  left to right
not         = "not" not | comparison ;                              prefix
comparison  = sum [ ( "<" | "<=" | ">" | ">=" | "==" | "!=" ) sum ] ;   does not chain
sum         = product { ( "+" | "-" ) product } ;                   left to right
product     = unary   { ( "*" | "/" ) unary } ;                     left to right
unary       = "-" unary | primary ;                                 prefix
primary     = NUMBER | "true" | "false" | call | REFERENCE | "(" rule ")" ;
call        = NAME "(" [ rule { "," rule } ] ")" ;
```

| Level (loosest first) | Operators | Associativity | Example and grouping |
|---|---|---|---|
| 1 | `or` | left | `a or b or c` is `(a or b) or c` |
| 2 | `and` | left | `a or b and c` is `a or (b and c)` |
| 3 | `not` | prefix | `not a and b` is `(not a) and b`; `not x < y` is `not (x < y)` |
| 4 | `<` `<=` `>` `>=` `==` `!=` | none | `a + 1 < b * 2` is `(a + 1) < (b * 2)`; `a < b < c` and `a == b == c` are syntax errors |
| 5 | `+` `-` | left | `a - b - c` is `(a - b) - c` |
| 6 | `*` `/` | left | `a + b * c` is `a + (b * c)`; `a / b * c` is `(a / b) * c` |
| 7 | unary `-` | prefix | `-a * b` is `(-a) * b`; `a - -b` is `a - (-b)` |
| 8 | call, reference, literal, `( )` | | `-abs(x)` is `-(abs(x))` |

- `not` sits below the comparisons, where Python puts it, so `not x < y` reads as it is said. It follows that
  `a == not b` is a syntax error (missing operand); write `a == (not b)`.
- Comparisons do not chain. CEL's grammar would read `a < b < c` as `(a < b) < c`, which here is always a type
  error for the ordering operators and a silent surprise for `a == b == c` with a `bool`; refusing it in the
  grammar gives one clear error. Parentheses say it when it is meant: `(a == b) == c`.

Tokens:
- **NUMBER:** `[0-9]+` or `[0-9]+ "." [0-9]+`. A number directly followed by a letter, `_` or another `.` is a
  malformed number.
- **NAME:** `[A-Za-z_][A-Za-z0-9_]*`, ASCII, case-sensitive. Reserved words: `and`, `or`, `not`, `true`,
  `false`, `self`.
- **REFERENCE:** NAMEs joined by `.` with no space, read as one token: `sample.stock`, `self.base`.
  - `self.<field>`: a field of the def that carries the rule, exactly one NAME after `self` (T8 resolves it;
    until then it is an unknown name). A def field whose name is not a NAME (a hyphen, say) cannot be referred
    to; T8 gives the clear error.
  - Anything else: the whole dotted text is looked up as one name in the value catalogue. A catalogue name is
    one or more NAMEs joined by `.`, never a reserved word and never starting with `self.`.
- **Function call:** a single NAME followed by `(`, arguments separated by `,`. The names are lowercase and
  closed: `abs`, `sign`, `min`, `max`, `clamp`, `floor`, `ceiling`, `round`, `truncate`, `sqrt`, `exp`, `log`,
  `pow`, each the `DMath` member of that name with its shipped overloads. Any other NAME before `(` is "unknown
  function" (T4), `scale` included. A name is a call only when `(` follows, so a registered value may share a
  function's name.
- **Operators and punctuation:** `+ - * / < <= > >= == != ( ) ,`.
- **Whitespace:** space and tab, between tokens only. A JSON string cannot hold a raw line break, so a rule is
  on one line of its file, and a line-feed or carriage return that arrives through a JSON escape is a
  forbidden character.
- **Everything else is "a character the syntax forbids"**, at its position: `%`, a lone `=` or `!`, `&`, `|`,
  `?`, `:`, `^`, quotes, brackets, braces, any non-ASCII character. The messages for `&&`, `||`, `!` and `=`
  should name the word or operator to write instead (T3's wording).
- The length and depth limits are T3's; nested parentheses, prefix operators and call arguments all count
  toward depth.

**Follow-ups noticed (not tasks):** a long rule cannot be wrapped over several lines of its file (Cataclysm:
DDA allows an array of strings for this); nested def fields (`self.a.b`) are not in the set.

## T2: the speed spike (2026-12-09)

No code in `src/` or `tests/`. A throwaway console project in git-ignored `tmp/t2/spike/` (A2) hand-built the
`rules-load` shape in three flat forms and timed them in Release against Economicon.Core's Release build, with
econ's runtime settings (tiered compilation off, server GC), inside the agent job (`. scripts/agent-job.ps1;
Enter-AgentJob`: the 16 processors of the CCD without the 3D V-Cache, BelowNormal priority). The fast check was
green before (`GREEN in 9.8s`) and after (`GREEN in 12.0s`).

**Result in one line:** interpreting one row at a time misses the budget (31 ns a formula-and-condition pair
at its best, against 30); running each step over a batch of rows meets it at about 10 ns a pair on a quiet
table and 14 to 26 ns with the PC up to 75 % busy, at 0 bytes. The batch form is chosen (A6).

### Decision: the flat compiled form and its evaluator (T2, 2026-12-09)

**Options:**

- **A. Postfix steps on a value stack.** A step is an opcode and at most one operand (a constant, a value
  slot, a jump target); operands are implicit on the stack. `and`/`or` are a jump that leaves the deciding
  value on the stack, as Crafting Interpreters compiles them ("`OP_JUMP_IF_FALSE` leaves the value on top of
  the stack. When the left-hand side of the `and` is falsey, that value sticks around to become the result").
  Simplest to compile ("Stack-based bytecode is marvelously simple"). The two rules are 32 steps.
- **B. Steps that name their operand slots (three-address), one row at a time.** A frame holds the rule's
  constants, the values it refers to (read once, up front) and the intermediate results; a step is an opcode,
  a target slot and up to three operand slots. Lua 5.0 moved from A to this: it "avoids several 'push' and
  'pop' instructions" and "reduces the total number of instructions per function", at the price of "code size
  and decoding overhead"; its `sum` loop went from 1.23 s to 0.54 s (44 %). The two rules are 16 steps.
- **C. B's steps, each run over a batch of rows before the next step starts.** A slot is a column, one value a
  row; a step is dispatched once a batch and its work is a plain loop over arrays. This is the "vectorized"
  execution of column databases: MonetDB/X100 found that tuple-at-a-time execution "causes both high
  interpretation overhead, and hides opportunities for CPU parallelism from the compiler" (one MySQL addition
  cost 49 cycles where a loop costs 3), and that "all values between 128 and 8K actually work well" for the
  batch size, with a batch of 1 as slow as tuple-at-a-time; DuckDB: "queries are still interpreted, but a
  large batch of values (a 'vector') are processed in one operation", fixed at 2048.
  - No jump is needed for `and`/`or`: nothing a step computes has an effect, so evaluating both sides gives
    the value stopping early gives. Only a *failure* on a side that stopping early would not have reached
    must not count. The compiler brackets a right side that can fail with `OnlyWhereTrue`/`OnlyWhereFalse`
    ... `EndOnly`, which record for which rows a failure counts; a right side that cannot fail (comparisons,
    references, literals, `min`, `max`, `not`) needs no bracket. T1's semantics (left to right, the first
    failure in that order, `when` first) are unchanged; the spike checks this row for row against form B on a
    zero divisor, an overflowing quotient and ordinary rows.
  - A failing row is marked in a failures column and the batch carries on, so a failure costs no exception
    and no branch out of the loop.
- **Not measured, ruled out by the rules:** a tree of delegates or closures (a delegate call per node,
  `.claude/rules/performance.md`); runtime code generation (goal.md).

Against the constraints:

| | A stack | B slots, one row | C slots, a batch |
|---|---|---|---|
| 0 bytes per evaluation | yes (stack on the thread's stack) | yes (frame on the thread's stack) | yes (scratch columns the caller owns, made at setup) |
| No runtime code generation, NativeAOT | a `switch` | a `switch` | a `switch` once a batch, generic over a struct value source |
| Tier L | integer steps | integer steps | integer steps; a row's result does not depend on the batch size (folds below are equal for 1, 16, 64, 256, 1024) |
| Immutable, shared between threads | steps and constants arrays | the same | the same; the scratch is per caller |
| Each step printable beside its source | flat array, a position per step | the same, fewer steps | the same |
| Budget: 30 ns a pair (a run's median) | **miss**, 31 to 57 | **miss**, 32 to 59 | **met**, 10 to 22 |
| Unpredictable data | every jump and `clamp` is a data-dependent branch | the same | no data-dependent branch on the success path |
| Safe code | needs unchecked indexing to reach 31 ns | the same | plain spans, no `unsafe` |
| One row alone | 31+ ns a pair | 31+ ns a pair | 125 to 320 ns a pair (batch of 1) |

**Sources (opened in this session):**
- https://www.lua.org/doc/jucs05.pdf (Ierusalimschy, de Figueiredo, Celes, *The Implementation of Lua 5.0*,
  section 7 and figure 10; text extracted from the PDF with a script in `tmp/t2/tools/`)
- https://craftinginterpreters.com/a-virtual-machine.html (the dispatch loop, the design note on
  register-based bytecode) and https://craftinginterpreters.com/jumping-back-and-forth.html (`and`/`or`)
- https://www.cidrdb.org/cidr2005/papers/P19.pdf (Boncz, Zukowski, Nes, *MonetDB/X100: Hyper-Pipelining Query
  Execution*; the introduction, the analysis of MySQL's expression code and the vector-size experiment of
  figure 10; text extracted the same way)
- https://duckdb.org/why_duckdb and https://duckdb.org/docs/2.0/internals/vector.html
- In the repo: `src/Economicon.Core/Fixed64.Arithmetic.cs`, `Fixed64.Multiply.cs`, `Fixed64.Divide.cs`,
  `DMath.cs` (the checked operations the non-throwing copies were made from), `src/Economicon.Cli/
  ScenarioMeasurement.cs` (how a tick is timed), `FixedMathLoad.cs`, `EngineSuite.cs`.
- Shi, Gregg, Beatty, Ertl, *Virtual Machine Showdown: Stack Versus Registers* was fetched but its text could
  not be extracted (an embedded font with its own encoding), so it is not used as evidence.
- The experiment below.

**Chosen:** C, at 256 rows a batch. It is the only form that meets the budget, it does so in safe code with
room to spare, and its speed does not depend on the data being predictable. What it costs: the evaluate call
takes a run of rows and columns instead of one row (so the value-access interface is column-shaped, see
below), the caller owns a scratch buffer, and a caller with one row at a time pays 125 to 320 ns a pair. A
consumer whose rows are scattered gathers their values into columns first; that is `m3-rules-world`'s to bind.

### What was measured

Each tick evaluates, for each of 100,000 rows, the condition and then the formula, and folds both results and
both failure codes into one sum. 5 warm-up ticks and 101 measured ticks, each measured tick timed on its own
with `Stopwatch.GetTimestamp` and the bytes from `GC.GetAllocatedBytesForCurrentThread` across the 101, as
`ScenarioMeasurement` does; median and 99th percentile by nearest rank. Every variant ran once in each pass, the
passes one after another, so load on the PC falls on all of them. "ns a pair" is the median divided by 100,000.

- **Formula** (`Fixed64`, 16 nodes): `clamp(a * (1.0 + b) - c * d, 0.0, e) + max(f, 0.5)`
- **Condition** (`bool`, 4 terms, 14 nodes): `n > 0 and a < e and (not closed or m >= n)`
- Synthetic names with no game meaning. Three literals, nine references, two function calls, `+ - *`, three
  comparisons, `and`, `or`, `not`. No `Fixed64` divide: one costs more than the rest of the formula (below).
- **Values:** nine columns of `long` (a `Fixed64` as its raw steps, a `bool` as 0 or 1), one element a row, from
  one SplitMix64 stream seeded with 1 (state += 0x9E3779B97F4A7C15, then the two xor-shift-multiplies by
  0xBF58476D1CE4E5B9 and 0x94D049BB133111EB, then `^ >> 31`), drawn row by row in this order: `a = x >> 25`
  ([0, 128)), `b = x >> 32` ([0, 1)), `c = x >> 25`, `d = x >> 32`, `e = x >> 24` ([0, 256)),
  `f = (long)x >> 31` ([-1, 1)), `m = x % 1000`, `n = x % 1000 - 250`, `closed = x & 1`. Nothing in either rule
  can fail on them. The failing table sets `c = 0` and `f = Fixed64.MaxValue` (and draws nothing for them), so
  the formula's last add overflows on every row.
- **Table size:** 4,096 rows walked round and round (295 KB, stays in the cache), and 100,000 rows (7.2 MB, one
  row an evaluation). A tick starts at row `tick * 7919 mod rows`.
- **Fold:** `fold += raw + holds + conditionFailure + formulaFailure`, unchecked, a failed row's result folded
  as 0. Every variant of the same rules and table gives the same fold (4,096 rows: `21C7FED165DC5519`; 100,000
  rows: `21FE8D3646E90A14`), which is the check that the forms compute the same thing.
- **Variants:** "direct C#" is the two rules written by hand over `Fixed64`'s operators and `DMath`, the floor.
  A and B "tight" reach steps, frame and stack through refs with no bounds checks and no zeroed locals; the
  plain A and B are safe spans. C is safe spans throughout. Values are read through a generic struct (`Read(slot)`
  for A and B, `Column(slot, firstRow, count)` for C), so no call is virtual, except where a row says
  "interface call".

**Run 1: 4,096 rows, 3 passes, about 15:55Z, PC 18 to 32 % busy** (sampled just before; this run was read
from the console and not saved to a file). Median of the passes (lowest .. highest pass), ms a tick:

| Variant | median ms | worst p99 | slowest tick | ns a pair | bytes |
|---|---|---|---|---|---|
| direct C# | 1.007 (1.007 .. 1.017) | 1.822 | 2.017 | 10.07 | 0 |
| A stack | 3.899 (3.846 .. 4.081) | 6.188 | 6.774 | 38.99 | 0 |
| A stack, tight | 3.126 (3.083 .. 4.915) | 5.181 | 5.367 | 31.25 | 0 |
| A stack, values behind an interface call | 5.619 (5.398 .. 5.699) | 9.649 | 9.656 | 56.19 | 0 |
| B slots | 4.409 (3.694 .. 4.713) | 6.312 | 7.411 | 44.09 | 0 |
| B slots, tight | 3.197 (3.061 .. 4.264) | 10.150 | 11.343 | 31.97 | 0 |
| B slots, tight, condition compiled without jumps | 2.784 (2.765 .. 3.513) | 4.553 | 4.577 | 27.84 | 0 |
| B slots, row-major values | 4.366 (3.667 .. 4.397) | 5.872 | 5.899 | 43.66 | 0 |
| B slots, values behind an interface call | 5.938 (5.347 .. 5.992) | 8.984 | 9.460 | 59.38 | 0 |
| C batch of 64 | 1.181 (1.168 .. 1.195) | 1.543 | 1.835 | 11.81 | 0 |
| **C batch of 256** | **1.025 (1.002 .. 1.026)** | 1.840 | 1.880 | **10.25** | **0** |
| C batch of 1024 | 0.951 (0.941 .. 0.959) | 1.607 | 1.613 | 9.51 | 0 |
| B slots, tight, formula fails at its last step | 3.011 (2.998 .. 3.113) | 4.190 | 4.208 | 30.11 | 0 |
| C batch of 256, formula fails at its last step | 1.168 (1.165 .. 1.205) | 2.653 | 2.729 | 11.68 | 0 |
| B slots, tight, guarded-divide condition | 3.714 (3.697 .. 3.744) | 4.808 | 5.153 | 37.14 | 0 |
| C batch of 256, guarded-divide condition | 1.786 (1.730 .. 1.825) | 2.680 | 2.690 | 17.86 | 0 |
| direct C#, formula with a divide | 1.162 (1.159 .. 1.319) | 2.512 | 3.506 | 11.62 | 0 |
| B slots, tight, formula with a divide | 4.358 (4.340 .. 4.446) | 5.709 | 5.810 | 43.58 | 0 |
| C batch of 256, formula with a divide | 1.734 (1.726 .. 1.750) | 2.547 | 2.558 | 17.34 | 0 |
| B slots over Core's throwing operators, succeeding | 4.752 (4.183 .. 6.196) | 7.065 | 7.067 | 47.52 | 0 |
| The same, formula throws at its last step and is caught (1,000 a tick, 21 ticks) | 1.664 (1.634 .. 2.425) | 3.920 | 3.920 | 1,664 | 13,608,000 |

**Runs 2 to 5: 5 passes each, the PC busier** (other lanes' builds and test hosts on the same 16 processors;
`javaw`, `qemu-system-x86_64`, Discord and Teams beside them). The full output with every pass is in
git-ignored `tmp/t2/results-*.txt`. Median ms a tick (lowest .. highest pass) | slowest tick:

| Run, rows, PC busy before / after | direct C# | A stack, tight | B slots, tight | C batch of 256 | C batch of 1024 |
|---|---|---|---|---|---|
| 2, 100,000 rows, 15:58Z, 5-26 % / 11-45 % | 2.546 (1.920 .. 2.985) \| 35.3 | 5.258 (3.143 .. 5.854) \| 37.0 | 5.319 (3.293 .. 5.995) \| 73.5 | 2.099 (1.426 .. 2.276) \| 5.1 | 2.094 (1.370 .. 2.244) \| 7.9 |
| 3, 4,096 rows, 16:00Z, 11-30 % / 62-81 % | 1.051 (1.016 .. 2.155) \| 19.3 | 3.533 (3.348 .. 5.585) \| 9.2 | 4.368 (3.105 .. 5.015) \| 38.0 | 1.677 (1.145 .. 1.907) \| 6.9 | 1.558 (0.970 .. 1.801) \| 14.2 |
| 4, 4,096 rows, 16:03Z, 54-71 % / 68-76 % | 2.091 (1.016 .. 2.198) \| 9.5 | 3.986 (3.355 .. 6.593) \| 46.8 | 3.943 (3.083 .. 5.460) \| 85.1 | 1.065 (0.984 .. 1.867) \| 10.0 | 0.970 (0.944 .. 1.712) \| 10.6 |
| 5, 100,000 rows, 16:05Z, 66-75 % / 41-66 % | 3.096 (2.659 .. 3.197) \| 28.0 | 5.734 (5.134 .. 6.062) \| 31.7 | 5.853 (5.375 .. 5.864) \| 24.1 | 2.220 (1.642 .. 2.605) \| 35.4 | 2.189 (1.515 .. 2.394) \| 29.0 |

Every variant allocated 0 bytes in every pass of every run, except the caught exception.

Also from runs 2 to 5: a batch of 1 is 12.5 to 31.8 ms a tick (125 to 318 ns a pair) and a batch of 16 is 1.76
to 4.09 ms, so the batch form must be handed rows in runs; in run 5, on 100,000 rows with the PC 41 to 75 %
busy, C with the formula failing on every row was 2.475 ms (2.235 .. 2.587), C with a `Fixed64` divide in the
formula 3.475 ms (3.257 .. 3.691) and the guarded-divide condition 3.307 ms (3.061 .. 3.581), where direct C#
with the divide was 4.158 ms.

**What the numbers say**

- **Budget.** C at 256 rows a batch, 0 bytes: 0.98 to 1.91 ms on the 4,096-row table (36 to 67 % under 3 ms)
  and 1.43 to 2.61 ms on the 100,000-row table (13 to 52 % under) across all 23 passes, the slowest of them
  with the PC about 70 % busy, when the hand-written C# itself took 2.66 to 3.20 ms. On the quietest run it is
  66 % under. The slowest tick on a quiet PC is 1.9 ms; under load it reaches 35 ms for every variant, the
  hand-written one included, which is the PC and not the form. No question is parked.
- **A and B miss.** Their best passes are 3.06 to 3.36 ms and they were never under 3 ms as a run's median; a
  condition compiled without jumps gets B to 2.78 ms on a quiet small table only. Not re-measured on a quieter
  PC: their best single passes already miss, and C does not depend on it.
- **Where the time goes.** Hand-written C# is 10 ns a pair; one row at a time adds about 21 ns for 16 to 32
  dispatches and their operand loads, and its jumps on random data mispredict. C dispatches 16 steps per 256
  rows and has no data-dependent branch, so it matches the hand-written code and beats it under load.
- **Batch size.** 64, 256 and 1024 are within 20 % of each other; 256 is taken (2 KB a slot, so the 16 slots
  of a rule this size are 32 KB of scratch). T5 may change the number; nothing depends on it but speed.
- **A value source behind an interface call** costs 15 to 17 ns a pair one row at a time (about a dozen calls). C
  asks for a column once a step and a batch, so its form matters little; it stays a generic struct so the
  call is inlined, as NativeAOT also specialises it.
- **Table size.** The 100,000-row table costs about 0.4 ms a tick over the small one on a quiet pass (7.2 MB
  read a tick). `rules-load` should use 100,000 rows, one a evaluation: it is the size the goal names and the
  harder case, and it is still inside the budget.
- **A `Fixed64` divide** adds about 7 ns a row in C's loop (1.5 ns in the hand-written code, where it overlaps
  other work). The scenario's formula has none. Follow-up for T6: look at why when it builds the real
  non-throwing divide.

**Failures without an exception**

- The measured path has overflow-checked operations in non-throwing form in every variant but "direct C#":
  two `Fixed64` multiplies, two adds, a subtract and `clamp`'s bounds check, each a copy of Core's arithmetic
  whose throw is replaced by `return false` (`bool Add(long, long, out long)`, `bool MultiplyFixed(...)`,
  `FailureKind DivideFixed(...)`). The folds equal the hand-written code's, so they give Core's bits.
- **How a failure is reported.** One row at a time: the evaluate call returns an `int`, 0 for success, else
  `((step + 1) << 2) | kind` (kind: overflow, divide by zero, domain), and the result through `out`. In C: a
  `Span<int> failures` beside `Span<long> results`, one entry a row, the same code; a failed row's result
  means nothing. The step index is what names the operation and the source position, through the compiled
  rule's per-step table (T5's printer uses the same table).
- **Cost of a failing evaluation against a succeeding one** (run 1; the formula fails at its last step on
  every row, the worst case): C 11.68 ns a pair against 10.25, so about 1.4 ns more for a failing formula
  (one call that writes the row's failure). B tight 30.11 against 31.97: no dearer, it returns early. 0 bytes
  either way.
- **Catching Core's exception, the rejected way:** 1,664 ns for each failing evaluation (1,664 to 2,695 as a run's
  median) and 648 bytes each (13,608,000 bytes over 21 ticks of 1,000). That is 160 times a whole succeeding
  pair and it allocates on every failure, so 100,000 failing rules a tick would be 166 ms and 65 MB. On the
  success path the throwing operators cost what the non-throwing ones do (47.5 against 44.1 ns, inside the
  noise), so the non-throwing forms lose nothing.

### What the later tasks build from

The prototype is not committed. This is what was measured, in full for the chosen form.

A step, the rule and the frame (T5 names them properly):

```csharp
// Target is the slot a step writes. Frame slots are numbered: the rule's constants, then the values it
// refers to, then intermediate results. The last step is Return and its A is the result's slot.
public readonly record struct Step(Op Op, ushort Target, ushort A, ushort B = 0, ushort C = 0);

public sealed class Rule(Step[] steps, long[] constants, int[] values)   // values: the value slot of each reference
```

The formula, frame `1.0, 0.0, 0.5` in 0..2, `a b c d e f` in 3..8, results from 9; and the condition, frame
`0` in 0, `n a e closed m` in 1..5, results from 6 (no bracket: neither side of its `and`/`or` can fail):

```
AddFixed 9 <- 0, 4          GreaterLong 6 <- 1, 0
MultiplyFixed 10 <- 3, 9    LessFixed 7 <- 2, 3
MultiplyFixed 11 <- 5, 6    And 6 <- 6, 7
SubtractFixed 12 <- 10, 11  Not 7 <- 4
ClampFixed 13 <- 12, 1, 7   GreaterOrEqualLong 8 <- 5, 1
MaxFixed 14 <- 8, 2         Or 7 <- 7, 8
AddFixed 15 <- 13, 14       And 6 <- 6, 7
Return 15                   Return 6
```

The bracket, on `d == 0.0 or c / d > 3.0` (constants `0.0, 3.0` in 0..1, `d c` in 2..3):

```
EqualFixed 4 <- 2, 0
OnlyWhereFalse 4            a failure from here to EndOnly counts only for rows where slot 4 is false
DivideFixed 5 <- 3, 2
GreaterFixed 5 <- 5, 1
EndOnly
Or 4 <- 4, 5
Return 4
```

The evaluator (safe code; `batchRows` was 256):

```csharp
public interface IColumns { ReadOnlySpan<long> Column(int slot, int firstRow, int count); }

// scratch: a column for every constant, intermediate result and nested bracket, made once by the caller.
public static void Evaluate<TColumns>(
    Rule rule, ref TColumns values, int firstRow, int count, int batchRows,
    Span<long> scratch, Span<long> results, Span<int> failures)
    where TColumns : IColumns
{
    failures[..count].Clear();
    var constants = rule.Constants;
    for (var constant = 0; constant < constants.Length; constant++)
    {
        scratch.Slice(constant * batchRows, batchRows).Fill(constants[constant]);
    }

    for (var done = 0; done < count; done += batchRows)
    {
        var rows = Math.Min(batchRows, count - done);
        new Batch<TColumns>(rule, ref values, firstRow + done, batchRows, scratch,
            results.Slice(done, rows), failures.Slice(done, rows)).Run();
    }
}

// In Batch<TColumns> (a ref struct holding the arguments above; _read is rule.Values.Length,
// _constants is rule.Constants.Length, _guardBase is the frame's slot count minus _read):
public void Run()
{
    var steps = _rule.Steps;
    var rows = _results.Length;
    var guards = 0;
    ReadOnlySpan<long> counted = default;          // empty: a failure counts for every row
    for (var index = 0; index < steps.Length; index++)
    {
        var step = steps[index];
        switch (step.Op)
        {
            case Op.AddFixed:
                AddFixed(In(step.A), In(step.B), Out(step.Target), _failures, counted, index);
                break;
            // SubtractFixed, MultiplyFixed, DivideFixed: the same call shape.
            case Op.ClampFixed:
                ClampFixed(In(step.A), In(step.B), In(step.C), Out(step.Target), _failures, counted, index);
                break;
            case Op.MaxFixed:
                MaxFixed(In(step.A), In(step.B), Out(step.Target));
                break;
            // Greater, GreaterOrEqual, Less (Greater with the operands swapped), Equal, Not, And, Or: the same.
            case Op.OnlyWhereTrue:
            case Op.OnlyWhereFalse:
            {
                var guard = _scratch.Slice((_guardBase + guards) * _batchRows, rows);
                Guard(In(step.A), step.Op == Op.OnlyWhereTrue ? 1 : 0, counted, guard);
                counted = guard;
                guards++;
                break;
            }

            case Op.EndOnly:
                guards--;
                counted = guards == 0 ? default : _scratch.Slice((_guardBase + guards - 1) * _batchRows, rows);
                break;
            default:                                // Return
                if (step.A != _resultSlot || _resultSlot < _constants + _read)
                {
                    In(step.A).CopyTo(_results);    // the rule is one constant or one reference
                }

                return;
        }
    }
}

// The scratch holds the constants' columns and the intermediate results'; a value is read in place, and
// the step that makes the result writes straight into the caller's results.
private readonly ReadOnlySpan<long> In(int slot)
{
    var rows = _results.Length;
    if (slot < _constants)
    {
        return _scratch.Slice(slot * _batchRows, rows);
    }

    return slot < _constants + _read
        ? _values.Column(_rule.Values[slot - _constants], _firstRow, rows)
        : Out(slot);
}

private readonly Span<long> Out(int slot) =>
    slot == _resultSlot ? _results : _scratch.Slice((slot - _read) * _batchRows, _results.Length);

private static void AddFixed(
    ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target, Span<int> failures,
    ReadOnlySpan<long> counted, int step)
{
    for (var row = 0; row < target.Length; row++)
    {
        if (!NoThrow.Add(left[row], right[row], out target[row]))
        {
            Fail(failures, counted, row, step, FailureKind.Overflow);
        }
    }
}

private static void ClampFixed(
    ReadOnlySpan<long> value, ReadOnlySpan<long> minimum, ReadOnlySpan<long> maximum, Span<long> target,
    Span<int> failures, ReadOnlySpan<long> counted, int step)
{
    for (var row = 0; row < target.Length; row++)
    {
        var low = minimum[row];
        var high = maximum[row];
        if (low > high)
        {
            Fail(failures, counted, row, step, FailureKind.Domain);
        }

        var clamped = value[row];
        clamped = clamped < low ? low : clamped;
        target[row] = clamped > high ? high : clamped;
    }
}

private static void Greater(ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target)
{
    for (var row = 0; row < target.Length; row++)
    {
        target[row] = left[row] > right[row] ? 1 : 0;
    }
}

private static void Guard(ReadOnlySpan<long> value, long wanted, ReadOnlySpan<long> outer, Span<long> guard)
{
    for (var row = 0; row < guard.Length; row++)
    {
        guard[row] = value[row] == wanted && (outer.IsEmpty || outer[row] != 0) ? 1 : 0;
    }
}

// Steps run in evaluation order, so the first failure a row records is the one stopping early would have
// met first, and a failure in a row the bracket leaves out is one stopping early would never have reached.
[MethodImpl(MethodImplOptions.NoInlining)]
private static void Fail(Span<int> failures, ReadOnlySpan<long> counted, int row, int step, FailureKind kind)
{
    if (failures[row] == 0 && (counted.IsEmpty || counted[row] != 0))
    {
        failures[row] = ((step + 1) << 2) | (int)kind;
    }
}

// The non-throwing forms: Core's arithmetic with the throw replaced by the return.
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static bool Add(long left, long right, out long sum)
{
    sum = unchecked(left + right);
    return ((left ^ sum) & (right ^ sum)) >= 0;
}

[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static bool MultiplyFixed(long left, long right, out long raw)
{
    var product = (UInt128)(ulong)left * (ulong)right;
    var high = unchecked((long)(ulong)(product >> 64) - ((left >> 63) & right) - ((right >> 63) & left));
    var low = (ulong)product;
    var rounded = low + (1UL << 31);
    if (rounded < low)
    {
        high++;
    }

    raw = (high << 32) | (long)(rounded >> 32);
    if ((uint)rounded == 0 && (raw & 1) != 0)
    {
        raw--;
    }

    return high == (int)high;
}
```

The measured tick (scratch, `_raws`, `_holds` and the two failures arrays are made once, `batchRows` long):

```csharp
public void RunTick(long tick)
{
    var row = (int)((ulong)tick * 7919 % (ulong)rows);
    var fold = Fold;
    var remaining = evaluations;                    // 100,000
    while (remaining > 0)
    {
        var count = Math.Min(Math.Min(batchRows, remaining), rows - row);
        Evaluate(condition, ref _values, row, count, batchRows, _scratch, _holds, _conditionFailures);
        Evaluate(formula, ref _values, row, count, batchRows, _scratch, _raws, _formulaFailures);
        for (var index = 0; index < count; index++)
        {
            var conditionFailure = _conditionFailures[index];
            var formulaFailure = _formulaFailures[index];
            var holds = conditionFailure == 0 ? _holds[index] : 0;
            var raw = formulaFailure == 0 ? _raws[index] : 0;
            fold = unchecked(fold + (ulong)raw + (ulong)holds + (uint)conditionFailure + (uint)formulaFailure);
        }

        row += count;
        if (row == rows)
        {
            row = 0;
        }

        remaining -= count;
    }

    Fold = fold;
}
```

What this hands on:
- **T5** builds form C: typed opcodes from the checker (`AddFixed`, `AddLong`, ...), one loop method an
  opcode, slots numbered constants / values / results, the bracket where a right side of `and`/`or` can fail
  (and a jump nowhere). The value-access interface is `Column(slot, firstRow, count)` over 64-bit values; a
  caller-owned scratch sized from the rule. A rule that is a single literal or reference is the `Return`
  copy. It should also check a row's result is the same at batch sizes 1 and 256.
- **T6** replaces the copied arithmetic with the Core addition (`bool`-returning forms fit the loops as they
  are) and keeps the per-row failures column; the 0-byte failing path is already shown.
- **T7** builds `rules-load` from the definition above at 100,000 rows and 256 a batch, 5 warm-up and 101
  measured ticks, and tightens the budget from its own five runs. The spike's medians on that table are 1.43 ms
  (quiet) to 2.61 ms (PC 70 % busy); its 99th percentile and slowest tick on a busy PC are the PC's.

**Evidence:** the tables above; the equal folds across forms, batch sizes and the hand-written code; the
start-up self-check of the bracket (zero divisor: true, no failure; overflowing quotient: failure in both
forms; ordinary rows equal). Fast check after: `GREEN in 12.0s` (build, fast tests, guard scan).
Looked at: the spike's own output, every pass of every run (`tmp/t2/results-*.txt`); there is nothing for the
`econ` CLI to show until T3's parser.

**Decisions:** the flat form and evaluator (above; questions.md A6). The scenario's table is 100,000 rows.

**Notes for review:** none; nothing outside `work/m3-rules-compile/` changed.

**Follow-ups noticed (not tasks):** why the copied `Fixed64` divide costs 7 ns a row in a loop (T6 looks when
it builds the real one); a one-row-at-a-time evaluate path, should a consumer ever need many scattered single
evaluations a tick (125 to 320 ns a pair through a batch of 1 today); `tmp/t2/` is left in place, git-ignored,
and can be deleted at any time.

## T3: the parser (2026-12-09)

`origin/main` merged first (`335c9bf`; it brought `m1-world-schedule`). The parser is in
`src/Economicon.Content/Rules/`: `RuleParser.TryParse(text, start, out tree, out error)` is the public entry
point; `RuleScanner` reads one token at a time and `RuleGrammar` is the recursive descent.

**The gates' wall time before any code of this goal landed** (after the merge, on the owner's PC with other
lanes running): fast `GREEN in 24.8s` with a cold build (9.9 s before the merge with a warm one), full
`GREEN in 140.5s` (build 16.8 s, all tests 123.1 s, guard scan 0.5 s). T9 states the after.

### Decision: the parser's technique (T3, 2026-12-09)

**Options:**

- **A. Recursive descent, a method per grammar rule.** "Each rule becomes a function" (Crafting
  Interpreters), and left-to-right operators are a loop inside the function, not recursion. "GCC, V8 ... and
  many other heavyweight production language implementations use recursive descent"; it "can support
  sophisticated error handling". The parser knows at every character which grammar rule it is in, so an error
  says what was expected there. Its cost: a nested rule is a run of calls on the stack (one per precedence
  level), so nesting depth must be counted and capped before the calls are made.
- **B. Precedence climbing / Pratt for the binary levels.** One loop driven by a table of binding powers
  ("uses both loops and recursion", matklad; "Clang's parser is hand-written recursive descent, and it uses
  precedence climbing for efficient parsing of expressions", Bendersky). Fewer frames a level. But T1's grammar
  is not a plain precedence table: `not` sits between `and` and the comparisons and may not be an operand of a
  comparison (`a == not b` is a missing operand), and comparisons do not chain. Each is a special case added
  to the table-driven loop, where in A it is simply what the grammar rule says.
- **C. An explicit operand and operator stack (shunting-yard, Dijkstra 1961).** No recursion, so no stack
  depth to guard. But it "does not reject all invalid expressions" (Wikipedia: `1 2 +` is accepted as
  `1 + 2`), unary operators and "an operand or an operator is expected here" need a state machine beside it,
  and exact first-error positions are this goal's item 2.

**Sources (opened in this session):**
- https://craftinginterpreters.com/parsing-expressions.html
- https://matklad.github.io/2020/04/13/simple-but-powerful-pratt-parsing.html
- https://eli.thegreenplace.net/2012/08/02/parsing-expressions-by-precedence-climbing
- https://en.wikipedia.org/wiki/Shunting_yard_algorithm
- https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonreaderoptions.maxdepth (default depth 64;
  "Reading past this depth will throw")
- https://raw.githubusercontent.com/google/cel-spec/master/doc/langdef.md (what a CEL implementation must at
  least support: "12 repetitions of recursive rules", 24 to 32 of repeating ones)
- The stack experiment below.

**Chosen:** A. `RuleGrammar` follows T1's grammar rule for rule (the grammar is quoted in its header); the
four left-to-right levels (`or`, `and`, sum, product) share one loop, `ParseChain`. Errors are never thrown:
a method returns null once the first fault is recorded and every caller passes the null up, so nothing is
read after a fault and no follow-on can be reported. The scanner is asked for the next token only when the
grammar has accepted everything before it, so a forbidden character late in the text never hides an earlier
fault (`1 + + %` reports the second `+`).

**The limits, and why:**
- **Length: 1,024 characters** (`RuleParser.MaxLength`), checked before anything is read. The `rules-load`
  formula is 51 characters and T1's longest example 52; a rule cannot be wrapped over lines, so one past a
  few hundred characters is unreadable anyway. The limit bounds the work and the tree: at most 512 operands,
  and a tree at most about 512 tall (a chain `1+1+...`; see the note for T4 and T5).
- **Depth: 32 levels** (`RuleParser.MaxDepth`); a pair of parentheses, a prefix `-` or `not`, and a call's
  arguments are each a level, counted before the parser goes down. CEL asks implementations for 12; JSON
  readers default to 64. Measured with the parser's own sources in a throwaway program (`tmp/t3/depth/`,
  nested calls `abs(abs(...))`, the deepest path through the grammar, searching for the deepest nesting that
  does not overflow):

  | Build | Stack | Deepest that parses | Stack a level |
  |---|---|---|---|
  | Debug | 256 KB | 73 levels | about 3.6 KB |
  | Debug | 1 MB | 334 levels | about 3.1 KB |
  | Release | 256 KB | 160 levels | about 1.6 KB |
  | Release | 1 MB | 739 levels | about 1.4 KB |

  So 64 would have left 12 % of a 256 KB stack in a Debug build, and 32 leaves more than half (about 115 KB
  used) and uses about 50 KB in Release. `TryParse_TheDeepestRuleTheLimitAllows_FitsInTheSmallestStackAThreadGets`
  holds this in the suite. Both limits can be raised later without breaking a pack; lowering one could.

**What the parser settles beyond T1's record** (questions.md A7 and A8):
- A `-` whose next token is a number is that number's sign (spaces between allowed), only where a value is
  expected: `-5` and `- 5` are the literal, `a -5` is a subtraction, `-(5)` is a negation of 5.
- A node's position: a literal's or reference's first character (the `-` of a negative literal), a call's
  function name, an operator's own symbol or word. T4's errors and T5's printed steps point there.
- `RuleFixedLiteral` holds its text, sign included (`-1.25`), for T8's exact decimal parser; a `long`
  literal is converted and range-checked here.
- A name with dots is one reference whatever its parts are called (`sample.not` is a name); a single word is
  a keyword if it is one. `self` alone, `self.a.b`, and a dot that no name follows are `MalformedName`.
- Where a value is expected, anything else is `MissingOperand` (also `)` and `,`); where an operator or the
  end is expected, a value or `,` is `UnexpectedToken`, a `)` with no partner is `UnbalancedParenthesis`. An
  unclosed `(` is reported at the `(`, once the text has ended. A second comparison is its own kind,
  `ChainedComparison`, with the fix in the message.
- A malformed number points at the faulty character (`12abc` at `a`, `1.2.3` at the second point, `1.` and
  `.5` at the point).
- A tree prints (`ToString`) as the rule with every operator's grouping in parentheses, and that text parses
  back to the same tree. The fuzz test found the one case where it did not: a negated number printed as
  `(-5)`, which reads back as the literal; it now prints as `(-(5))`.
- Columns count UTF-16 characters from the rule's start column. Mapping them through JSON escapes is T8's:
  `column - start.Column` is the offset in the rule's text.

**Evidence:** fast check `GREEN in 37.2s` (build 25.8 s on a busy PC, fast tests 10.1 s, guard scan 1.2 s).
188 tests in `tests/Economicon.Content.Tests` (187 of them the parser's):
- `RuleParserTests`: literals, references, calls, each of the 12 binary and 2 unary operators at its own
  position, and `TryParse_AnExpression_GroupsItsOperatorsByPrecedenceAndAssociativity`, 38 rows covering every
  level and associativity of T1's table.
- `RuleParserErrorTests`: one test per error kind, 82 rows, each asserting pack, file, line and column
  (`...ACharacterTheSyntaxForbids...`, `...EndsWhereAValueIsExpected...`, `...AParenthesisWithoutItsPartner...`,
  `...IsAMissingOperand...`, `...IsAnUnexpectedToken...`, `...ASecondComparison...`, `...IsAMalformedNumber...`,
  `...OutsideTheRangeOfLong...`, `...IsAMalformedName...`), and `TryParse_ATextWithTwoFaults_ReportsOnlyTheFirst`.
- `RuleParserLimitTests`: exactly 1,024 characters parses and 1,025 is `TooLong` naming both numbers; 32
  levels of each nesting kind parse and 33 are `TooDeep` at the 33rd opening; 60 groups side by side are not
  nesting; the deepest rule on a 256 KB thread.
- `RuleParserFuzzTests`: 125,000 texts from five SplitMix64 streams written out in the test (seeds 1 to 5),
  25,000 each: rules written from the grammar (all must parse and print back to the same tree), mutated
  rules, tokens in any order, characters in any order (forbidden ones, control characters, a lone surrogate,
  sometimes far over the length limit), and nesting up to 80 deep. Each gives a tree or an error whose
  position is inside the text; each junk family yields more than 100 of both. 19 to 204 ms a family in Debug,
  so it stays in the fast tier.
- Red first: 76 of 77 tests failed against a stub (`'true' did not parse: the parser is not written yet`);
  the error and limit tests were written before the grammar; the fuzz test's first run failed on the
  `(-5)` print above.

**Looked at:** the real `RuleParser.TryParse` from a throwaway console program (`tmp/t3/show/`), since `econ`
has no rules verb until T9: T1's three example rules and the `rules-load` formula printed with their
grouping (`((self.base * (1.0 + sample.level_bonus)) + sqrt(self.area))`), and one fault of each kind, e.g.
`ChainedComparison at base defs/sample.json:12:26: comparisons do not chain; join two comparisons with
'and', or put one in parentheses` and `TooDeep at base defs/sample.json:12:52: the rule nests deeper than the
limit of 32 levels`.

**Notes for review:** `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares the parser's public types
(`RuleParser`, `RulePosition`, `RuleSyntax` and its seven node types, the two operator enums,
`RuleSyntaxError` and its kind), which goal.md lists for this file.

**For T4 and T5:** the tallest tree is not the deepest nesting but the longest chain: 512 operands joined by
one operator is a tree 512 nodes tall (`TryParse_ARuleOfExactlyTheLengthLimit_Parses` builds it). A walker
that recurses over the tree must be tested on it, or not recurse.

**Follow-ups noticed (not tasks):** `tmp/t3/` is left in place, git-ignored; a rule's error has no one-line
text form of its own yet (`pack file:line:column: message`), which T8 will want when it reports them.

## T4: the type checker (2026-12-09)

The checker is in `src/Economicon.Content/Rules/`. `RuleChecker` is the public entry point, with four calls:
`TryCheckFormula(tree, expected, catalogue, out rule, out errors)`, `TryCheckCondition`, `TryCheckModifier`
and `TryCheckEffect`. `RuleExpressionChecker` is the walk that types one expression; `RuleFunctions` is the
closed table of the 18 `DMath` overloads.

**What it settles:**
- **Types:** `RuleValueType` is `Fixed64`, `Whole` (a `long`; the analyzers refuse an enum member called
  `Long`, CA1720) and `Bool`. Messages say `Fixed64`, `long` and `bool`. A literal's form gives its type (T1);
  nothing converts.
- **Operators:** `+ - * /` and unary `-` take two numbers of one type and give it; the four orderings take two
  numbers of one type and give `bool`; `==` and `!=` take two values of one type, any of the three; `and`,
  `or`, `not` take and give `bool`. A side of a type the operator never takes is `OperatorNotForType` (it
  names the side); two sides it takes but of different types are `MixedOperands`, and when one side is a whole
  literal beside a `Fixed64` the message says what to write (`write 2.0 to make 2 a Fixed64`).
- **Functions:** exactly `abs`, `sign`, `min`, `max`, `clamp` for `long` and `Fixed64` (`sign` gives `long`
  for both), `floor`, `ceiling`, `round`, `truncate` from `Fixed64` to `long`, `sqrt`, `exp`, `log`, `pow` on
  `Fixed64`. Any other name before `(` is `UnknownFunction` and the message lists the thirteen. A wrong count
  points at the name; a wrong type points at the first argument that no overload fitting the arguments
  before it can take, and names what the function takes (`'min' takes (long, long) or (Fixed64, Fixed64)`).
- **The value catalogue** (the form T4 has to record, and why it is that small): `RuleValueCatalogue` is a
  sealed class built once from a list of `RuleValue` and never changed; `TryFind(name, out value)` is its only
  member. A `RuleValue` is a name, a `RuleValueType` and four permissions that all default to off: `Readable`
  (a rule may read it), `Writable` (an effect may set it, and add to it when it is a number), `AcceptsAdd`
  and `AcceptsMultiply` (a modifier of that kind may target it). That is the list in goal.md item 3 and
  nothing more: no ids, no slots, no owner module. T5 adds what the compiler needs to find a value's column
  and `m3-rules-world` what its binder needs. The constructor refuses a name no rule could write (the parser
  decides: a rule that is nothing but the name must parse to a reference to it, and it may not start with
  `self.`), a name given twice, and a `bool` that accepts add or multiply. It is a concrete class and not an
  interface because there is one implementation (code-quality rule); the "test double" is a catalogue the
  tests fill by hand (`tests/Economicon.Content.Tests/SampleValues.cs`), the way a module will.
- **References:** an unknown name is `UnknownName`; a registered value that is not `Readable` is
  `NotReadable`. `self.<field>` is an unknown name until T8 resolves it against the def type.
- **A modifier or effect is handed over as its four parts** (A3): `RuleModifierSyntax` and `RuleEffectSyntax`
  hold the target's name and its position, the kind (an enum: `Add`/`Multiply`, `Set`/`Add`) and its position,
  the parsed value and the optional parsed `When`. Checked as a whole: the target must be registered
  (`UnknownName` at the target); a modifier's kind must be one the target accepts (`KindNotAccepted` at the
  kind); an effect's target must be `Writable` (`NotWritable` at the target) and `add` needs a number
  (`KindNotAccepted`); the value's type must be the target's (`WrongResultType` at the value); `When` must be
  a `bool` (`ConditionNotBool`). The result is a `CheckedModifier` or `CheckedEffect` holding the registered
  target, the kind and the checked value and gate, which is what T5 compiles.
- **Every fault, none twice** (questions.md A9): a check returns all the faults in what it was given, in the
  order they are written. A node with a fault has no type, so whatever holds it is not checked and nothing
  follows from it: `(1 + 1.5) * sqrt(true and 1)` reports the `+` and the `and`, not the `*` or the `sqrt`. An
  unknown target stops only the checks that need the target.
- **What T5 gets:** `CheckedRule` holds the tree, the result type and `TypeOf(node)` for every node, so the
  compiler picks the `long` or the `Fixed64` operation without typing anything again.

### Decision: how the checker walks a tree (T4, 2026-12-09)

**Options:**
- **A. Recursion, one call per node.** The shortest code. T3's note applies: the tallest tree is a chain,
  `1+1+...` with 512 operands, 511 nodes tall.
- **B. Recursion, with the left side of a chain walked in a loop.** The stack then grows only with nesting,
  which the parser limits to 32, but each level of nesting can still hold five operators on right-hand sides
  (`or`, `and`, a comparison, `+`, `*`), and an ill-typed rule is walked all the way down too.
- **C. No recursion: the walk keeps its own stack of nodes to visit**, each node with operands visited twice
  (once to queue its operands, again when they have types), and a node's type read from the table the result
  needs anyway.

**Sources:** an experiment, since the question is this code's stack use (`tmp/t4/stack/`, the real checker in
a thread with a given stack; Windows rounds a thread's stack up to a multiple of 64 KB):

| Walk | Build | Tallest chain (512 operands) | Deepest nesting (32 levels, 3 operators each) |
|---|---|---|---|
| A | Debug | overflows at 128 KB, fits in 256 KB | fits in 64 KB |
| B | Debug | fits in 64 KB | overflows at 64 KB, fits in 128 KB |
| B | Release | fits in 64 KB | fits in 64 KB |
| C | Debug | fits in 64 KB | fits in 64 KB |

**Chosen:** C. A leaves less than half of the smallest stack a thread gets (256 KB) to whatever calls the
checker, B needs more than 64 KB for three operators a level and the worst case is five, and both make the
answer depend on the build and the machine. C has no stack question at all, and it is no longer than B. Two
tests hold it on a 128 KB thread: `TryCheckFormula_TheTallestTreeTheParserAllows_...` (A crashes the test
host there) and `TryCheckCondition_TheDeepestRuleTheParserAllows_...` (five operators a level, ill-typed).
**For T5:** the compiler walks the same trees; the same pattern applies.

### Decision: what a checked rule is (T4, 2026-12-09)

**Options:** (a) a second, typed tree (a class per node kind again, each with its type), the classic bound
tree; (b) the syntax tree as it is, plus a table from node to type inside the result; (c) only the result
type, the compiler typing every node again as it emits.
**Sources:** no outside source decides this; the evidence is what the repo needs. The syntax nodes are
immutable and public (T3), so types cannot be written into them. (a) repeats seven classes for one extra
field. (c) puts the typing rules in two places, and T5's compiler must choose a `long` or a `Fixed64`
operation for every node. The walk of the decision above already needs a table to read operand types from.
**Chosen:** (b): `CheckedRule.TypeOf(node)`. The table is keyed by the node object (the nodes do not
override equality), it is only looked up, never enumerated, and it is not changed after the check.

**Evidence:** fast check `GREEN in 25.9s` (build 18.0 s on a busy PC, fast tests 6.6 s, guard scan 1.3 s). 353 tests in
`tests/Economicon.Content.Tests`, 165 of them new:
- `RuleCheckerTests`: literal and reference types; `...AnOperatorOnTheTypesItTakes_GivesItsResultType` (27
  rows, every operator on every type it takes); `...EachFunctionOverload_IsAcceptedWithItsResultType` (the
  18 overloads); `TypeOf_EveryNodeOfAnAcceptedRule_IsItsOwnType`; a value named like a function; the two
  128 KB tests.
- `RuleCheckerErrorTests`: one test per kind, each with pack, file, line, column and the names or types in
  the message: `...OperandsOfDifferentTypes...`, `...AnOperatorOnATypeItDoesNotTake...`,
  `...APrefixOperatorOnATypeItDoesNotTake...`, `...TheWrongNumberOfArguments...`,
  `...AFunctionGivenATypeItDoesNotTake...`, `...AFunctionOutsideTheList...`, `...ANameNobodyRegistered...`,
  `...AValueRulesMayNotRead...`, `TryCheckCondition_ARuleThatIsNotABool...`,
  `...ATypeItsTargetDoesNotExpect...`; two faults reported in order; a fault reported once and nothing that
  follows from it; `ARuleOutsideTheEpicsSet_IsNeverAccepted` (`%` and a string stop at the parser, `scale`
  and a `long` where a `Fixed64` is needed stop at the checker).
- `RuleCheckerEntryTests`: modifiers and effects accepted with and without a gate; a kind the target does
  not accept; an unknown target; a value of the wrong type; a gate that is not a `bool`; an effect on a value
  that is not writable (`NotWritable`); `add` on a `bool`; a fault in each part reported once, in order.
- `RuleValueCatalogueTests`: found, not found, and the three refusals.
- Red first: 139 of the 165 failed against a stub that accepted nothing. The 26 that passed were the
  catalogue's (its code is the data types) and the five "never accepted" rows; the catalogue's refusals were
  then shown to fail by taking each check out (4 tests red: the `self.` name, the name given twice, the two
  `bool` rows).

**Looked at:** the real parser and checker from a throwaway console program (`tmp/t4/show/`), since `econ`
has no rules verb until T9: T1's formula and both conditions accepted with their types, one rule of every
error kind, and modifiers and effects with faults in several parts, e.g.
`MixedOperands at base defs/sample.json:12:32: '*' has a Fixed64 on its left and a long on its right; both
sides must be the same type; write 2.0 to make 2 a Fixed64`,
`WrongArgumentType at base defs/sample.json:12:25: argument 1 of 'sqrt' is a long; 'sqrt' takes (Fixed64)`
and `KindNotAccepted at base defs/sample.json:31:20: 'sample.stock' does not accept 'multiply' modifiers`.

**Notes for review:** `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares the checker's public types
(`RuleChecker`, `CheckedRule`, `CheckedModifier`, `CheckedEffect`, `RuleModifierSyntax`, `RuleEffectSyntax`,
the two kind enums, `RuleTypeError` and its kind, `RuleValue`, `RuleValueCatalogue`, `RuleValueType`), which
goal.md lists for this file.

**For T8:** the kind of a modifier or effect reaches the checker as an enum, so a kind word in a def file
that is not `add`, `multiply` or `set` is T8's error, at the kind's position. `self.<field>` needs a second
place to look names up in; today it is `UnknownName`. A type error has the same three parts as a syntax
error (kind, position, message) and the same missing one-line text form.

**Follow-ups noticed (not tasks):** the checker is not run over the parser's fuzz texts (its walk is a
closed switch over the seven node kinds and cannot throw on a tree the parser made, but no test says so);
`RuleBinary.Symbol` became internal so the checker's messages print operators as the tree does; `tmp/t4/` is
left in place, git-ignored.

## T5: the compiler, the evaluator and the printer (2026-12-09)

In `src/Economicon.Content/Rules/`: `RuleCompiler.Compile` takes a `CheckedRule`, `CheckedModifier` or
`CheckedEffect` and gives a `CompiledRule`, `CompiledModifier` or `CompiledEffect`; `CompiledRule.Evaluate`
runs a rule over a run of rows; `RulePrinter.ToText` and `ToJson` print any of the three. `RuleEmitter` is
the walk that writes the steps, `RuleBatch` runs them over one batch, `RuleUnaryOperations` and
`RuleBinaryOperations` hold one small struct an operation. The generated set is `RuleSamples` in
`src/Economicon.Cli/`.

**The flat form is T2's form C** (*Decision: the flat compiled form and its evaluator*): steps that name
their slots, each run over a batch of 256 rows, slots numbered constants, then values, then results, a
bracket (`OnlyWhereTrue`/`OnlyWhereFalse` ... `EndOnly`) round a right side of `and`/`or` that can fail and
none round one that cannot, no jump. **What changed from the prototype:**

- **One operation for both number types where the arithmetic is the same.** A `Fixed64` is its raw steps, and
  `+`, `-`, unary `-`, `abs`, `sign`, `min`, `max`, `clamp` and the six comparisons are the same integer
  operation on those as on a `long` (`Fixed64.Arithmetic.cs`, `Fixed64.cs`, `DMath.cs` read in this session:
  `Fixed64`'s `+` is the checked add of the raws, `DMath.Sign(Fixed64)` is `Sign(value.Raw)`, the orderings
  compare `Raw`). So there are 33 operations and not 41, and T6 needs one non-throwing add, subtract and abs
  and not two. Only `*` and `/` are typed (`MultiplyLong`/`MultiplyFixed`, `DivideLong`/`DivideFixed`). The
  per-operator tests run every one of them on both types against `Fixed64`'s own operators and `DMath`'s own
  overloads, so the claim is tested and not assumed (questions.md A12).
- **Results are numbered as a stack.** An operation frees the results it takes and writes the lowest free
  slot, so a rule needs as many result columns as are alive at once: T2's formula takes 2 (512 elements of
  scratch) where the prototype took 7.
- **`Return` copies the result out** instead of the last step writing into the caller's buffer: one copy of
  256 values a batch, and no special slot in the evaluator.
- **Until T6, an operation that can fail is not applied to a row that is not reached.** Core's forms throw,
  so inside a bracket the loop skips the rows the guard column leaves out and writes 0 there (a step carries
  `CanFail`, and only those steps look at the guard). A row that is reached and fails throws Core's exception
  out of `Evaluate`, as plan.json says for this task. T6 replaces the skip with a mark in `failures`; the
  call's shape (`results` and `failures`, one element a row) does not change. `failures` is cleared today.
- **Constants' columns are filled once per `Evaluate` call**, for the rows of the first batch.
- **`long` division is C#'s `/`** (A5), which throws for a zero divisor and for the lowest value by -1.
- **A rule with a number with a fraction cannot be compiled** (A3): `Compile` throws `NotSupportedException`
  naming the literal and its place, with a test; T8 converts it. The tests and the samples use whole-number
  and `bool` literals and `Fixed64` values built in C#.

### Decision: the value-access interface (T5, 2026-12-09)

**Options:**
- **A. `IRuleValues.Column(int value, int firstRow, int count)`, a column of 64-bit values, `value` being the
  value's place in the catalogue** (`RuleValueCatalogue.Values`, new and public). One binder serves every
  rule of a catalogue with an array indexed by that number; nothing is looked up by name or by object while
  evaluating. `Evaluate` is generic over the implementation and takes it by `ref`, so a struct binder is
  called directly (and NativeAOT specialises it the same way).
- **B. `Column(RuleValue value, ...)`**: the binder would look the object up in a table on every step of every
  batch, and a table keyed by object needs hash codes, which tier L logic stays away from.
- **C. A value read one row at a time, `long Read(int value, int row)`**: T2 measured 15 to 17 ns a pair more
  for values behind an interface call one row at a time, and the batch form needs columns anyway.
- **D. The caller hands in the columns of the rule's own values up front**: spans cannot be held in an array,
  so this means copying each column or a `Memory` per value per call.

**Sources:** T2's measurements (above, *What the numbers say*: "A value source behind an interface call");
the experiment below, in which the columns are read through A.
**Chosen:** A. It is one method. What a row is stays the caller's: `Evaluate` passes `firstRow` and `count`
through. A column of the wrong length is refused with the value's name. `m3-rules-world` binds it and may
change it (questions.md A11).

### Decision: one loop per operation, written once (T5, 2026-12-09)

**Options:** (a) a hand-written loop method for each of the 29 computing operations, as the prototype had
for the 12 it needed: about 250 lines of the same loop, and the unreached-row check repeated in each;
(b) two generic loops (one operand, two operands) over a small struct per operation with one
`static abstract long Apply(...)`, so the runtime compiles a loop of its own for each operation with the
operation inlined, and the row handling exists once; (c) a delegate or a virtual call per row: ruled out by
`.claude/rules/performance.md`.
**Sources:** the experiment below. No outside source was opened: the question is what this code costs.
**Chosen:** (b). The dispatch is a `switch` once a batch, split by the number of operands so no method is
over the complexity limit (15). `clamp` is the only three-operand operation and has its own loop.

**Experiment (throwaway, `tmp/t5/time/`, Release, tiered compilation off, not in the agent job, PC 56 to 58 %
busy, 2026-12-09 about 17:15Z):** T2's `rules-load` shape on T2's 100,000-row table, the two rules compiled
from text by the real parser, checker and compiler (the formula's three literals as constant columns until
T8), 256 rows a call, 5 warm-up and 101 measured ticks, 5 passes; "direct C#" is the two rules written by hand.

| | median ms a tick (5 passes) | ns a pair | bytes |
|---|---|---|---|
| compiled rules | 2.438, 2.726, 2.776, 2.860, 2.759 | 24.4 to 28.6 | 0 |
| direct C# | 2.417, 2.633, 2.676, 2.704, 2.774 | 24.2 to 27.7 | 0 |
| compiled, condition with a guarded `m / n` | 4.042, 3.971, 4.117, 4.098, 4.090 | 39.7 to 41.2 | 0 |

- **The fold is `21FE8D3646E90A14` for both, which is the fold T2 recorded for the 100,000-row table**: the
  real compiler and evaluator compute what the spike's three forms and the hand-written code computed.
- The compiled rules cost what the hand-written ones cost on the same busy PC (within 6 %), as in T2. The
  hand-written code itself is 2.4 to 2.8 ms here against 1.0 on T2's quiet run, so these medians are the PC's
  load and say nothing about the 3 ms budget; T7 measures that, in the agent job, after T6.
- The guarded-divide condition is not the budgeted scenario; T2 saw a similar step up (17.9 against 10.3 ns).

### Decision: where the generated rules live (T5, 2026-12-09)

**Options:** (a) `RuleSamples` in `src/Economicon.Cli`, public like `FixedMathLoad`: `econ` is the binary the
NativeAOT job publishes, it already references `Economicon.Content`, and `Economicon.Cli.Tests` already tests
its loads; (b) in the test project: T7's NativeAOT host could not reach it; (c) in `Economicon.Content`:
test data in the engine's public API; (d) in `Economicon.Testing`: it references NUnit, which a published
`econ` must not.
**Chosen:** (a), with the comparison test and the test-only reference evaluator in
`tests/Economicon.Cli.Tests` (questions.md A13).

**The set:** `RuleSamples.Create(number)` for 0 to 9,999, over ten values (`f0`..`f3` `Fixed64`, `w0`..`w3`
`long`, `b0`, `b1` `bool`).
- Samples 0 to 49 apply each operator and function, and five guarded forms, to the references directly, over
  64 rows in which two operands meet in every pair of eight edge values (`long`: lowest, lowest + 1, -1, 0, 1,
  2, highest - 1, highest; `Fixed64` raw: the same with 1.0 for 2). So `highest - 1 + 1` (fits) and
  `highest + 1` (one step past), every zero divisor and the lowest value divided by -1 are all there.
- Samples 50 to 9,999 are rules written from the grammar, at most four operations deep, with 8 rows each:
  a quarter `Fixed64`, a quarter `long`, half `bool` (half of whose forms are `and`/`or`). One value in eight
  is an edge.
- The draws are written out: `LoadGenerator`'s 64-bit step (Knuth's MMIX constants) seeded with the sample's
  number, two steps before the first draw, bits 33 and up taken. No `System.Random`.
- Over the 10,000: every computing operation is used at least 725 times (`Greater`) and at most 2,613
  (`Add`); 730 rules have a bracket (877 brackets in all) and 93 a bracket inside a bracket; the longest text is 192 characters and the longest
  rule 23 steps. 59,124 rows evaluate and 23,676 reach an operation that fails.
- **Fingerprint `0x7D5462AE5529C7D9`**: every row in order, `RuleSamples.Fold(fingerprint, failure, result)`
  (FNV-1a's step over two words), a failed row folded as `(1, 0)` until T6 has a failure code to fold. The
  constant was read off the compiled rules' results; the same test holds each of them equal to the reference.

**Evidence:** fast check `GREEN in 90.6s` (build 66.3 s on a busy PC, fast tests 16.5 s, guard scan 7.7 s).
435 tests in `tests/Economicon.Content.Tests` (82 new), 4 new in `tests/Economicon.Cli.Tests`:
- `CompiledRuleTests`: `Evaluate_AnOperatorOrAFunction_GivesTheBitsOfTheSameComputationWrittenDirectly` (47
  rows: every operator on every type it takes, all 18 function overloads, and T2's two shapes, each against
  the same expression in C# over six rows); one literal, one reference; `...ASideThatStoppingEarlyNeverReaches_
  DoesNotFailTheRow` (3 rows) and `...AGuardInsideASideThatIsNotReached...`; `...AFailureTheRuleReachesBefore
  ItsGuard_IsNotGuarded` (throws `DivideByZeroException` until T6); more rows than a batch; one row at a time
  equals the whole run; a run that starts past row 0; whatever the scratch and failures held before; four
  buffers too short; a value access that hands back the wrong number of rows; the fractional literal's
  refusal; the tallest tree and the deepest nesting on a 128 KB thread.
- `CompiledRuleAllocationTests.Evaluate_AFormulaAndAConditionAfterWarmUp_AllocateNothing` (600 rows, a
  bracket on the path, `Allocation.Measure`, fast tier).
- `RulePrinterTests`: the text and the JSON of `w == 0 or 10 / w > 3` in full, each step with pack, file,
  line and column; a rule that is one value; no bracket round a side that cannot fail; a modifier with a gate
  and an effect without one, compiled and printed both ways.
- `RuleSamplesTests`: `Evaluate_TheFirstSamples_GiveTheBitsThePlainReadingGives` (400 samples, fast tier) and
  `Evaluate_EverySample_...FoldsToTheRecordedFingerprint` (all 10,000, slow tier, 0.4 to 0.6 s here), each row
  evaluated in one run and one row at a time; the same number twice; a number outside the set.
- Red first: every operator row failed against an evaluator that only returned (results 0); the printer
  tests failed while a step printed without its place; the comparison failed on constants of 0. Mutations:
  an array allocated in `Evaluate` reads 192 bytes; `Fixed64` multiply changed by one bit fails sample 2
  `f0 * f1` in the fast tier; guard columns miscounted crash the deepest-rule test at `RuleBatch.Guard`.
  The two small-stack tests passed when written: the walk was built without recursion from the start.

**Looked at** (throwaway `tmp/t5/show/`, since `econ` has no rules verb until T9): the printed form of T2's
formula and condition, e.g. `1: MultiplyFixed r0 <- v0, r0 at base defs/sample.json:12:28` and
`4: Clamp r0 <- r0, v5, v6 at base defs/sample.json:12:20`; the JSON of `m / n > 3 or closed`; eleven samples'
texts; the operation counts above.

**Notes for review:**
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `CompiledRule`, `CompiledModifier`,
  `CompiledEffect`, `IRuleValues`, `RuleCompiler`, `RulePrinter` and `RuleValueCatalogue.Values`, which goal.md
  lists for this file.
- `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj`: references `Economicon.Testing` and sets
  `ConcurrentGarbageCollection` to false, as the Core, Sim and Cli test projects do, because
  `Allocation.Measure` refuses a host that collects in the background.

**For T6:** the non-throwing forms the loops need are one each of add, subtract and abs on `long` (they
serve `Fixed64` too), `long` multiply and divide, `Fixed64` multiply and divide, `clamp`'s bounds check, and
`sqrt`, `exp`, `log`, `pow`; negate is subtract from 0. The skip of unreached rows in `RuleBatch.Each` and
`Clamp` goes when a failure is marked instead. `Evaluate_AFailureTheRuleReachesBeforeItsGuard_IsNotGuarded`
and the fold of a failed row are rewritten there, and the fingerprint constant changes with them.
**For T7:** `RuleSamples`, `RuleSample`, `RuleSampleValues` and `RuleSamples.Fold` are in the CLI project
already; the host only has to compile, evaluate and fold. **For T8:** the refusal is in
`RuleEmitter.OperandOf`; the samples hold no `Fixed64` literal, and adding them changes the fingerprint.

**Follow-ups noticed (not tasks):** a caller whose rows are scattered has to gather them into columns first
(`m3-rules-world`); a condition with a guarded division costs about half as much again as one without (4.0
against 2.7 ms on this busy PC), which is not the budgeted scenario; `RuleFunctions` now relies on every
overload of a name being one operation; `tmp/t5/` is left in place, git-ignored.
