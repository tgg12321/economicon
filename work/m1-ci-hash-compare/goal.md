# Same results checked on every system: Windows, Linux, macOS and the NativeAOT build each write one trail of exact results, CI compares them byte for byte, and the nightly benchmark job

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation: on 2026-12-08 he said "work through the rest of m1 and we will reconvene", and children that follow the approved epic count as approved. On 2026-12-09 he approved parallel lanes ("go ahead with your recommendations") and said "just proceed and i will review your decisions after the fact". The epic's amendment of 2026-12-09 split this child out of `m1-acceptance`. The epic reserves no choice for this child beyond its guardrails, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails.
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Same results checked on every system
**Summary:** Every time the code changes, Windows, Linux and Mac each work out the same long list of exact numbers and random results, and so does the build games ship as. The check fails if any answer differs by a single digit. A nightly speed check is added too.
**You'll get:**
- Every change checked on Windows, Linux, Mac and the build games ship as
- If they ever differ, the check says which system and where
- A deliberate difference caught, proving the check works
- A nightly check that catches the engine getting slower

## Why
M1's exit criteria include "cross-arch equal hashes in CI" (design §13). The CI half of design §12 is still missing: a
"cross-platform hash comparison job" and a "benchmark job with regression budget (nightly)". Today the
same-bits evidence is indirect. `Fixed64FingerprintTests` and `RandomFingerprintTests` fold millions of results
into constants, and each OS job checks its own result against those constants. No job puts one machine's output
next to another's. The `native-aot` job compares only `econ info --json` and `econ diag` output, and only against
the regular build on the same Linux runner. Nothing compares Windows with Linux, or x64 with ARM64.

M0 left one known gap here (`work/m0-build-guarantees/summary.md`): "The JSON line ends with the platform's
newline: byte-identical on one runner, not across OSes". Any output compared across OSes has to fix that first.

The epic (amended 2026-12-09) builds the mechanism now, on what is already on `main` (`Fixed64`, `DMath`,
`RandomSource`, `NamespacedId`, `EntityIdAllocator`). `m1-acceptance` then points the same mechanism at the
`core-load` hash trail instead of building it at the end. design §9 asks for the nightly benchmark job, which
m1-measurement's follow-ups left to the end of M1. `econ bench --against` (built in `bench-ab`) can now judge a
slowdown on a noisy machine without a stored baseline, so the job can be built here.

## Done when
- [ ] **The trail.** One command run from the built `econ` writes a deterministic trail to a file path it is given.
      The command is either a new `econ` verb or an `econ bench` mode, and the decision record says which.
      - **Content.** The trail is made of named sections (`pack:name`). It holds the results, from fixed
        generated inputs with their edges, of every `Fixed64` operation and every `DMath` function that
        `Fixed64FingerprintTests` folds today (except "to double"). It also holds every `RandomSource` draw kind
        from `ForEntity` and `ForChunk` streams, `NamespacedId.Key` for a fixed list of IDs, and the IDs an
        `EntityIdAllocator` hands out over a fixed script (why these two are included: *Decisions already
        made*). Failure outcomes (overflow, divide by zero, refusal) are written as outcomes. No `float` or
        `double` value is written.
      - **Coverage test.** A test checks that every one of those operation, function and draw names appears in
        the trail.
      - **Pinpointing.** A change in one result changes the line or lines for that operation, and those lines
        name it, so the first differing line points at what moved.
      - **Same bytes.** Tests show the same bytes from two runs in one process, from two `econ` processes, and
        under the invariant, `en-US`, `de-DE` and `tr-TR` cultures.
      - **Bounded.** The file is at most 1 MB.
- [ ] **Line endings.** Every line of the trail, of the command's `--json` summary and of `econ info --json`
      (the M0 follow-up) ends with `\n` alone on every OS. The program writes those bytes itself; it does not
      rely on a writer's or a shell's newline. A test that runs in the Windows CI job finds no `\r` byte in any
      of the three outputs. It is either a fast-tier test over a reduced input set that fits the gate's 1 s, or
      a slow-tier test over the full trail (`check.ps1 -Full` runs the slow tier on Windows CI).
- [ ] **Produced and compared on every push.** In `.github/workflows/`, each of these runs the command and
      uploads the file as an artifact named for its platform and build:
      - the Windows x64, Linux x64 and macOS ARM64 jobs, from a Release build of the branch's own code;
      - the NativeAOT job, from the published native `econ`.

      A comparing job needs all four. It fails unless exactly four non-empty trail files arrive, and it fails
      unless they are byte-identical. The comparison never ignores whitespace or line endings. The reference
      file is the Linux x64 regular build's. On a mismatch the log names each other file that differs from the
      reference and that file's first differing line against it. No step of it uses `continue-on-error`. It
      runs on every push and pull request, as the `check` job does. Two tests, run as script checks or in the
      throwaway run below, show the job going red when a file is missing and when a file is empty; progress.md
      records how each was shown.
- [ ] **Red on purpose.** progress.md links two CI runs:
      - a green run on the goal branch;
      - a run on a throwaway branch (pushed under a name of its own, never merged) whose trail gained one line
        that differs per OS and one that differs between the regular and the NativeAOT build. In that run the
        four producing steps are green, the comparing job is red, and its log names the differing files and
        lines.

      The deliberate lines go in code outside the tier L assemblies (for example `Economicon.Cli`), so no
      banned-API rule fires. They must leave main's `check.ps1 -Full` green on all three OS jobs of the
      throwaway run: they do not break the coverage, golden, line-ending or same-bytes tests. The throwaway
      commit's diff is in progress.md.
- [ ] **Ready for the `core-load` trail.** What gets produced is chosen by one input: the section or trail
      name(s) handed to the command, set in one place in the workflow. The comparing job holds no list of
      sections or files; it compares whatever the producing jobs uploaded. progress.md shows this with the diff
      of the commit that adds the random-draw sections after the number sections, which changes no line of the
      comparing job. The decision record states the change `m1-acceptance` makes to compare the `core-load`
      hash trail: a new section, and that one input.
- [ ] **Nightly benchmark job.** A workflow runs once a night on a schedule, and can also be started by hand. It
      checks out with `fetch-depth: 0`, builds the head commit in Release, and runs
      `econ bench engine --against <commit> --json` on one runner.
      - **The comparison commit.** By default `<commit>` is the newest commit of `origin/main` whose commit date
        is at least 24 hours old, found from history (for example `git rev-list -1 --before=<now minus 24h>
        origin/main`), never from the reflog (`main@{24 hours ago}` returns the current `main` in a fresh CI
        clone). The job log prints the commit it resolved, and the uploaded report or a file beside it names it.
      - **Nothing new.** On a scheduled run, when the resolved commit is the run's own head commit, the job
        skips the benchmark and says so in its log.
      - The job fails when the verb exits non-zero (a slowdown beyond `--against`'s tolerance, a byte allocated
        on the tick's thread, or a crash).
      - It uploads the report as an artifact.
      - It never records a baseline.

      progress.md links two runs, each with the commit it resolved:
      - one complete run on the goal branch;
      - one run on a throwaway branch whose only change to engine code at least doubles one `engine` scenario's
        median. That run turned the job red, and the report names that scenario.
- [ ] **A mod can use it.** `testmods/TestMod` adds a section of its own, named in its own pack (`testmod:...`),
      through the same public declaration the engine's sections use. It is handed to the command in-process,
      the way TestMod's bench scenarios are handed to `econ bench`. If that declaration is a new public type,
      it is declared in `src/Economicon.Core/PublicAPI.Unshipped.txt`. A test of TestMod's code shows:
      - its section is in the trail;
      - its lines end with `\n` alone;
      - adding it leaves every engine section's bytes unchanged.

      No engine file names the mod.
- [ ] **Visibility.** The command's `--json` prints one JSON object with each section's name, line count and a
      64-bit fingerprint of its bytes, and the trail file's path, ending with `\n` alone. A test parses it. Its
      exit codes are the ones in `ExitCode` (0 written, 2 usage error, 3 engine error, such as an unwritable
      path), stated in its usage text, with a test for each.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job and the comparing job. The summary states the full gate's time before and after, and lists
      the throwaway branches under *Before you merge* for the owner to delete.

## Scope
**In:**
- The command that writes the trail, its sections over the existing `Economicon.Core` number, random and ID
  types, its `--json` summary and its exit codes.
- Lines ending in `\n` alone in the trail, its `--json` summary and `econ info --json`.
- In `.github/workflows/`:
  - the producing step in each of the three OS jobs and in the NativeAOT job;
  - the artifact uploads;
  - the comparing job;
  - the nightly benchmark workflow.
- The throwaway-branch runs and the links in progress.md.
- TestMod's section.
- Decision records for:
  - the command: a new verb or a `bench` mode;
  - the trail's form: text or binary; per-result lines, per-operation folds, or both;
  - which inputs it uses and how they are generated;
  - how the comparing job reports a mismatch;
  - the one input `m1-acceptance` changes;
  - the nightly job's comparison commit, runner and trigger before it is on `main`.

**Out:**
- The `core-load` world, table stores, xxHash3, per-store hashing and the hash trail (`m1-table-stores-hashing`,
  `m1-acceptance`). Pointing the comparison at the `core-load` trail is `m1-acceptance`'s.
- The 1/2/8/32-thread sweep and many worlds on one pool (`m1-jobs`, `m1-acceptance`).
- The tier A cross-platform report (design §5). Nothing in M1 is tier A.
- NativeAOT on Windows, macOS or ARM64. Design §12 asks for one NativeAOT publish; it stays on Linux x64.
- Running `econ bench` from the NativeAOT binary (an `m1-measurement` follow-up). It stays a follow-up for the
  owner.
- Baselines for CI runners, and recording or re-recording any baseline.
- A looser CI tolerance for `--against`. If one turns out to be needed, it is a question (see *Owner decides*).
- In-process peers comparing hashes (M2).
- Replacing `Fixed64FingerprintTests` or `RandomFingerprintTests`. They stay; the trail sits beside them.
- Deleting the throwaway branches. The guard denies `git push --delete`; they stay for the owner to delete.
- These M0 follow-ups:
  - CI job time limits (the epic leaves them to the owner);
  - moving `actions/checkout` and `actions/setup-dotnet` off Node 20;
  - `econ diag`'s missing error path.
- Any change to `scripts/` (including `check.ps1` and how CI calls it) or to `tradegame-game`.

## Decisions already made
- **Byte-identical, nothing less** (epic, *Done when*, **Machines**). The comparison reads raw bytes. Line endings,
  culture and encoding are fixed where the output is written, never smoothed over in the comparison.
- **The four outputs** are Windows x64, Linux x64, macOS ARM64 (GitHub's macOS runner is ARM64, so the OS
  matrix gives the x64/ARM64 comparison, design §5) and the one NativeAOT publish on Linux x64 (design §12, the
  existing `native-aot` job).
- **Built on `main` as it is.** The trail covers what exists now. The mechanism takes one input so
  `m1-acceptance` adds the `core-load` trail without rebuilding the comparison (epic, Breakdown item 10).
- **The ID sections are included on purpose.** Breakdown item 10 names the `Fixed64`, `DMath` and random-draw
  results as examples of "what exists on `main`". `NamespacedId.Key` and `EntityIdAllocator` came from the same
  dependency (`m1-rng-ids`). The `core-load` state that `m1-acceptance` hashes is keyed by them, and a string
  hash such as `NamespacedId.Key` is a known way for two platforms to drift. Each is one small section of fixed
  input.
- **CI's gate stays main's.** The `check` job runs `check.ps1` from `origin/main`, and `scripts/` is a process
  file agents cannot change. The producing step runs from the branch's own checkout after that step.
- **CI workflow files are open to agents** (`quality/protected-paths.txt` marks `.github/` open). Each change
  gets a one-line reason in progress.md.
- **Artifacts move between jobs with GitHub's own `actions/upload-artifact` and `actions/download-artifact`.**
  These are CI steps, not packages the engine ships or links. No new package.
- **The nightly job judges with `econ bench --against`** (`bench-ab`), comparing paired runs on one runner.
  GitHub's runners of one label are not one CPU model (`work/m1-measurement/progress.md`, T8 follow-up), so a
  stored baseline per runner would mean nothing. Shared runners are noisy (design §9). In `--against` mode the
  scenarios' absolute times are reported but do not fail the run. The zero-byte rule still does.
- **Integer and text results only.** The sections hold `long`, `ulong`, `Fixed64` raw bits or its invariant
  decimal text, and IDs. Formatting is culture-invariant (design §5).
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence, never
  copied.

## Approach
1. Decide first. Research two forms of the producer, a new `econ` verb or an `econ bench` mode that writes what
   each scenario `Produced`, and two forms of the trail: per-result text lines, or a fold per operation plus a
   bounded sample of raw results. Also check how GitHub artifacts carry bytes between jobs, and how a `push`
   trigger's `branches` and `paths` filters behave on a new branch. Write the decision record before code.
2. Build the command test-first with the number sections (`Fixed64`, `DMath`), including the line-ending and
   culture tests and `econ info --json`'s line ending.
3. Wire CI: the four producing steps, the uploads and the comparing job, with its missing-file and empty-file
   checks. A green run on the goal branch.
4. Add the random-draw, ID-key and allocator sections without touching the comparing job (the one-input proof).
5. The throwaway branch with the two differing lines: the red run.
6. TestMod's section and the `--json` summary.
7. The nightly workflow: a green run on the goal branch, then the throwaway slowdown and its red run.
8. Gates and the summary.

Rejected:
- Comparing only each OS's fingerprint constants. That is what exists today. It never puts two machines'
  bytes side by side, and it cannot take the `core-load` trail later.
- A comparison that normalises line endings. It hides the M0 gap instead of fixing it.
- Stored baselines for the nightly job (above).
- Finding the nightly comparison commit from the reflog (`main@{24 hours ago}`). A fresh CI clone has no reflog
  history, so it would compare `main` with itself and never go red.

## Performance
The epic's *Performance* table has no row for this child (it was split out on 2026-12-09). The trail is written
once per CI job, never per tick, so it has no tick or allocation budget. No existing scenario's budget or baseline
changes. The nightly job uses each scenario's budget and `--against`'s tolerance as they are.

Developer-loop time follows the epic: no new limit on the push's overall CI time, which depends on runner queues
(the macOS queue in particular) that five lanes pushing at once make longer. One provisional budget covers the new
step itself, set under the owner's delegation (agents may tighten it, never loosen it):

| What | Budget | Measured how |
|------|--------|--------------|
| Writing the trail, on each CI runner | ≤ 60 s | the step's own time in the job log, per platform, in progress.md |

progress.md also reports, without a budget, the comparing job's own duration and the nightly job's duration
(build of both commits plus the benchmark). Fast tests stay within the gate's 1 s; anything slower goes in the
slow tier. The summary states the full gate's time before and after.

## Moddability
There are no content packs until M3 and no mod loader until M6. A C# mod is handed to `econ` in-process, as in M0.

The trail is built from sections declared through the engine's public API. A mod declares a section in its own
pack the same way the engine declares its own, and that section is held to the same rules: same bytes, `\n`
line ends, culture-invariant. In CI the producing jobs run the plain `econ`, which has no mod in it until M6.
Until then a mod's section is checked by its own tests, which run on all three OSes.

Nothing here is a number a game or mod would tune; the input set is fixed in source. No hooks, callbacks or
options are added for modders. Proof: the *Done when* item "A mod can use it".

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- **The command.** Default: a new `econ` verb, since bench output carries times and a trail must not. Also its
  name, options and usage text.
- **The trail's form.** Default: UTF-8 text, one line per operation fingerprint plus the raw results for the
  edges, so the first differing line reads on its own.
- **Inputs.** How they are generated and how many. They may reuse the fingerprint tests' recipes, but those
  use 1,000,000 inputs per operation and are slow-tier; the trail must still fit 1 MB and 60 s, and a fast
  test needs a reduced set.
- **Section names and the fingerprint in `--json`.**
- **Workflow layout.** Whether the producing steps sit in the existing `check` and `native-aot` jobs or in jobs
  of their own. Also artifact names and how the comparing job reports differences, within the reference-file
  rule in *Done when*.
- **The nightly job.** Its runner OS (default `ubuntu-latest`) and its schedule time.
- **How the nightly job is run before it is on `main`.** GitHub fires `schedule` only on the default branch,
  `workflow_dispatch` only appears there, and `gh workflow run` is outside the guard's allowed set. Default: the
  workflow also runs on a push to a branch matching `nightly-try/**`, and on a push that changes its own file.
  The slowdown throwaway is pushed as `nightly-try/<name>`. A benchmark must not run on every push of every
  branch.
- **The deliberate lines and the deliberate slowdown** on the throwaway branches, within the rules in *Done
  when*.
- **Internal naming and file layout.**

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not. This includes a looser `--against` tolerance on CI runners: design
  §9 says CI gets a looser budget, but its number is the owner's. If a same-commit nightly run fails, park the
  measurements;
- recording or re-recording any baseline;
- any package (none is granted to this child);
- any process file, including `scripts/`, `.claude/`, a `goal.md`, and the guard's two lists;
- anything that weakens a check, such as a CI step allowed to fail, a platform or build left out of the
  comparison, or a comparison of less than every byte;
- any departure from the design doc;
- a design decision with a significant trade-off that is costly to change later (workflow doc, *Stop for the
  owner*).

The owner is unavailable overnight on 2026-12-09. By his instruction that day, questions of this kind are decided
by the orchestrating session with the recommended option and logged for his review after the fact. Three kinds
are excluded and stay parked until he answers: a process file or a package (the guard still sends those to
him), and any answer that would weaken a check or loosen a budget. Agents still record each question in
questions.md in the normal format (Decision, Why it matters, Choices with the recommended one first,
Recommendation), mark the task blocked, and go on with other tasks. Once the orchestrating session has written
its answer under the question in questions.md, the task is unblocked and resumes on the next autopilot run.

## Owner files this goal may change
None. The files it changes are open to agents with a one-line reason in progress.md: `.github/workflows/*.yml`,
and `src/**/PublicAPI.*.txt` if the section declaration is a new public type.

## Waiting on other lanes
No *Done when* item needs another child: everything here builds on what is on `main` now. Other lanes run at the
same time (epic, *Parallel lanes*). Two of them touch what this goal touches:
- `m1-determinism-analyzers` adds build rules. When it lands, merge `origin/main` and make this goal's code build
  clean under them.
- Lanes that change `.github/workflows/`: keep both sides of a conflict.

If a task turns out to need another child's work, merge `origin/main` first. If that work is not on `main` yet,
mark the task blocked with "waits on `<child>` reaching main" (not an owner question), and plan such tasks last.

## Risks and unknowns
- **A shell can change the bytes.** `Console.Out` ends lines with `\r\n` on Windows, and redirecting a program's
  output through a shell can re-encode it or change its line endings. Writing the file from the program itself
  (a path option) avoids both. The `econ info --json` fix must hold for standard output too, so test it through
  `Program.Run` with a writer whose `NewLine` is `\r\n`.
- **Culture on macOS and Linux.** ICU data differs between runners. Formatting must be invariant everywhere,
  and the culture tests prove it.
- **The comparison could be vacuous.** A download that returns nothing, or an empty upload, would make "all
  equal" mean nothing. *Done when* makes the job fail unless exactly four non-empty files arrive.
- **Scheduled workflows run only on `main`.** Seeing the nightly job run before merge needs the extra push
  trigger (see *Agents decide*). GitHub's `paths` filter compares only the newly pushed commits on a new branch,
  so the own-file trigger alone would not fire for the slowdown throwaway; the `nightly-try/**` branch pattern
  covers that. Its first scheduled run happens only after the owner merges.
- **`--against` needs history.** It runs `git rev-parse` and `git worktree add` on the comparison commit, so the
  nightly checkout needs `fetch-depth: 0` (as the `check` job already has), and the head commit must be built
  in Release first.
- **`--against` on a runner** builds a second commit, which takes minutes, and noise on a shared runner may be
  worse than on the owner's PC. A false alarm on a same-commit run is parked as a question with the numbers,
  not tuned away.
- **The NativeAOT build's behaviour** is checked today only for `info` and `diag`. The trail code must stay free
  of reflection, as everything in `econ` already is.
- **Throwaway branches pile up.** Agents cannot delete them (the guard denies `git push --delete`); the summary
  lists them for the owner.
- **Context size.** Plan the decision spike, the command, the CI wiring and the nightly job as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- <the command> --json` (the summary names it): exit 0,
   with each section listed with its line count and fingerprint.
3. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the comparing job, all green. The
   four trail files can be downloaded from the run.
4. In `work/m1-ci-hash-compare/progress.md`: the link to the red run on the throwaway branch and what its log
   named, and the two nightly runs (green, and red on the deliberate slowdown) with the commit each compared
   against.
5. After merging: the nightly job's first scheduled run on `main` in GitHub Actions, and its log line naming the
   commit it compared against. Then delete the throwaway branches the summary lists.
