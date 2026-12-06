# Questions for the owner

## A1 (plan, 2026-12-05): assumed
**Question:** goal.md asks for a fast-tier test that shows zero bytes per tick of `diag-load` after its warm-up
ticks. The scenario is 10,000 ticks after 100 warm-up ticks, and a fast test must finish in 1 s in a Debug
build. How many ticks does the fast-tier test run?
**Options:** (a) The fast-tier test runs the full per-tick shape (1,000 zones, 1,000 metric values across 100
series, 100 log lines) for 100 warm-up ticks and then as many measured ticks as fit the 1 s limit, and the
benchmark's full 10,000-tick run also reports bytes allocated, which must be zero. (b) All 10,000 ticks in the
fast tier: at the budgeted 200 µs a tick that is 2 s in Release and more in Debug, over the limit `check.ps1`
enforces. (c) Only in the slow tier: goal.md says fast tier. No measurement yet; the tick count is set in T7
from what a Debug tick costs.
**Chosen:** (a), in T7 and T8. Allocation per tick is exact and does not depend on how many ticks are run;
anything that only shows up late (a buffer that grows) is caught by the benchmark's full run.
**To change it later:** One constant in the fast-tier test, or its category.

## A2 (plan, 2026-12-05): assumed
**Question:** Four things in *Done when* cannot be proven by a test in the suite: the benchmark's numbers on the
owner's PC, `tradegame-game`'s gate (a sibling repo CI does not have), CI green on the goal branch, and the 6 s
fast gate. What counts as proof?
**Options:** (a) Run the goal's commands and record their output, the machine and the CI run URL in
progress.md (T6, T8, T14, T15), as `m0-build-guarantees` did (its A2). (b) Tests that reach into the sibling
repo, call GitHub or assert times on any machine: they fail on CI runners and for anyone without that
checkout, and a time asserted on a shared runner flakes.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A3 (plan, 2026-12-05): assumed
**Question:** goal.md asks for the research spike and the implementation of each mechanism as separate tasks.
What does a spike leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed (T3 may add the chosen package's one version line to
`quality/Packages.props`, which goal.md grants). (b) Commit the prototypes as benchmarks or tests: code nobody
asked for, kept green from then on, and each mechanism's own allocation test and the `diag-load` benchmark
replace them within a few tasks.
**Chosen:** (a). The numbers that last come from T4 to T8.
**To change it later:** Nothing to redo; a prototype can be re-created from its record.

## Q1 (T3, 2026-12-05)
**Question:** A log method written by the logging package's source generator cannot hand a parameter to any
sink without allocating. goal.md decides "source-generated log methods" (design section 9: "so no
allocation") and asks for zero bytes per log call and per `diag-load` tick. For a message with parameters
the two cannot both hold. Which gives way?
**Context:** Measured in T3 (progress.md, *T3*, the table "Bytes allocated per log call"): a generated method
with an integer and a string costs 80 bytes a call when the sink calls the formatter (the message string) and
64 when it reads the values as key-value pairs (two boxes), the same in Debug, Release and NativeAOT; a
generated method without parameters costs 0; a typed call that writes the values straight into the sink's
buffer costs 0 for both and takes the same time (6 µs per 100 lines). The cause is in the package, not in
the sink: the generated method passes `ILogger.Log` a private struct (`LogValues<int, string>`,
`LoggerMessage.cs:552` in `release/10.0`) whose only ways out are `ToString()` (a new string,
`LogValuesFormatter.cs:195`) and an indexer that returns each value as `object` (`LoggerMessage.cs:567`); the
generated code is in `tmp/t3/sources/generated-LoggerMessage.g.cs:20`. The docs' "eliminates boxing" is true
at the call site only. In `diag-load` with 50 parameterised lines a tick that is 4 KB a tick and a gen0
collection about every 10,000 ticks. Blocked: T6 (its allocation test for a message with an integer and a
string) and T7 (zero bytes per tick with parameterised lines); T8 and T11 to T15 depend on them. T4, T5, T9
and T10 do not and go on.
**Options:**
1. **(recommended) The engine's logger offers typed log calls beside `ILogger`.** The sink's loggers
   implement `ILogger`, so the package's generated methods and any library work through it: free without
   parameters, one string per call with them. For messages with parameters on a tick path, engine and mod
   code call a typed method on the same logger (a template and its values, written straight into the line;
   the exact shape is T6's). Zero bytes in Debug, Release and NativeAOT, the same line bytes, about 60 lines
   in the prototype. The allocation tests then cover a generated method without parameters and a typed call
   with an integer and a string, and `diag-load` uses both. Cost: two ways to log, and a mod author has to
   know which one a hot path needs; design section 9's sentence and this goal's "source-generated log
   methods" would be read as "the logging API, generated methods where they are free". A generator of our
   own (M1, `Economicon.Analyzers`) can later write the typed calls from attributed partial methods, so call
   sites become generated again without the sink changing.
2. **Write that generator now**, in this goal: attributed partial methods that compile to the typed call.
   Keeps "source-generated" to the letter. It brings the generator project forward from M1 (out of scope
   here), is several hundred lines with its tests, and needs a boundary on parameter types.
3. **Adopt ZLogger** (2.6.2, MIT): its own generator and interpolated-string calls avoid the boxing. It
   depends on `Microsoft.Extensions.Logging`, `System.IO.Hashing`, `System.Threading.Channels` and
   `Utf8StringInterpolation`, brings its own writer pipeline where design section 9 says "our own sinks", and
   was not measured here (whether it reaches zero bytes in a Debug build, and under NativeAOT, is unknown).
4. **Accept the allocation** for generated methods with parameters: 80 bytes a call here. The *Done when*
   item and the allocation test would say "zero bytes for a message without parameters", and `diag-load`
   would allocate 4 KB a tick, against the performance rule (nothing allocates per tick).
5. **No parameters on tick paths:** only fixed messages there. Zero bytes, but a line can then not say
   which entity or how much.
**Answer:** _(owner)_
