---
name: finish-goal
description: Close out a goal whose tasks all pass - run the adversarial review, fix what it finds, and hand the branch to the owner with a summary. Use when every task in work/<goal>/plan.json passes (the autopilot runs it), or when the owner asks to finish a goal.
argument-hint: <goal-folder-name>
---

# Finish a goal

1. Confirm every task in `work/$ARGUMENTS/plan.json` passes and `pwsh -NoProfile -File scripts/check.ps1` is
   green on `goal/$ARGUMENTS`. Run it in the foreground with the longest timeout, never in the background
   beside a sleep. The full check runs on CI, on the pull request step 6 opens. Run
   `scripts/check.ps1 -Full` here too only when the goal changed what the graphics card draws (workflow doc,
   *Review once per goal*).
2. Rewrite `status.md` first (workflow doc, *Write for the owner*; e.g. `**Now:** In final review before it
   comes to you`), and commit it, so the adversary checks it with the rest. Then run the `adversary` agent on
   the goal, in the foreground, and wait for its report. Give it the goal folder
   name and branch; for round 2, tell it so and give it round 1's findings and the commit round 1 reviewed
   (round 2 only confirms those fixes, with a test that fails when each fix is reverted; it does not sweep
   again). Record the round in progress.md
   as `Adversary round <n>` with its verdict and findings.
3. NOTES never block. Fix the ones that take a minute (an owner-text slip, a misleading comment) in this
   session without another review; list the rest as follow-ups in the summary. For each finding:
   - goal gap, bug or untested behavior that a *Done when* item or the goal's own use depends on: add a task
     to plan.json (acceptance taken from the finding, including its probe test).
   - anything else that is true but that the goal's own use does not reach: a follow-up line in progress.md
     and the summary, not a task (workflow doc, *Keep the goal the size it was approved at*).
   - extensibility or design finding you agree with: same.
   - finding only the owner can settle (workflow doc, *Stop for the owner*): park it as a `Q` entry, with the
     plain fields the work-task skill gives. A technical finding that does not pass that bar is yours to
     decide: record it as an assumption.
   - finding you disagree with: record it and your reasoning in progress.md for the owner.
4. **One round per session, two rounds at most.** Round 1 is the thorough review; round 2 only confirms
   round 1's fixes. If you added
   tasks and progress.md records one round: rewrite
   `status.md` (e.g. `**Now:** Fixing 3 problems the final review found`), commit, push and end the session
   without a summary. Under the autopilot, the next sessions do those tasks with
   `work-task` (fresh context) and then run this skill again. Working with the owner in a
   conversation, do them with the `work-task` procedure and start again from step 1. Do not do the tasks in
   this session: a review session that also builds outgrows its context.
   Go on to step 5 when the adversary says SHIP, when its remaining findings are all recorded disagreements,
   or when this was the second round. After a second round that still found real problems, add no tasks: list
   the findings in the summary and give it the status "needs owner".
5. If CI has already finished on the branch and a job really failed, add a task for it and end the session as
   in step 4 (after round 2: list it in the summary with the status "needs owner"). Do not wait for a run: the
   pull request is not merged until its own is green, and a failure there comes back as a task.
   Then write `work/$ARGUMENTS/summary.md` for the owner. Under its `# ` title (the goal's plain *Name*) it starts
   with the owner layer, in plain words (workflow doc, *Write for the owner*):

   ```
   ## For the owner
   **What changed for you:**
   - <1 to 3 bullets, at most 80 characters each>
   **Before you merge:**
   - <0 to 3 bullets, at most 100 characters each: what he should check or decide by hand>

   ## Details
   ```

   With nothing for him to check by hand, write the `**Before you merge:**` label with no bullets under it.
   Everything after the `## Details` heading is for agents and for the owner's Details screen:
   - what was built, in a few sentences, and how to see it working (commands);
   - the final adversary verdict and any disagreements;
   - every assumption made (the `A` entries in questions.md): the question and what was chosen, one line each,
     so the owner can reverse any of them;
   - the decision records in progress.md, one line each;
   - the noteworthy entries under "Notes for review" in the `check.ps1` output (a suppressed warning, a
     changed setting, CI or golden file, a removed, renamed or skipped test), one line each with its reason
     from progress.md. They go here, not under *Before you merge*, unless the owner must act on one;
   - questions still parked (the `Q` entries without an answer) and follow-ups;
   - the check summary line.
   Never end your turn while a subagent or background command you started is still running: an unattended
   session stops them ten minutes later and their work is lost.
6. Rewrite `status.md` (e.g. `**Now:** Finished; waiting for you to merge`). If goal.md names a *Parent*
   epic, rewrite the epic's `work/<parent>/status.md` too: what just finished and what comes next, without
   counting parts (the board counts them, and a count here goes stale or disagrees with it), e.g.
   `**Now:** Exact numbers and money is finished; random numbers and names are next`. Commit
   (`docs: finish <goal>`), push the branch, and open a pull request against main with the summary as its body:
   `gh pr create --base main --head goal/$ARGUMENTS --title "<the goal's plain Name>" --body-file work/$ARGUMENTS/summary.md`.
   The owner merges; never merge it yourself.
