# Pack dependency versions: an optional version range on each dependency, checked when packs are ordered, with a precise fault when a dependency's version is outside it

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-10, drafted by Claude under the owner's go-ahead of 2026-12-10, from his decision of the same day ("I do think we will ultimately need mod versioning and may as well plan on it now")
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Mods that say which versions they need
**Summary:** Lets a mod say which versions of the mods it needs it works with, written the same way as the game versions it supports. A needed mod at a version outside that gets an error naming both mods, both versions and the line. Mods that name no versions load as today.
**You'll get:**
- Mods can say which versions of the mods they need they work with
- An error naming both mods and both versions when they don't fit
- One way of writing versions, for the game and for other mods
- Every mod written today keeps loading exactly as before

## Why
`m3-content-packs` (on `main`) gave every pack a manifest, `pack.json`, with a version of three numbers
(questions.md A16), compatible game versions in bracket notation (A18), and dependencies named by pack ID
alone (A17). Its goal.md left version ranges on dependencies to agents with the default "no, by ID only, since
nothing needs one and adding them later breaks no pack", and A17 took that default. On 2026-12-10 the owner
decided mod versioning will be needed and should be planned now. Today a pack that needs a feature added in
version 1.2.0 of another pack cannot say so: it loads beside 1.0.0 and fails later, far from the cause, or
silently. Design §7 lists "dependencies on other packs" in the manifest and says every content error names pack,
file and line; this goal makes a dependency able to carry the versions it needs and makes a mismatch one of
stage (a)'s ordering faults. Doing it before game packs exist outside the repo keeps it purely additive.

## Done when
- [ ] **Manifests.** A dependency entry in `pack.json` may carry a version range written in exactly the
      notation `gameVersions` uses (A18: square bracket includes, round excludes, an open side is empty,
      `[1.2.3]` pins one version, a bare version is refused), read by the same reader, so the two can never
      drift. An entry written as today (a pack ID string) is still valid and means what it means today: any
      version of that pack. Each of these is a stage (a) reading fault at its line, with pack, file, line, the
      IDs involved and one test each: a range that is not written as a range; a range no version could match
      (for both a dependency range and `gameVersions`, closing the `m3-content-packs` follow-up that
      `GameVersionRange.TryRead("(1.0.0,1.0.1)")` is accepted against its own doc comment); a dependency entry
      of the new form with a missing pack ID, an unknown field, or a field of the wrong type; a malformed pack
      ID in the new form. The manifest fuzz target (`PackManifestFuzzTests`) generates and mutates entries of
      both forms and still runs at least 10,000 cases in `check.ps1 -Full`, each giving a manifest or one
      content error and never another exception.
- [ ] **Version faults.** When packs are ordered (`PackOrder.Of`, stage (a)'s ordering step), a dependency that
      is present at a version outside its range is a new ordering fault kind, added to `ContentErrorKind`. It
      names the pack, the manifest file and the line of the dependency entry concerned, the dependency's ID,
      the version found and the range wanted; its IDs are the pack and the dependency, as `MissingDependency`'s
      are. No fault is a follow-on of another: a missing dependency gets only the missing-dependency fault; a
      pack that depends on a pack with a version fault gets no fault of its own for that; a version fault and a
      cycle fault on the same entry are each reported, because each is a separate line a modder must fix. A
      pack set with a version fault has no load order, as with the other ordering faults. Precise-errors tests
      as `m3-content-packs` wrote them: a test pack set seeded with exactly one version fault makes
      `econ content validate --json` exit 1 and report it exactly once with pack, file, line, stage, kind and
      IDs, and nothing else; `ContentValidate_EveryKindOfOrderingFaultOnePerManifest_ReportsThemAllInOneRun`
      gains the version fault and still reports every kind in one run, and the reading-fault counterpart gains
      the malformed-range fault; the same packs without the faults exit 0 with no errors. Tests at the edges of
      a range: included and excluded bounds on both sides, an open side, a pinned version, and `(,)`.
- [ ] **Packs written today are unchanged.** Every `pack.json` committed in the repo (`samples/`, `testmods/packs/`
      and the test packs of `tests/Economicon.Content.Tests`) loads with the same load order, the same reason
      per pack and the same faults as on `main` before this goal; every existing `PackManifest`, `PackOrder`,
      `PackSet` and `econ content` test passes unedited, apart from tests whose expected JSON gains the new
      dependency field in `econ content` output (each named, with its reason, in progress.md). The six-pack set
      in all 720 orders still gives one load order, and the same set with a range every dependency satisfies
      added to each entry gives that same order in all 720.
- [ ] **A mod pack names the versions of the pack it needs.** Through the public loading API alone
      (`PackSet.Open`), with test packs that have no game meaning: a mod pack whose dependency on a base pack
      carries a range that includes the base pack's version loads after it; the same mod with a range that
      excludes it gets the version fault naming both packs and both versions, and no load order; the same mod
      naming the base pack by ID alone loads as it does today. The base pack goes through the same call as the
      mod, and no file under `src/` names any test pack.
- [ ] **Visibility.** `econ content validate <packs> --json` lists each pack's dependencies with their ID and
      the range each carries (none when the entry names an ID alone), and reports the version fault in the
      fault list in the content error's existing JSON form, with the same bounded output (total, limit, paging
      per A32) and exit codes (0 none, 1 content faults, 2 usage, 3 engine) as today. The text output shows a
      dependency's range beside its ID. progress.md shows both run on the test pack sets with and without the
      fault.
- [ ] **Benchmark.** `econ bench engine` in Release on the owner's PC exits 0 with `engine:pack-order` within its
      existing budget (median ≤ 50 ms; 99th percentile and maximum ≤ 150 ms, A39) and within its committed
      baseline's tolerance. The scenario's manifests are not changed (see *Performance*). The numbers are in
      progress.md.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job.

## Scope
**In:**
- An optional version range on each dependency entry in `pack.json`, in the `gameVersions` notation, read by one
  shared range reader; the entry form that carries it, beside today's bare pack ID.
- Refusing, where it is written, a range no version could match, for dependency ranges and `gameVersions` alike
  (the `m3-content-packs` follow-up on `(1.0.0,1.0.1)`).
- The reading faults of the new entry form and the new ordering fault for a dependency at a version outside its
  range, with the no-follow-on rule.
- `PackDependency`, `PackManifest`, `PackOrder` and the range type's declared public API for the above.
- `econ content validate` output (JSON and text) showing each dependency's range; the new fault in its fault list.
- Test packs for the new faults and the mod-pack proof; the manifest fuzz target covering the new form.

**Out:**
- **Optional dependencies, load-before rules and incompatible-with declarations.** `m3-content-packs` put them out
  of scope and this goal keeps them out (decided here, not left to agents). They are follow-ups for a later goal.
  The entry form chosen here must leave room for them: a later field on a dependency entry must not change what
  any entry written under this goal means.
- Choosing among several versions of one pack, fetching a matching version from anywhere, or any resolver: the
  packs are the ones the player has. Finding packs in user folders, downloading, Workshop, signing.
- Pre-release or build-metadata versions, and any change to how a pack's own version is written (A16 stands).
- Module versions and module dependencies (design §4; C# mod code is M6), and pack versions in the fingerprint,
  sessions and replays (`m3-fingerprint`, `m3-schema-session-checks`; they compare which packs and versions are
  loaded, not what a pack asks for).
- A JSON Schema for `pack.json` (`m3-schema-session-checks` writes schemas for def types).
- Saves with a changed pack list (`m3-save-pack-changes`); hot reload of a manifest (`m3-hot-reload`).
- Any change to the `engine:pack-order` scenario's manifests, budget or baseline.
- Any game-design content. Any change to `tradegame-game`.

## Decisions already made
- **The owner's decision of 2026-12-10:** packs get dependency versioning now. It supersedes the default
  `m3-content-packs` goal.md gave and A17 took ("by ID only"); the summary says so beside A17.
- **A dependency with no range keeps today's meaning** (any version of that pack), so no pack written before this
  goal breaks. Every existing manifest form stays valid.
- **One notation for every version range** a pack writes: the bracket notation of A18, with its two deliberate
  departures from NuGet's (a bare version is refused; a range nothing can match is refused where written). A
  modder learns it once, and one reader serves both fields.
- **Versions are compared as A16 defines them:** three non-negative numbers, compared part by part. No new
  version form.
- **A dependency at a version outside its range is a stage (a) ordering fault** (epic, *Precise errors*): it
  needs the whole pack set, so it is found when packs are ordered, never while one manifest is read. Ordering
  runs only when reading found no fault, as today. A pack set with any ordering fault has no load order.
- **Every content error names pack, file and line** (design §7); the version fault points at the manifest line of
  the dependency entry, as `MissingDependency` does, which is the line a modder edits.
- **The range check does not change load order.** Order still follows declared dependencies with ties broken by
  pack ID and a player order replacing the tie-break (design §7, `PackOrder`); a range only adds a fault.
- **`Economicon.Content` is tier L**: the analyzers and bans apply. Version comparison is integer comparison.
- **No new package.** Nothing here needs one.
- **Prior art is evidence, never a design to copy** (workflow doc, *Decide with evidence*). Factorio's dependency
  syntax (a prefix for optional dependencies, comparison operators and a version), NuGet's ranges and others may
  be read for trade-offs; the notation is A18's, already chosen.
- **Implementation choices are researched** and recorded (workflow doc).

## Approach
Where the code is today, on `main`:
- `src/Economicon.Content/PackManifest.cs`: `TakeDependencies` accepts an array of pack-ID strings and builds
  `PackDependency(Id, Where)` (`src/Economicon.Content/PackDependency.cs`); `TakeGameVersions` reads `gameVersions`
  through `GameVersionRange.TryRead`.
- `src/Economicon.Content/GameVersionRange.cs`: the bracket reader and `Allows(PackVersion)`; its
  `AnyVersionFitsBetween` misses exclusive bounds with no version between them.
- `src/Economicon.Content/PackOrder.cs`: `PackFaults` checks the game version and missing dependencies per pack in
  ID order, `CircleFaults` the circles; `PackOrder.PlayerOrder.cs` the player order. `PackSet.Open`
  (`src/Economicon.Content/PackSet.cs`) runs reading then ordering.
- `src/Economicon.Content/ContentErrorKind.cs`: `MissingDependency` (39), `GameVersionMismatch` (41) and the
  other ordering kinds; the new kinds are appended after the last value on `main`.
- `src/Economicon.Cli/ContentCommand.cs` (`Listed`, and the text line that joins dependencies) and
  `src/Economicon.Cli/PackListed.cs`: the `econ content` pack listing.

About five tasks:
1. Decision record: the entry form (see *Agents decide*), checked against the rule that a later optional or
   incompatible field must not change an entry written now; the range type shared by both fields; the
   no-match fix with its tests.
2. Manifests: the new entry form, its reading faults, the fuzz target extended.
3. Ordering: the version fault with the no-follow-on cases and the range-edge tests.
4. `econ content` output, the precise-errors sets, the mod-pack proof and the unchanged-packs checks.
5. The bench pass and the gates.

Rejected: a dependency range in a notation of its own (two notations for one idea, which a modder must learn
twice); checking ranges while one manifest is read (the other pack's version is not known then); letting a range
steer load order or pick among packs (there is one copy of each pack, and A26's order rules stand); making every
dependency carry a range (breaks every pack written today).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build. Loading runs as a background job
(design §4.2); nothing here runs inside a tick.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `engine:pack-order`: 200 pack manifests, 3 dependencies each, read and ordered (unchanged) | median ≤ 50 ms; 99th percentile and maximum ≤ 150 ms | `m3-content-packs` goal.md and A39 |

No new budget: the added work is at most one comparison of three integers per dependency entry, about 600 in the
scenario, beside reading 200 files from disk. The scenario's generated manifests stay as they are (bare IDs), so
its fixed fixture folder (A41) is reused and its committed baseline stays comparable; changing them would rewrite
the fixture and need a new baseline, which only the owner may record. The cost of the new form is recorded once
in progress.md instead: the same 200 packs with a range on every dependency, read and ordered through
`PackSet.Open`, median and maximum beside the scenario's. If that measurement is over the scenario's budget, it
is parked as a question with the numbers. A miss of the scenario measured while other lanes run is re-measured
once the PC is quieter before it counts. Developer loop: no new limit. The summary states the full gate's time
before and after.

## Moddability
This goal is for modders: a mod pack can now state which versions of the packs it needs it works with, and a
player gets a precise error naming both packs, the version found and the range wanted, instead of a failure
somewhere later. The base game's pack is ordinary here: a mod names its versions the way it names any pack's, and
the base pack goes through the same `PackSet.Open` call. A range uses the same notation as `gameVersions`, so a
modder writes versions one way. No hooks, callbacks or options for modders. Proof: the *Done when* item "A mod
pack names the versions of the pack it needs".

## Visibility
- `econ content validate <packs> --json`: each pack's dependencies with ID and range; the version fault with pack,
  file, line, column, stage, kind, IDs and its message naming the version found and the range wanted. Bounded,
  with totals and paging; exit codes 0, 1, 2, 3 as today.
- The text output shows each dependency's range.
- Before a task is done, its author runs these on the test pack sets and says in progress.md what was seen.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- The entry form for a dependency with a range. Default: a dependency entry is either a pack-ID string, as
  today, or an object with the pack ID and the range, with unknown fields a fault as in the rest of the manifest;
  the object keeps the range's own line and column and can take a later field without changing what an entry
  means. Field names follow A15's camelCase.
- Whether the range type keeps its name or is renamed now that it serves dependencies too (its declared API is
  still unshipped), and whether a malformed dependency range shares the game-version fault kind or has its own.
  Default: one type with a name that fits both, and a kind of its own for each field so a tool can tell them
  apart.
- Whether the found version and wanted range are carried only in the message, as `GameVersionMismatch` does
  today, or also as structured fields of the content error. Default: the message, as today; if structured fields
  are added, `GameVersionMismatch` gets the same ones so the two faults read alike.
- One pack ID named twice in one pack's dependencies, with ranges. Default: each entry is checked on its own and
  each out-of-range entry is its own fault at its own line; nothing accepted on `main` today is refused.
- The new fault kinds' names, the JSON shape of a dependency in `econ content` output, and the text output's
  form; how test packs are laid out (committed or generated, following T9 of `m3-content-packs`); file layout.
**Decided by agents under the 2026-12-10 go-ahead, listed in the summary for the owner's review:** the entry
form; that a range nothing can match is refused for `gameVersions` too, which refuses one manifest form `main`
accepts today (it could never load beside any game version).
**Decided in this goal:** optional dependencies, load-before rules and incompatible-with declarations stay out of
scope, as follow-ups.
**Owner decides (park in questions.md):** loosening the budget; re-recording a baseline; changing the
`engine:pack-order` scenario's manifests; any package; any process file; anything that weakens a check; any
change to A16's version form or A18's notation; any departure from the design; any game-design or creative
content.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the dependency's range, the range type if renamed or shared, and the new
  fault kinds

## Dependencies and blocked work
- M3: `m3-content-packs` on `main` (packs, manifests, load order, `econ content validate`, the `engine:pack-order`
  scenario), there. No other M3 child is needed; this goal touches no def, rule or database code.
- M1 on `main`: `m1-measurement` (bench host, baselines) and `m1-rng-ids` (`NamespacedId.ReasonItIsNotAPackId`),
  and the analyzers, all there. M2: none.
- No task waits on anything. Each task merges `origin/main` first.

## Risks and unknowns
- **The `econ content` JSON shape changes.** Dependencies listed as plain strings today gain a range; a test or
  an agent reading the old shape breaks. The new shape is recorded with its reason, and every test whose
  expected JSON changes is named in progress.md.
- **The no-match fix tightens `gameVersions`.** A manifest whose range no version can match, accepted on `main`,
  becomes a reading fault. A18 already says such a range is refused, and no committed pack uses one; the test
  run over every committed `pack.json` shows it.
- **A later optional or incompatible declaration.** The entry form must take it without reinterpreting entries
  written now; the decision record checks the chosen form against that.
- **The bench fixture race.** `m3-content-packs`' second review found two processes can race on the pack-order
  fixture folder (`PackOrderLoad.WritePacks` deletes and rewrites it non-atomically, still so on `main`). A flaky
  bench or slow test here may be that, not this goal: note it, re-run, and do not fix it here unless a gate
  cannot be made green without it.
- **Shared PC and lanes.** The bench reads files on a busy PC; judged as in *Performance*.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- content validate <the test pack set the summary names> --json`:
   exit 0, each dependency listed with its range. The same with the summary's seeded set: exit 1 and one error
   naming both packs, the version found, the range wanted, the file and the line.
3. The summary's run over the committed packs from before this goal: the same load order as before.
4. `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0, `engine:pack-order` within
   its budget and baseline.
5. Read in `work/m3-pack-dependency-versions/progress.md`: the entry-form decision record.
6. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
