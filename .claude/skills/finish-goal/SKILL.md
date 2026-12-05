---
name: finish-goal
description: Close out a goal whose tasks all pass - run the adversarial review, fix what it finds, and hand the branch to the owner with a summary. Use when every task in work/<goal>/plan.json passes (the autopilot runs it), or when the owner asks to finish a goal.
argument-hint: <goal-folder-name>
---

# Finish a goal

1. Confirm every task in `work/$ARGUMENTS/plan.json` passes and `pwsh -NoProfile -File scripts/check.ps1 -Full`
   is green on `goal/$ARGUMENTS`.
2. Run the `adversary` agent on the goal. Give it the goal folder name and branch.
3. For each finding:
   - goal gap, bug or untested behavior: add a task to plan.json (acceptance taken from the finding, including
     its probe test), then do it with the `work-task` procedure.
   - extensibility or design finding you agree with: same.
   - finding you disagree with: record it and your reasoning in progress.md for the owner.
4. Repeat from step 2 until the adversary says SHIP, or its remaining findings are all recorded disagreements.
   If you have run it three times and it still finds new real problems, stop and leave the summary below with
   status "needs owner".
5. Write `work/$ARGUMENTS/summary.md` for the owner:
   - what was built, in a few sentences, and how to see it working (commands);
   - the final adversary verdict and any disagreements;
   - every assumption made (the `A` entries in questions.md): the question and what was chosen, one line each,
     so the owner can reverse any of them;
   - the decision records in progress.md, one line each;
   - each owner-controlled file changed under the goal's grant, and what changed in it;
   - questions still parked (the `Q` entries without an answer) and follow-ups;
   - the check summary line.
6. Commit (`docs: finish <goal>`), push the branch, and open a pull request against main with the summary as
   its body: `gh pr create --base main --head goal/$ARGUMENTS --title "<goal title>" --body-file work/$ARGUMENTS/summary.md`.
   The owner merges; never merge it yourself.
