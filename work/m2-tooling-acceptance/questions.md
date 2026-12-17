# Questions for the owner

One question is parked: Q2 below, on how the engine's automatic checks may read the trading game. Every
dependency of this goal is on `main`, and the planning decisions (matrix split, task order) are recorded in
progress.md.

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

## Q2 (T10, 2026-12-17): How should the automatic checks reach the trading game's code?

**Decision:** May the checks read the trading game, and how - by opening it up or with a key?

**Why it matters:** The engine is open to everyone and the trading game is not, so the engine's checks cannot
read the game at all. Until they can, an engine change can still break the game with nobody told.

**Choices:**
- **Open the trading game to everyone** (recommended): Anyone can read the game's code and notes. The check
  then runs on every change, including ones sent in from outside.
- **Give the checks a read-only key**: The game stays private. The check runs on your changes but not on ones
  sent in from outside, and the key needs replacing now and then.
- **Leave the game unchecked for now**: Nothing to set up, and engine changes can keep breaking the game with
  nobody told until you run it yourself.

**Recommendation:** Opening it up needs nothing set up, nothing kept secret and nothing replaced later, and it
is the only choice that also checks changes sent in from outside.

**Question:** How does the engine's public CI job check out the private `tradegame-game` repository, so it can
run the game's gate against the engine commit under test?

**Context:** `gh repo view` reports `tgg12321/economicon` PUBLIC and `tgg12321/tradegame-game` PRIVATE. No
workflow in `.github/workflows/` references `secrets.` at all, so CI has no credential beyond the automatic
`GITHUB_TOKEN` today. The layout the job needs is settled and proved locally
(`evidence/t10/game-gate-local.txt`): the game's `scripts/check.ps1:3` walks up for
`economicon/scripts/check.ps1`, and its `Directory.Build.props:5` and `Directory.Packages.props:5` walk up for
`economicon/Economicon.slnx`. Only `Directory.Build.props` takes an override (`-p:EngineRoot=`); the gate
script and the package import are hard-wired to the walk-up, so the engine checkout must be a sibling named
`economicon`. With that layout the game's full gate is green against this worktree's commit `774720de` in
11.7s cold. Only the checkout credential is missing. goal.md, *Owner decides*, names repository-access
authorization as the owner's, and plan.json's T10 note says to park it if the public checkout is not enough.

**Options:**
- Make `tradegame-game` public. The job then checks it out with the automatic `GITHUB_TOKEN` and needs no
  secret, and the job also runs for pull requests from forks. Evidence: GitHub's secrets guide says "With the
  exception of `GITHUB_TOKEN`, secrets are not passed to the runner when a workflow is triggered from a forked
  repository" (https://docs.github.com/en/actions/security-for-github-actions/security-guides/using-secrets-in-github-actions),
  so every secret-based option leaves fork pull requests unchecked.
- Add a read-only credential (a fine-grained PAT on a service account, or a deploy key) as a secret in the
  engine repo and pass it to `actions/checkout` as `token:` or `ssh-key:`. Evidence: actions/checkout's README
  says "`${{ github.token }}` is scoped to the current repository, so if you want to checkout a different
  repository that is private you will need to provide your own PAT", describes `token:` as "Personal access
  token (PAT) used to fetch the repository" and `ssh-key:` as "SSH key used to fetch the repository", and for
  both says "We recommend using a service account with the least permissions necessary"
  (https://github.com/actions/checkout#checkout-multiple-repos-nested). Costs: the job has to be guarded so a
  fork pull request skips it instead of failing, and the credential has to be rotated.
- Leave the game out of engine CI. Follow-up 18 stays open and the goal item "The trading game has a working
  CI job" cannot be met.

**Answer:** _(owner)_
