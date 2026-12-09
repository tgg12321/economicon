# Simple rules in content data: formulas, conditions, modifiers and effects parsed, type-checked, compiled at load and evaluated with the same bits on every machine

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact). Drafted from the approved epic's Breakdown; the one choice the epic hands this child under the delegation (the rules syntax modders write) is made by its first task and recorded as an assumption for his review
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Simple game rules written as data
**Summary:** Lets content files carry simple rules, like a formula or a condition, so mods can change how numbers are worked out without programming. Rules give the same result on every machine, and a broken one gets an error naming the mod, file and line.
**You'll get:**
- Formulas and conditions in content files, no programming needed
- Clear errors naming the mod, file and line for a broken rule
- The same rule results on Windows, Linux and Mac, checked automatically
- 100,000 rule results worked out in under half a frame

## Why
Design §7.1 gives mods two layers and no script interpreter: C# modules, and rules in data (conditions, effects,
modifiers and formulas) that the engine evaluates deterministically in tier L arithmetic, need no code, are safe
to share and work in multiplayer. Nothing in the repo can read, check or evaluate such a rule today. The epic
fixes the first version's operator set (*Decisions already made*, **Rules**) and splits the work: this child
builds everything that needs no world (the syntax, parsing with pack, file and line, type checking, compiling to
a flat form, a zero-allocation evaluator, rules in def files and their validation errors), and
`m3-rules-world` binds it to stores, applies modifiers and effects, and proves it in a running world. Because the
compiler and evaluator need no `World`, most of this child can start before M1 is fully merged.

## Done when
Item 1 needs nothing in the repo. Items 2 to 8 need only the empty `Economicon.Content` project on `main`, plus
`m1-fixed-math` and `m1-measurement`, which are there. Items 9 to 12 wait on `m3-content-packs` and
`m3-defs-binding` (see *Approach*, step 0, and the blocking rule there) and are worked last.

- [ ] **1. Syntax chosen with evidence.** The first task writes a decision record in progress.md that compares at
      least two real prior-art syntaxes for rules or expressions written by hand inside data files (sources
      opened in this goal), against this project's constraints: written by hand inside JSON def files, exact
      error positions, the fixed operator set, no interpreter, tier L arithmetic. It settles how a formula, a
      condition, a modifier (add or multiply on a registered value, optionally gated by a condition) and an
      effect (set or add on a registered value, optionally gated by a condition) are written in a def; how a
      modder writes a `Fixed64` literal and a `long` literal (and so how an integer literal is typed); whether
      `and` and `or` evaluate both sides or stop early; and what `/` does on `long` (rounding, sign). The choice
      is recorded in questions.md as an assumption under the 2026-12-09 delegation and listed in the summary for
      the owner.
- [ ] **2. Parsing.** A public entry point in `Economicon.Content` takes rule text and the source position it
      came from (pack, file, line, and where in the line the rule starts) and returns either a syntax tree or
      one syntax error, the first in the rule, never a follow-on. Tests: every operator in the epic's set, unary
      minus, parentheses, `true`/`false`, integer literals, function calls and references; a table of
      expressions and their expected grouping covers every precedence level and associativity. One test per
      syntax error kind (at least: a character the syntax forbids, an unexpected end, an unbalanced
      parenthesis, a missing operand, a malformed number, an integer literal out of range), each asserting the
      exact pack, file, line and position within the line. Rule text is untrusted input (design §8): a rule over
      the length limit or nested deeper than the depth limit is an error naming the limit, never a stack
      overflow (a test reaches each limit), and a fuzz test feeding at least 100,000 generated and mutated rule
      texts gets an error or a tree every time, with no other exception and no hang.
- [ ] **3. Type checking.** Values are `Fixed64`, `long` and `bool`, with no implicit mixing. Functions are
      exactly the `DMath` overloads on `main` for the epic's list (`Abs`, `Sign`, `Min`, `Max`, `Clamp` for
      `long` and `Fixed64`; `Floor`, `Ceiling`, `Round`, `Truncate` from `Fixed64` to `long`; `Sqrt`, `Exp`,
      `Log`, `Pow` on `Fixed64`) with their shipped argument and result types (`Sign`'s `int` is read as `long`).
      References resolve against a value catalogue the caller supplies (name, type, readable, writable, and
      which of add and multiply it accepts), a public type in `Economicon.Content`, filled by a test double in
      this child. One test per type error kind (at least: operands of different types, an operator on a type it
      does not take, a function given the wrong number or types of arguments, an unknown function, an unknown
      name, a condition that is not `bool`, a formula whose type differs from what its target expects, an effect
      on a value not registered as writable, a reference to a value not registered as readable, a modifier kind
      the value does not accept), each naming the position and the types or names involved. A rule outside the
      epic's operator set is a type or syntax error, never accepted.
- [ ] **4. Compiling and evaluating.** A checked rule compiles to an immutable flat form; formulas and conditions
      evaluate through the value-access interface (defined here, agents choose its form; `m3-rules-world` binds
      it). Results are bit-identical to the same computation written directly with `Fixed64`'s operators and
      `DMath` (for `long`: `+`, `-`, `*` as `DMath.Add`, `DMath.Subtract`, `DMath.Multiply`, unary minus as
      `DMath.Subtract` from 0, and `/` as item 1 settles): one test per operator and function, and a generated
      set of at least 10,000 expressions compared with a test-only reference evaluator that walks the syntax
      tree and calls those members. After warm-up, evaluating allocates exactly 0 bytes (checked with
      `Economicon.Testing`'s `Allocation.Measure` at a small size). A compiled rule holds no mutable state: the
      same 10,000 evaluations from 8 threads at once give the results of one thread.
- [ ] **5. Failures abandon the evaluation.** Overflow in any operator or function (`long` and `Fixed64`, unary
      minus of the lowest value and `long` division of the lowest value by -1 included), division by zero
      (`Fixed64` and `long`, and `Pow` of zero to a negative exponent) and a function given a value it does not
      accept (`Sqrt` of a negative number, `Log` of zero or a negative number, `Pow` of a negative base, `Clamp`
      with its minimum above its maximum) never wrap and never let an exception out of the evaluator: the
      evaluation is abandoned and the caller gets a failure that names the operation and the rule's source
      position. One test per operation that can fail. The same failure comes out on every run and at every
      thread count. After warm-up, a failing evaluation also allocates exactly 0 bytes (design §9: nothing
      allocates per tick; a rule may fail every tick), checked with `Allocation.Measure`; the cost of a failing
      evaluation against a succeeding one is measured and recorded in progress.md.
- [ ] **6. Same bits everywhere.** A test folds into one fingerprint, compared with a constant in the test, the
      results and failure kinds of the generated expressions of item 4 (edges included: values at the ends of
      `long` and `Fixed64`, zero divisors, results one step past the range). CI runs it on Windows x64, Linux
      x64 and macOS ARM64, all green with the same constant. The NativeAOT job evaluates the same expressions in
      a NativeAOT-published binary (agents choose the host: a bench scenario's produced value or an `econ`
      output) and fails unless it gets the same constant. progress.md shows the test turning red when one
      operator's result is changed by one bit. No `float`, `double`, `decimal`, `System.Math` or runtime code
      generation (`System.Reflection.Emit`, `System.Linq.Expressions`) is in the rules code (`git grep` in the
      summary shows it).
- [ ] **7. Benchmark.** `econ bench` has the `rules-load` scenario in *Performance*; on the owner's PC in Release
      it exits 0 within its budget at exactly 0 bytes and has a committed baseline for that PC. The numbers are
      in progress.md.
- [ ] **8. A compiled rule can be printed.** A public call returns a compiled rule's flat form as text and JSON,
      each step next to the source position it came from (pack, file, line, position in the line); a test
      checks the printed form of a fixed rule.
- [ ] **9. Rules in def files** (waits on `m3-content-packs` and `m3-defs-binding`). The public def-type
      registry gains a rule field kind (formula, condition, modifier, effect); a rule in a def file is parsed
      at the line of its value in that file, so every error of items 2 and 3 carries the pack, file and line
      of the def file and the def's `pack:name`. A rule may refer to a field of the def that carries it; the
      reference is type-checked against that def type (an unknown field, or a field whose type is not
      `Fixed64`, `long` or `bool` or differs from what the rule needs, is a type error naming the field and the
      def). Literals with a fraction are converted by `m3-defs-binding`'s exact decimal parser, with a test that
      `0.1` gives the same bits as that parser gives for a def field. The content load call takes the value
      catalogue from its caller; until `m3-rules-world` fills it from modules, `econ content validate` passes
      an empty one. Compiling happens at load; the compiled rules are immutable and held with the loaded
      content.
- [ ] **10. Precise errors** (waits on `m3-content-packs` and `m3-defs-binding`). Rules are validation stage (d)
      of the epic's **Precise errors** item and run only when the earlier stages found no fault. For each rule
      fault kind (a syntax error and a type error), a test pack set seeded with exactly that one fault makes
      `econ content validate --json` exit 1 and report it exactly once, at its line, with pack, file, line and
      the def IDs involved, and nothing else. One pack set with both kinds, one per file, reports both in one
      run. The same packs without the faults exit 0 with no errors. Errors that need a value catalogue
      (unknown, unreadable or unwritable values, wrong modifier kind) are tested through the public load call
      with a test catalogue and carry the same pack, file, line and IDs.
- [ ] **11. A mod's rule** (waits on `m3-content-packs` and `m3-defs-binding`). A rule written in a mod pack
      loaded after the sample base pack compiles and evaluates through the same path as a rule in the base
      pack, with no engine file, test helper or base-pack file naming the mod; a broken rule in that mod fails
      validation with the mod's pack, file and line. If `m3-inheritance-patching`'s sample data mod is on `main`
      when this task runs, the rule goes in it; otherwise it goes in a mod pack of this child's tests that
      declares a dependency on the sample base pack and only adds defs, and progress.md says so
      (`m3-rules-world` proves rules in the sample data mod either way).
- [ ] **12. Visible from the CLI** (waits on `m3-content-packs` and `m3-defs-binding`). An `econ content`
      option (agents choose its shape) prints, as `--json`, the compiled rules of the loaded packs by def
      `pack:name` and field, each next to its source position, with a total and paging so output is bounded; a
      test checks it on a fixed pack set. Rule errors appear in `econ content validate --json` with pack, file,
      line, stage and the IDs involved.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job.

## Scope
**In:**
- The syntax decision record and assumption (item 1).
- In `Economicon.Content`: the parser with source positions, limits and fuzz test; the type checker over the
  epic's operator set and the shipped `DMath` overloads; the value catalogue and value-access interfaces (public,
  declared); the flat compiled form and its printer; the zero-allocation evaluator for formulas and conditions;
  abandoning an evaluation on overflow, division by zero and domain errors, also without allocating.
- Parsing and type checking of modifier and effect entries (their targets, kinds and gating conditions) against
  the value catalogue, so every invalid rule is caught at load in this child.
- The cross-machine fingerprint test (three OS jobs and the NativeAOT job), the allocation tests, the 8-thread
  test.
- The `rules-load` bench scenario and its baseline for the owner's PC.
- After `m3-content-packs` and `m3-defs-binding` reach `main`: the rule field kind in the def-type registry,
  references to fields of the carrying def, fractional literals through the exact decimal parser, validation
  stage (d) in `econ content validate`, the mod's rule, the CLI print.

**Out:**
- Binding the value-access interface to stores and a system's context, modules registering readable and
  writable values through `IModule` (and so filling the catalogue `econ content validate` uses), combining
  modifiers (add, multiply, fixed order), applying set and add effects within declared writes, conditions gating
  them at run time, logging run-time failures with tick and system, the `modifier-load` bench, the world proof
  and the cross-OS hash trail (`m3-rules-world`).
- Any operator, function, type or effect kind beyond the epic's set (design risk 4; needs a consumer and an
  owner-approved goal). No `%`, no strings, no lists, no conversion from `long` to `Fixed64`, no user-defined
  functions or variables.
- Per-entity variables for data-only mods (epic, *Decisions already made*).
- Rules that define their own triggers or systems; rules with a tick interval.
- The exact decimal-text parser for `Fixed64` and `long` (`m3-defs-binding` builds it; this child uses it for
  literals with a fraction, see *Approach*).
- The sample data mod itself (`m3-inheritance-patching`), schema export of rule fields
  (`m3-schema-session-checks`), rules in the content fingerprint (`m3-fingerprint` hashes resolved content,
  rule text included).
- Hot reload of rules (`m3-hot-reload`).
- Any real game content, names or balance; any change to `tradegame-game`.

## Decisions already made
- **No script interpreter; rules in data, compiled at load, evaluated in tier L** (design §7.1, epic). The
  rules code is tier L: integer arithmetic only, overflow never wraps.
- **The first version's set is fixed by the epic:** value types `Fixed64`, `long`, `bool` with no implicit
  mixing; number and `true`/`false` literals; `+`, `-` (also unary), `*`, `/`; `<`, `<=`, `>`, `>=`, `==`, `!=`;
  `and`, `or`, `not`; the owner-approved `DMath` functions; references to fields of the carrying def and to
  registered readable values; modifiers (add, multiply) on registered values, conditions gating modifiers and
  effects, set and add effects on registered writable values.
- **`long` arithmetic never wraps either:** `+`, `-`, `*` give exactly what `DMath.Add`, `DMath.Subtract` and
  `DMath.Multiply` give and fail where they throw; unary minus and division fail on the lowest value where the
  result does not fit.
- **A rule that fails at run time never wraps and never crashes the world:** the evaluation is abandoned the
  same way on every peer, and the evaluating system decides what follows (epic). This child delivers the
  abandoned evaluation and its named failure, with no allocation (design §9); `m3-rules-world` logs it.
- **Where rules live:** parsing, type checking, compiling and evaluating are in `Economicon.Content`, against an
  abstract value-access interface defined there; `Economicon.Sim` binds it (epic). The compiler and evaluator
  need no world.
- **Literal numbers are exact.** A literal with a fraction is converted through `m3-defs-binding`'s exact
  decimal parser, never through `double`, and a decimal `Fixed64` cannot hold exactly rounds by the owner's
  2026-12-07 rule (nearest, ties to even); only a malformed or out-of-range number is an error (epic).
- **Every rule error names the pack, file and line** (design §7, epic), and validation reports every fault of a
  stage without follow-on errors.
- **Packs are untrusted input** (design §8): rule text has length and depth limits and a fuzz test.
- **Use what shipped:** `Fixed64`, `DMath` and their names and signatures as they are on `main` (`Floor`,
  `Ceiling`, `Round` and `Truncate` return `long`; `Sign` returns `int`; failures are thrown as
  `OverflowException`, `DivideByZeroException` and `ArgumentOutOfRangeException`). The evaluator may not rely on
  catching those on a path that must not allocate: it needs the smallest public, declared addition in
  `Economicon.Core` that reports the same failures without throwing (for example non-throwing forms of the
  operators and functions the rules use, returning exactly the same bits on success), recorded in progress.md.
  This grant covers that addition and nothing else in Core.
- **No new package** (epic: M3 adds no package line). No runtime code generation (NativeAOT, principle 8).
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence for
  trade-offs, never copied.

## Approach
0. **Start, dependencies and blocking.** M1 on `main`: `m1-fixed-math` and `m1-measurement`, both there; when
   `m1-determinism-analyzers` lands, merge it and fix what it finds. M2: none. M3: the empty
   `Economicon.Content` project (the epic's *Parallel lanes* puts it on `main` first) for every code task;
   `m3-content-packs` and `m3-defs-binding` for tasks 7 and 8 below. Task 1 needs nothing and starts at once. A
   task that needs other work merges `origin/main` first; if that work is not on `main` yet, the task is marked
   blocked with the reason "waits on the empty `Economicon.Content` project reaching main", "waits on
   `m3-content-packs` reaching main" or "waits on `m3-defs-binding` reaching main" (not an owner question), and
   the orchestrating session restarts the autopilot when it lands. Until `m3-defs-binding`'s exact decimal
   parser is on `main`, the parser recognises fractional literals and the tests of items 2 to 7 use integer
   literals and values built in C#; converting fractional literals is task 7's.
1. Syntax research and decision record (item 1).
2. Speed spike: a hand-built flat form of the `rules-load` shape, timed against the budget, including one
   non-throwing failure check, before the compiler is built, so a form that cannot meet about 30 ns per
   formula-and-condition pair is found on day one. The scenario skeleton it uses becomes the bench of task 6.
3. Parser with limits and the fuzz test (item 2), test-first.
4. Type checker with the value catalogue (item 3), test-first.
5. Compiler, evaluator and printer (items 4, 8); the fingerprint test lands with the first evaluated operator
   and grows with each.
6. Failures and the Core addition (item 5), the 8-thread test, the NativeAOT fingerprint check (item 6), the
   bench and its baseline (item 7).
7. Rules in def files and stage (d) errors (items 9, 10).
8. The mod's rule and the CLI print (items 11, 12).

Rejected: an embedded interpreter (design §7.1); compiling rules to IL or expression trees (no runtime code
generation under NativeAOT, and a second engine to make deterministic); evaluating the syntax tree directly in
the tick path (allocation and pointer chasing; kept only as the test reference); catching Core's exceptions on
the failure path (allocates every time a rule fails, design §9); waiting for the content children before
starting (the compiler needs no packs).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, one thread, exactly 0 bytes per
tick after warm-up.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `rules-load`: 100,000 evaluations per tick of a 16-node formula and a 4-term condition, 1 thread | median ≤ 3 ms, 0 bytes | provisional (epic) |

The formula and condition are synthetic, with no game meaning, and use operators, function calls, literals and
references read through a test implementation of the value-access interface; the scenario folds the results so
none is skipped. Provisional budgets follow the epic's rule: agents may tighten one from their measurements,
never loosen it. One that cannot be met is parked as a question with the measurements, and tasks that do not
depend on it go on. Parsing, type checking and compiling run at load, in the background, so they may allocate
and have no budget here (they count in `m3-defs-binding`'s and later children's load scenarios). Developer loop:
no new limit; the fuzz test and the 10,000-expression comparison go in the slow tier if they exceed the fast
tier's limit. The summary states the full gate's time before and after.

## Moddability
Rules are the way a data-only mod changes how numbers are worked out. A rule in a mod pack is parsed, checked,
compiled and evaluated through exactly the path a base-pack rule uses; nothing knows which pack a rule came from
except its error positions. The value catalogue and value-access interfaces are public types in
`Economicon.Content`, so a C# module (today `testmods/TestMod`, from M6 a loaded mod) describes the values rules
may read and write exactly as the engine does (registering them through `IModule` is `m3-rules-world`'s). The rule
field kind is part of the public def-type registry, so a module's own def type can carry rules. No hooks,
callbacks or options for modders beyond these. Proof: item 11.

## Visibility
Every rule error carries pack, file, line, the position in the line, the stage and the IDs involved (items 2, 3,
10). A compiled rule prints next to its source position through a public call (item 8) and through
`econ content ... --json`, bounded with a total and paging (item 12). A failed evaluation names the operation and
the source position (item 5); logging it with tick and system is `m3-rules-world`'s.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the parser's technique; the length and depth limits; the
literal typing rule; whether `and` and `or` stop early (fixed, documented, and the same everywhere); `long`
division semantics; the flat compiled form and the evaluator's design; the value catalogue's and value-access
interface's form (kept minimal; `m3-rules-world` may change it when it binds it); the form of the non-throwing
Core addition and how a failure is reported without allocating; how positions are counted inside a JSON string
with escapes (the reported position must point at the faulty character); the NativeAOT host for the fingerprint
check; the CLI option and output shapes; the synthetic `rules-load` formula; how the fingerprint's expressions
are generated; internal naming, namespaces, file layout, public member names, exception and error types.
**Decided by agents under the 2026-12-09 delegation, recorded as assumptions in questions.md and listed in the
summary for the owner's review after the fact:** the rules syntax modders write (item 1; cheap to change until
game content is written in it).
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package; any process
file; anything that weakens a check (including a failing evaluation that allocates); any departure from the
design or the epic; any growth of the rules layer beyond the epic's set (another operator, function, type or
effect kind); any game-design or creative content.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the parser, type checker, compiler and evaluator entry points, the value
  catalogue and value-access interfaces, the rule field kind, the printer, and the non-throwing `Economicon.Core`
  addition the evaluator needs
- `.github/workflows/ci.yml`: the rules fingerprint check in the NativeAOT job

## Risks and unknowns
- **Speed of an interpreted flat form.** 3 ms for 100,000 evaluations is about 30 ns for some 20 nodes, roughly
  1.5 ns a node, with every operation overflow-checked. Runtime code generation is not available under NativeAOT.
  The spike in *Approach* step 2 measures it before the compiler is built.
- **Exceptions on the failure path.** `Fixed64` and `DMath` signal overflow, division by zero and bad arguments by
  throwing; catching allocates and is slow, and a rule that fails every tick would allocate every tick. Hence the
  non-throwing Core addition; it must give exactly the bits the throwing forms give, which the fingerprint test
  and item 4's comparison check. If a function's failure cannot be found without throwing at reasonable cost,
  park it with the measurements (weakening the 0-byte rule is the owner's).
- **Untrusted rule text.** Deep nesting can overflow the stack of a recursive parser; the depth limit and fuzz
  test guard it.
- **The rules layer becoming a poor language** (design risk 4): the set is fixed by the epic; anything more is
  the owner's. With no `long`-to-`Fixed64` conversion in the set, some formulas cannot be written; that is a
  consumer's request for its own goal, not this child's.
- **The syntax is the part modders see.** It is chosen first with evidence and recorded for the owner's review;
  changing it later means rewriting every rule written in it, cheap now, costly once game content uses it.
- **Work it waits on.** The `Economicon.Content` project, and for items 9 to 12 `m3-content-packs`,
  `m3-defs-binding` and its exact decimal parser, are not on `main` when this is written; use what they ship,
  not the names guessed here (the def-type registry, the staged validation and the content load call).
- **The value catalogue has no real filler yet.** Until `m3-rules-world` lets modules register values,
  `econ content validate` checks rules against an empty catalogue, so any modifier or effect in a pack fails with
  an unknown-value error there. That is correct behaviour for now; the catalogue checks are proven through the
  public load call with a test catalogue.
- **The value-access interface is defined before its binder.** `m3-rules-world` may find it needs changes; keep
  it small and let that child change it.
- **Shared PC and lanes.** Speed measured while other lanes run is judged as the epic says: a pass stands; a miss
  is re-measured once the PC is quieter before it counts.
- **Context size.** The syntax research and the speed spike are separate tasks from their implementation.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `rules-load` listed with its numbers and baseline.
3. `dotnet run --project src/Economicon.Cli -- content validate <a pack set with a broken rule> --json`: exit 1,
   the error with pack, file and line; without the fault, exit 0.
4. Read in `work/m3-rules-compile/progress.md` and `questions.md`: the syntax decision record and assumption,
   the speed spike's numbers, the failure-path measurement, and the fingerprint turning red on a one-bit change.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
