# Game worlds built from content

## For the owner
**What changed for you:**
- Worlds are now built from the content packs a game names
- A data mod can change engine numbers and starting values
- Many worlds share one copy of the content, at no extra cost

**Before you merge:**
- Your second check shows no packs by design; use the new sample run to see content

## Details

### What was built

Content now reaches the world. A world is built from a loaded defs database (`WorldBuilder` /
`ModuleBuilder.Defs`, read back as `World.Defs`), and one database is shared by every world built from it:
eight `core-load` worlds hold 20,001 distinct def objects between them, the same number the database holds.
A system reads a def by dense ID or by content reference at 0 bytes a tick, and a content reference in a
table-store column or an entity component is covered by the state hash.

Def types enter the registry only through `IModule.RegisterDefTypes`; the engine's own types
(`EngineDefsModule`, `ContentReadLoad`'s four, `InputBindingDef`) go through the same call, and
`econ content validate` takes its types from the modules in the catalog with nothing handed in beside it.
A scenario file names its packs at format version 3 (`docs/formats/scenario-file.md`); `econ run` loads them
through `ContentLoad.Of`, the same public call a mod's pack goes through, and refuses a missing or faulty
pack with the content error (pack, file, line) and `econ content validate`'s exit code. A scenario naming no
packs runs exactly as before.

Six engine world settings (chunk size, store-hash interval, command and event capacities among them) are one
`engine:world-settings` def, and every registered tunable's default is a def of its own
(`engine:tunable-default-whole`, `engine:tunable-default-fixed`). The sample data mod patches one of each,
and a world built from base pack plus data mod carries the patched values where one built from the base pack
alone carries the base ones. A running world shows every change the mod makes - added, replaced, patched,
removed, and inheritance through a patched parent - read by a system; removing a def another def still refers
to fails at load, naming pack, file and the referring def, and no world is built.

Defs and the ID table are reachable by `pack:name` through M2's state queries, so `econ inspect --json` prints
a def's fields and the ID table from a run or a snapshot, and the control API answers the same query through
the same path. `econ bench` gained `engine:core-load-8-worlds-from-content` with its first baseline, and it
joins the nightly job through the `engine` suite with no workflow edit.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run --project src/Economicon.Cli -- run scenarios/pack-load.json --json
dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run --project src/Economicon.Cli -- inspect <a run's snapshot> def/sample:thing-002 --json --pack samples/SampleBasePack/pack
```

`scenarios/core-load.json` is deliberately left naming no packs (T4, T13): it is the flagship determinism
scenario and tying it to a fixture pack would move its hash trail for no gain. `scenarios/pack-load.json` is
the shipped scenario whose world is built from a pack, and every run's `--json` now carries a `packs` field.

### Gates

| Gate | Result |
|------|--------|
| `check.ps1 -Full` here, on `f217f1d2` | **GREEN in 935.8s** (build 44.3s, tests (all) 885.6s, guard scan 5.9s) |
| `../tradegame-game` built against this worktree, nothing in that repo changed | **GREEN in 6.2s**, `git status` clean afterwards |
| CI run 50069914789 on the finish commit `7f9118a7` | **GREEN**, all eight jobs |
| CI run 50059452883, the earlier head `f217f1d2` | 5 of 7 jobs green; one macOS timing flake, settled by the green run above over the same code |

**Status: ready.** The branch head is green here and on CI. One earlier CI attempt had the macOS
`check` job fail a single case of a 10,000-case content fuzz test on a stopwatch
(`the load took 00:00:01.7549923` on a 482-byte def file) against `DefSetFuzzTests`' flat one-second
per-case limit (`DefSetFuzzTests.cs:31`), the one CI limit that does not read `ECONOMICON_CI_TIMEOUT_SCALE`
(the macOS job sets it to 3); `compare-trails` then failed only because three of four trails arrived, and
the three that did were byte-identical. The test, `DefSet`, `DefBinder` and the registry the timed load is
handed are byte-identical to `main`, the same seed passes here in 42 s for all 10,000 cases, and the next
CI run over the identical tree passed every job, including macOS. It was the hosted runner. Making that
per-case limit scale with `ECONOMICON_CI_TIMEOUT_SCALE` like the others is a follow-up below.

### Adversary

- **Round 1** (commit `39e02448`): **FIX FIRST**, three blocking findings, all about what the owner can do
  from the command line: the shipped `econ` could not read the sample packs (→ T11), a pack-backed run wrote a
  replay no verb could play back (→ T12), and no shipped scenario named a pack (→ T13). Its probes of the
  mechanisms held: identical trails at 1 and 8 threads, the many-worlds bench inside budget with 0 bytes
  allocated, three mutations each caught by a named test.
- **Round 2** (commit `e89d7cd6`): **SHIP**. Each of the three fixes was reverted in the adversary's worktree
  and named the test that went red for it; it swept nothing new and found no check weakened by the fixes.
- **No disagreements.** Every round-1 finding was taken, as a task or as a follow-up below.
- Round 2's own notes, carried here rather than fixed: a peers run's `--json` does not carry the `packs`
  field the single-world summary gained; `replay` and `bisect` with a faulty pack write a text fault and exit
  1 without a JSON object, the same shape `econ inspect` has today.

### T14, after round 2

The full gate came back red on `ControlRequestFuzzTests.Serve_OfManyRequestsAtTheHeaderAndContentLimits_…`,
a slow-tier fuzz test this branch does not touch (`src/Economicon.Session` and its tests are byte-identical
to `main`). One draw in 300 cuts a message to zero bytes, and a connection carrying no bytes is not a request:
the host returns without writing, which the test then failed for not answering. The host was right, so the
claim was stated correctly and the host's behaviour on an empty connection was first written down as a test
of its own. No limit or expectation moved.

### Assumptions (reversible; questions.md holds each in full)

- **A1** The defs database is optional on the world builder, so existing worlds build unchanged.
- **A2** The new scenario format still reads the files written for the old one.
- **A3** The nightly benchmark job is left alone unless the evidence says otherwise.
- **A4** A world given no content gets its own empty database, not one shared copy.
- **A5** A run is refused over content its modules cannot read, never quietly ticked without it.
- **A6** A run checks no game version and registers no rule values when it loads its packs.
- **A7** The module that brings the engine's def types is named for all of them, not one.
- **A8** A default for a tunable no loaded module registered is ignored, not refused.
- **A9** A broken reference now names the def that holds it, not just the field.
- **A10** The stand-in mod now also sees the stand-in base game, as a real mod does.
- **A11** Eight worlds built from content are held to eight times one world's time.
- **A12** The whole ID table is asked for by one word, with no section named.
- **A13** A def read through a state query carries its values, not where they were written.
- **A14** A pack that will not load stops the inspection and is said on the error stream.
- **A15** *Owner review:* a replay now records the size of the content its run read, and a playback whose
  content does not match that number is refused (exit 2) rather than quietly computing another run. The
  content fingerprint in `m3-schema-session-checks` replaces the count later.

### Decision records (progress.md holds the options, sources and evidence)

- **T1** Def types are declared by a second `IModule` member, `RegisterDefTypes`, gathered by
  `ModuleDefTypes.Of`; the registry closes at the end of the pass, so "through a module or not at all" is
  enforced, not a convention.
- **T2** A world gets its database through `ModuleBuilder.Defs`, kept on `World.Defs`; the hash covers a
  reference by its dense ID.
- **T3** A scenario names `packs`, paths to pack folders or archives resolved against the scenario file, at
  format version 3, with load order left to `PackOrder`.
- **T4** Six settings as one `engine:world-settings` def, the record in `Economicon.Content` and the module in
  `Economicon.Sim`, resolved once when content is handed to the builder; the host's numbers stand when no pack
  wrote the def, and an out-of-range value is refused naming the field.
- **T5** One def per tunable in two typed def types, read once per build and applied inside
  `WorldTunables.Add<T>` before the slot is made; the module's registered number stands where no pack gives
  one, and a wrong kind or out-of-range value is refused naming the tunable and the def.
- **T8** The many-worlds scenario loads the 20,000-def pack the suite already writes plus a one-def pack of
  its own holding the world settings those worlds were built with.
- **T9** A def's fields for a state query come from a location-free walk (`DefWalk`) shared with the printer,
  so `econ content def` prints exactly what it printed before; a snapshot query reaches content through the
  one load function `--pack` already used.
- **T10** A replay records the number of defs its run's world read, in the head, raising the replay format
  from 1 to 2 (no replay file is committed anywhere).
- **T11** The sample base pack's module joins the shipped catalog rather than every content verb gaining a
  `--module` flag.
- **T12** One helper, `NamedPacks.Read`, serves `replay`, `bisect` and `inspect`; `bisect` re-simulating a
  divergence needs the same content and gets it.
- **T14** The fuzz test names the empty draw rather than the shared damage helper refusing to empty a message,
  which would take the zero-byte input away from five other fuzz tests that want it.

### Notes for review from `check.ps1 -Full` (14 lines, none a failure)

- `.github/workflows/ci.yml:265` and `:275`, and `ci.yml : changed (CI)`: the NativeAOT replay step now
  derives `--pack` per scenario from the scenario file with `jq`, because a recording of a world built from
  content is refused without its packs (T12/A15); without it the step would have failed the day
  `scenarios/pack-load.json` was added. The two removed lines are the comment and the command they replaced.
  No step was removed and none is allowed to fail.
- Two renamed tests, `ContentRules_WithNoDefTypesHandedIn_…` and `ContentValidate_WithNoDefTypesHandedIn_…`:
  T1 removed the handed-in registry those names describe; both tests still exist under names that match what
  they now check.
- Four `PublicAPI.Unshipped.txt` files (`Economicon.Content`, `.Core`, `.Persistence`, `.Sim`): the declared
  public API for the builder's database input, the `IModule` def-type call, the world-settings and
  tunable-default def types, the state-query additions and the replay head field.
- Six goldens: `InspectDefJson`, `InspectIdsJson`, `ReplayJson`, `RunRefusedJson` and the two
  `Replay.*.verified.txt`: the def and ID-table query output (T9), the run refusal over a faulty pack (T3) and
  the replay head's new field (T10).

### Parked questions

None. Nothing in this goal reached the owner's bar; every open choice is an assumption above.

### Follow-ups (not tasks; nothing in the repo reaches them today)

- A scenario whose pack uses the engine's own def types must also name module `engine:defs`; the id is in no
  document and the `unknown-def-type` fault does not hint at it.
- Two `engine:world-settings` defs across packs pass `econ content validate` and are refused only at run time;
  and no cross-field check exists on world settings (a payload limit above its capacity validates clean).
- A tunable default naming a tunable no loaded module registered is ignored and nothing flags it (A8).
- `samples/SampleBasePack` now references `Economicon.Sim`, so it is no longer an example of a code-free pack.
- A bisect takes one pack list for both runs; two runs over different pack sets cannot be compared.
- `econ run --peers N --json` does not carry the `packs` field a single-world run gained.
- A `Fixed64` default outside its range prints the raw step in the refusal, which a modder cannot read;
  `Fixed64` has no `ToString` yet.
- A snapshot's `IdTable` still leaves its content section empty, which is why `--pack` is needed on `inspect`
  at all; filling it belongs to `m3-save-pack-changes`.
- Every `econ inspect` query refusal ends in `(Parameter 'query')`, pre-existing on every form.
- The sim test helper `SampleContent.Of` does not run `WorldSettingsDef.Check`, so a test loading a bad mod
  patch sees the builder's refusal rather than the content error. Test-only.
- `StocktakeModule.RowOf` is a linear scan over the IDs it was asked about; fine at seven.
- `BaseBuildCacheTests` times out at its 2-minute base-build limit on a loaded machine and passes alone;
  pre-existing, and it will flake again under "the PC is never quiet".
- `FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_…` went red once in this session's first full gate
  and green on its own and in the second: the ratio it asserts falls when the whole suite competes for the
  CPU. It is a performance threshold, so only the owner moves it.
- Several fast tests brushed the 3-second fast-tier limit while four projects ran at once on the owner's
  gaming PC, each an order of magnitude under it alone. Worth a look at how that limit is measured.
- `DefSetFuzzTests`' per-case limit is a flat one second that ignores `ECONOMICON_CI_TIMEOUT_SCALE`,
  unlike the rest of the CI limits; it flaked once on a hosted macOS runner and passed on the next run over
  the same code. Making it scale like the others is a performance threshold, so it is the owner's to move.

### Performance

`engine:core-load-8-worlds-from-content`: median 17.52 ms, 99th 17.97 ms, maximum 17.97 ms, 0 bytes, against
a budget of 32 / 55.2 / 111.2 ms (eight times one `core-load` world, A11) - 55 % of its median budget, and
level with the three eight-world variants that read their settings from the host (17.88 / 18.07 / 18.68 ms).
`engine:core-load` itself: 1.74 / 1.93 / 2.75 ms, inside its M1 budget of 4 / 6.9 / 13.9 ms and faster than
its stored baseline, which was **not** re-recorded. `benchmarks/baselines.jsonl` gains exactly one line.
`econ bench engine --against main --json`: 32 scenarios, 32 passed, 0 failed, exit 0, nothing allocated.
Machine: AMD Ryzen 9 9950X3D, 16 logical processors, Release, the agent job pinned to processors 16-31, the
owner's game running.

### Moddability evidence

`git grep -l -i -E "SampleDataMod|sample\.mod" -- src/ samples/ tests/` returns ten files: the mod's own two
pack files and eight test files whose own names carry the mod's folder name. No file under `src/`, no base-pack
file and no test helper. `git grep -i testmod -- src/` returns nothing: no engine file names the stand-in mod.
