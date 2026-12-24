---
name: tdd
description: The red-green-refactor cycle every code change follows. Use whenever you add or change behavior in src/, including bug fixes.
---

# Test-driven development

Repeat for each small behavior (minutes, not hours, per cycle):

1. **Red.** Write one test for the next behavior. Run only that test:
   `dotnet test <test project> -m:8 --filter "FullyQualifiedName~<TestName>"`.
   It must fail, and for the right reason (an assertion about the missing behavior, not a typo or a missing
   file). Keep the failure message: it goes in the commit message or progress note. A test that was never seen
   failing is not accepted. For a bug fix, the red test reproduces the bug.
2. **Green.** Write the least production code that makes it pass. No extra cases, parameters or structure
   "while you're there". Never special-case the test's inputs.
3. **Refactor.** With the test green, remove duplication and improve names and structure, in production code
   and tests. Run `pwsh -NoProfile -File scripts/check.ps1` (fast tier, seconds) after refactoring.

Rules:
- Run the narrow test while iterating and the fast check after each cycle. `check.ps1 -Full` runs once
  locally when the goal finishes and on CI on its pull request, not per task.
- If a test is hard to write, the design is usually wrong: make the unit smaller or its dependencies explicit
  rather than reaching for mocks.
- Bugs found later get a red test first, then the fix.
- Never weaken, skip or delete an existing test to get to green (see the tests rule).
