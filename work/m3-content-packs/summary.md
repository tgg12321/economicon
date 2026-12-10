# Content packs and their load order

## For the owner
**What changed for you:**
- The engine can read a game's data and mods from folders or zip files
- Mods load after the mods they need, or in the order a player chooses
- A broken mod is named, with its file and the line that is wrong

**Before you merge:**
- One problem is left: two checks running at once can wipe the speed check's test mods
- The mod-reading speed check can report red the first time it runs on a machine

## Details

**Status: needs owner.** Every item of the goal is met and every gate is green, but the second adversary
round found one real problem, and the finish-goal skill is explicit that a second round which still finds one
adds no task: the finding goes here and the owner decides who fixes it (`.claude/skills/finish-goal/SKILL.md`,
step 4). It is one small, closed change in one file plus one test, written up in full in progress.md under
`## Adversary round 2`.

### What was built

`Economicon.Content` (tier L) now holds the whole of stage (a) of content loading:

- **A position-keeping JSON reader of our own** (`ContentReader`, `ContentFile`, `ContentValue`): one UTF-8
  file becomes a tree in which every value, member name included, carries its pack, its path inside the pack,
  its line and its column. It takes `//` and `/* */` comments, trailing commas and a byte-order mark; numbers
  are kept as their exact source text and never pass through `double`. Every fault is one `ContentError` at
  the fault's line, never a second exception.
- **Pack manifests** (`PackManifest`, `PackVersion`, `GameVersionRange`) read from one `pack.json` per pack:
  ID, version, the packs it needs, the game versions it works with and whether it carries code. The pack ID
  is checked by one public rule in `Economicon.Core` (`NamespacedId.IsPackPart`), shared with `NamespacedId`.
- **Folder packs and zip packs** (`FolderPack`, `ZipPack`, `ContentPack`) giving the same manifest, the same
  file list in the same order and the same bytes on Windows, Linux and macOS. Nothing outside a pack is read:
  `..`, absolute paths, drive letters, `\` separators and links out of the pack are each refused by name.
  Archive limits count the bytes that actually arrive, never the sizes a header declares.
- **CsCheck fuzz targets** for the reader, the manifest reader and the archive reader, 20,000 cases each in
  the full gate, each printing the seed that reproduces a failure.
- **The layered lookup** (`ContentLookup`): every pack's files pack by pack in load order for def loading, and
  for every other path the file of the latest pack that has it, with the packs it overrides.
- **Load order** (`PackOrder`): dependencies first, ties broken by ordinal pack ID, a player's order replacing
  the tie-break, every pack's place explained, and the four load-order faults with no follow-on errors.
- **The public loading API** (`PackSet.Open`, `PackSet.Loaded`) that a game calls with its packs, an optional
  player order and the running game version - the same call a mod goes through.
- **`econ content validate` and `econ content file`**, both with `--json`, bounded output and the design's
  exit codes (0 none, 1 content faults, 2 usage, 3 engine).
- **The `engine:pack-order` bench scenario** with its baseline for this PC: 200 folder packs read and ordered
  through `PackSet.Open`.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- content validate <pack> [<pack> ...] --json
dotnet run -c Release --project src/Economicon.Cli -- content file --path defs/goods.json <pack> ... --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
```

The committed test pack sets are under `tests/Economicon.Content.Tests/packs/`; progress.md's T8 and T9
entries show both verbs run over them, with the load order, each pack's reason, the layered answer for one
path and the fault JSON.

### The final adversary verdict, and the one blocking finding

**Round 1 (head `f62a407`): SHIP**, no blocking findings, eight notes all recorded as follow-ups.
**Round 2 (head `f75bb8d`): FIX FIRST**, one blocking finding.

**The finding.** The bench scenario's 200 test packs now live in one fixed folder of the machine
(`%TEMP%\economicon-bench-pack-order`) so that a pass reads files that have sat on the disk. A pass that finds
that folder wrong deletes it whole (`PackOrderLoad.WritePacks`, `src/Economicon.Cli/PackOrderLoad.cs:251`) and
writes it again, and the check-then-write is not atomic (`PackOrderLoad.cs:86`). Two processes on one machine
therefore race: one can delete the folder another is in the middle of reading.

The repo reaches it. `check.ps1` runs one `dotnet test` over the solution, which runs test assemblies in
parallel processes, and two Slow tests in different assemblies both touch the real fixture -
`PackOrderLoadTests.Folder_TheLoadEveryPassMeasures_IsOneFixedFolderUnderTheMachinesTemporaryFolder`
(`tests/Economicon.Cli.Tests/PackOrderLoadTests.cs:119`) constructs the machine's own fixture, and
`BaseBuildCacheTests` (`tests/Economicon.Quality.Tests/BaseBuildCacheTests.cs:222`) runs a whole
`econ bench engine` child through `BenchPass`, which treats an exit of 3 as a failure. The adversary
reproduced it on the first attempt with two bench processes against one fresh temporary folder (`A exit=1`,
`B exit=3` with `pack-not-found` on `000`), and with four constructions on one folder from four threads
(three threw `IOException`). It is probabilistic, which is why CI has been green on all five jobs at the last
three heads and both full gates at this head were green.

The fix, which looks right: write to a sibling folder and move it into place so the swap is atomic (or hold a
lock file around check-and-write and re-verify after it), and let that one test assert the path from a static
property instead of constructing the load. The adversary's probe for the related weak check
(`Holds` compares bytes; a same-length change is the case the suite misses) belongs with it.

**Disagreements: none.** Everything round 2 raised is accepted as written.

### Assumptions made (questions.md `A` entries) - any of these can be reversed

- A1: Proof that needs your PC or the build server is recorded output, not a test.
- A2: Research prototypes keep their notes and numbers; the throwaway code is not kept.
- A3: The engine reads data files with its own reader, so the errors are ours to word.
- A4: Lines and columns are counted the way a text editor shows them.
- A5: Data files may nest 64 levels deep, and deeper is an error naming the line.
- A6: A file's values are kept in one compact table instead of an object each.
- A7: A game or mod tool sees a reader, a file, a value and an error, and nothing else.
- A8: A broken data file is an ordinary answer, not a crash.
- A9: A value's text is exactly what the file says, escapes and all.
- A10: Half of a surrogate pair written on its own is a fault.
- A11: A file's path means exactly what it says, capital letters and all.
- A12: A pack's files come back in one order, whatever order the folder gives them in.
- A13: A pack holds files, never a shortcut to a file somewhere else.
- A14: One file of a pack may hold 64 MB, and its path 200 characters.
- A15: A pack says what it is in one file called `pack.json`.
- A16: A version is three numbers, and nothing else.
- A17: A pack names the packs it needs, not which versions of them.
- A18: A pack says which game versions it works with using brackets.
- A19: A pack ID may be 48 characters, which leaves 79 for a name.
- A20: No pack may call itself the engine.
- A21: A pack's limits come with the engine, and a game may tighten them.
- A22: A folder inside a zip is not a file, and is passed over.
- A23: Two files at one path is a fault of its own, named as what it is.
- A24: Asking for a file no pack has gets an answer, not a crash.
- A25: A file says which earlier packs it replaced, named oldest first.
- A26: A player's own order must list every pack exactly once, and is refused if it does not.
- A27: A pack's place is explained by the pack loaded just before it.
- A28: A circle of packs is named as the whole group that depends on itself.
- A29: The tool shows a pack set, or answers about one file in it.
- A30: A pack is known by the folder it came in only until it says its own name.
- A31: A fault that needs a link or a case-blind disk is proven where it is found.
- A32: Fifty packs or faults at a time, and it always says how many there are.
- A33: Without the game's version, the version check is reported as not run.
- A34: Asking about a file in a broken pack set gets the faults, not an answer.
- A35: A file no pack has is an answer, not a fault.
- A36: The tool writes a fault exactly the way the engine writes it.
- A37: The benchmark's 200 packs each need three of the packs written before them.
- A38: The loading scenario measures 21 ticks, where the tick scenarios measure 101.
- A39: The worst reading of 200 mods must now stay under a seventh of a second.
- A40: A mod archive that reads slowly once is read again before it counts as too slow.
- A41: The bench's packs are reused only when all 200 manifests are byte for byte right.
- A42: A folder a caller has already found is opened without asking the disk again.

### Decision records in progress.md

- T1: how the reader keeps a line and column on every value - our own UTF-8 tokenizer, with `Utf8JsonReader`
  kept as the differential fuzz oracle in tests.
- T2: how the fuzz target knows the reader is right - the differential against `Utf8JsonReader`, with the
  walk over every value kept as well.
- T3: how a pack's files are named, compared and ordered - the engine's own rule (ordinal, case-sensitive,
  `/` separators, sorted), not the file system's.
- T4: what a manifest is called, what it holds and how its versions are written - `pack.json`, with `id`,
  `version` and `gameVersions` required and unknown fields a fault.
- T5: how a zip pack is read and what the limits are - count the bytes that actually arrive, never the sizes
  a header declares.
- T5: how the test archives and their hostile variants are made - generated in memory from the same array the
  folder half is built from.
- T6: how the lookup indexes paths across packs - one flat index built once over all packs, not a chain of
  per-pack lookups.
- T7: how packs are put in load order and how each place is explained - Tarjan for circles then Kahn with an
  ordinal-ID tie-break, each pack's reason recorded.
- T8: what a pack is called before its manifest has been read - the folder it came in, replaced by its
  declared ID the moment the manifest is read.
- T9: where the test packs live and how a test reaches them - as real committed files, because the subject is
  a mod as a modder ships one.
- T10: how a loading scenario is judged when the zero-byte rule would fail anything that allocates - a
  declared byte allowance per tick instead of zero.
- T11: how the pack a game loads from keeps the ID it declares with one open - rename the open pack rather
  than open it a second time.
- T12: how the chunk a pack file is read through is held - a borrowed buffer, as the runtime's own stream copy
  does, keeping the chunk size the limits were measured at.
- T13: whether the bench drift was this task's to fix - no: the budget and the baseline are the owner's, so
  Q2 was parked with the cheaper-load findings offered as one of its choices.

### Notes for review from `check.ps1 -Full`, with their reasons

- `src/Economicon.Content/PublicAPI.Unshipped.txt` : changed (the declared public API) - T2 and the tasks
  after it declare this goal's new public surface in the new project; the reason is in progress.md under T2.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` : changed (the declared public API) - T4 exposes the smallest
  public check of a pack ID part in `Economicon.Core`, which goal.md's *Manifests* item asks for; the reason
  is in progress.md under T4.

No other note: no suppression, no `NoWarn`, no skipped, removed or renamed test, no changed analysis setting
or package version, no CI step removed or allowed to fail. T13 declares no public API (its new open is
`internal`), and the `engine:pack-order` baseline line was first a new line for a new scenario and then
re-recorded under the owner's answer to Q2.

### Questions still parked

None. Q1 (the 50 ms budget for reading 200 mods) and Q2 (the same reading being three times slower on
just-written files) are both answered in questions.md, and the work both answers called for is done.

### Follow-ups (not tasks)

Carried from round 1 and round 2:

- The per-pack file listing is not printable from `econ content`; `m3-defs-binding` will likely want it.
- `econ content file --path ../etc/passwd <pack>` drops the `path-not-inside-pack` error and answers
  `{"found":false,"pack":null}` (`src/Economicon.Cli/ContentCommand.cs:103`).
- `GameVersionRange.TryRead("(1.0.0,1.0.1)")` is accepted although no version can satisfy it, against its own
  doc comment (`GameVersionRange.cs:52`).
- A member name written as an escape is not matched against its plain spelling, so `{ "a": 1, "a": 2 }` reads
  with no `repeated-key` fault; it surfaces one stage later as an unknown field.
- `--limit`/`--skip` page the pack list and the fault list together (A32).
- `ZipPack` is not usable from more than one thread; nothing in the repo reads a pack concurrently, but
  `m3-defs-binding` or `m3-hot-reload` reading in parallel would meet it.
- File names outside ASCII are exercised nowhere, and macOS stores names NFD-decomposed, so the same pack
  could list different paths there (goal.md, *Risks and unknowns*).
- A *file* symbolic link is exercised nowhere: Windows refuses to make one without the privilege, so the new
  attribute gate's soundness for file links rests on CI's folder-symlink test.
- Dropping `&& entry.LinkTarget is not null` from `FolderPack.Gather` passes all 297 Content tests, so A42's
  cloud-storage-placeholder claim is untested; nothing in the repo can make one.
- `PackOrderLoad.Holds` compares bytes, but the suite only corrupts a manifest in a way that changes its
  length, so a length-only comparison survives; the adversary's probe kills it.
- Nothing ever removes `%TEMP%\economicon-bench-pack-order`, and several lanes share this PC; a way to drop or
  rewrite the fixture on purpose would help.
- A read-only or in-use wrong fixture fails with a message that does not name the fixture folder.
- `econ bench` runs a whole suite and cannot be asked for one scenario, which made each of this goal's ~45
  measurement passes run all seven.
- `BaseBuildCacheTests` and `PassBaselineTests` build git worktrees under `%TEMP%`, so a long temporary path
  makes them red with `Filename too long`, and their 30 s child timeouts sit near `econ bench engine`'s own
  measured time on a busy PC.
- What a load still allocates is the `MemoryStream` each read keeps its bytes in: 1.15 MB a tick for 200
  manifests.
- `%TEMP%` on this PC holds 138,326 entries, 45,188 of them workload log files nothing cleans up, plus folders
  from earlier test fixtures.
- Last-access time updates are on for this volume (`DisableLastAccess = 2`), so every open of a file here is
  also a metadata write. Turning them off needs an administrator and would change every file-system
  measurement on this PC; the scenario holds its budget without it.
- `engine:rng-draws` went over its own 99th percentile and maximum budgets in one of three quiet passes, in a
  scenario this goal did not write.

### The merge with `main`

`origin/main` (through `e807d5f`, `m2-field-images` finished) is merged at `93399d5`. The conflicts were all in
the bench host and were resolved by keeping both sides: `MayAllocate` (this goal's T10 decision in
progress.md) stays beside `main`'s `BytesAllowedPerTick` and `Counts` on `BenchmarkScenario`, and a scenario
that may allocate is neither judged nor measured a second time whatever allowance it states, while every
other scenario is judged against its allowance as on `main`. This goal's T10 decision rejected a byte budget
for loading on evidence, and `BytesAllowedPerTick` is documented for ticks that cannot reach zero, so
`engine:pack-order` takes no allowance; the ~895 KB allowance forecast before the merge was not needed.
`engine:pack-order` runs tenth in the suite, after `main`'s `hash-load`, `field-image` and `serialize-load`;
its tests find it by name. Both `PublicAPI.Unshipped.txt` files and `benchmarks/baselines.jsonl` are the union
of both sides, no recorded number changed. `Scenarios_TheOtherEight_CountNothing` is renamed
`Scenarios_TheOtherNine_CountNothing` because the suite has one more scenario; its body is `main`'s.

### The checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` at `f75bb8d`: **GREEN in 147.3s** (`build 17.8s`,
  `tests (all) 127.0s`, `guard scan 2.5s`), two notes for review, both listed above. The adversary's own full
  gate at the same head in its own worktree: green in 176.6 s.
- CI on `goal/m3-content-packs` at `f75bb8d`, run 48431356917: **success on all five jobs** -
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `compare-trails`.
- `../tradegame-game`'s own full gate against this worktree: green in 22.3 s, with no file in that repo
  changed (progress.md, T10 continued).
- `econ bench engine --json` in Release on this PC: **exit 0 five times out of five**, all seven scenarios
  passing, `engine:pack-order` median 15.0-15.4 ms against its 50 ms budget and 99th percentile and maximum
  15.7-17.3 ms against 150 ms, no hitches. The adversary measured five more passes of its own: exit 0 five
  times out of five, medians 14.90-18.73 ms, witness within +2.6 % to +8.7 %.
- One thing to know about that number: the budget holds on packs that have settled on the disk, which is the
  state the owner's answer to Q2 asked for. A pass that has just written them, or written them a minute
  earlier, reads 45-79 ms and can exit 1, so the first pass or two on any machine may report red; the pass
  says `packs written by this pass` in its report line when its number is not the load's.
