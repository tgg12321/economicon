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

## T6: a failing rule abandons its row (2026-12-09)

**In one line:** an operation that has no result (a sum past the range, a division by zero, the root of a
negative number) no longer throws out of `CompiledRule.Evaluate`. The row is marked in `failures`, the other
rows keep their results, and `CompiledRule.FailureOf` reads the mark as what went wrong, which operation and
where it is written. A failing evaluation allocates 0 bytes and costs what a succeeding one costs.

**What changed**
- `Economicon.Core`: 11 non-throwing forms (list below). The throwing forms are now built on them, so each
  pair shares one piece of arithmetic; no existing Core test or fingerprint constant was touched.
- `Economicon.Content/Rules`: `RuleFailureKind` (`None`, `Overflow`, `DivideByZero`, `OutOfDomain`),
  `RuleFailure` (`Kind`, `Operation`, `Position`), `CompiledRule.FailureOf(int)`; `RuleStepFailures` (where a
  step reports a row); `IRuleCheckedUnaryOperation` and `IRuleCheckedBinaryOperation` for the 13 operations
  that can fail (the other 16 keep the plain interfaces and their loops have no failure branch).
  `RuleBatch` computes every step for every row: the skip of unreached rows is gone, and so is
  `RuleStep.CanFail`, which only the skip read.
- Tests: `NonThrowingFormsTests` (Core), `CompiledRuleFailureTests` and one more allocation test (Content),
  the reference evaluator and `RuleSamplesTests` (Cli) now compare failures.

### Decision: the non-throwing forms in Core (T6, 2026-12-09)

**Options:**
- **A. The Try pattern: `bool TryX(operands, out result)` beside each form that throws.** The .NET design
  guidelines: "CONSIDER the Try-Parse Pattern for members that might throw exceptions in common scenarios to
  avoid performance problems related to exceptions", "DO use the prefix "Try" and Boolean return type for
  methods implementing this pattern", "DO provide an exception-throwing member for each member using the
  Try-Parse Pattern". The page does not say what the out value is on failure; here it is zero, always. A
  `bool` does not say which failure it was, and two forms fail in more than one way (the `Fixed64` divide:
  zero divisor or quotient past the range; `Pow`: negative base, zero to a negative power, result past the
  range). The operands say which, and each form's summary states it. Rust's `checked_div` does the same: it
  gives `None` both for a zero divisor and for `MIN / -1` (see the note on this source below).
- **B. Each form returns a failure enum** (none, overflow, divide by zero, out of domain). The kind has one
  source, but it needs a new public enum in Core for the sake of two members, and it is not the pattern a
  C# author expects from a member named `Try...`.
- **C. The wrapped result and a flag**, as GCC's `bool __builtin_add_overflow(a, b, *res)` ("If the stored
  result is equal to the infinite precision result, the built-in functions return `false`, otherwise they
  return `true`"; the result is "cast to the type the third pointer argument points to and stored there").
  It fits add, subtract and multiply only: a domain failure has no wrapped result. T2's prototype was this
  shape (`bool Add(long, long, out long)`), with the sense of the `bool` reversed.
- **D. Tester-Doer** ("CONSIDER the Tester-Doer Pattern..."): `CanAdd(a, b)` and then `Add(a, b)`. For an
  overflow the test is the computation, so every row would compute twice.
- **E. No form in Core for the four that fail on a plain precondition** (`Abs`, `Clamp`, `Sqrt`, `Log`): the
  evaluator tests the documented precondition and calls the form that throws. Seven members instead of
  eleven, but the rule for when each fails is then written twice, in two assemblies, and an exception
  leaves the evaluator the day they differ.

**Sources (opened in this session):**
- https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/exceptions-and-performance (read in
  full; the quotes above are verbatim).
- https://gcc.gnu.org/onlinedocs/gcc/Integer-Overflow-Builtins.html (read in full; verbatim).
- https://doc.rust-lang.org/std/primitive.i64.html: the page was fetched, but it is long and the fetch
  returned its method descriptions through a summary and not as verbatim text, so it is used only for the one
  fact above (`checked_div` gives `None` in both cases) and no sentence is quoted from it.
- In the repo: `src/Economicon.Core/DMath*.cs`, `Fixed64.Arithmetic.cs`, `Fixed64.Multiply.cs`,
  `Fixed64.Divide.cs` (every throw site), T2's measurements above (*Failures without an exception*: a caught
  exception is 1,664 ns and 648 bytes; a `bool`-returning form costs nothing on the path that succeeds), and
  the two experiments below.

**Chosen:** A. **The members added, all `public static`, each false with a result of zero exactly where its
throwing form throws:**

| Member | Its throwing form | Fails for |
|---|---|---|
| `DMath.TryAdd(long, long, out long)` | `DMath.Add` (and `Fixed64 +` on raw steps) | sum past the range |
| `DMath.TrySubtract(long, long, out long)` | `DMath.Subtract` (and `Fixed64 -`, and unary `-` as 0 minus) | difference past the range |
| `DMath.TryMultiply(long, long, out long)` | `DMath.Multiply` | product past the range |
| `DMath.TryAbs(long, out long)` | `DMath.Abs` (both overloads, on raw steps) | the lowest value |
| `DMath.TryClamp(long, long, long, out long)` | `DMath.Clamp` (both overloads, on raw steps) | minimum above maximum |
| `Fixed64.TryMultiply(Fixed64, Fixed64, out Fixed64)` | `Fixed64 *` | product past the range |
| `Fixed64.TryDivide(Fixed64, Fixed64, out Fixed64)` | `Fixed64 /` | zero divisor; quotient past the range |
| `DMath.TrySqrt(Fixed64, out Fixed64)` | `DMath.Sqrt` | a negative value |
| `DMath.TryExp(Fixed64, out Fixed64)` | `DMath.Exp` | result past the range |
| `DMath.TryLog(Fixed64, out Fixed64)` | `DMath.Log` | zero or a negative value |
| `DMath.TryPow(Fixed64, Fixed64, out Fixed64)` | `DMath.Pow` | negative base; zero to a negative power; result past the range |

- **Why these eleven and no fewer:** one for each operation of the rules that can throw, counted by
  arithmetic and not by type (A12: add, subtract, abs and clamp on a `Fixed64` are the same operation on its
  raw steps, so there is no `Fixed64.TryAdd`). Nothing else in Core changed: no new type, no change to a
  signature, a message or an exception.
- **`long` division is not in Core.** There is no `DMath.Divide` to pair a non-throwing form with: the
  rules' `/` on `long` is C#'s own operator (A5). `RuleBinaryOperations.DivideLong` tests the two operand
  pairs for which that operator throws (a zero divisor; the lowest value by -1) before it divides.
- **The throwing forms are built on the Try forms** (`if (!TryX(..., out var result)) Throw...; return
  result;`) rather than the arithmetic being written twice, so a pair cannot give different bits. The throw
  helpers that had one cause each became one per function where the function fails in several ways
  (`ThrowDivideFailed`, `ThrowPowFailed`), choosing the exception from the operand as before.
- **`engine:fixed-math` and `engine:dmath` did not move** (`dotnet run -c Release --project
  src/Economicon.Cli -- bench engine --json`, this PC, 17:35Z and 17:40Z, PC 2 % busy after; baselines
  1.355 ms and 4.236 ms, no baseline written):

  | | before | after (3 runs) |
  |---|---|---|
  | `engine:fixed-math` median | 1.384 ms | 1.376, 1.378, 1.373 ms |
  | `engine:dmath` median | 4.333 ms | 4.284, 4.441, 4.411 ms |

  All six scenarios passed in all four runs, 0 bytes.

### Decision: how the evaluator reports a failure (T6, 2026-12-09)

**Options:** (a) T2's form, kept: one `int` a row in the caller's `failures`, 0 for a row whose result
stands, else `((step + 1) << 2) | kind`; `CompiledRule.FailureOf` turns it into a `RuleFailure` from the
rule's own step table. 4 bytes a row, written only on the rare path. (b) One failure for the whole call
(the first failing row): the caller evaluates 100,000 rows a call and needs to know which rows have no
result. (c) A `RuleFailure` a row in a span the caller owns: 40 bytes a row with three references in it,
against 4. (d) Catching Core's exceptions: 1,664 ns and 648 bytes each (T2), and one failing row would stop
the batch.
**Sources:** T2's record and measurements; the experiment below.
**Chosen:** (a).
- **Which failure a row reports:** the first operation that failed in the order the rule is read (steps run
  in that order and a row's mark is written once), and only an operation the row reaches: on a side of
  `and`/`or` that stopping early skips, the operation is still computed but its failure is not recorded
  (`RuleStepFailures.Report` reads the bracket's guard column).
- **Every step is computed for every row**, also for rows that already failed or do not reach it. That is
  safe because no operation can throw any more, for any operands (the `long` divide tests before it
  divides), and it is what keeps the loops free of a branch on the data. A failed row's result means
  nothing; it is the same nothing on every machine, because the Try forms leave zero.
- **Naming a failure allocates nothing:** the operation names are an immutable table made once from the
  enum (`Enum.ToString` on each call was not measured; a copy of the name per call was, as the mutation
  below).
- **Two kinds of operation, two loops.** Of the 13 operations that can fail, 12 implement
  `IRuleChecked...Operation` (`RuleFailureKind Apply(..., out long result)`) and `clamp` has its own loop; the 16 that cannot keep `long
  Apply(...)`, so their loops are the ones T5 measured, with no failure test in them.

**Experiment: what a failing evaluation costs** (throwaway `tmp/t6/time/`, Release, tiered compilation off,
server GC, inside the agent job (`Enter-AgentJob`: processors 16 to 31, BelowNormal), this PC, 17:50Z to
17:51Z, PC 0 % busy before and 43 % after; T2's `rules-load` shape on T2's 100,000-row table, rules compiled
from text by the real parser, checker and compiler, 256 rows a call, 5 warm-up and 101 measured ticks, 5
passes; the last pass ran with the PC busier and is the high end of each range). Median ms a tick:

| Variant | 5 passes | ns a pair | bytes |
|---|---|---|---|
| compiled, succeeding | 1.679, 1.679, 1.677, 1.702, 1.722 | 16.8 to 17.2 | 0 |
| direct C# (Core's throwing forms) | 1.565, 1.558, 1.617, 1.614, 1.597 | 15.6 to 16.2 | 0 |
| **compiled, the formula's last add overflows on every row** | 1.613, 1.640, 1.944, 1.716, 2.360 | 16.1 to 23.6 | 0 |
| compiled, guarded-divide condition | 2.635, 2.686, 2.735, 2.762, 3.881 | 26.4 to 38.8 | 0 |
| compiled, formula with a `Fixed64` divide | 2.438, 2.450, 2.741, 2.536, 3.594 | 24.4 to 35.9 | 0 |
| direct C#, formula with a `Fixed64` divide | 2.416, 2.432, 2.556, 2.538, 3.215 | 24.2 to 32.2 | 0 |

- **A failing evaluation costs what a succeeding one costs:** on the two quiet passes 1.613 and 1.640 ms
  against 1.679 (it is not dearer; within 4 % either way), and 0 bytes. 10,600,000 rows failed over the 106
  ticks of each pass, one mark each. T2's prototype had it 1.4 ns a pair dearer. Catching the exception
  instead is 1,664 ns for each (T2), about 100 times a whole succeeding pair.
- **The fold of the succeeding run is `21FE8D3646E90A14`**, the fold T2 and T5 recorded: the evaluator
  built on the Try forms computes what the three earlier ones did.
- The compiled rules are 4 to 8 % behind the hand-written code on a quiet PC and 44 % under the 3 ms
  budget; T7 measures the budget properly with `econ bench`.
- **T2's follow-up, closed:** T2 saw its copied `Fixed64` divide cost 7 ns a row in a loop and 1.5 ns in
  the hand-written code. With the real divide the hand-written formula pays for it too (2.42 against 1.56
  ms, 8.6 ns a row) and the compiled one pays the same (2.44 against 1.68). The cost is the 128-bit
  division itself, not the loop.

**Evidence**
- Fast check: `GREEN in 41.9s` (build, fast tests, guard scan) before the last commit; the final line is
  below.
- `tests/Economicon.Core.Tests`: 3,172 tests green, of which 11 new
  (`NonThrowingFormsTests.TryForm_OverTheEdgesAndASpread_AnswersAndFailsExactlyAsTheThrowingFormDoes`, one a
  member: every way of filling its operands from 22 edge values (15 for `TryClamp`'s three), then 5,000
  generated operand sets at every size, each held to the throwing form's answer or to false and zero where
  that form throws). Red first: the tests did not compile (CS0117, no such member). Mutation: a failed
  `TryAbs` leaving its operand behind fails with "(-9223372036854775808): failed with -9223372036854775808,
  and the throwing form throws".
- `tests/Economicon.Content.Tests`: 472 tests green (435 before, 38 new, 1 moved).
  `CompiledRuleFailureTests.Evaluate_AnOperationThatFails_AbandonsTheRowNamingTheOperationAndItsPlace`: 23
  cases, one for each operation and each way it fails, on both types (`+`, `-`, unary `-`, `*`, `/` by zero,
  `/` past the range, `abs`, `clamp` on `long` and on `Fixed64`; `sqrt` of a negative; `exp` past the range;
  `log` of zero and of a negative; `pow` of a negative base, of zero to a negative power, past the range),
  each asserting the kind, the operation's name, pack, file, line and column, and that the row beside it
  did not fail. Also: the rows round a failed row keep their results; two failures on one row report the
  first (both orders); a side stopping early skips does not fail the row (3 rules); a failure before its
  guard does; a reached side fails only the rows that reach it; a guard inside an unreached side; 300 rows
  one at a time give the failures of one run; `FailureOf` refuses 0, a negative number, a number with no
  kind and a step the rule does not have.
  `CompiledRuleAllocationTests.Evaluate_RulesThatFailOnTheRowsTheyReachAfterWarmUp_AllocateNothing`: 600
  rows, a formula that fails on every row and a condition that fails inside its bracket on four rows in
  five, every failure read with `FailureOf`, `Allocation.Measure`, 0 bytes. Red first: 30 of the new tests
  failed with Core's `DivideByZeroException` and `OverflowException` leaving `Evaluate`. Mutation: a copy
  of the operation's name made per failure reads 132,480 bytes.
- `tests/Economicon.Cli.Tests`: `RuleSamplesTests`, 4 green. The reference evaluator now reports, for a
  row on which it throws, the exception's kind and the place of the operation whose own call threw; every
  one of the 82,800 rows of the 10,000 samples is compared, result or failure, in one run and one row at a
  time: 59,124 rows give the reference's bits and 23,676 fail with the reference's kind at the reference's
  place (the same counts as T5). **Fingerprint `0x6B7EAA2172098DAB`** (was `0x7D5462AE5529C7D9`): a failed
  row now folds as `(kind, 0)` where T5 folded `(1, 0)` for want of a kind. Red: the slow test failed on
  the old constant with "the samples folded to 0x6B7EAA2172098DAB" and nothing else, which is to say no row
  disagreed. Mutation: the `Fixed64` divide naming its two failures the wrong way round fails sample 3
  `f0 / f1` in the fast tier ("gave [..., DivideByZero at column 4, ...]").
- **Looked at** (throwaway `tmp/t6/show/`, the printer and `FailureOf` on real rules; `econ` has nothing
  that shows a rule until T8 and T9): `stock * 1000 / demand + stock` over five rows prints `2510` for
  (10, 4), `DivideByZero, DivideLong, base defs/sample.json:12:33` for a zero demand, and `Overflow,
  MultiplyLong, ...:12:26` for the highest stock, each column the operator's own, and each operation the
  name the printed steps carry. `open and stock / demand > 2` gives 0 with no failure where `open` is false
  and demand is 0, a `DivideByZero` where `open` is true, and `Overflow` at `DivideLong` for the lowest
  stock by -1.

**Notes for review:**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares the 11 non-throwing forms above, the addition
  goal.md grants in `Economicon.Core` (*Decisions already made*, "Use what shipped").
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `RuleFailure`, `RuleFailureKind` and
  `CompiledRule.FailureOf`, the failure the caller gets (goal.md item 5).
- Test moved and rewritten: `CompiledRuleTests.Evaluate_AFailureTheRuleReachesBeforeItsGuard_IsNotGuarded`
  expected `DivideByZeroException` "until T6"; it is now in `CompiledRuleFailureTests` under the same name
  and expects the reported failure, because this task changes that behaviour (plan.json, T5's notes).
- `RuleSamplesTests`' recorded fingerprint changed because what a failed row folds changed (above); the
  two row counts did not.

**For T7:** the NativeAOT host folds each row as `RuleSamples.Fold(fingerprint, (int)kind, result)` with
`kind` from `FailureOf(code).Kind` and a result of 0 for a failed row, 0 and the result otherwise; the
constant is `0x6B7EAA2172098DAB`. The one-bit mutation, the 8-thread test and `rules-load` are T7's.
**For T8:** nothing changed in the compiler's inputs.

**Follow-ups noticed (not tasks):** `FailureOf` trusts the number came from the same rule (one from another
rule names a step of this one or is refused); `m3-rules-world` logs failures and may want the kind without
the name, which `FailureOf` gives at no cost today; `Fixed64` has no `TryAdd`, `TrySubtract` or negate of
its own because the rules do not need them; `tmp/t6/` is left in place, git-ignored.

## T7: the same bits everywhere, eight threads, and `rules-load` (2026-12-09)

**In one line:** `econ bench engine` has `rules-load` (100,000 evaluations a tick of a 16-node formula and a
4-term condition, compiled from rule text): a median of 1.537 ms at 0 bytes on the owner's PC, about half the
3 ms asked, with its first baseline committed. `econ rules samples` prints the fingerprint of the 10,000
generated rules from any build; a NativeAOT build prints the tests' constant, here and on CI. Eight threads
evaluating the same compiled rules at once get what one thread gets.

**What changed**
- `src/Economicon.Cli/RulesLoad.cs` (new): the scenario's table, its two rules and its tick, with its tick
  counts and budget. `EngineSuite` lists it seventh and reports its fold as `produced`.
- `src/Economicon.Cli/RuleSamplesReport.cs` (new) and `Program`: the verb `econ rules samples [--json]`.
- `.github/workflows/ci.yml`: three steps in the NativeAOT job (below).
- `benchmarks/baselines.jsonl`: one line added, `engine:rules-load` for the owner's PC; no line changed.
- Tests: `RulesLoadTests`, `RulesCommandTests` (new); `EngineSuiteTests` and `RuleSamplesTests` (grown).
- `origin/main` merged (49 commits; see *CI*): four conflicts, each a list both sides added a line to
  (`Program`'s verbs, `EconJsonContext`, and the two tests that hold the list of commands).

### Decision: the NativeAOT host of the fingerprint check (T7, 2026-12-09)

**Options:**
- **A. A verb, `econ rules samples [--json]`.** The binary compiles and evaluates the 10,000 samples itself
  (`RuleSamplesReport.OfEverySample`: parse, check, compile, one `Evaluate` a sample, every row folded with
  `RuleSamples.Fold` as T6 set out) and prints
  `{"samples":10000,"rows":82800,"rowsThatFail":23676,"fingerprint":"0x6B7EAA2172098DAB"}`. The NativeAOT job
  already publishes `econ` and compares `info --json` between the two builds byte for byte
  (`.github/workflows/ci.yml`, read in this session), so the check is three more steps of the same kind. The
  output holds nothing about the machine, the runtime or the time.
- **B. A bench scenario whose `produced` value is the fingerprint.** `econ bench` judges a scenario against a
  baseline for the machine it runs on and reports "the baseline for this machine is missing" with exit 1 where
  there is none (`BenchCommand.MeasureSuite`, `ScenarioJudgement`; the five recording runs below all exited 1
  for that reason), and a hosted runner has none. The job runs the old benchmark program with
  `--allocation-only` for the same reason. Compiling 10,000 rules is also load-time work with no tick to
  budget.
- **C. A field of `info --json`.** Every `econ info` would compile and evaluate 10,000 rules (0.2 s).
- `rules-load`'s own `produced` fold is not the item's "same expressions": it is two rules, not the 10,000.

**Sources:** the files named; the experiment below. No outside source: the question is what this repository's
CI can run.
**Experiment:** `dotnet publish src/Economicon.Cli -c Release -r win-x64 -p:PublishAot=true -o tmp/t7/aot`
on the owner's PC, then `tmp/t7/aot/econ.exe rules samples --json` and the regular build's
`econ.dll rules samples --json`: both print the line above, exit 0. So a NativeAOT binary reaches
`0x6B7EAA2172098DAB` on Windows x64 too, before CI said so for Linux.
**Chosen:** A (questions.md A17). The steps added to the job: run the verb on both builds; `grep -F
'"fingerprint":"0x6B7EAA2172098DAB"'` in the native output; `cmp` the two outputs. The constant is in two
places, `RuleSamplesTests.RecordedFingerprint` and the workflow;
`RulesCommandTests.RulesSamplesJson_...WritesTheFingerprintTheTestsHoldAsOneJsonObject` holds the verb's
output to the tests' constant, so a change to the samples that updates only the tests turns the NativeAOT job
red. The JSON line ends with a line feed on every OS, as `info --json` does on `main` since the merge.

### Decision: what `rules-load` evaluates and what it may cost (T7, 2026-12-09)

**The scenario** is T2's definition (*What was measured*, *What the later tasks build from*), built on the
real parser, checker, compiler and evaluator:
- Formula `clamp(a * (one + b) - c * d, zero, e) + max(f, half)` (16 nodes, `Fixed64`), condition
  `n > 0 and a < e and (not closed or m >= n)` (4 terms). Operators, two function calls, a written number
  (`0`), and twelve values read through a private `IRuleValues` (a column a value, the stand-in for a store).
- **The formula's three constants are values that hold the same number on every row**, where T2 wrote `1.0`,
  `0.0` and `0.5`: a rule cannot hold a number with a fraction until T8 (A3). Options: this; wait for T8 (it
  waits on two other goals); record now and switch later (the baseline would measure something else, and
  re-recording is the owner's). Chosen: this, for good (questions.md A16). It is the shape T5 and T6 timed.
- Table: 100,000 rows from one SplitMix64 stream seeded with 1, drawn as T2 lists. A tick evaluates every
  row once, 256 rows a call, the condition and then the formula, starting at row `tick * 7919 mod 100,000`.
- Fold: `raw + holds + both failure numbers`, summed. **A pass of 106 ticks folds to `0x21FE8D3646E90A14`,
  the number T2 recorded for this table from its three hand-built evaluators and from the two rules written
  by hand in C#**, before the compiler existed. `EngineSuiteTests` holds the pass to it, and the report prints
  it as `produced`.
- 5 warm-up and 101 measured ticks, as `fixed-math` and for its reasons.

**The budget.** Options: (a) the suite's rule for a measured budget (`EngineSuite.cs`: 1.9 times the slowest
median of five runs, 2.5 times the worst 99th percentile, the frame for the slowest tick); (b) keep the
provisional 3 ms and give the two limits goal.md does not name the frame; (c) just above the measurement.
Chosen (a): **median 2.9 ms, 99th percentile 4.1 ms, slowest tick 6.9 ms** (questions.md A18). (c) would fail
whenever the owner's game runs beside it: the busy passes below reach 2.8 ms.

**Measurements** (`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json`, the suite
`engine`, Release, inside the agent job: processors 16 to 31, BelowNormal; this PC, Ryzen 9 9950X3D;
`tmp/t7/measure.ps1`, the JSON of every run in git-ignored `tmp/t7/`). `rules-load` allocated 0 bytes and
produced `0x21FE8D3646E90A14` in every run. Milliseconds:

| Runs | PC busy before / after | median | 99th percentile | slowest tick |
|---|---|---|---|---|
| 5, before a baseline, 18:02Z | 23 % / 39 % (64 % a minute later) | 2.695, 2.260, 2.807, 1.690, 2.768 | 17.883, 3.246, 3.015, 6.179, 11.822 | 25.023, 8.483, 3.053, 6.307, 12.981 |
| 3, 18:09Z | 8 % / 10 % | 1.602, 1.579, 1.554 | 2.452, 2.529, 1.649 | 2.471, 2.838, 1.757 |
| **5 with `--record`, 18:10Z** | 13 % / 10 % | **1.539, 1.530, 1.537, 1.530, 1.540** | 1.635, 1.575, 1.622, 1.617, 1.621 | 1.657, 1.864, 1.645, 1.631, 2.237 |
| 3, against the baseline, 18:11Z | 43 % / 19 % | 2.588, 2.600, 1.714 | 2.933, 2.932, 2.321 | 3.272, 3.135, 2.518 |
| 1, text report, after | quiet | 1.525 | 1.576 | 1.577 |

- **Baseline (the median of each number over the five recording runs): median 1,536,600 ns, 99th percentile
  1,620,600 ns, slowest tick 1,656,700 ns.** 15.4 ns a formula-and-condition pair, 49 % under the 3 ms asked
  and 47 % under the tightened 2.9 ms. Recorded once, by `--record`, which writes only where no entry exists;
  `git diff origin/main -- benchmarks/baselines.jsonl` is one added line.
- **Exit 0 within the budget:** the last run printed `ok      engine:rules-load: median 1525100 ns, 99th
  percentile 1575800 ns, maximum 1577400 ns, hitches 0, bytes 0`, `the median ... is -0.7 % against its
  baseline`, `produced 0x21FE8D3646E90A14`, `7 scenarios: 7 passed, 0 failed.`, exit 0. The three runs before
  it passed `rules-load` as well, with the PC 43 % busy (two of them exited 1 on `dmath` or another
  scenario, not this one).
- **The busy passes:** the median stayed under 3 ms in all five (and under 2.9), 0 bytes. Their 99th
  percentiles and slowest ticks (to 25 ms, 8 hitches) are the PC: in the same passes `dmath` missed its own
  budget three times and reached a 43.9 ms tick. Re-measured once the PC was quieter, as goal.md says, before
  anything was recorded.
- The recording runs exit 1 by design (a scenario with no baseline has not passed) and `fixed-math` and
  `dmath` held their own baselines in them (1.384 to 1.394 ms against 1.355; 4.137 to 4.154 against 4.236).

### Eight threads

`RuleSamplesTests.Evaluate_EverySampleFromEightThreadsAtOnce_GivesEachThreadTheResultsAndFailuresOfOne`
(slow tier, 0.4 s): the 10,000 samples are compiled once; one thread evaluates all 82,800 rows; then eight
threads, released together by a `Barrier`, each evaluate the same 10,000 `CompiledRule` objects with buffers
of their own and read every failure with `FailureOf`. Each thread's outcome for every row (the result, or
the failure's kind and place) must equal the one thread's. Passed when written, which is the claim (a
compiled rule is immutable arrays). **Mutation:** a `CompiledRule` that keeps one scratch buffer of its own
and ignores the caller's fails it three runs in three: "rows on which each of the eight threads got
something other than one thread gets ... But was: < 9716, 9607, 9640, 11400, 11147, 10308, 10197, 9446 >".

### One bit

**The change:** `RuleBinaryOperations.Max.Apply` returning `DMath.Max(left, right) ^ 1` (the lowest bit of
`max`'s result flipped). **The message**
(`RuleSamplesTests.Evaluate_EverySample_GivesTheBitsThePlainReadingGivesAndFoldsToTheRecordedFingerprint`):

```
1)   Assert.That(outcome.Faults, Is.Empty)
  But was:  < "sample 8 "max(f0, f1)": gave [-9223372036854775807, -9223372036854775808, -2, 1, 0, 4294967297, ...
2)   the samples folded to 0x168C165A69B70369
  Expected: 7745815469747703211
  But was:  1624698143150375785
3)   rows compared
  Expected: 59124
  But was:  59114
4)   rows on which an operation fails
  Expected: 23676
  But was:  23686
```

`RulesCommandTests.RulesSamplesJson_...` failed beside it (`"rowsThatFail":23686`). Reverted; the file is
unchanged in the commit.

### The rules code holds no floating point and generates no code

```
$ git grep -nE "(^|[^A-Za-z])Math\.|MathF\.|System\.Math|Reflection\.Emit|Linq\.Expressions" -- src/Economicon.Content
(nothing; exit 1)
$ git grep -nwE "float|double|decimal" -- src/Economicon.Content
src/Economicon.Content/Rules/RuleEmitter.cs:141:        // Converting one is the exact decimal parser's work, which reaches the engine with def files.
src/Economicon.Content/Rules/RuleFixedLiteral.cs:7:/// its text, sign included, because converting it is the exact decimal parser's work and not the rule
```

The two lines are comments that name the decimal parser; no `float`, `double` or `decimal` type is used. The
same two searches over `RulesLoad.cs`, `RuleSamples.cs` and `RuleSamplesReport.cs` find nothing.

### CI

**Green: https://github.com/tgg12321/economicon/actions/runs/48373861553** (commit `e729efe`, the branch
with `origin/main` merged), every job:

| Job | Result | Gate line |
|---|---|---|
| `check (windows-latest)`, x64 | success | `GREEN in 417.9s` |
| `check (ubuntu-latest)`, x64 | success | `GREEN in 362.1s` |
| `check (macos-latest)`, ARM64 | success | `GREEN in 443.3s` (16 minutes in the hosted queue first) |
| `native-aot` | success | the three new steps below |
| `compare-trails` (from `main`) | success | |

- The three OS jobs run the full check, slow tier included, so each ran
  `RuleSamplesTests.Evaluate_EverySample_...FoldsToTheRecordedFingerprint`, the eight-thread test, the
  `rules-load` pass (`0x21FE8D3646E90A14`) and `RulesCommandTests` against the one constant
  `0x6B7EAA2172098DAB`.
- `native-aot`: `Run rules samples --json on both` printed
  `{"samples":10000,"rows":82800,"rowsThatFail":23676,"fingerprint":"0x6B7EAA2172098DAB"}` from the native
  binary; `The native binary reaches the recorded rules fingerprint` and `The two rules outputs are
  byte-identical` succeeded.
- **The run before it was red, and not for this task's code:**
  https://github.com/tgg12321/economicon/actions/runs/48371055821 (commit `0139533`): `native-aot` green with
  the new steps, the three OS jobs red on
  `Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`. That test
  runs the fast check on a copy of the branch, and inside it T3's
  `RuleParserFuzzTests.TryParse_RulesWrittenFromTheGrammar_AllParseAndPrintBackToTheSameGrouping` and
  `TryParse_TextsThatAreMostlyNotRules_...(Nesting,5UL)` took 1.1 to 1.5 s on the hosted runners ("fast tests
  must take <= 1s"). Every earlier run of this branch had been cancelled by the next push, so this was the
  first to finish. `main` already had the cure (`b7c18ec`, "a nested gate does not judge the fast-test time
  limit", in `scripts/check.ps1`), and the nested check uses the branch's own copy of that script, so the
  branch needed `main`: merged (`378a0a1`), no test changed for it, and the next run is the green one above.

**Evidence**
- Fast check: `GREEN in 17.4s` (build, fast tests, guard scan) after the last code commit.
- `tests/Economicon.Cli.Tests`, the fixtures this task touched: 50 green (`EngineSuiteTests`,
  `RuleSamplesTests`, `RulesCommandTests`, `RulesLoadTests`, `DiagCommandTests`), slow ones included.
- `RulesLoadTests` (fast tier, a 1,000-row table): `RunTick_OneTick_FoldsWhatTheTwoRulesWrittenInCSharpGive
  ForEveryRow` (the two rules written by hand over `Fixed64`'s operators and `DMath`, on a table the test
  draws itself from the definition); `RunTick_ATickThatStartsPartWayThroughTheTable_StillFoldsEveryRowOnce`
  (tick 1 starts at row 919 and runs round); `RunTick_AfterWarmUp_AllocatesNothing` (`Allocation.Measure`);
  zero before a tick; a size of 0 or less refused. Red: an empty tick does not build here (CA1822, IDE0060),
  so by mutation: `a < e` written `a > e` fails the three fold tests ("Expected: 225764777499710 But was:
  225764777499397"); an array made in the tick reads 320 bytes. `m >= n` written `m > n` is not caught on
  1,000 rows (no row has `m == n` where it decides); the 100,000-row pass below is.
- `EngineSuiteTests`: the suite's names (seven); `Scenarios_...HoldRulesLoadAtAHundredThousandEvaluationsA
  TickAndItsBudget` (red against the provisional budget before it was tightened: "Expected: Median =
  00:00:00.0030000 ... But was: 00:00:00.0029000"); `Bench_TheEnginesSuite_RunsEveryTickOfRulesLoad_And
  ReportsItWithNoByteAllocated` (slow: the pass's fold, `produced`, bytes 0, exit 0).
- `RulesCommandTests`: the JSON line and the text line in full (slow), and three usage errors. Red: "Unknown
  command 'rules'. Commands: bench, diag, info".
- **Looked at:** `econ rules samples` and `--json` from the regular and the NativeAOT build (above);
  `econ bench engine` as text and `--json` (`rules-load` with its numbers, baseline, `againstTheBaseline`
  lines, `produced`, `allowedProcessors: 16-31`).

**Notes for review:**
- `.github/workflows/ci.yml`: three steps in the NativeAOT job that evaluate the generated rules in the
  native binary and fail unless it prints the recorded fingerprint, which goal.md lists for this file.
- `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget`: the list of names it
  expects gained `engine:rules-load`, because this task adds the scenario; the whole-suite pass records one
  more stand-in baseline for the same reason.
- `DiagCommandTests` and `EconProcessTests`: the list of commands an unknown command is answered with gained
  `rules` (and `hash-trail`, from `main`).
- `RuleSamplesTests.RecordedFingerprint` became `internal` so `RulesCommandTests` holds the verb to the same
  constant; its value did not change.
- `EngineSuite.cs` was 408 lines with the scenario's size and budget in it (limit 400), so those are in
  `RulesLoad` beside the load.

**For T8:** the samples hold no `Fixed64` literal; adding them changes the fingerprint in two places,
`RuleSamplesTests` and the workflow. `rules-load` keeps its three constants as values (A16). **For T9:** the
`rules` verb has one form, `samples`; the compiled rules of loaded packs are `econ content`'s.

**Follow-ups noticed (not tasks):** `econ info --json` does not list `Economicon.Content` among the engine's
assemblies; `EngineSuite.cs` is 397 lines of 400, so the next scenario needs it split; `rules-load`'s fold is a
sum, so it shows a tick that was skipped or a row that changed, not the order ticks ran in (T2's definition,
kept for its recorded number); T3's two fuzz tests took 1.1 to 1.5 s in a gate nested inside a test on
CI's runners, which `main`'s gate no longer judges; on a slow machine they are close to the fast tier's
second; `tmp/t7/` is left in place, git-ignored.

## T8 and T9 wait on other goals (2026-12-09)

**In one line:** no task is workable. T8 needs `m3-content-packs` and `m3-defs-binding` on `main`, and neither
is there; T9 depends on T8 and has the same waiting rule. Nothing is asked of the owner and no question is
written (goal.md *Approach* step 0).

**What was checked**
- `origin/main` at `c0ad5ab`: `src/Economicon.Content/` holds the project file and the two empty public API
  files only, so the def-type registry, the staged validation, the content load call and the exact decimal
  parser T8 builds on are not there.
- `origin/goal/m3-content-packs` (`f62a407`): all 12 tasks pass, status "In final review before it comes to
  you". It reaches `main` when the owner merges its pull request.
- `origin/goal/m3-defs-binding` (`7aa7507`): 4 of 9 tasks pass; its T5 to T9 themselves wait on
  `m3-content-packs` reaching `main`. So T8 here needs both merges, in that order.

**What changed**
- `origin/main` merged (`c40caef`, 82 commits: `m4-gpu-spike`'s Platform and Render projects, the cross-machine
  trails), no conflict, as T8's notes ask before the check.
- plan.json: `blocked_by` of T8 and T9 set to "waits on `m3-content-packs` reaching main". When that lands, T8
  merges `origin/main` again and, if `m3-defs-binding` is still out, changes the reason to that goal.
- status.md: Health `stuck`.

**Evidence**
- Fast check before the merge: `GREEN in 13.4s`; after it: `GREEN in 45.8s` (the build now has the Platform
  and Render projects). The same three notes for review as before, with their reasons under T3 to T7.
- CI: the run of `604bf84` (https://github.com/tgg12321/economicon/actions/runs/48379239399) was in progress
  when this was written; the run before it is the green one recorded under T7.

**To restart:** when `m3-content-packs` and then `m3-defs-binding` are on `main`, clear `blocked_by` on T8 and
T9 and run the autopilot for this goal.

## Merge of main with content packs (2026-12-09)

**In one line:** `origin/main` merged (`e2d0970`: `m3-content-packs`, `m2-binary-format`, `m2-field-images`,
`m1-table-stores-hashing`); T8 and T9 no longer wait on `m3-content-packs`. `m3-defs-binding` is still not on
`main` (only its goal.md is), so T8 checks that first, as its notes say.

**Conflicts, each kept from both sides**
- `PublicAPI.Unshipped.txt` (Content and Core): union of both sides' lines; neither side removed one.
- `Program.cs` and the three unknown-verb tests (`DiagCommandTests`, `EconProcessTests`): both verbs, so the
  usage line lists `bench, content, diag, hash-trail, info, rules`.
- `EngineSuite.cs`: main's four new scenarios kept, `rules-load` appended after `pack-order`. The file went past
  the 400-line limit, so `rules-load`'s field, fold, scenario and start moved to `EngineSuite.RulesLoad.cs`, as
  main put `pack-order` in `EngineSuite.PackOrder.cs`.
- `EngineSuiteTests.cs`: main's version plus this goal's constants, the name in the suite's list, the
  zero baseline in the whole-suite test, and the two rules-load tests, now finding the scenario by name
  (`RulesLoadOf`) rather than by index 6, which main's hash-load now holds. No expectation changed.
- `Economicon.Content.Tests.csproj`: main's CsCheck reference and test packs plus the Testing reference both had.

**Evidence:** fast check `GREEN in 14.0s` with the same three notes for review as before (reasons under T3 to
T7). `EngineSuiteTests`, `RulesLoad*`, `RulesCommand*` and `DiagCommandTests` including the slow ones: 66 passed.

## Merge of main with defs-binding and jobs (2026-12-10)

**In one line:** `origin/main` merged (`fdb7971`: `m3-defs-binding`, `m1-jobs`); both goals T8 and T9 waited on
are now on `main`, so nothing blocks them (`blocked_by` was already null on both since the last merge).

**Conflicts, each kept from both sides**
- `PublicAPI.Unshipped.txt` (Content and Core): union of both sides' lines, no duplicate line.
- `Economicon.Content.Tests.csproj`: main's `SampleBasePack` reference and reflection-off setting plus this
  goal's Testing reference comment.
- `EngineSuite.cs`: main's `entity-load` and `content-read` kept, `rules-load` appended after them in the
  tick-thread list (main moved the jobs-load and core-load-worlds variants to lists of their own after it).
  The file stays at 399 lines, so nothing moved.
- `EngineSuiteTests.cs`: main's version plus this goal's constants, the name in the suite's list, the zero
  baseline in the whole-suite test and the two rules-load tests, found by name. No expectation changed.

**What `m3-defs-binding` shipped that T8 should use** (its `summary.md` has the rest)
- `DefTypeRegistry` (Content, public): `new DefTypeRegistry()`, `Add<TDef>(NamespacedId typeId,
  IJsonTypeInfoResolver metadata)`; field kinds `long`, `Fixed64`, `bool`, text, `pack:name` reference, lists
  and nested records. The kind enum and field table (`DefFieldKind`, `DefFieldType`, `DefBinding.DefField`)
  are internal: T8's rule field kind is added there and surfaced through the registry.
- `DefSet.Of(ContentLookup files, DefTypeRegistry defTypes)` binds `defs/` files: `Defs`, `Errors`, `Ok`;
  limits `MaxListLength`, `MaxTextBytes`. The binder is `DefBinder`/`DefBinding` (internal, source-generated
  System.Text.Json, no reflection; the Content test project runs with reflection off).
- `BoundDef`: `Id`, `TypeId`, `Value`, `Fields` (`BoundField(Path, Where)`), `Where`, and `WhereOf(fieldPath)`
  -> `ContentLocation(Pack, Path, Line, Column)`: the position a rule in a field is parsed at.
- `ContentLoad.Of(PackSet packs, DefTypeRegistry defTypes, params ReadOnlySpan<ContentCheck> later)`:
  `Defs`, `Errors`, `Ok`, `DefsChecked`. `ContentCheck(ImmutableArray<BoundDef> defs,
  ICollection<ContentError> faults)` is the hook for a later stage: rules are stage (d), run only when binding
  found no fault. Stages so far: `ContentStage.Reading`, `Ordering`, `Binding`.
- `ContentError(kind, stage, where, message)` with `Ids`, `Also`; new kinds up to `TextTooLong = 47`.
- `NumberText` (Core): `TryParseFixed64(span, out Fixed64, out NumberTextFault)`, `TryParseWhole(...)`,
  `SaidPlainly(fault)`, `MaxDigits = 256`: the exact decimal parser for fractional literals (A3).
- `econ content validate` calls `ContentCommand` with an optional `DefTypeRegistry`; with none it reports
  `"defsChecked":false` (defs-binding A8). `samples/SampleBasePack` and `testmods/TestMod` register def types
  through the public registry; `ContentReadLoad.DefTypeRegistry()` in the CLI is an example.

**Merge hygiene** (three lanes merge into `main` in parallel)
- A new benchmark scenario goes in its own `EngineSuite.<Scenario>.cs` partial, one line in the scenario list.
- Edits to shared lists (the scenario list, `PublicAPI.*.txt`, `benchmarks/baselines.jsonl`,
  `.github/macos-gate.slnf`) stay appended lines; never reorder or rewrap existing ones.

**Evidence:** fast check `GREEN in 28.2s`. Its three notes for review are the same as before the merge, with
their reasons already under T3 to T7: `ci.yml` (T7, the NativeAOT fingerprint step) and the two
`PublicAPI.Unshipped.txt` files (T3 to T6 declared the rules API and the non-throwing Core forms; this merge
only adds main's lines beside them).

Tests after the merge, slow tier included: `Economicon.Content.Tests` 845 passed, `Economicon.Cli.Tests` 659 passed,
none skipped.

## T8: rules in def files (2026-12-10)

**In one line:** a def type can declare a formula, a condition, a modifier or an effect; a rule in a def file
is parsed at the line and column of its own value, type-checked against the def that carries it, and compiled
as validation stage (d), with `econ content validate --json` reporting a rule's faults with pack, file, line,
column, stage and the def IDs.

**What changed**
- `Economicon.Content`, the written forms (public): `WrittenRule` and its four kinds - `StepFormula`,
  `WholeFormula`, `RuleCondition` (the three a def field may be declared as) and `TargetFormula` (a
  modifier's or an effect's value, whose type is its target's) - plus the records `RuleModifier` and
  `RuleEffect` (target, kind, value, optional when) and the enum `RuleFieldKind`.
- The registry and the binder: `DefFieldKind` gained `Rule`, `Modifier` and `Effect`; `DefFieldType.Of` maps
  the six C# types; `DefTypeRegistry.ReadWith` registers a converter per written kind, as it does for
  `Fixed64`. A rule field binds as the text value it is; a modifier and an effect bind through the walk a
  nested record already goes through, so each of their four parts keeps its own line and column
  (`BoundDef.WhereOf` of `modifiers[0].kind`). The registry refuses a `TargetFormula` as a def field and a
  rule inside a nested record, each with a message naming the field.
- Stage (d), `DefRules` (internal, two files): `DefRulePlaces` works out once per load where a def type's
  rules are and which of its fields its rules may read; the stage then walks each def, parses, checks and
  compiles. `ContentStage.Rules` is 4, `ContentErrorKind.RuleSyntax` 48 and `RuleType` 49.
- `ContentLoad.Of` now takes the value catalogue (`RuleValueCatalogue`) and exposes `Rules`
  (`CompiledRules`: the formulas and conditions, the modifiers and the effects, each an immutable array of
  `DefRule`, `DefModifier` or `DefEffect` with the def, the field path and the source position).
  `econ content validate` hands in an empty catalogue, so a pack whose rules read only their own def's fields
  validates and a modifier is told its target is a value nothing registered (goal.md, *Risks*).
- A def's own fields: `RuleValueCatalogue.ForDef` (internal) hands the checker and the compiler one def's
  fields; an unknown field and a field no rule can read are type errors naming the field and the def
  (`RuleTypeErrorKind.FieldNotAValue`).
- Fractional literals: converted by Core's `NumberText.TryParseFixed64`, the same parser a def field's number
  goes through. T5's interim refusal and its test are gone, as T8's notes said they would be: the test is now
  `Evaluate_ANumberWithAFraction_GivesTheBitsTheExactDecimalParserGivesADefField`. A literal no `Fixed64`
  holds is a type error (`RuleTypeErrorKind.NumberOutOfRange`) at the literal.
- Positions inside a JSON string: `RuleColumns` (internal) and one line of `RuleGrammar`.
- `samples/SampleBasePack`: `ThingDef` gained an optional `Output` formula and `things.json` carries one
  (`self.rate * 2.0 + sqrt(self.rate)`), so the sample pack exercises stage (d) through
  `econ content validate`.

### Decision: how a position inside a JSON string is counted (T8, 2026-12-10)

**Options:**
- **Count the rule's own characters and add them to where the string starts.** One line of arithmetic, and
  right for every rule that holds no JSON escape. A rule written with one (the six characters of a u002a
  escape for one asterisk) then reports every fault after it short by five columns an escape - exactly what
  T8's acceptance forbids ("a test with an escape before the fault shows the reported position points at the
  faulty character").
- **Refuse an escape in rule text.** A rule needs none: its characters are ASCII letters, digits, operators
  and spaces, and a backslash is a character the grammar forbids anyway. But a def file may write an escape in
  any text value, so this is a rule of its own for a modder to learn, and the acceptance asks for a fault
  after an accepted escape.
- **Keep, per rule, how many columns of the file each of its characters took** (chosen). The converter that
  reads a rule field has both forms in hand: the reader's GetString gives the characters, and its ValueSpan
  with ValueIsEscaped gives the bytes as written. RuleColumns.Of walks the written form once (1 column a
  plain character, 2 for a two-character escape, 6 for a hex escape, so each half of a surrogate pair gets its
  own six) and keeps an offset per character plus one for the end. RuleGrammar.PositionAt is the one place a
  position is made, so the map applies to every syntax error, every type error and every step of the printed
  compiled form. The default value is the identity, so a rule with no backslash in it allocates nothing and
  costs one branch.

**Sources:** the reader's own escape validation in `src/Economicon.Content/JsonParser.Scanning.cs`
(ScanEscape, CheckSurrogatePair), so a backslash that reaches stage (d) is always a well-formed JSON escape;
`ContentValue.Column` (the opening quote of a text value, counted in UTF-16 units), so a rule's first
character is one column past it.

**Chosen:** the third. It costs nothing to find whether a rule needs it (one search for a backslash).
Evidence it works: `RuleColumnsTests` (four cases: a six-column escape, a two-column escape, none, and a
fault at the end of the text) and, end to end through a def file,
`RuleStageTests.Of_ARuleWithAnEscapeBeforeTheFault_ReportsTheColumnOfTheFaultyCharacterInTheFile`, where the
asterisk of `self.rate * % 2.0` is written as a hex escape and the per cent sign is reported at column 31 and
not 26.

### Decision: how a def field's value reaches the evaluator (T8, 2026-12-10)

**Options:**
- **Through the value access, like a value a module registered.** Every def's every field would need a place
  in the catalogue the evaluator indexes, so the catalogue would grow with the content (20,000 defs by a dozen
  fields) rather than with the game's own values, the numbering would differ per def, and every rule would pay
  a lookup for a number that cannot change after the load. It would also make `m3-rules-world` responsible for
  serving def fields it does not own.
- **Folded in when the rule compiles** (chosen). A def is immutable once its content has loaded, so a
  reference to its own field is a constant of the compiled rule. The type checker reads the field's type off
  the def type and the compiler reads its value off the bound def, both through the one per-def catalogue
  (`RuleValueCatalogue.ForDef`). A rule that names nothing but its own def's fields asks the value access for
  nothing at all (`Compile_ARuleThatOnlyReadsItsDefsFields_NamesNoValueOfTheCatalogue`).

**Sources:** in the repo, `CompiledRule.Values` and `ValueNumbers` with `IRuleValues` (T5's decision record
above), which index by a value's place in the catalogue; `BoundDef.Value`, an immutable record instance, and
the source-generated metadata's property getter, which reads a field off it with no reflection.

**Chosen:** folding. It keeps the catalogue the game's and the def's values the content's, and costs a step
rather than a lookup when the rule runs. What it gives up: a rule cannot see a def field change, which nothing
can do.

**Evidence**
- Fast check: GREEN in 30.3s (and GREEN in 23.0s, 32.1s at the earlier green steps). Two runs went red on
  `On_ASmallTarget_ReportsTheFenceWaitMethodAndBothTimesOfEveryMeasuredFrame` and
  `ClearAndReadFrame_FrameAfterFrame_AllocatesNothing`, both GPU-timing tests from `m4-gpu-spike` that sit at
  the one-second fast-test limit when the PC is busy; they pass on a quieter run and nothing in this task
  touches them (follow-up below).
- New tests: `RuleFieldBindingTests` (9: every kind of rule bound, the line and column of six of their parts,
  a rule written as a number, a modifier short of a part), `RuleColumnsTests` (4), `RuleOwnFieldTests` (8),
  `RuleStageTests` (21, through the public load call), `ContentValidateRulesTests` (8, through
  `econ content validate --json`), and a case each in `DefTypeRegistryTests`, `CompiledRuleTests` (the
  fractional literal against the def field's own conversion) and `RuleCheckerErrorTests` (a literal out of
  range, and more digits than the parser reads).
- Looked at it, not only the tests: `econ content validate` on a pack seeded with `self.rate * % 2.0` printed
  stage `rules`, kind `rule-syntax`, pack `base`, path `defs/things.json`, line 12, column 28, message
  "'%' is not an operator a rule has", ids `sample:thing`, `sample:thing-001`, `output`; with `self.rate * 2`
  it printed kind `rule-type` at column 26 with "'*' has a Fixed64 on its left and a long on its right ...
  write 2.0 to make 2 a Fixed64". The def types reach the verb in-process until the mod loader exists, so this
  is read from the test's own output (.claude/rules/visibility.md). On the command line,
  `econ content validate samples/SampleBasePack/bin/Debug/net10.0/pack --json` reports `defsChecked` false, as
  it does for every pack: no def types reach that path.

**Decisions inside the task** (questions.md A19 to A22): the five kinds of rule field and what each says about
its result; folding a def field in at compile; counting columns through JSON escapes; matching a modifier's
kind exactly.

**One note for review this task adds:** `src/Economicon.Content/PublicAPI.Unshipped.txt` - the written rule
kinds, `RuleFieldKind`, `CompiledRules` and its three records, the new stage, the two new error kinds and the
new load call are declared there; the old three-argument load call line was removed because the call now takes
the value catalogue, which is T8's acceptance. `.github/workflows/ci.yml` and
`src/Economicon.Core/PublicAPI.Unshipped.txt` are the same two notes as before, with their reasons under T3
to T7.

**A red commit, fixed in the next one:** 0e6dbc2 was committed while the check was red - a test of T4's (a
self name in a rule that carries no def) expected "a name nobody registered" and got the new "not a value"
kind. The check ran in the same command line as the commit and its result was not read. 6c7c436 makes a self
name in a rule that carries no def an unknown name again, which is what it is, and the T4 test stands
unchanged.

**Follow-ups noticed (not tasks)**
- A rule inside a nested record of a def type is refused at registration rather than compiled. Supporting it
  needs the stage to walk a tree of places instead of a def's own fields and lists.
- A field of a nested record cannot be named by a rule; the scanner already says so (T1's follow-up).
- The two GPU-timing fast tests above sit at the one-second limit on a busy PC. They are `m4-gpu-spike`'s.
- A modifier whose kind is a word nobody recognises reports that fault alone: what its value must be is not
  knowable without the kind, so the value's own type is not checked in the same run.

## T9: a mod's rule, the compiled rules from the CLI, and the gates (2026-12-10)

**In one line:** a rule written in a data-only mod pack, loaded after the sample base pack, is compiled and
evaluated by the same stage and the same evaluator as the base pack's own, and a broken one names the mod's
pack, file and line; `econ content rules` prints the compiled rules of a loaded pack set by def and field,
each beside where it was written, bounded with a total and paging.

**Where the mod's rule lives.** `m3-inheritance-patching`'s sample data mod is **not** on `main` (that goal
has no branch and no plan yet; `git ls-tree origin/main samples testmods` holds only `samples/SampleBasePack`,
`testmods/TestMod` and `testmods/packs`), so goal.md item 11's second case applies: the rule goes in a mod pack
of this goal's own tests, written by the test to a temporary folder, declaring `"dependencies": ["sample"]` and
carrying nothing but one def file. `m3-rules-world` proves rules in the sample data mod when it exists.

**What changed**
- `tests/Economicon.Content.Tests/ModRuleTests.cs` (new, 3 tests): the sample base pack and the mod opened
  together through `PackSet.Open` and loaded through `ContentLoad.Of`, with the def types registered through
  `BasePack.Register`. The mod adds a def of the base pack's own `sample:thing` type under its own name
  (`rulesmod:thing-001`) carrying `self.rate * 3.0 - 1.0`; the base pack's thing carries
  `self.rate * 2.0 + sqrt(self.rate)`. The two rules come out of the load in pack order, each under its own
  pack, file and line; each evaluates to what the same arithmetic written in C# over `Fixed64`'s operators and
  `DMath.Sqrt` gives for that def's own `rate`; and the mod's rule written `self.rate * % 3.0` is one
  `rule-syntax` fault at stage `rules`, with pack `rulesmod`, the mod's file, line 8 and the mod's def ID.
- `econ content rules <pack>... [--json] [--limit n] [--skip n]`: a third verb of the verb set
  (`ContentVerb.Rules`, one line in `ContentOptions`), reported as `RuleListing` in the one `ContentReport`
  the verb prints. Each entry carries the def's `pack:name`, the field (a list item by its place in the list),
  the kind as the word a content file writes (`formula`, `condition`, `modifier`, `effect`), the pack, file,
  line and column it was written at, and what it compiled to.
- `src/Economicon.Cli/PrintedRuleJson.cs`: the compiled form is `RulePrinter.ToJson`'s output written into the
  report as the JSON it already is, so this tool shows the engine's own printed form rather than a second copy
  of that shape that could drift (the same reason `ContentFaultsJson` writes faults through
  `ContentError.WriteJson`).
- Only the page asked for is printed: `ContentCommand.ListedAt` indexes the formulas and conditions, then the
  modifiers, then the effects, so a pack set with thousands of rules builds text for the `--limit` shown and no
  more.

### Decision: the shape of the CLI option that prints compiled rules (T9, 2026-12-10)

**Options:**
- **A third verb, `econ content rules`** (chosen). The verb set is already `validate` and `file`, and the
  option reading, the pack sources, `--game`, `--player-order`, `--limit` and `--skip` are shared by all of
  them, so the verb costs one enum member, one line in the verb table and the listing itself. It also keeps
  the three things `econ content` answers apart, each with one list: the packs in load order, the layered
  answer for one path, the rules.
- **An option on `validate`, such as `--rules`.** `validate`'s report already holds two bounded lists (the
  packs and the faults) and `--limit`/`--skip` page both of them; a third list under the same paging would
  make one `--skip` mean three things at once, and a run that only wants the rules would print the pack list
  as well.
- **A form of the existing `econ rules` verb** (T7's, which prints the engine's generated sample rules and
  its fingerprint). That verb takes no pack and exists to be run from a NativeAOT binary with no content at
  all; giving it packs would put content loading in the one place that must stay content-free.

**Sources:** the repo's own verbs - `src/Economicon.Cli/ContentOptions.cs` (the shared option reading and the
`--limit`/`--skip` paging), `src/Economicon.Cli/ContentCommand.cs` (one `ContentReport` per run with a bounded
list per question), `src/Economicon.Cli/Program.cs` (`rules samples`, the content-free verb), and
`.claude/rules/visibility.md` ("compact by default, with a limit, a total and a way to page").

**Chosen:** the third verb. What it gives up: a run that wants both the load order and the rules needs two
commands.

### Decision: what a rule's file is called in the JSON (T9, 2026-12-10)

**Options:** `econ content validate --json` names a fault's file `path`, because a fault carries a
`ContentLocation`, whose member is `Path`. A rule and each of its compiled steps carry a `RulePosition`, whose
member is `File`, which is what `RulePrinter` already writes.
- **Each object names its file after the member it prints** (chosen): the rules listing and the compiled steps
  inside it both say `file`, the faults list says `path`. One rule to know, and the name in the JSON is always
  the name in the type, so a reader can follow either back to the engine.
- **One word everywhere.** It would mean changing either `ContentError.WriteJson`, the one shape every loading
  stage reports a fault through, or `RulePrinter`'s printed form and its tests - neither of them this task's
  behaviour, and the printed form is a public call a game may read.

**Chosen:** the first. `RuleListed.File` matches the printer whose output it embeds, and nothing had to change.

**Looked at it, not only the tests.** `econ content rules` on the fixed pack set (the sample base pack and the
mod). The def types reach the verb in-process until the mod loader exists, so this is read from the test's own
output (`.claude/rules/visibility.md`), as T8's stage-(d) runs were:

```
$ econ content rules <sample base pack> <the mod> -> 0
2 rules
  sample:thing-001 output formula at sample defs/things.json:17:16
  rulesmod:thing-001 output formula at rulesmod defs/ruled-things.json:8:14
no faults
```

and with `--json`, the same run (one line, wrapped here):

```json
{"ok":true,"gameVersion":null,"gameVersionsChecked":false,"defsChecked":true,
 "rules":{"total":2,"skipped":0,"limit":50,"shown":[
  {"def":"sample:thing-001","field":"output","kind":"formula","pack":"sample",
   "file":"defs/things.json","line":17,"column":16,
   "compiled":{"type":"Fixed64","constants":[2147483648,8589934592],"values":[],"steps":[
     {"operation":"MultiplyFixed","target":"r0","operands":["c0","c1"],"pack":"sample","file":"defs/things.json","line":17,"column":26},
     {"operation":"Sqrt","target":"r1","operands":["c0"],"pack":"sample","file":"defs/things.json","line":17,"column":34},
     {"operation":"Add","target":"r0","operands":["r0","r1"],"pack":"sample","file":"defs/things.json","line":17,"column":32},
     {"operation":"Return","operands":["r0"],"pack":"sample","file":"defs/things.json","line":17,"column":32}]}},
  {"def":"rulesmod:thing-001","field":"output","kind":"formula","pack":"rulesmod",
   "file":"defs/ruled-things.json","line":8,"column":14,
   "compiled":{"type":"Fixed64","constants":[9663676416,12884901888,4294967296],"values":[],"steps":[
     {"operation":"MultiplyFixed","target":"r0","operands":["c0","c1"],"pack":"rulesmod","file":"defs/ruled-things.json","line":8,"column":24},
     {"operation":"Subtract","target":"r0","operands":["r0","c2"],"pack":"rulesmod","file":"defs/ruled-things.json","line":8,"column":30},
     {"operation":"Return","operands":["r0"],"pack":"rulesmod","file":"defs/ruled-things.json","line":8,"column":30}]}}]},
 "errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}
```

The base pack's rule reads `self.rate` twice and its own constants, so `values` is empty and `constants` holds
the half (2147483648) and the two (8589934592) folded in at compile (A20). On a real command line, where no
def types reach the verb, `econ content rules samples/SampleBasePack/bin/Debug/net10.0/pack` prints
`rules: not compiled, no def types reached this run` and `--json` gives `"defsChecked":false` with
`"rules":{"total":0,...}`, as `validate` does on that path; `econ content rules` with no pack prints the three
usage lines and exits 2.

**Nothing but the two tests knows the mod** (goal.md item 11):

```
$ git grep -niI rulesmod -- src samples testmods scripts quality .github
(nothing; exit 1)
$ git grep -lniI rulesmod
tests/Economicon.Cli.Tests/ContentRulesCommandTests.cs
tests/Economicon.Content.Tests/ModRuleTests.cs
```

No engine file, no test helper (`PackFolder`, `TestFolder`, `Compiled`, `SampleRows`) and no file of
`samples/SampleBasePack` names it; the mod's own name lives only in the two tests that are about it.

**Evidence**
- Fast check: `GREEN in 22.3s` after the last code commit (and `GREEN in 22.6s`, `GREEN in 30.0s` at the
  earlier green steps). Its three notes for review are the same as before, with their reasons under T3 to T8.
- New tests: `ModRuleTests` (3), `ContentRulesCommandTests` (8). All red first:
  - `ModRuleTests` needed no production code - the moddability proof is that a mod's rule goes through the
    path that already exists - so each was shown red by mutation instead. Defs read in reverse order:
    "Values differ at index [0] Expected: sample:thing-001". Fixed64 subtract written as add:
    "Expected: 24696061952 But was: 33285996544". The rule's line taken one past its field's:
    "Expected: 8 But was: 9". Each mutation was reverted with `git checkout --` before the commit.
  - `ContentRulesCommandTests`: seven of the eight failed with "The given key was not present in the
    dictionary" on `rules`, the eighth (no pack to read) passed because `rules` was no verb yet and the
    usage error was already right.
- **The full gate here:** `pwsh -NoProfile -File scripts/check.ps1 -Full` with two other autopilot lanes
  running on the PC: `[ok] build 33.0s`, `[ok] tests (all) 275.7s`, `[ok] guard scan 4.7s`,
  **GREEN in 313.4s**, exit 0, the same three notes for review.
- **The full gate's time before and after the goal.** Before any code of this goal landed (T3, after that
  day's merge of `main`): **140.5 s** (build 16.8 s, all tests 123.1 s). Now: **313.4 s** (build 33.0 s, all
  tests 275.7 s). Most of the difference is not this goal: the branch has since merged `m3-content-packs`,
  `m3-defs-binding`, `m1-jobs`, `m2-binary-format`, `m2-field-images`, `m1-table-stores-hashing` and
  `m4-gpu-spike` from `main`, which brought two new projects and hundreds of tests, and two other lanes were
  building on the PC during this run. This goal's own slow tests are the rules fuzz run, the
  10,000-expression comparison, the fingerprint fold, the eight-thread run and the `rules-load` pass.
- **`../tradegame-game`'s gate against this worktree.** That repo on `main` at `89dfc51`,
  `git status --porcelain` empty before the run. With `EngineRoot` set to this worktree's path with its
  trailing slash and the working directory in that repo: `pwsh -NoProfile -File scripts/check.ps1 -Full`
  gives `[ok] build 5.5s`, `[ok] tests (all) 2.4s`, `[ok] guard scan 0.2s`, **GREEN in 8.2s**, exit 0, and
  `git -C ../tradegame-game status --porcelain` printed nothing afterwards - no file in that repo changed and
  no commit was made there. That it was this worktree's engine: the game's
  `src/Game/bin/Release/net10.0/Economicon.Core.dll` is byte for byte this worktree's
  `src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll` (both MD5
  `0C62B51E5E546D6952FF338C6DF1174E`). The game references `Economicon.Core` only, so it ships no
  `Economicon.Content.dll`; nothing in it uses rules yet, which is `m3-rules-world`'s and a game goal's.

**Notes for review this task adds:** none. The three the gate lists (`.github/workflows/ci.yml`,
`src/Economicon.Content/PublicAPI.Unshipped.txt`, `src/Economicon.Core/PublicAPI.Unshipped.txt`) are the same
ones as before, with their reasons under T3 to T8; this task changed no settings file, no CI step, no golden
file and no declared public API, because everything it added is `internal` to `Economicon.Cli` or a test.

**Decisions inside the task:** the shape of the CLI option (a third verb) and what a rule's file is called in
the JSON, both recorded above. Neither is an assumption for the owner: goal.md puts "the CLI option and output
shapes" under *Agents decide (record the choice in progress.md)*.

### The assumptions the summary must show the owner

All 22 are in questions.md with their options, what was chosen and what changing it would cost. No question is
parked: the owner is asked nothing. The ones he is most likely to want to reverse, in that order:

- **A4 (T1): the syntax modders write rules in** - one line of plain text in a def field, such as
  `base * 1.5 + 2`. Made under his 2026-12-09 delegation, and the one he was told would come back to him.
  Cheap to change until game content is written in it.
- **A5 (T1): dividing whole numbers drops the remainder** (`7 / 2` is 3, `-7 / 2` is -3).
- **A19 (T8): a content file says what a rule gives by which kind of field it is written in** (five kinds).
- **A7 (T3): a rule may be 1,024 characters long and nest 32 levels deep.**
- **A10 (T4): a value allows nothing until its module says so** (read, change, add to, multiply).
- **A22 (T8): a modifier says `add` or `multiply` exactly, in lower case.**
- **A18 (T7): the rules speed check was tightened to 2.9 ms** from the 3 ms the goal asked for. Tightening is
  allowed; he may want it back at 3.
- The rest are internal: A1 to A3 (what counts as proof; the speed trial being throwaway; the interim state
  before def files could carry rules), A6, A8, A9, A11 to A17, A20, A21.

### The follow-ups the summary must list

None of these is a task of this goal (workflow doc, *Keep the goal the size it was approved at*):

1. A long rule cannot be wrapped over several lines of its file (T1).
2. Nested def fields (`self.a.b`) are not in the set, and a field of a nested record cannot be named (T1, T8).
3. A rule inside a nested record of a def type is refused at registration rather than compiled (T8).
4. A rule's error has no one-line text form of its own (`pack file:line:column: message`) (T3).
5. The type checker is not run over the parser's fuzz texts (T4).
6. A caller whose rows are scattered must gather them into columns first - `m3-rules-world`'s (T5).
7. A one-row-at-a-time evaluate path, should a consumer ever need many scattered single evaluations (T2).
8. Why the `Fixed64` divide costs about 7 ns a row in a loop (T2, T6).
9. `FailureOf` trusts that a number came from the same rule (T6).
10. `Fixed64` has no `TryAdd`, `TrySubtract` or negate of its own: the rules do not need them (T6).
11. `econ info --json` does not list `Economicon.Content` among the engine's assemblies (T7).
12. `EngineSuite.cs` is at 399 of its 400 lines, so the next scenario needs it split (T7, T8).
13. `rules-load`'s fold is a sum, so it does not show the order ticks ran in (T7).
14. T3's two fuzz tests are close to the fast tier's one second on a slow machine (T7).
15. A modifier whose kind is a word nobody recognises reports that fault alone, its value unchecked (T8).
16. A condition with a guarded division costs about half as much again as one without (T5).
17. `RuleFunctions` relies on every overload of a function name being one operation (T5).
18. The two GPU-timing fast tests of `m4-gpu-spike` sit at the one-second limit on a busy PC (T8).
19. `tmp/t2/` to `tmp/t7/` are left in place, git-ignored, and can be deleted at any time (T2 to T7).

**Follow-ups this task noticed (not tasks)**
- `econ content rules` needs the def types in-process, so there is no command line that shows a pack's rules
  until the mod loader exists (M6). The same is true of `econ content validate`'s stage (b) and (d)
  (`m3-defs-binding`'s A8); whichever goal gives the verb a way to load def types from a pack fixes both.
- A run that wants both the load order and the rules needs two commands, the price of the third verb.
- `--skip` and `--limit` page whichever list the verb prints; a verb that printed two bounded lists at once
  would need a limit per list.
- **CI on the goal branch at its final state, green.**
  **https://github.com/tgg12321/economicon/actions/runs/48523088472** at `e2b1260` (the commit that records
  this task), every job success:

| Job | Result | Gate line |
|---|---|---|
| `check (windows-latest)`, x64 | success | `GREEN in 773.4s` |
| `check (ubuntu-latest)`, x64 | success | `GREEN in 383.5s` |
| `check (macos-latest)`, ARM64 | success | `GREEN in 472.3s` |
| `native-aot` | success | the native binary printed the recorded rules fingerprint |
| `compare-trails` (from `main`) | success | |

  The three OS jobs run the full check, slow tier included, so each ran
  `RuleSamplesTests.Evaluate_EverySample_...FoldsToTheRecordedFingerprint`, the eight-thread test, the
  `rules-load` pass and the two new test classes of this task. `native-aot` printed, from the NativeAOT
  binary, `{"samples":10000,"rows":82800,"rowsThatFail":23676,"fingerprint":"0x6B7EAA2172098DAB"}` - the same
  constant as the JIT build - and both of its comparison steps succeeded. The runs of this task's two earlier
  commits (`576e04c`, `6672d95`) were cancelled by the next push, as every run of this branch has been;
  the last of them had `check (ubuntu-latest)` and `native-aot` green before the cancel. `finish-goal`
  confirms the full check and CI once more.

**Every acceptance item of T9, and where it is proved**
1. A mod's rule compiled and evaluated through the same path, with a test that evaluates both:
   `ModRuleTests.Of_ARuleInAModLoadedAfterTheBasePack_IsCompiledBesideTheBasePacksOwnRule` and
   `Of_ARuleInAModAndOneInTheBasePack_BothEvaluateToWhatTheirDefsFieldGives`. No engine file, test helper or
   base-pack file names the mod: the two `git grep` runs above. Where the rule lives, and why: the paragraph
   at the top of this entry.
2. A broken rule in that mod, with the mod's pack, file and line:
   `ModRuleTests.Of_ABrokenRuleInAMod_ReportsItWithTheModsPackFileAndLine` and, through the verb,
   `ContentRulesCommandTests.ContentRules_ABrokenRuleInTheMod_ExitsOneAndReportsItWithTheModsPackFileAndLine`.
3. The `econ content` option, its shape recorded, printing the compiled rules by def and field beside their
   source positions with a total and paging, tested on a fixed pack set: the decision record above and
   `ContentRulesCommandTests` (the listing, the compiled steps, `--limit`, `--skip`, no def types, the text
   form, the usage error). The command and what it printed are under *Looked at it* above.
4. Rule errors in `econ content validate --json` with pack, file, line, stage and the IDs: T8's
   `ContentValidateRulesTests` (8 tests: one per fault kind at its exact line and column, both kinds in one
   run, two packs in load order, the clean packs exiting 0, and a binding fault stopping stage (d)).
5. The gates: the three records above - the full check here, `../tradegame-game` against this worktree with
   its `git status`, and the CI run with its four jobs - plus the gate's time before and after, the
   follow-ups and the assumptions.

## Adversary round 1 (finish, 2026-12-10)

**Verdict: FIX FIRST**, one blocking finding. Branch head at review `803b43e`; the adversary ran the full
check in its own detached worktree (`GREEN in 473.3s`) and this session ran it here too
(`GREEN in 502.4s`, build 28.8s, tests (all) 461.8s, guard scan 11.8s), with the same three notes for review
(`.github/workflows/ci.yml`, both `PublicAPI.Unshipped.txt` files), each already given its reason under T3 to
T8 and each named in goal.md's *Owner files this goal may change*.

**Finding 1 (untested, blocking) - a guard that closes inside another guard.**
`src/Economicon.Content/Rules/RuleBatch.cs:60`, the line
`reached = guards == 0 ? default : Guard(guards - 1);`: nothing in the suite tests that a guard bracket
closing *inside* another bracket hands its rows back to the bracket around it. The adversary mutated it to
`Guard(guards)` and the whole suite stayed green - `Economicon.Content.Tests` 901/901,
`Economicon.Cli.Tests` 675/675, `Economicon.Core.Tests` green - and so did a 4,000-rule random differential
probe (1,555 rules with `and`/`or`, 9,638 abandoned rows), so random generation will not find it either.
With the mutation in place a division by zero a row genuinely reaches is reported as no failure at all and
the row keeps a wrong `false`: exactly the failure mode outcome 5 exists to prevent. The shipped code is
correct; the line is unguarded. Because a *Done when* item depends on it this became a task, **T10**, with
the adversary's probe as its acceptance test:

```csharp
// pa or ((pb and 10 / wb > 0) or 10 / wa > 0)
//   the outer bracket holds the rows where pa is false
//   the inner bracket holds the rows where pa is false and pb is true
// The last divide is reached by every row where pa is false and the inner 'or's left side is false -
// which includes the rows the inner bracket left out.
private const string Text = "pa or ((pb and 10 / wb > 0) or 10 / wa > 0)";

private static readonly RuleValueCatalogue Catalogue = new(
[
    new RuleValue("wa", RuleValueType.Whole) { Readable = true },
    new RuleValue("wb", RuleValueType.Whole) { Readable = true },
    new RuleValue("pa", RuleValueType.Bool) { Readable = true },
    new RuleValue("pb", RuleValueType.Bool) { Readable = true },
]);

//                                   0  1  2  3
private static readonly long[] Wa = [0, 0, 5, 0];
private static readonly long[] Wb = [1, 1, 1, 1];
private static readonly long[] Pa = [0, 0, 0, 1];
private static readonly long[] Pb = [0, 1, 0, 0];

[Test]
public void Evaluate_ADivideAfterABracketThatClosedInsideAnother_FailsEveryRowThatReachesIt()
{
    var rule = Compiled.Rule(Text, RuleValueType.Bool, Catalogue);
    var rows = new Rows();
    var results = new long[4];
    var failures = new int[4];

    rule.Evaluate(ref rows, 0, 4, new long[rule.ScratchLength], results, failures);

    Assert.Multiple(() =>
    {
        // Row 0: pa false and pb false, so the inner 'and' is false and the last divide is reached
        // with wa zero. The row is abandoned.
        Assert.That(failures[0], Is.Not.Zero, "row 0 reaches 10 / wa with wa zero");
        Assert.That(
            failures[0] == 0 ? default : rule.FailureOf(failures[0]).Kind,
            Is.EqualTo(RuleFailureKind.DivideByZero),
            "row 0's failure");

        // Row 1: pb true, so the inner 'and' holds and the last divide is never reached.
        Assert.That(failures[1], Is.Zero, "row 1 stops early before 10 / wa");
        Assert.That(results[1], Is.EqualTo(1), "row 1 holds");

        // Row 2: the last divide is reached and gives 2, so the rule holds and nothing fails.
        Assert.That(failures[2], Is.Zero, "row 2 fails nothing");
        Assert.That(results[2], Is.EqualTo(1), "row 2 holds");

        // Row 3: pa true, so nothing inside the outer bracket is reached at all.
        Assert.That(failures[3], Is.Zero, "row 3 stops early at pa");
        Assert.That(results[3], Is.EqualTo(1), "row 3 holds");
    });
}

private struct Rows : IRuleValues
{
    public ReadOnlySpan<long> Column(int value, int firstRow, int count) => value switch
    {
        0 => Wa.AsSpan(firstRow, count),
        1 => Wb.AsSpan(firstRow, count),
        2 => Pa.AsSpan(firstRow, count),
        _ => Pb.AsSpan(firstRow, count),
    };
}
```

**Fixed in this session (a note, no review round):** A13's heading in questions.md named the command-line
tool's project, which is file layout the owner does not read. The heading now says what was chosen in plain
words; the technical fields under it are unchanged.

**Nothing disagreed with.** No finding was parked for the owner: finding 1 is a missing test, not a decision.

**The adversary's non-blocking notes.** They are follow-ups or already-known behaviour, not tasks, and go to
the owner in the summary:

20. The committed `engine:rules-load` baseline (median 1,536,600 ns) came from an unusually quiet pass; three
    quiet runs in review gave 1.766, 1.912 and 2.118 ms, +15 to +25 % against it (p99 +43 %), so ordinary
    runs print `againstTheBaseline` lines although the budget (2.9 ms) still passes with 0 bytes and 0
    hitches and the same fold `0x21FE8D3646E90A14`. `jobs-load` from another lane behaves the same way. Only
    the owner may re-record a baseline, so this is his call, not a task.
21. `DefRules.ReportFound`'s sort survives being replaced by `_found.Reverse()`: its one test has two faults
    whose declaration order happens to be the reverse of their line order, so only a three-fault def would
    tell them apart. Presentation order only; inverting the comparator *is* caught.
22. `DefRules.Of`'s `faults.Count > 0 ? CompiledRules.None() : ...` is dead code, because `ContentLoad.Of`
    already drops the rules when faults exist. Removing it survives the suite because it cannot be observed.
23. `RuleBatch.Unary` and `RuleBatch.Binary` fall through to `Truncate` and `NotEqual` in their `default`
    arms, so an operation left out of a switch later becomes a different operation instead of failing loudly.
24. One new operator or function touches `RuleScanner`, `RuleGrammar`, `RuleBinaryOperator`, `RuleOperation`,
    `RuleFunctions`, three switches in `RuleBatch` and `RuleEmitter.CanFail`, plus the samples fingerprint
    written twice (`RuleSamplesTests` and `.github/workflows/ci.yml`): mechanical but wide.
25. A single 1,024-character rule of distinct constants needs roughly 700 KB of caller scratch
    (`ScratchLength` grows with the constants a pack writes); nothing caps it and the caller allocates it.
26. `IRuleValues.Column(value, firstRow, count)` forces a contiguous run of rows, so `m3-rules-world` must
    compact indices (or evaluate rows it throws away) for a modifier over a filtered set of entities, and a
    chunked store needs its own copy buffer that stays valid for a whole step. This sharpens follow-up 6.
27. `econ content rules` and `econ content validate` print nothing about rules on a real command line until a
    goal gives the verb a way to load def types (M6): a copy of the sample pack with an unbalanced
    `sqrt(self.rate` gives `{"ok":true,...,"defsChecked":false,...}` and exit 0. Already known (this task's
    own follow-up list and `m3-defs-binding` A8) and tested on purpose in `ContentRulesCommandTests`; the
    summary must carry it as a *Before you merge* line so the owner does not try the broken-rule check from a
    command line and conclude it does not work.

**What the adversary could not break.** Its probes that held, in one line each: the full check in a clean
worktree; 22 rule texts over 1,000 rows of edge values (`long.MinValue`, `-1`, `0`, `long.MaxValue`,
`1<<32`) in chunks of 1, 7, 255, 256, 257, 512 and 999, identical values *and* identical failure codes;
runs started at rows 1, 3, 255, 256 and 300 agreeing row for row with the whole run; four rule shapes
against a hand-written reading over `DMath`; 4,000 generated boolean rules against a reference tree-walker
that really stops early (value, abandon-or-not and failure kind all matched); length 1,024 parsing and 1,025
refused by name, depth 32 and 33, 32 `not`s and 33, no stack overflow; 15 nested `and` brackets identical in
one call and row by row; one scratch buffer shared by a guarded and a plain rule, prefilled with
`long.MinValue` and stale failure codes, each rule getting only its own answers; a 1,000-row run with
failures across four batches plus `FailureOf` for every row at 0 bytes; empty catalogue, `count` 0, a
one-literal rule and a one-reference rule; `econ rules samples --json` printing the recorded
`0x6B7EAA2172098DAB`; `econ bench engine --json` 18 passed with `rules-load` at 0 bytes and 0 hitches;
`rules-load`'s fold the same with its ticks run backwards; 36 further mutations across the scanner, grammar,
checker, emitter, evaluator, the non-throwing Core forms and the def stage, every one of them caught; no
`float`, `double`, `decimal`, `System.Math`, `Reflection.Emit` or `Linq.Expressions` anywhere in the rules
code; no process file, package, suppression or skipped, removed or renamed test in the diff, and
`benchmarks/baselines.jsonl` gaining exactly one line; no engine, sample or test-helper file naming the mod;
and `../tradegame-game` clean and referencing `Economicon.Core` only. Its scaling measurements: 15.9 ns a
formula-and-condition pair at 100,000 rows, 16.7 at 400,000, 17.6 at 1,000,000, 22.1 at 4,000,000, exactly 0
bytes at every size, max/median 1.1 to 1.3.

**Next:** T10 is the only open task. One review round is recorded, so this session adds no summary; the next
session does T10 with `work-task` and then `finish-goal` runs again from its first step (round 2 re-checks
this round's finding only).

## 2026-12-10 - T10: a guard that closes inside another guard

**What changed.** One test, no production change:
`tests/Economicon.Content.Tests/CompiledRuleFailureTests.cs` gains
`Evaluate_ADivideAfterABracketThatClosedInsideAnother_FailsEveryRowThatReachesIt` and the four-value
catalogue it reads (`StockBehindTwoGates`), beside the other guard tests. It is the adversary's round 1
finding 1 probe, written with this file's own helpers (`Compiled.Rule`, `Compiled.Run`, `SampleRows`) instead
of the probe's hand-rolled `IRuleValues`, so it reads like the tests around it.

The rule is `pa or ((pb and 10 / wb > 0) or 10 / wa > 0)` over four rows. The inner bracket (`pb and ...`)
closes *inside* the outer bracket (`pa or ...`), and the last divide sits after it, still inside the outer
bracket. Each row covers one path:

| row | `pa` | `pb` | `wa` | what it proves |
|-----|------|------|------|----------------|
| 0 | false | false | 0 | the inner bracket left this row out, the outer one did not, so `10 / wa` *is* reached: abandoned with `DivideByZero` |
| 1 | false | true | 0 | the inner `and` holds, so the `or` stops early and the divide is never reached: holds, no failure |
| 2 | false | false | 5 | the divide is reached and gives 2: holds, no failure |
| 3 | true | - | 0 | `pa` holds, so nothing inside the outer bracket is reached: holds, no failure |

Row 0 is the one the suite had no test for: it is reached only because `RuleBatch.Run`'s `EndOnly` arm hands
the rows back to the guard *around* the one that closed.

**The mutation was tried and the test caught it.** With
`src/Economicon.Content/Rules/RuleBatch.cs:60` changed from
`reached = guards == 0 ? default : Guard(guards - 1);` to `Guard(guards)`, the test fails on row 0:

```
Failed Evaluate_ADivideAfterABracketThatClosedInsideAnother_FailsEveryRowThatReachesIt [93 ms]
  row 0 reaches 10 / wa with 'wa' zero
  Assert.That(failures[0], Is.Not.Zero)
  Expected: not equal to 0
  But was:  0
```

That is exactly the failure mode outcome 5 exists to prevent: a division by zero the row genuinely reaches
reported as no failure at all. Under the mutation the `or`'s `Mark` call reads and writes the same guard
column (`outer` and `guard` become the same span), so the rows the divide counts for narrow to the inner
bracket's instead of the outer bracket's. The mutation was reverted with
`git checkout -- src/Economicon.Content/Rules/RuleBatch.cs` and the test passes on the shipped code
(`Passed! 1, 50 ms`). `RuleBatch.cs` is unchanged on the branch; the shipped evaluator was already correct.

**No decision record.** Nothing was chosen here: the rule text, the rows and the assertions are the
adversary's probe, and the acceptance names it as the test. The only judgement was to use the test file's
existing helpers rather than the probe's own row struct, and to leave row 0's *result* unasserted - a row
that failed holds nothing meaningful, as `RuleBatch`'s summary says, so asserting it would pin down
behaviour the evaluator does not promise. The three-deep variant the acceptance allows was not written: the
two-deep case distinguishes round 1's mutation. (Corrected at round 2: the claim here first said a second
shape "would test the same line". Round 2 showed it would not - the two-deep case pins *whether* rows are
handed back, not *which* enclosing guard they go back to, so a `Guard(0)` mutation survives it. That is
follow-up 29.)

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 28.4s` (build 6.8s, tests (fast) 15.4s, guard scan
  6.2s), with the same three notes for review as before this task
  (`.github/workflows/ci.yml`, both `PublicAPI.Unshipped.txt` files), each already given its reason under T3
  to T8. This task adds no note of its own.
- The new test runs in 50 ms, inside the fast tier's one-second bound.
- Looked at, not only tested: `econ rules samples --json` prints
  `{"samples":10000,"rows":82800,"rowsThatFail":23676,"fingerprint":"0x6B7EAA2172098DAB"}` - the recorded
  fingerprint, so the evaluator is bit-for-bit what T7 recorded and this task changed nothing about it.
  `econ content rules samples/SampleBasePack/bin/Debug/net10.0/pack --json` still prints
  `"defsChecked":false` with no rules, which is adversary note 27 (the verb has no way to load def types
  until M6) and is why the nesting case can only be seen from a test today.
- Checked while writing it: `RuleSamples`' written samples include one nested shape,
  `b0 and (b1 or w0 + w1 > 0)` (`src/Economicon.Cli/RuleSamples.cs:65`), but its inner bracket is the last
  thing in the outer one, so nothing follows it inside the outer bracket and the mutation survives it. That
  is why neither the samples nor the adversary's 4,000-rule random probe found the line.

**Noticed, not this task's work.** The branch's last finished run (48526333087, for `803b43e`) failed only
on `macos-latest`, in a test from an earlier goal:
`Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(Record)` drew CsCheck seed
`8YsaJ98GZseo` and read a 213-byte record in 5,000 B against its 4,948 B bound (`compare-trails` then
reported `digest-mismatch` because that leg never finished). The run for `ec583d9` was still going when
this task finished, so nothing was acted on for it. The fast check is green here, the full check was green
locally at `803b43e` twice during review (473.3s in the adversary's worktree, 502.4s in this one), and the
macOS leg is a 1 % overshoot of an allocation bound on one random seed out of 100,000, so this is a flaky
bound, not a defect this goal introduced. Raising the bound would be loosening a budget, which is the
owner's call, so it is a follow-up for `finish-goal` to carry to him rather than a task.

**Follow-up.** 28. `Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(Record)`'s
allocation bound (4,948 B) is tight enough that a rare CsCheck seed overshoots it by ~1 % on macOS. Either
the bound wants a margin or the reader wants the 52 bytes back; only the owner may widen a budget.

## Adversary round 2 (finish, 2026-12-10)

**Verdict: SHIP.** No findings. Round 2 re-checked round 1's one blocking finding and nothing else, as the
finish-goal skill prescribes for a second round. Branch head at review `162e852`.

**Round 1 finding 1 is closed.** The adversary re-ran the mutation in its own detached worktree:
`src/Economicon.Content/Rules/RuleBatch.cs:60` changed from `Guard(guards - 1)` to `Guard(guards)` makes
`Economicon.Content.Tests` go `Failed: 1, Passed: 901, Total: 902`, the single failure being T10's
`Evaluate_ADivideAfterABracketThatClosedInsideAnother_FailsEveryRowThatReachesIt`; on the shipped code that
test passes in 69 ms. It is the only test in the suite that catches the mutation, exactly as T10 claimed.

**Not a tautology.** A second, independent mutation of the same line - `reached = default;`, dropping the
hand-back altogether - is also caught by that test alone (`Failed: 1, Passed: 901`): without the hand-back
the last divide's failure would be counted for row 3, which the outer bracket stops early on. Using the test
file's own helpers (`Compiled.Rule`, `Compiled.Run`, `SampleRows`) instead of the probe's hand-rolled
`IRuleValues` weakened nothing: `SampleRows.Column` is the same contiguous-span read, the columns are passed
in catalogue order, and the asserted rows and values are the probe's.

**T10 is test-only, as claimed.** `git diff --stat 803b43e..162e852` shows only
`tests/Economicon.Content.Tests/CompiledRuleFailureTests.cs` (+33) and this goal's four work files. No file
under `src/` has changed since round 1's review head; `RuleBatch.cs`'s last touch is still T6 (`b8c6486`).

**Gates at round 2.**
- Full check in the adversary's own clean detached worktree at `162e852`: `GREEN in 318.7s` (build 25.7s,
  tests (all) 284.8s, guard scan 8.1s).
- Full check in this worktree at `162e852`: `[ok] build 29.9s`, `[ok] tests (all) 290.0s`,
  `[ok] guard scan 4.3s`, **GREEN in 324.2s**, exit 0.
- Both list the same three notes for review (`.github/workflows/ci.yml`,
  `src/Economicon.Content/PublicAPI.Unshipped.txt`, `src/Economicon.Core/PublicAPI.Unshipped.txt`), each
  already given its reason under T3 to T8 and each named in goal.md's *Owner files this goal may change*.
- CI at the branch head `162e852`, run **48540858409**, every job success: `check (windows-latest)`,
  `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`. Round 1's macOS
  allocation flake (follow-up 28) did not recur.
- `econ rules samples --json` still prints
  `{"samples":10000,"rows":82800,"rowsThatFail":23676,"fingerprint":"0x6B7EAA2172098DAB"}`, the recorded
  constant, so T10 changed no bits.
- `status.md` reads as the owner layer requires: three lines, no paths, ids, code identifiers or test jargon.

**Nothing disagreed with, nothing parked.** No finding was for the owner to settle.

**Round 2's non-blocking notes.** Both are test gaps over shapes nothing in the repo produces, so neither is
a task (workflow doc, *Keep the goal the size it was approved at*); they go to the owner as follow-ups 29 and
30. The third note needed no action: A13's reworded heading is 81 characters, inside the owner layer's 90.

**Follow-ups this round adds (not tasks)**
29. A third mutation of `RuleBatch.cs:60`, `Guard(0)` instead of `Guard(guards - 1)`, survives the whole
    suite (`Economicon.Content.Tests` 902/902, `Economicon.Cli.Tests` 675/675, the 10,000-sample fold
    included), because the two-deep case pins *whether* rows are handed back, not *which* enclosing guard
    they go back to. The shipped code is right and nothing in the repo - the samples generator included -
    writes the shape that tells them apart. The three-deep probe that would close it, from the adversary:
    rule `pa or (pb and ((pc or 10 / wa > 0) or 10 / wb > 0))`, catalogue `pa, pb, pc, wa, wb` all readable,
    columns `pa=[0,0,0] pb=[0,1,1] pc=[0,0,1] wa=[-1,-1,1] wb=[0,0,5]`; shipped code gives `results=0,0,1`
    and `failures=0,38,0`, while `Guard(0)` gives `failures=38,38,0` - row 0 spuriously abandoned with a
    divide by zero it never reaches.
30. Dropping the other arm of the same line (`reached = Guard(guards - 1);`, so a close at the top level
    reads `Guard(-1)`, an aliased result column) is caught, but only by the generated-samples tests in
    `Economicon.Cli.Tests`; `Economicon.Content.Tests` stays 902/902 green. The depth-0 reset has no named
    test of its own, although a rule as ordinary as `(pa or 10 / wa > 0) and 10 / wb > 0` loses every failure
    of its right side under that mutation.

**Next:** step 5 of finish-goal - the summary for the owner, then the pull request.

## Addendum (2026-12-10): the owner reversed A5 - `/` gives a fraction, `//` divides whole numbers

Done on branch `goal/m3-rules-division` after this goal finished. The owner's decision: `/` always gives the
`Fixed64` quotient (`7 / 2` is 3.5; `Fixed64` division keeps nearest, ties to even) and a new `//` divides
rounding down (`7 // 2` is 3, `-7 // 2` is -4), the Python 3 / Lua 5.3 convention. The grammar's `product`
level is now `unary { ( "*" | "/" | "//" ) unary }` (`RuleGrammar`); T1's grammar above is historical.

**`/` between two longs.** One operation, `RuleOperation.Divide`, for both types: `Fixed64.TryDivide` over
the two values' raw steps. The quotient of two longs is the quotient of two `Fixed64` values with those raw
steps, so the result is exactly `(Fixed64)a / (Fixed64)b` wherever both convert (held so by
`CompiledRuleTests`), and a long past a `Fixed64`'s range still divides: the row fails only for a zero divisor
or a quotient outside +-2^31.

**Decision: what `//` does on `Fixed64` operands.** Question: the result's type, and floor of which quotient.
Options: (a) a `Fixed64` holding the floor of the exact quotient; (b) a `long`; (c) the floor of the quotient
already rounded to a step. Sources opened this session: Python's numeric-operations table, note 1
(https://docs.python.org/3/library/stdtypes.html): "For operands of type float, the result has type float ...
The result is always rounded towards minus infinity"; Python's reference, 6.7
(https://docs.python.org/3/reference/expressions.html): floor division is "mathematical division with the
'floor' function applied to the result", and `x == (x//y)*y + (x%y)`; Lua 5.3 manual 3.4.1
(https://www.lua.org/manual/5.3/manual.html): "Floor division (//) is a division that rounds the quotient
towards minus infinity", integers give an integer and other numbers a float. Chose (a): both languages keep
the operands' type, which also keeps this checker's rule that arithmetic gives its operands' type (only `/`
is the exception); `floor(a / b)` already gives a long for a modder who wants one. The floor is of the exact
quotient, as Python's identity requires: (c) would make (768 - 2^-32) // 256 be 3.0, because the nearest-step
quotient rounds up to 3 (`DMathFloorDivideTests` holds that case). It costs one long division of the raw steps,
no 128-bit division. A whole quotient outside a `Fixed64`'s +-2^31 fails the row as an overflow. Core gained
`DMath.FloorDivide(long, long)`, `DMath.FloorDivide(Fixed64, Fixed64)` and their two `TryFloorDivide` forms
(A14's 11 non-throwing forms are now 13), held to the throwing forms by `NonThrowingFormsTests` and to an
Int128 floor over every pair of the reference set.

**Decision: a fraction where a whole number is wanted.** `self.total / 2` in a long field now gives a
`Fixed64`. Options: (a) a load-time type error at the place the `Fixed64` meets the long, naming the `/` and
suggesting `//` or `round()`/`floor()`/`ceiling()`; (b) an implicit conversion to long (truncate or round) at
the field; (c) Lua's rule, converting only a value with an exact integer representation and failing
otherwise. Sources: Lua 5.3, 3.4.3 (same page): float-to-integer conversion "checks whether the float has an
exact representation as an integer" and otherwise "the conversion fails" - a failure at run time, on the
values a row happens to hold; C#'s numeric conversions
(https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/numeric-conversions): "There
are no implicit conversions from the double and decimal types", the lossy direction needs a cast; CEL's
language definition (https://github.com/google/cel-spec/blob/master/doc/langdef.md): "no automatic arithmetic
conversions for the numeric types" - the source A4 already followed. Chose (a): (b) is exactly the silent
surprise the owner wants gone (a modder's `7 / 2` would quietly become 3 or 4 again), and (c) moves the fault
from load, where it names pack, file, line and column, to a row abandoned during play only for some values.
The error keeps its kind and place (`WrongResultType` at the rule, `MixedOperands` at the operator,
`WrongArgumentType` at the argument) and adds "the '/' at column N gives a Fixed64 even between two longs:
write '//' to divide whole numbers rounding down, or put the division in round(), floor() or ceiling()",
found by walking the `Fixed64` part of what is wrong without recursion (`RuleWholeDivision`). A `/` with a long
on one side and a `Fixed64` on the other stays a `MixedOperands` error: A4's no-implicit-mixing rule was not
reversed, so "whatever the operand types" is read as two longs or two `Fixed64` values.

**The samples and the cross-machine constant (intended change).** `RuleSamples` now has edge rules
`f0 // f1`, `w0 / w1` (a `Fixed64`) and `w0 // w1`, guards over `//` and over a long `/`, and written rules
draw `//` on both types and `/` between two longs. `econ rules samples --json` now prints
`{"samples":10000,"rows":82912,"rowsThatFail":23133,"fingerprint":"0x73AC6E0BC80181A4"}` (was 82800 rows,
23676 failing, `0x6B7EAA2172098DAB`), with every row still equal to the plain reading's; the constant is in
`RuleSamplesTests`, `RulesCommandTests` and `ci.yml`'s native-binary step.

**Tests whose expectations changed (the behaviour changed).** Rules that divided longs where a long or a
long comparison is wanted now write `//` (`CompiledRuleTests`, `CompiledRuleFailureTests`,
`CompiledRuleAllocationTests`, `RuleCheckerEntryTests`, `RulePrinterTests`, whose printed operation is now
`FloorDivideLong` and whose later columns move one place); `RuleCheckerTests` types `sample.stock / 2` as a
`Fixed64`; the operation names `DivideLong`/`DivideFixed` became `Divide`, `FloorDivideLong` and
`FloorDivideFixed`. The parser fuzz writers draw `//` too.

**Notes for review, with reasons.** `.github/workflows/ci.yml`: the native-binary fingerprint line carries the
new constant. `src/Economicon.Core/PublicAPI.Unshipped.txt`: the four `FloorDivide` members.
`src/Economicon.Content/PublicAPI.Unshipped.txt`: `RuleBinaryOperator.FloorDivide`, placed after `Divide`, so
the unshipped values after it move up by one.

**`rules-load`.** No rule of the scenario divides, so its work is unchanged (the same fold,
`0x21FE8D3646E90A14`, in both runs below). `bench engine --json`, Release, at this branch's head, PC busy with
other agents' work: outside the agent job (32 processors, no stored baseline for that shape) median
1,676,200 ns, 99th percentile 2,403,900 ns, maximum 2,434,500 ns; inside it (processors 16-31, the stored
baseline's shape) `"passes":true`, median 2,651,300 ns, 99th percentile 2,945,600 ns, maximum 3,534,400 ns,
0 bytes and 0 hitches in both - inside its budget, with `againstTheBaseline` notes of +72.5 % and +81.8 %.
The same run put 15 of 20 scenarios this change does not touch over their own budgets (`content-read` at
twice its median budget, `rng-draws` four times its 99th percentile), so the PC, not the change, is what
moved; nothing was re-recorded and no budget changed. The command exits 1 for those other scenarios.

**Not done here.** There is no modder-facing syntax document beyond T1's record and `RuleGrammar`'s comment;
writing one is not this change's.
