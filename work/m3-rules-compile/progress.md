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
