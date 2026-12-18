# Content edits without a restart: host-side watching, background validation, a recorded reload command at a tick boundary, refusals, replay handling and control API reports

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-17, drafted from the approved epic's Breakdown (child 10); approved by the owner 2026-12-17
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner

**Name:** Content edits without a restart
**Summary:** Your content edits take effect during a test run without restarting it. Broken edits leave the old content running and tell you where the problem is. Changes that need a new world are refused with a reason.
**You'll get:**

- Content edits taking effect while a test world runs
- Clear errors naming the mod, file and line
- A record of when each reload happened and whether it worked
- Content reloading without a pause that exceeds the speed limit

## Why

The approved epic calls for hot reload in headless runs and `econ serve`: watch content files, read and
validate changes in the background, then swap the immutable defs database at a tick boundary through the
engine's command path. A bad edit must never replace working content.

The prerequisites already supply worlds built from packs, immutable shared defs, content fingerprints,
commands and their log, replay refusal paths, and the control API. This goal connects those pieces. It
delivers design §7 hot reload; it does not introduce new content types or game behavior.

## Done when

The epic's named prerequisites have summaries on `main`: `m3-world-content`, `m3-fingerprint`,
`m3-schema-session-checks`, `m2-commands-events`, `m2-replays` and `m2-control-api`, together with all of M1.
`m3-rules-world` is approved but not built; it is not a named dependency of child 10. Any task that needs its
world bindings is marked **[waits]** and planned after tasks that need nothing new.

- [ ] **Watch and prepare.** A host-side watcher with debouncing notices content edits in a headless run.
      Reading, loading and validation happen in the background, outside tier L. The candidate goes through
      the existing content loading and staged validation path. Tests drive file events directly, including
      the temp-file and rename pattern editors use, without wall-clock sleeps.
- [ ] **Apply through a command.** A successfully prepared reload is submitted as an engine command and
      applied at the start of a tick, like other commands. Editing a field in the sample data mod's file
      while a headless world runs puts the new value in use at that boundary. The reload appears in the
      run's command log and report with the new fingerprint.
- [ ] **Keep working content on failure or refusal.** A failed reload leaves the old database in use and
      reports the content errors with pack, file and line. A reload is refused when it adds or removes def
      IDs, changes a world setting or tunable default, or the session has more than one peer. The refusal
      names the reason and, for changed content, the IDs or fields involved. Tests prove each refusal and
      that the old content remains in use.
- [ ] **Reach it through the control API.** Hot reload is reachable from `econ serve`. Every reload is logged
      and reported through the control API with its tick, result, new fingerprint and any content errors
      with pack, file and line. Failed and refused reloads say why the old content remains in use. JSON
      output is bounded, with a total and paging where results form a list.
- [ ] **Replay and save boundary.** A replay runs up to a recorded reload, then refuses with exit 3, naming
      the tick and both fingerprints. A save taken after the reload replays normally. Tests cover both
      paths through the existing persistence and replay APIs; replaying across a reload remains out of scope.
- [ ] **Reload under load.** `econ bench` includes the scenario in *Performance*. On the owner's PC in
      Release it exits 0 within all three limits, with a first stored baseline for that PC. The measured
      save-to-use time, boundary-swap time and maximum tick time are recorded in progress.md.
- [ ] **A mod can use it.** The sample data mod's edited field reaches a running world through the public
      loading and reload path, with its new fingerprint in the command log and report. No engine file,
      test helper or base-pack file names the mod; the summary includes the search evidence.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. CI is green on Windows x64, Linux x64 and
      macOS ARM64, including the NativeAOT and cross-machine hash comparison jobs. The proof of
      `tradegame-game`'s full gate against engine `main` is that game's own CI run against engine `main`,
      with no game-repo file changed for this goal, following the owner's 2026-12-17 answer in
      `work/m2-tooling-acceptance/questions.md` Q2.

## Scope

**In:**

- The host-side file watcher and debouncing.
- Background content reload and validation through the existing loader.
- The reload command, tick-boundary database swap, command log and run report.
- Failed reloads retaining the old content and the epic's four refusal cases.
- Replay refusal at a recorded reload and the post-reload save proof.
- Hot reload reachable from `econ serve` and reported through the control API.
- The sample data mod proof and reload-under-load benchmark.

**Out:**

- Reloads that add or remove defs, or change world settings or tunable defaults; a new world applies those
  changes.
- Reloads in sessions with more than one peer.
- Replaying a run across a reload.
- In-game mod-development mode and its tools; this goal reaches headless runs and `econ serve` only.
- Art, audio, UI layouts, text and localization as interpreted content types.
- Loading C# mod code or reloading assemblies.
- Save remapping after pack-list changes and missing-content refusals (`m3-save-pack-changes`).
- New rules, mechanics, game content or changes to `tradegame-game`.

## Decisions already made

- **One mutation path.** Reload is an engine command, applied at the start of a tick and recorded in the
  run's command log and report with the new fingerprint (epic, design §4.2 and §7).
- **Prepare in the background.** Reading and validation happen outside the tick path. File watching lives
  in the host, not in tier L.
- **Immutable content.** Defs are immutable after loading and shared between worlds. A reload swaps the
  database rather than editing live def objects.
- **Failure keeps the old database.** A bad pack never replaces working content or crashes a running world;
  content errors name pack, file and line.
- **Reload limits.** Added or removed def IDs, changed world settings or tunable defaults, and more than
  one peer each cause refusal with the reason named. Settings and defaults are read when a world is built.
- **Replay limit.** Playback stops at a recorded reload with exit 3, its tick and both fingerprints. A save
  taken after that reload replays normally.
- **Existing facilities.** `FileSystemWatcher` is part of .NET; the epic adds no package line.
- **The game owns its CI.** The owner's 2026-12-17 answer assigns the gate against engine `main` to
  `tradegame-game`'s own CI, rather than an engine-side checkout of the private game repository.

## Approach

0. **Confirm prerequisites.** Plan against the merged summaries and current public APIs, rather than the
   templates' historical blocked-work lists. If a task requires unmerged work, mark it **[waits]**, name
   the dependency and place it after independent tasks.
1. **Research the host watcher and handoff.** Record the options and evidence for debouncing, editor save
   events and passing a prepared candidate to the command path. Resolve the open technical questions below.
2. **Prepare and validate candidates in the background.** Reuse the loader, staged errors and fingerprint;
   prove a failed candidate leaves the running database alone.
3. **Apply the reload command.** Swap at the start of a tick; prove the sample mod's new value is used and
   the command log and report carry the new fingerprint.
4. **Prove the refusals.** Added and removed IDs, world settings, tunable defaults and multi-peer sessions;
   retain the old content and name the reason.
5. **Expose reload through `econ serve`.** Add control API reach and bounded reports through the existing
   host and reporting paths.
6. **Prove persistence behavior.** Refuse replay at the recorded reload; prove a post-reload save replays.
7. **Measure reload under load.** Run the full-size scenario early enough to address a miss, store its first
   baseline and complete the gates.

About 7 tasks, with boundaries settled by the planner.

**Rejected:**

- **Loading or validating on the tick thread.** The epic requires background preparation and a bounded swap.
- **Mutating live defs in place.** The epic requires immutable databases and a tick-boundary swap.
- **An unrecorded host-side swap.** Reload must use the command path and appear in the log and report.
- **Accepting structural changes or continuing playback across a reload.** Both are explicitly deferred.

## Performance

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| One edited file of the patched `content-load` while `core-load` runs on 8 threads | new content in use ≤ 2 s after the file is saved; swap at the tick boundary ≤ 100 µs; no tick over 13.9 ms | the epic, provisional; 13.9 ms from design §9 |

Measure on the owner's PC in Release through `econ bench`. Background loading may allocate; tick paths
allocate exactly zero bytes after warm-up. Include the reload command and swap in the allocation proof.

Measure the scenario early. A met budget stands and may be tightened, never loosened; a miss is parked with
the measurements while independent work continues. Commit the first baseline for this new scenario; do not
re-record an existing baseline without the owner's decision. The summary states the full gate's time before
and after.

## Moddability

Editing a field in the sample data mod's file changes the value a running world uses, through the same
loader and reload command as base content. The command log and report show the new fingerprint. Broken
content gets the same positioned validation errors as an initial load, and the running world keeps its old
database. No engine file, test helper or base-pack file names the mod.

The existing rule compiler remains part of content validation; this goal adds no rule operators, effects,
triggers or systems.

## Visibility

Every reload is logged and reported through the control API with its tick, result, new fingerprint and
errors with pack, file and line. Failed or refused reloads explain why the old content remains in use;
structural and setting refusals name the IDs or fields involved.

The run's command log and report record an applied reload with its new fingerprint. Replay refusal names
the recorded reload's tick and both fingerprints and exits 3. JSON lists remain bounded with totals and
paging. Exact field names and API method names are left to the planner.

## Agents decide / owner decides

**Agents decide (record the choice in progress.md):**

- file-watch debouncing, explicitly delegated by the epic;
- CLI sub-options and output shapes beyond the required fields;
- the implementation of background preparation and the tick-boundary command handoff;
- test structure, benchmark name, internal naming and file layout.

The technical questions under *Risks and unknowns* remain open for planning; this draft does not select
their answers.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**

- loosening any budget or re-recording an existing baseline;
- departures from the design or epic, including widening the allowed reload changes or replay behavior;
- weakening a check, process-file changes, and any game-design or creative content.

The epic also reserves packages and costly design trade-offs to the owner. Apply the workflow's later
2026-12-15 instruction when implementing: research significant technical trade-offs and new packages,
record the recommended choice as an `Owner review` assumption and continue unless it is a showstopper.
This draft selects no new package or such trade-off.

## Owner files this goal may change

Keep each change as narrow as the work needs, with its reason in progress.md.

- `src/**/PublicAPI.*.txt`: declare the reload and reporting API the implementation requires.
- `benchmarks/baselines.jsonl`: the first baseline of the reload-under-load scenario on the owner's PC.
- `.verified.*` golden files where the required reload reports or replay refusals change recorded output.

No process-file change is selected by this draft. If planning finds one necessary, follow the workflow's
owner-decision rule.

## Dependencies and blocked work

- **Named prerequisites on `main`:**
  - `m3-world-content`: `World.Defs`, module-registered def types, pack-backed worlds, settings and defaults.
  - `m3-fingerprint`: the fingerprint and its comparable parts.
  - `m3-schema-session-checks`: fingerprint checks and the replay refusal path.
  - All of M1, including `m1-acceptance`'s `core-load`.
  - `m2-commands-events`: command submission, application and logging.
  - `m2-replays`: recording, playback and public replay calls.
  - `m2-control-api`: `econ serve` and the control API.
- **Approved but not built:** `m3-rules-world`. Child 10 does not name it as a prerequisite. A task that
  actually needs its running-world bindings waits for it; this goal does not implement those bindings.
- **Adjacent work:** `m3-save-pack-changes` owns save metadata completion and content-ID remapping. Any
  dependency of the post-reload save proof on that work must be identified during planning.
- **Waiting on this goal:** `m3-acceptance`'s full hot-reload proof.

A task needing another goal's work waits for that work to reach `main`; it does not rebuild the dependency.

## Risks and unknowns

- **Editor saves.** Temp files and renames can produce several events for one edit. The planner chooses
  debouncing and event handling with evidence; automated tests drive events directly rather than sleeping.
- **Overlapping edits.** The epic does not specify how several candidates prepared before application are
  ordered or superseded. Resolve and record this as a technical choice.
- **Shared databases.** Existing worlds may share one immutable database. The epic does not say which worlds
  a host's reload targets; resolve the ownership and handoff without mutating a shared database in place.
- **Command payload and candidate lifetime.** How a prepared database is associated with the recorded command
  is open. The choice must preserve the single mutation path, the replay refusal and the swap budget.
- **Failed-attempt reports.** A failed candidate may have no new fingerprint and may never reach a tick.
  Choose and document how the required tick and fingerprint fields represent that outcome.
- **Post-reload saves.** Determine what the existing save path needs to establish the new replay starting
  content, and which work belongs to `m3-save-pack-changes`; do not expand this goal into pack remapping.
- **Timing proof.** Define the measurement points for file-saved, content-in-use and boundary-swap duration,
  keeping the epic's limits unchanged.

## How the owner will check it

1. `pwsh scripts/check.ps1 -Full`: green.
2. Follow the headless reload demonstration in the summary: edit the sample data mod's field and observe the
   new value, application tick and fingerprint without restarting.
3. Follow the `econ serve` demonstration in the summary: inspect successful, failed and refused reload
   reports through the control API.
4. Replay a run containing a reload: exit 3 at that tick with both fingerprints. Replay from a save taken
   after the reload: normal playback.
5. Run the reload scenario through `econ bench` in Release: exit 0, with the first baseline and all three
   timing limits met.
6. Check engine CI on the three operating systems, NativeAOT and hash comparison, and the game repo's own CI
   run against engine `main`.