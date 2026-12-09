---
paths:
  - "**/*.cs"
---

# Code quality: readable by a human, no bloat

The owner reads and maintains this code for years. Write it the way a careful senior engineer would by hand.
The analyzers enforce formatting, naming, dead code and complexity; these rules cover what they cannot.

**Write less**
- Write the smallest code that makes the failing test pass. No speculative features, parameters, options,
  overloads or extension points. Add them when a caller needs them.
- No interface, abstract base, factory or wrapper unless there are already two real implementations or callers
  that need it. Prefer concrete `sealed` types; use a delegate for a single seam.
- Search for an existing helper before writing one (`Grep` the repo, including the engine from a game repo).
  Extend it instead of writing a near-duplicate.
- Delete what you replace. No `Old`, `Legacy`, `V2`, commented-out code, or unused leftovers.
- Stay in the task's scope. Unrelated improvements you notice go in `progress.md` as follow-ups.

**Say what you mean**
- Names are domain words: `Market`, `PriceIndex`, `TickSchedule`. Never `Manager`, `Helper`, `Util`, `Data`,
  `Info`, `Processor`, `Handler` as a vague catch-all.
- One idea per method. If a method needs a comment to separate its parts, split it.
- Comments explain why (a constraint, a source, a trade-off, a non-obvious invariant), never what the next
  line does. A public type gets a one-line summary of its purpose; skip XML docs on members whose names say it.
- No magic numbers in logic: name the constant, and give physical or design constants their unit and source.

**Trust the types**
- Nullable is on. Don't null-check what can't be null; validate only at public API and external-data
  boundaries (files, network, mods), and throw with a message that says what was wrong.
- Never catch `Exception` except at a top-level host boundary, and never swallow one. Don't use exceptions for
  control flow.
- Default to `internal` and `sealed`; `public` is the engine's API and needs a reason. Prefer `readonly struct`
  and `record` for values.

**Performance where it matters**
- In per-tick simulation code: no LINQ, no allocation per tick, no boxing, no `foreach` over unordered
  collections. Elsewhere, clarity wins; optimize only with a benchmark showing the need.

**Never game the gates**
- Never add `#pragma warning disable`, `[SuppressMessage]`, or edit analyzer settings to get green. Fix the
  code. If a rule is wrong for a case, park the question for the owner.
- A settings change the work genuinely needs is yours to make (e.g. an analyzer project must call
  `ConfigureGeneratedCodeAnalysis`, a netstandard2.0 project cannot be AOT-compatible): make it as narrow as
  you can and give a one-line reason in progress.md. `check.ps1` lists it under "Notes for review"; a note is
  not a failure, and the adversary checks each one has a reason and hides nothing.
