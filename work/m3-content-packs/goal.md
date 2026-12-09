# Content packs and their load order: the position-keeping JSON reader, pack manifests, folder and zip packs, the layered file lookup and load order

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 1)
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Content packs and their load order
**Summary:** Lets the engine read packs, the folders or zip files that hold a game's data, with the base game as the first pack. Packs load in an order set by what each one needs, or by the player's own choice, and a broken pack gets an error naming the pack, file and line.
**You'll get:**
- Mods load after the packs they need, whatever they are called
- Players can choose their own mod order when it breaks nothing
- A mod's file replaces the same file of the packs loaded before it
- Errors naming the mod, file and line when a mod is broken or can't load

## Why
After M1 the engine can run a world, but nothing a game is made of can come from data: there are no packs, no
manifests, no load order and no way to read a hand-edited file and still say which line a value came from.
Design §7 says all content arrives in packs (folders or archives with a manifest: ID, version, dependencies,
compatible game versions, whether it carries code), that load order follows declared dependencies with ties
broken by pack ID and a player-chosen order overriding that, and that every error names pack, file and line.
Principle 3 says the base game is the first pack, loaded through exactly the path a mod uses. Design §8 says
packs players share are untrusted input: bounds-checked, size-limited and fuzz-tested. Every later M3 child
reads its files through what this goal builds: the epic's *Approach* step 1 puts the position-keeping reader
here, first, so that merging, binding and errors all keep the line of every value.

## Done when
- [ ] **Reader.** A reader in `Economicon.Content` turns one UTF-8 file into a tree in which every value
      (object, array, member name, string, number, `true`, `false`, `null`) carries its pack, its path inside
      the pack, its line and its column. It accepts `//` and `/* */` comments, trailing commas and a UTF-8
      byte-order mark. Numbers keep their exact text and are never converted through `double` (tests: `0.1`,
      `-0`, `1e400` and a 30-digit integer come back as the text written). Line tests: the same file with LF
      and with CRLF line ends gives identical lines and columns; a value after a multi-line comment; a value
      after multi-byte UTF-8 characters on its line (column, in the unit recorded under *Agents decide*); a
      value on a last line with no line end. These faults each give one content error at the fault's line and
      never another exception: unclosed string or comment, invalid escape in a string, missing comma or colon,
      stray character, invalid UTF-8, an empty document, two top-level values, nesting deeper than the
      reader's limit, and a key repeated in one object (the error names both lines).
- [ ] **Reader choice is measured.** progress.md holds a decision record comparing at least two real ways to
      build the reader (for example `Utf8JsonReader` with a byte-offset-to-line table, and a tokenizer of our
      own), each measured on a generated file the size of `m3-defs-binding`'s `content-read` scenario (20,000
      defs, 10 fields and 2 references each) and checked for correct lines on the cases above, before the
      public surface is built. The chosen reader's time for that file is recorded, so a choice that would sink
      the later 300 ms `content-read` budget is caught here.
- [ ] **Manifests.** Every pack has one manifest giving its ID, version, dependencies (by pack ID), compatible
      game versions and whether it carries code. A pack ID uses exactly the characters the pack part of
      `NamespacedId` allows, checked by one rule in one place in `Economicon.Core` (today that check is
      internal to `NamespacedId`; this goal exposes the smallest public check of a pack part alone), and is
      short enough to leave room for a name within `NamespacedId.MaxLength` (agents set the limit). Each of
      these is a stage (a) content error with pack, file, line and the IDs involved, with a test each: the
      manifest is missing, is not valid JSON, has an unknown field, a field of the wrong type, lacks a required
      field, or holds a malformed pack ID, version or game-version range; two packs in one set have the same ID
      (the error names both sources).
- [ ] **Folders and archives.** A pack is a folder or a zip archive. The same pack as a folder and as a zip
      gives the same manifest, the same file list in the same order and the same bytes for every file, and that
      list is the same on Windows, Linux and macOS (the test runs in CI on all three). Paths are relative to
      the pack root with `/` separators and one comparison rule on every machine (*Agents decide*). Nothing
      outside a pack is ever read: entries or names with `..`, absolute paths, drive letters or `\` separators,
      and a symbolic link or junction in a folder pack that points outside it, are each refused with an error
      naming the pack and the path, with a test each that runs (never skips) on every CI machine. Limits on one
      file's size, an archive's total unpacked size, its number of entries and its compression ratio are
      enforced while reading, by counting the bytes actually read, never by trusting the sizes an archive
      declares; a test archive whose headers lie about its size and one that unpacks far past the limit are
      both stopped at the limit with an error naming it. A truncated or corrupt archive gives an error, not a
      crash.
- [ ] **Fuzzing.** CsCheck fuzz tests drive the reader, the manifest reader and the archive reader with random
      inputs and with mutations of valid ones: each input gives a result or a content error, never another
      exception and never a read past a limit, and no case hangs (each runs under a per-case timeout generous
      enough for a busy PC; agents set it and record it). Each target runs at least 10,000 cases in
      `check.ps1 -Full`; a failing case prints the seed that reproduces it.
- [ ] **Layered lookup.** Given packs in load order, the lookup gives (a) every pack's files, pack by pack in
      load order and ordinal path order within a pack, which is what def loading reads (defs override by ID in
      `m3-inheritance-patching`, not by path); and (b) the layered view for every other file: a path resolves
      to the file of the latest pack in load order that has it, and lists the packs it overrides. Tests: one
      path in three packs resolves to the latest; a path only in the first pack resolves to it; folder and zip
      packs mixed; a path in no pack is reported as not found, not as an exception.
- [ ] **Load order.** Packs are ordered so that every pack follows the packs it depends on, with ties broken by
      ordinal pack ID; a player-chosen order, when given, replaces the tie-break. Every pack's position records
      why it sits there: it follows a pack it depends on (naming it), it won an ID tie-break, or the player
      order put it there. A test hands one six-pack set to the loader in all 720 orders and gets the same load
      order each time. Load-order faults, each naming the IDs involved and the manifest line of the dependency
      entry concerned: a missing dependency (the pack and the missing ID); a dependency cycle (one error naming
      every pack in the cycle); a compatible game-version range that excludes the running game (the pack, its
      range and the running version); a player order that puts a pack before a pack it depends on (both
      packs). No error is a follow-on of another: a pack that depends, directly or through others, on a pack
      with a missing dependency or on a cycle gets no error of its own for that. A player order that names an
      unknown pack, leaves one out or names one twice is not a content fault: `econ content validate` exits 2
      (usage error) naming it, and the public loading API rejects it with an argument error naming it.
- [ ] **Precise errors, stage (a).** Stage (a) runs in two steps so that no error is a follow-on: *reading*
      (folder, archive and manifest faults, duplicate pack IDs) and *ordering* (the load-order faults), and
      ordering runs only when reading found no fault (a pack whose manifest cannot be read has no known ID, so
      a dependency on it would otherwise be reported as missing). For each stage (a) fault kind, a test pack
      set seeded with exactly that one fault makes `econ content validate --json` exit 1 and report it exactly
      once, with pack, file, line (where the fault has a line), stage, kind and the IDs involved, and nothing
      else. One pack set with every reading fault kind, one per pack, reports all of them in one run; one pack
      set with every ordering fault kind, one per manifest (the player-order fault through the option),
      reports all of them in one run. The same packs without the faults exit 0 with no errors. The content
      error type these use is the one later stages add their kinds to.
- [ ] **A mod pack loads the way the base game does.** Through the public loading API alone, with test packs
      that have no game meaning: a mod pack that depends on a base pack loads after it both when its ID sorts
      before the base pack's and when it sorts after; a player-chosen order that differs from the ID tie-break
      is used when given; a file at the same path in a later pack replaces the earlier one in the layered
      lookup; a pack whose manifest says it carries code loads its data (its files are in the lookup) and is
      listed as carrying code, and no code is loaded. The base pack goes through the same call as the mod, and
      no file under `src/` names any test pack.
- [ ] **Visibility.** `econ content validate <packs> --json` (pack arguments, player order and game version
      as options agents choose) lists the packs in load order, each with ID, version, dependencies, the reason
      for its position (dependency, ID tie-break or player order) and whether it carries code, then the errors.
      Output is bounded: compact by default, with a total, a limit and a way to page, for packs and for
      errors. Exit codes per design §9: 0 no faults, 1 content faults, 2 usage error, 3 engine error. The
      layered lookup's answer for one path (the pack it comes from and the packs it overrides) is printable
      from `econ content` with `--json`. progress.md shows both used on the test pack sets.
- [ ] **Benchmark.** `econ bench` has the `engine:pack-order` scenario in *Performance*; on the owner's PC in
      Release it exits 0 within its budget and has a committed baseline for that PC. The numbers are in
      progress.md.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS
      jobs and the NativeAOT job.
- [ ] **Build checks (waits on `m1-determinism-analyzers`; not a blocker).** If `m1-determinism-analyzers` is
      on `main` when this goal finishes, `origin/main` is merged and its analyzers find nothing in this goal's
      code. If it is not, the summary says so, and whichever of the two goals reaches `main` second merges the
      other and fixes what the analyzers find.

## Scope
**In:**
- The position-keeping JSON reader and its tree (comments, trailing commas, numbers kept as text, pack, file,
  line and column on every value), with the spike and decision record first.
- The content error type (pack, file, line, column, stage, kind, IDs involved, message) and its JSON form,
  with the stage (a) fault kinds; later children add theirs to it.
- Pack manifests and their stage (a) errors; the public pack-part check shared with `NamespacedId`.
- Folder packs with path containment; zip packs read in place through System.IO.Compression, with limits;
  fuzz tests for the reader, manifests and archives.
- The layered file lookup and the per-pack file listing in load order.
- Load order: dependencies, ID tie-break, player order, the reason per pack, the load-order errors.
- The public loading API a game calls with its packs, optional player order and running game version, with
  its declared public API.
- The first `econ content validate` (packs, stage (a)) and the layered-lookup print.
- The `engine:pack-order` bench scenario and its baseline for the owner's PC.
- Test pack sets in `tests/Economicon.Content.Tests` (synthetic, no game meaning).

**Out:**
- Def files: which files are defs, binding to typed records, the def-type registry, exact `Fixed64` and
  `long` parsing, stages (b) to (d) of validation (`m3-defs-binding`). The reader keeps number text; it
  parses no number.
- The sample base pack under `samples/` (`m3-defs-binding`) and the sample data mod
  (`m3-inheritance-patching`). This goal uses its own test packs, so the lanes do not collide.
- A def declared again by ID in a later pack, and every patch operation (`m3-inheritance-patching`).
- The content fingerprint and the canonical form (`m3-fingerprint`); this goal hands it the pack list with
  versions in load order.
- File watching and hot reload (`m3-hot-reload`); the reader only needs to be callable again on a changed file.
- Interpreting text, art, audio or UI files (M4, M5): packs carry them and the lookup finds them.
- Loading code from a pack that carries code, assembly hashes (M6).
- Optional dependencies, load-before rules and incompatibility declarations. Finding packs in user folders,
  downloading, Workshop, signing. (Version ranges on dependencies: *Agents decide*, default none.)
- Save pack lists and the refusal on a missing pack (`m3-save-pack-changes`).
- Any change to `tradegame-game`.

## Decisions already made
- **What this goal builds on.** The empty `Economicon.Content` project (tier L, its test project
  `tests/Economicon.Content.Tests`, references from `Economicon.Sim` and `Economicon.Cli`, the architecture
  test of the dependency rule) goes on `main` first, from the orchestrating session, as `Economicon.Sim`
  did; it is this goal's only blocker. M1 on `main`: `m1-measurement` (bench host, baselines) and
  `m1-rng-ids` (`NamespacedId`), both there; `m1-determinism-analyzers` is not a blocker (last *Done when*
  item). M2: none. Other M3 children: none.
- **`Economicon.Content` is tier L** and sits between Core and Sim (design §3, §5; epic). Tier L rules apply:
  no `double`, no `System.Math`, no `Stopwatch`, no `Console`, no `Task.Run`, no enumeration of `Dictionary`
  or `HashSet`, no culture-dependent parsing. File reading is allowed; file watching lives in the host, not
  here.
- **JSON with System.Text.Json**, comments and trailing commas allowed (design §7). No reflection-based
  serializer (principle 8); CLI output goes through source generation. Numbers are kept as their decimal text
  so `m3-defs-binding` can parse them exactly, never through `double`.
- **Every content error names pack, file and line** (design §7, moddability rule). A bad pack fails at load;
  a later stage runs only when the earlier ones found none (epic, *Precise errors*). This goal is stage (a),
  run as reading then ordering (*Done when*).
- **Load order** follows declared dependencies with ties broken by pack ID; a player-chosen order replaces the
  tie-breaking; a player order that puts a pack before a pack it depends on is a load error naming both
  (design §7; epic).
- **A file in a later pack overrides by path** in the layered lookup; defs override by ID, not by path
  (epic, *Decisions already made*).
- **A pack whose compatible game versions exclude the running game is a load error** (epic). The running game
  version is passed in by the caller (the game); the engine has no game version of its own.
- **A pack that carries code** is flagged in its manifest and listed; its code is not loaded before M6.
- **Packs are untrusted input**: bounds-checked readers, size limits, no path leaves the pack, fuzz tests
  (design §8).
- **A key repeated in one JSON object is an error** naming both lines (decided under the 2026-12-09
  delegation): last-one-wins would silently hide a modder's mistake, and patching needs one value per field.
- **Packages:** System.Text.Json and System.IO.Compression are part of .NET; CsCheck is a test tool design §11
  names and already has its version line in `quality/Packages.props`, so the test project only references it.
  No new package line.
- **Results are the same on every machine**: file lists are sorted by the agreed path rule, never taken in
  the order a file system or archive returns them.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence for
  trade-offs, never copied.

## Approach
0. This branch is made from `main`. If the empty `Economicon.Content` project is not on `main` yet, only the
   spike (step 1) is worked; every other task is marked blocked "waits on the empty `Economicon.Content`
   project reaching main", and the orchestrating session restarts the autopilot when it lands. Each task
   merges `origin/main` first.
1. Spike the reader: at least two candidates, measured on the `content-read`-size file and checked on the line
   cases, before any public surface (decision record).
2. The reader, the tree and the content error type, with the reader's fault tests and its fuzz target.
3. Manifests (with the public pack-part check in Core) and folder packs with path containment, with their
   faults.
4. Zip packs with limits, the lying-header and bomb archives, and the archive and manifest fuzz targets.
5. The layered lookup and per-pack listing.
6. Load order with player order, the reasons and the load-order faults.
7. `econ content validate` and the lookup print, the precise-errors tests, the mod-pack proof.
8. The `engine:pack-order` scenario and its baseline; last, merge `origin/main` for
   `m1-determinism-analyzers` if it has landed (the last *Done when* item).

Rejected: `JsonDocument` or `JsonNode` with positions recovered afterwards (they expose no source offsets, so
lines would be guessed); binding manifests straight to records with `JsonSerializer` (its errors give JSON
paths, not lines, and lose whether a field was written); extracting archives to disk (a path risk, and
slower); taking files in the order the file system returns them (differs between machines).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build. Loading runs as a background job
(design §4.2), so it may allocate; nothing here runs inside a tick.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `pack-order`: 200 pack manifests, 3 dependencies each, read and ordered | median ≤ 50 ms | provisional |

The manifests are generated into folder packs before timing; the timed part reads them through the public
loading API and orders them. Provisional budgets follow the epic's rule: agents may tighten one from their
measurements, never loosen it; a miss is parked as a question with the measurements while other tasks go on.
A miss measured while other lanes run is re-measured once the PC is quieter before it counts. The reader's
time on the `content-read`-size file is recorded for `m3-defs-binding`, not budgeted here. Developer loop: no
new limit; fuzz runs over the fast gate's time go in the slow tier. The summary states the full gate's time
before and after.

## Moddability
This goal is the path every mod takes: a mod is a pack with the same manifest as the base game, ordered by its
declared dependencies, and its files replace same-path files of earlier packs. The base game's pack goes
through the same public loading call as a mod's, with no base-only path. A player order is honoured when it
breaks no dependency. A pack that carries code is named as such, so a game can show it to the player (design
§7.1). Pack IDs follow the same character rule as the pack part of every `pack:name` ID, so a mod's IDs are
valid engine IDs. No hooks, callbacks or options for modders. Proof: the *Done when* item "A mod pack loads
the way the base game does".

## Visibility
- `econ content validate <packs> --json`: packs in load order with ID, version, dependencies, the reason for
  each position and whether it carries code; every error with pack, file, line, column, stage, kind and IDs.
  Bounded, with totals and paging; documented exit codes 0, 1, 2, 3.
- The layered lookup for one path (its source pack and the packs it overrides), from `econ content --json`.
- The content error's JSON form is the one every later M3 stage prints.
- Before a task is done, its author runs these on the test pack sets and says in progress.md what was seen.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the reader's design from the spike; the tree's form
and which parts are public (keep public what callers outside the assembly need; `m3-defs-binding` may later
make more of it public for module def types); the column unit (default: as editors count, in UTF-16 code
units); the manifest file name and field names; version and game-version-range syntax; whether dependencies
carry version ranges (default: no, by ID only, since nothing needs one and adding them later breaks no pack);
the pack ID length limit; the form of the public pack-part check; the path comparison rule (default: ordinal
and case-sensitive, with two paths in one pack differing only in case an error, so Windows, Linux and macOS
agree); the limit values (file size, archive size, entry count, compression ratio, nesting depth); how links
and junctions are detected; the content error's shape and kinds' names; how a player order is given and
checked; whether a content pack may use the pack ID `engine`; the `econ content` options and output shape
beyond the items above, including what `validate` does with no game version given (default: the check is
reported as not run); the default page size; how the fuzz inputs are generated beyond the minimum and the
per-case timeout; how test archives and line-end test files are made (generated in tests or committed);
file layout and names.
**Decided by agents under the 2026-12-09 delegation, listed in the summary for the owner's review after the
fact:** a repeated key is an error; dependencies name packs by ID only (if kept); a player order must name
every pack exactly once; the path comparison rule; stage (a) runs as reading then ordering.
**Owner decides (park in questions.md):** loosening the budget; re-recording a baseline; any package; any
process file; anything that weakens a check; any departure from the design; any game-design or creative
content.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the loading API, packs, manifests, the lookup, the content error, the
  reader's public parts, and the smallest `NamespacedId` addition needed to check a pack part alone

## Risks and unknowns
- **Line numbers.** System.Text.Json's reader gives byte offsets, not lines, for values; its exceptions give
  lines only for syntax errors. The spike settles how every value keeps its line and column.
- **Line ends in test files.** Git on Windows may check committed test files out with CRLF, which would change
  both line-end tests and the folder-versus-zip byte comparison. Generate those files in the test, or mark
  them so Git keeps their bytes, and say which in progress.md.
- **The empty `Economicon.Content` project is not on `main` yet.** See *Approach*, step 0.
- **Different machines, different file systems.** Folder enumeration order, case sensitivity (Windows and
  macOS ignore case, Linux does not) and Unicode forms of file names differ; the path rule and sorting make
  the file list the same everywhere, and CI checks it on three machines.
- **Untrusted archives.** Headers can lie about sizes, entries can use `\` or `..`, a small file can unpack
  to gigabytes. Limits count bytes actually read; fuzz tests cover the readers.
- **Link tests on every machine.** Creating a symbolic link on Windows may need rights the CI runner or a busy
  PC lacks; `check.ps1` fails a skipped test, so the test must work everywhere (for example a junction on
  Windows and a symbolic link elsewhere).
- **The pack ID `engine`.** The engine already names its own systems and scenarios `engine:...`; a content
  pack with that ID could collide with them once defs exist. The choice is recorded (*Agents decide*).
- **The reader is shared by every later M3 child.** `m3-defs-binding` starts in parallel and binds from it;
  a reader too slow or with the wrong shape would cost that lane. The spike measures at its size first.
- **Analyzers land later.** `m1-determinism-analyzers` may flag code here; see the last *Done when* item.
- **Shared PC and lanes.** The bench reads files on a busy PC; judged as in *Performance*.
- **Context size.** Plan the spike and the reader's implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- content validate <the test pack set the summary names> --json`:
   exit 0, the packs in load order with the reason for each. The same with the seeded broken sets: exit 1 and
   one error per fault, each with pack, file and line.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json`: exit 0, `engine:pack-order`
   with its number and baseline.
4. Read in `work/m3-content-packs/progress.md`: the reader spike's decision record with its measurements.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
