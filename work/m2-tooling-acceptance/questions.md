# Questions for the owner

None parked. Every dependency of this goal is on `main`, and the planning decisions (matrix split, task
order) are recorded in progress.md.

## A1 (T2, 2026-12-17): The new end-to-end picture test runs on every check, not only the slow ones

**Question:** The combined-path test T2 added covers four goals' work at once. Should it run on every check,
or only in the slow set that runs when a goal finishes?

**Options:** Putting it in the slow set matches the task's own wording for an "integration test" and keeps
the quick check a few hundred milliseconds shorter. Keeping it in the quick check means it runs on every
commit, so a break in the shared path is caught the moment it happens; the repo's rule for the slow set is a
time bracket (over one second), and these two tests take 225 ms and 87 ms together with the rest.

**Chosen:** Kept in the quick check, because the rule is about how long a test takes, not whether it is an
integration test, and this is the only test that crosses all four pieces of work.

**To change it later:** one line on the test class, and the check at the end of a goal becomes the only place
it runs.
