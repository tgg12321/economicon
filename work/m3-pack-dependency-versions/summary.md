# Mods that say which versions they need

## For the owner
**What changed for you:**
- A mod can say which versions of the mods it needs it works with
- A version that doesn't fit is an error naming both mods and the line
- Every mod written so far loads exactly as it did before

**Before you merge:**
- Loading now refuses a span of versions nothing could ever fit; before it allowed it
- The list of needed mods you can read out changed shape; nothing outside reads it yet
- One Linux check went red on an unrelated wobble; read the fresh run on the request

## Details

### What was built

A dependency in a pack's manifest may now carry a version range, written in exactly the notation
`gameVersions` already uses and read by the same reader, so the two fields can never drift:

```json
"dependencies": [
  "testpack.base",
  { "id": "testpack.base", "versions": "[1.2.0,)" }
]
```

An entry that is a bare pack-ID string still means what it always meant: any version of that pack (A7 gives
the object form with no `versions` field the same meaning, so the two forms can never say different things).

- `PackVersionRange` (renamed from `GameVersionRange`, A3) is the one range type both fields write. It now
  refuses a range no version at all could match - `(1.0.0,1.0.1)`, `(1.0.0,1.0.0)`, `[1.0.0,1.0.0)`,
  `(2.0.0,1.0.0)` - for a dependency range and for `gameVersions` alike, closing the `m3-content-packs`
  follow-up that its own doc comment already promised this.
- Reading faults, each one fault at its own line with pack, file, line and the IDs involved: a range that is
  not a range (`malformed-dependency-versions`, its own kind per A4), a range nothing can match, an entry
  with no pack ID, an unknown field, a field of the wrong type, a malformed pack ID, and an entry that is
  neither form (a number, `null`, an array) as one `wrong-field-type` on `dependencies`.
- `PackOrder.Of` reports a new ordering fault, `dependency-version-mismatch`, once per dependency entry whose
  pack is present at a version outside that entry's range, at the line the range is written on, naming both
  packs, the version found and the range wanted, with the pack and the dependency as its IDs. A pack set with
  one has no load order. No fault is a follow-on of another: a dependency the set has not gets only the
  missing-dependency fault; a pack depending on a pack that has a version fault gets no fault of its own; a
  version fault and a cycle fault on the same entry are each reported.
- `econ content validate` shows it: `--json` lists each dependency as `{"id":...,"versions":...}` with
  `null` for an entry that named a pack by ID alone, and the text line reads `needs:testpack.base@[1.2.0,)`.
  Totals, `limit`, `skipped`, paging (A32) and the exit codes 0, 1, 2, 3 are unchanged.
- Three test packs under `testmods/packs/` prove it through `PackSet.Open` alone, with the base pack handed
  over as one source like any other: a mod whose range fits loads after the base pack, the same mod with a
  range that misses gets the fault and no load order, and the same mod naming the base pack by ID alone loads
  as it did before.

**How to see it working.** From this worktree:

```
dotnet run --project src/Economicon.Cli -- content validate testmods/packs/testpack-base-game testmods/packs/testpack-mod-with-a-range-that-fits testmods/packs/testpack-mod-with-no-range --json
dotnet run --project src/Economicon.Cli -- content validate testmods/packs/testpack-base-game testmods/packs/testpack-mod-with-a-range-that-misses --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
pwsh -NoProfile -File scripts/check.ps1 -Full
```

The first exits 0 with each dependency listed with its range (`null` for the ID-alone mod). The second exits 1
with one fault, `dependency-version-mismatch` at `pack.json:8:42`, message "pack
'testpack.asks-for-a-later-base' needs pack 'testpack.base' at versions [2.0.0,) and the one being loaded is
1.0.0", and no pack in the load order. Drop `--json` from either for the text form.

### The review

**Adversary round 1: SHIP.** No blocking finding. It ran the full gate in its own worktree (GREEN in 501.7s)
and confirmed CI green on all five jobs; it could not break a *Done when* item, make two runs diverge, break a
budget, find something a mod cannot reach or an agent cannot see, or find a crossed guardrail. Its own probes:
`econ bench engine --against <merge base>` gave `engine:pack-order` a median ratio of 1.0011 inside the 5 %
tolerance with allocation unchanged; 2000 packs with an out-of-range dependency each gave 5,994 faults with
bounded output in 581 ms; the same faulting set in sorted, shuffled and reversed order gave a byte-identical
fault list; and seven of eight mutations of the new code were caught by the suite.

The eighth was not, and is **fixed in this branch**: the version fault's line was pinned only where a manifest
is read, never where the fault lands, because every test manifest wrote its entry on one line.
`PackOrderTests.Of_ADependencyWrittenOverSeveralLines_PointsAtTheRangeAndNotAtTheEntryItOpensWith` now writes
an entry over several lines and holds the fault to the range's own line; re-applying the mutation fails it.

**Nothing disagreed with.** The adversary's other notes are all accepted as true and listed as follow-ups
below; none is reached by what this goal built.

### Decisions made for you (goal.md gave these to agents)

Every one of them is reversible; `progress.md` has the full record with the sources read, and `questions.md`
has what each would cost to change.

- **A2, the entry form.** A dependency entry is either a pack-ID string, as today, or an object with `id` and
  `versions`. Read this session: Factorio's prefix-operator-and-version string (lua-api.factorio.com) and
  npm's ID-to-range map (docs.npmjs.com). Only the object form carries a two-sided interval, so both fields
  write the same text through the same reader; a later field (optional, load-before, incompatible-with) is a
  new named field whose absence means today's meaning, so it cannot reinterpret an entry written now.
- **A range nothing can ever match is now refused for `gameVersions` too.** This refuses one manifest form
  `main` accepts today - a range that could never have loaded beside any version of the game. A test reads
  every `pack.json` committed in the repo and shows none of them writes one.
- **The `econ content` JSON shape changed.** A dependency that was a bare string in `dependencies` is now an
  object with `id` and `versions` (A9). Anything outside this repo reading the old shape would break; no game
  pack exists outside the repo yet, which is why it is recorded for you now.
- **A3** the range type is `PackVersionRange`, not `GameVersionRange`, since both fields write one.
- **A4** a malformed dependency range gets a fault kind of its own, not `gameVersions`' kind, so a tool can
  tell a modder which field to fix.
- **A5** the version found and the range wanted are named in the fault's message, not added as structured
  fields, as the game-version fault already does.
- **A6** one pack named twice is two dependencies, each checked on its own, each out-of-range entry its own
  fault at its own line.
- **A7** an entry naming a pack and no versions means any version of it, as the bare pack ID does.
- **A8** a dependency keeps two places, one for the pack ID and one for the range, so a fault points at the
  line that has to change.
- **A1** proof that needs this PC (the speed numbers, the game repo's gate, CI) is recorded output in
  progress.md, not a test.

### Decision records in progress.md

- **How does a dependency entry carry a version range?** (T1) The object form, against Factorio's string form
  and npm's map, checked against the rule that a later field must not reinterpret an entry written now.
- **The JSON and text shape of a dependency in `econ content` output** (T5) An object with the manifest's own
  two field names, against a second parallel list of ranges (npm's own workaround) and encoding the range
  inside the string.
- **What a range on every entry costs** (T7) 200 packs, bare against ranged, through `PackSet.Open`: bare
  medians 14.40 to 16.94 ms, ranged 14.24 to 15.35 ms - the ranged form was the faster of the pair in three
  of four, which is noise either way, and both are a third of the 50 ms budget. Allocation rose from 24.79 MB
  to 31.09 MB over 21 ticks, about 300 KB per load of 200 packs: the ranges and entry objects themselves.
  `engine:pack-order`'s own bytes are unchanged at 24.02 MB, because its manifests still write bare IDs.

### Speed

`econ bench engine` in Release, exit 0, 20 of 20 scenarios passed, three times. `engine:pack-order` median
15.49 to 18.02 ms against a 50 ms budget, 99th percentile and maximum well under 150 ms, and inside its
committed baseline's tolerance (the adversary's `--against` run put the ratio at 1.0011). The scenario's
manifests, budget and baseline are untouched.

The full gate here: **GREEN in 372.0s** at the merge base against **GREEN in 407.5s** at T6, 35.5s more
(9.5 %), all of it in the tests - the fuzz target now covers both entry forms, the 720-order determinism test
runs a second time over six packs with a range on every entry, and the new range, fault, CLI and committed-pack
tests run beside the old ones.

### Notes for review from `check.ps1 -Full`

- `src/Economicon.Content/PublicAPI.Unshipped.txt : changed` - the declared public API, which goal.md lists
  under *Owner files this goal may change*: the dependency's range and its place, the renamed range type
  (A3) and the two new fault kinds. T1, T2 and T3 each give it a reason in progress.md.

No test was removed, renamed or skipped (checked by diffing the sorted list of test method names against the
merge base), no suppression was added, no analyzer or quality setting changed, no package version moved and no
CI step was removed or allowed to fail.

### Parked questions

None. Every question this goal raised was an implementation choice and was decided with evidence (A1 to A9
above).

### Follow-ups (one line each, none reached by this goal)

- The text line joins dependencies with a comma and a range contains one, so
  `needs:a@[1.0.0,2.0.0),b@[1.0.0,)` is ambiguous where the `--json` output is not.
- `CommittedPackTests` scans the live worktree for `pack.json` rather than the committed files, so scratch
  packs written in the worktree can fail it; scoping it to the committed file list would close that.
- `PackManifestFuzzTests` reaches the new entry form thinly (37 to 42 ranged manifests of about 530 read over
  10,000 cases) and nothing holds that number above zero.
- `PackDependency` is a four-member positional record struct, so a later field on an entry rewrites its
  constructor and declared API even though the manifest field itself is additive.
- `samples/SampleBasePack/pack/pack.json` still writes bare IDs, so a modder copying the sample never sees a
  range; the committed packs had to stay unchanged this goal.
- A JSON escape inside a range is reported as malformed with the escape printed literally - pre-existing in
  the shared value reader, identical for `gameVersions` on `main`.
- A manifest's `dependencies` array is unbounded and each entry's JSON is now about three times the bytes, so
  one pack with an enormous dependency list prints in full inside the packs listing. Pre-existing.
- A reading fault names the pack by the folder it was found in, not by the ID the manifest declares (noticed
  in T2).
- `CommittedPackTests`' recorded load order has to gain a line when a pack is committed, and only the test
  failing tells its author so (noticed in T6).
- `WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` failed once at the start
  of T7 and passed on every run since, including both full gates. It is in `Economicon.Sim`, which this goal
  does not touch.
- The bench fixture race `m3-content-packs` found (`PackOrderLoad.WritePacks` rewrites its fixture folder
  non-atomically) is still there and was not hit by anything here.

### The gate

`pwsh -NoProfile -File scripts/check.ps1 -Full` here at the head: **GREEN in 382.7s** (build 10.3s, tests
370.5s, guard scan 1.8s), with the one `PublicAPI.Unshipped.txt` note above. The gate in `../tradegame-game`
built against this worktree: GREEN in 10.2s, with `git -C ../tradegame-game status --porcelain` printing
nothing before and after.

**CI needs one more look.** The run at the previous head was green on all five jobs. The run at this head
(before the finish commit) was green on windows-latest, macos-latest and native-aot, and red on
ubuntu-latest on one allocation test in the simulation code this goal does not touch
(`Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`, 240 bytes out either way); `compare-trails`
went red only because that job then skipped writing its Linux hash trail, leaving nothing to compare. The
same test failed once on this PC early in the goal with the opposite sign and has passed in every run since,
including all three full gates here, which is why it is read as that test's own flakiness and not as this
goal's doing - it is listed as a follow-up above. Re-running a job is not something an agent may do here, so
the finish commit re-runs the whole workflow; the result on the pull request is the one that counts.
