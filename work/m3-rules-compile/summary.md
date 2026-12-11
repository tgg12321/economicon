# Simple game rules written as data

## For the owner
**What changed for you:**
- Content files can carry rules, so mods change numbers without programming
- A broken rule gives an error naming the mod, the file and the line
- The same results on every machine, 100,000 rules in under half a frame

**Before you merge:**
- Check the way rules are written suits you; it is cheap to change until content uses it
- A broken rule is caught on load, but is not yet visible from a command line; a later goal adds that
- You may want the rules speed record taken again; ordinary runs are 15 to 25 per cent slower

## Details

### What was built

`Economicon.Content` gained the whole rules layer that needs no world: a scanner and parser that turn one
line of rule text plus where it came from into a syntax tree or the first syntax error in it (pack, file,
line and the column inside the line, counted through JSON escapes so it points at the faulty character); a
type checker over `Fixed64`, `long` and `bool` with no implicit mixing, the epic's operator set and exactly
the shipped `DMath` overloads, resolving references against a public `RuleValueCatalogue`; a compiler to an
immutable flat form; and a batch evaluator (`RuleBatch`) that evaluates a rule one operation at a time over
many rows, allocating exactly 0 bytes after warm-up and holding no mutable state (the same 10,000
evaluations from 8 threads give one thread's results). A failing row - overflow, division by zero, a domain
error - is abandoned with a named failure and its source position, at 0 bytes, through 11 new non-throwing
forms in `Economicon.Core` that return the throwing forms' bits on success. A compiled rule prints as text
and JSON with each step beside its source position. In the def layer, the def-type registry has a rule field
kind (five kinds), a rule may read its own def's fields, fractional literals go through `m3-defs-binding`'s
exact decimal parser, and rules are validation stage (d) of `econ content validate`. A rule in a mod pack
loaded after the sample base pack compiles and evaluates through exactly the base pack's path.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run --project src/Economicon.Cli -- rules samples --json
dotnet run --project src/Economicon.Cli -- content rules <pack set> --json
dotnet run --project src/Economicon.Cli -- content validate <pack set> --json
```

`bench engine --json` exits 0 with `rules-load` at 0 bytes and 0 hitches. `rules samples --json` prints
`{"samples":10000,"rows":82912,"rowsThatFail":23133,"fingerprint":"0x73AC6E0BC80181A4"}` - the constant the
tests, the three OS CI jobs and the NativeAOT binary all reproduce (it was `0x6B7EAA2172098DAB` over 82800 rows
until the owner's 2026-12-10 reversal of A5 added `//`; progress.md, the division addendum). `content rules` lists a pack set's
compiled rules by def and field with `--skip`/`--limit` paging; note that both `content` verbs need the def
types in-process, so on a real command line they print `"defsChecked":false` until a goal (M6) gives the
verb a way to load def types from a pack - the broken-rule check of goal.md's step 3 is proved in
`ContentValidateRulesTests` and `ModRuleTests` instead.

### Adversary verdict

**Round 1 (2026-12-10): FIX FIRST**, one blocking finding - `RuleBatch.cs:60`, the line that hands a closing
guard's rows back to the guard around it, had no test; the shipped code was correct. That became T10, a
test-only change.

**Round 2 (2026-12-10): SHIP**, no findings. The mutation now fails exactly one test out of 902, and a second
independent mutation of the same line fails it too, so the test is a real guard. Two non-blocking notes
became follow-ups 29 and 30.

**Nothing was disagreed with and no question is parked for you.**

### Assumptions (questions.md), any of which you may reverse

| | What was chosen |
|---|---|
| A1 | Proof that needs the owner's PC, the build server or the game repo is recorded output |
| A2 | The speed trial is throwaway code, and the speed baseline is recorded once, at the end |
| A3 | Until content files could carry rules, tests built them in code and fractions waited |
| A4 | Rules are short formulas in plain text, such as `base * 1.5 + 2`, typed into content files |
| A5 | Dividing whole numbers drops the remainder (`7 / 2` is 3, `-7 / 2` is -3) - reversed by you 2026-12-10: `/` gives 3.5, `//` gives 3 and -4 |
| A6 | Rules are worked out for many rows at a time, a step at a time, not row by row |
| A7 | A rule may be up to 1,024 characters long and nest up to 32 levels deep |
| A8 | A minus sign before a number is part of the number, with or without a space |
| A9 | A rule with several separate mistakes gets an error for each one, in one go |
| A10 | A value allows nothing until its module says so: read, change, add to, multiply |
| A11 | A rule reads a value by its place in the list of values the game registered |
| A12 | Adding, comparing and the like are one operation for both kinds of number |
| A13 | The 10,000 rules that prove results match everywhere are built once, in one place |
| A14 | The engine's maths gained 11 versions that report a failure instead of stopping |
| A15 | A rule that cannot be worked out for a row skips that row only and says why |
| A16 | The speed check's formula reads its three fixed numbers as values, not as written numbers |
| A17 | A new command prints one check number for the rule maths, the same from every build |
| A18 | The rules speed check must finish in 2.9 ms, a little tighter than the 3 asked for |
| A19 | A content file says what a rule gives by which kind of rule field it is written in |
| A20 | A rule reading one of its own def's numbers has that number baked in when it compiles |
| A21 | A mistake in a rule points at the character itself, even past a written-out character |
| A22 | A modifier says `add` or `multiply` exactly, in lower case |

The ones most likely to be worth reversing, in order: A4 (the syntax, made under the 2026-12-09 delegation
and the one promised back for review), A5, A19, A7, A10, A22, A18. The rest are internal.

### Decision records in progress.md

| Task | Decision |
|---|---|
| T1 | The syntax modders write rules in (prior art compared, sources opened in the goal) |
| T2 | The flat compiled form and its evaluator (column-at-a-time over rows) |
| T3 | The parser's technique (hand-written precedence climbing) |
| T4 | How the checker walks a tree; what a checked rule is |
| T5 | The value-access interface; one loop per operation, written once; where the generated rules live |
| T6 | The non-throwing forms in Core; how the evaluator reports a failure without allocating |
| T7 | The NativeAOT host of the fingerprint check; what `rules-load` evaluates and what it may cost |
| T8 | How a position inside a JSON string is counted; how a def field's value reaches the evaluator |
| T9 | The shape of the CLI option that prints compiled rules; what a rule's file is called in the JSON |
| T10 | None - the test was the adversary's own probe |

### Notes for review, with their reasons

The full check lists three, the same ones at every green step. Each is a file goal.md names under *Owner
files this goal may change*, and none is a suppression, a loosened budget or a removed, renamed or skipped
test.

| File | Why |
|---|---|
| `.github/workflows/ci.yml` | The NativeAOT job compares the rules fingerprint from the native binary (item 6) |
| `src/Economicon.Content/PublicAPI.Unshipped.txt` | Declares the parser, checker, compiler, evaluator, catalogue, value-access interface, printer and rule field kind |
| `src/Economicon.Core/PublicAPI.Unshipped.txt` | Declares the 11 non-throwing maths forms the evaluator needs (goal.md's grant) |

### Parked questions

None.

### Follow-ups (none of them a task of this goal)

1. A long rule cannot be wrapped over several lines of its file.
2. Nested def fields (`self.a.b`) are not in the set, and a field of a nested record cannot be named.
3. A rule inside a nested record of a def type is refused at registration rather than compiled.
4. A rule's error has no one-line text form of its own (`pack file:line:column: message`).
5. The type checker is not run over the parser's fuzz texts.
6. A caller whose rows are scattered must gather them into columns first - `m3-rules-world`'s.
7. A one-row-at-a-time evaluate path, should a consumer ever need many scattered single evaluations.
8. Why the `Fixed64` divide costs about 7 ns a row in a loop.
9. `FailureOf` trusts that a number came from the same rule.
10. `Fixed64` has no `TryAdd`, `TrySubtract` or negate of its own: the rules do not need them.
11. `econ info --json` does not list `Economicon.Content` among the engine's assemblies.
12. `EngineSuite.cs` is at 399 of its 400 lines, so the next scenario needs it split.
13. `rules-load`'s fold is a sum, so it does not show the order ticks ran in.
14. T3's two fuzz tests are close to the fast tier's one second on a slow machine.
15. A modifier whose kind is a word nobody recognises reports that fault alone, its value unchecked.
16. A condition with a guarded division costs about half as much again as one without.
17. `RuleFunctions` relies on every overload of a function name being one operation.
18. The two GPU-timing fast tests of `m4-gpu-spike` sit at the one-second limit on a busy PC.
19. `tmp/t2/` to `tmp/t7/` are left in place, git-ignored, and can be deleted at any time.
20. `engine:rules-load`'s committed baseline (median 1,536,600 ns) came from an unusually quiet pass; quiet
    review runs gave 1.766, 1.912 and 2.118 ms, so ordinary runs print `againstTheBaseline` lines although
    the 2.9 ms budget passes with 0 bytes, 0 hitches and the same fold. Only the owner may re-record it.
21. `DefRules.ReportFound`'s sort survives being replaced by a reverse: presentation order only.
22. `DefRules.Of`'s `faults.Count > 0` arm is dead code, because `ContentLoad.Of` already drops the rules.
23. `RuleBatch.Unary` and `RuleBatch.Binary` fall through in their `default` arms, so an operation left out
    of a switch later becomes a different operation instead of failing loudly.
24. One new operator or function touches eight places plus the samples fingerprint written twice.
25. A single 1,024-character rule of distinct constants needs roughly 700 KB of caller scratch; nothing caps
    it and the caller allocates it.
26. `IRuleValues.Column` forces a contiguous run of rows, so `m3-rules-world` must compact indices for a
    modifier over a filtered set (this sharpens follow-up 6).
27. `econ content rules` and `econ content validate` print nothing about rules on a real command line until a
    goal gives the verb a way to load def types (M6); tested on purpose, and the *Before you merge* line
    above.
28. An unrelated goal's test, `Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory`, has
    an allocation bound (4,948 B) tight enough that a rare random seed overshoots it by about 1 per cent on
    macOS; it failed once in review and passed at the head. Only the owner may widen a budget.
29. A `Guard(0)` mutation of `RuleBatch.cs:60` survives the whole suite: the two-deep test pins whether rows
    are handed back, not which enclosing guard they return to. A three-deep probe that closes it is written
    out in progress.md; nothing in the repo writes that shape.
30. The depth-0 guard reset has no named test of its own - it is caught only by the generated-samples tests.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree at `162e852`: `[ok] build 29.9s`,
`[ok] tests (all) 290.0s`, `[ok] guard scan 4.3s`, **GREEN in 324.2s**, exit 0, the three notes above. The
adversary's own clean worktree at the same commit: `GREEN in 318.7s`. CI run **48540858409** at `162e852`:
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`
all success. `../tradegame-game` built against this worktree: `GREEN in 8.2s` with no file in that repo
changed. The full check took 140.5 s before this goal's code and 324.2 s now; most of the difference is the
seven other goals merged from `main` in between, not this one.
