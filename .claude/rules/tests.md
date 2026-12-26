---
paths:
  - "tests/**"
---

# Tests

Every behavior is driven by a test written first (see the `tdd` skill). Tests are the specification the owner
relies on when agents work unattended, so they must be trustworthy.

**What a good test is**
- It tests observable behavior through the public surface of the unit, not private state or mock interactions.
- It would fail if the behavior broke. Before you finish, name the bug each new test catches; if you can't,
  the test is not pulling its weight.
- One behavior per test, named `Method_Condition_ExpectedResult` (or `Scenario_ExpectedResult` for
  integration tests). Arrange, act, assert, with no logic (loops, branches) in the test body beyond setup.
- Prefer real objects. Use fakes only at true boundaries (file system, network, clock); no mocking frameworks.
- Extend an existing test or `[TestCase]` before adding a near-duplicate test.

**Kinds of tests and when to use them**
- Unit tests for every behavior.
- Property tests (CsCheck) for invariants that must hold for all inputs: conservation, round-trips, ordering.
- Determinism tests for anything that touches simulation state: same seed and commands give the same state
  hash across runs, thread counts, and record/replay.
- Golden (snapshot) tests for serialized formats: compare with a committed `.verified.*` file through our own
  small helper (Verify is not used). A changed `.verified.*` file needs the owner.
- The public API is not a golden test: the build checks each public assembly against its `PublicAPI.*.txt`
  files (`Microsoft.CodeAnalysis.PublicApiAnalyzers`). Changing those files needs the owner too.
- Allocation tests for every per-tick or per-frame path: run it repeatedly after warm-up and assert zero bytes
  allocated (see the performance rule). Exact and fast, so they live in the fast tier.
- Benchmarks (BenchmarkDotNet, and `econ bench` scenarios once it exists) for hot paths, in a separate project,
  never in the test suite. They compare against stored baselines; only the owner re-records a baseline.

**Speed**
- A wait for something that should happen fails the test when it does not. A wait that gives up quietly hides
  the fault and costs its whole patience every time.
- Fast tier (default): every test finishes in under 1 s; the whole fast suite stays in seconds. `check.ps1`
  fails any fast test over 3 s, which leaves room for a busy PC (owner, 2026-12-11).
- Mark anything slower `[Category("Slow")]` (large worlds, long soaks, sweeps). Slow tests run in
  `check.ps1 -Full` and CI, not between TDD steps.
- Keep slow tests few and purposeful; prefer a small world that exercises the same logic.

**Never weaken a test to get green**
- Do not delete, skip (`[Ignore]`, `[Explicit]`), loosen (wider tolerance, weaker matcher), or rewrite an
  existing test's expectation to get green. A failing test is a finding about the code, not about the test;
  if you believe the test is wrong, park the question for the owner.
- A legitimate test change is yours to make: the task changes that behavior, a test is renamed or merged, a
  golden (`.verified.*`) file records an intended change. Say why in the commit message and in one line in
  progress.md. `check.ps1` lists removed, renamed and skipped tests under "Notes for review" (not failures);
  the adversary checks each has a reason and none was catching a real bug.
- Tests must still pass: a skipped or inconclusive test fails `check.ps1`.
- Do not special-case test inputs in production code or detect that code is running under test.
