# The idle game's rules

## For the owner
**What changed for you:**
- A whole small game: workshops make goods, goods sell, coins buy more
- Bots play it start to finish, and it always moves forward
- Every price, recipe and upgrade sits in files a mod can change

**Before you merge:**
- Three picks are yours: the game's numbers, its upgrades, what starting over clears
- One cloud test machine ran out of room; start that one again if it is still red

## Details

### What was built

`samples/IdleGame` is a game project of its own (sim tier L) that reaches the engine only through its public
API, with `samples/IdleGame/pack` as its base pack. Goods run in a three-step chain (ore, plate, tool); each
workshop runs one recipe, taking its inputs from the shared stock, working for the recipe's ticks and adding
its output, and a workshop without inputs waits. Each good has a `Fixed64` price that falls as it is sold,
recovers over ticks and drifts by a seeded amount inside the floor and ceiling its def gives. The player's five
commands - buy a workshop, buy an upgrade, sell, switch a standing order on or off, start the run over - are
actions with declared reads and writes and an instance payload reader, each invalid case refused with a
rejection event that changes nothing. Upgrade effects and the restart bonus reach output and price through the
rules layer against registered rule values. `samples/IdleGameMod/pack` adds, replaces, patches and removes one
good, recipe, workshop kind, upgrade, price limit and cost curve, and a scenario proves each change in the run.
`GreedyBot` and `RandomBot` reach the game only through the player's commands and play 100,000 ticks on four
seeds in the slow tests under invariants. `CatchUp.cs` runs missed ticks in bounded slices with two gauges
reporting progress, landing on the hash of the run played live. `econ bench idle` is the game's own benchmark
suite over 100,000 workshops.

**To see it working:**

```
dotnet run --project src/Economicon.Cli -- run scenarios/idle-restart.json --json
dotnet run --project src/Economicon.Cli -- run scenarios/idle-mod.json --json
dotnet run --project src/Economicon.Cli -- bench idle --json
dotnet run --project src/Economicon.Cli -- inspect --pack samples/IdleGame/pack --select idle:kinds
```

### Adversary verdict

**Round 1 (b315a704): FIX FIRST**, three findings, all accepted and fixed as T11 and T12, plus one already-red
full-gate test fixed as T10. **Round 2 (20b9e108): SHIP**, no findings; each of the four fixes proved by
reverting it behind an existing test and watching exactly the round-1 symptom come back. One disagreement, in
progress.md under T11: round 1 suggested that the founding ask whether a run ended on this tick and work the
count out from what stands, which is a read per workshop every tick at the benchmark's size; the fix taken
instead records what the game owes the world in the kind's store row, so the two counts are equal by
construction and nothing is read per workshop. Same behaviour, nothing per tick.

### Assumptions (reversible; full text in questions.md)

Three are marked for the owner's review:
- A1: the game is a three-step craft chain, a sliding market and three upgrades, with the numbers the decision
  record lists.
- A8: an upgrade's effects are written as pack rules, driven per upgrade by the game.
- A11: what starting over clears (stock, coins, workshops) and what it keeps (upgrades, standing orders, the
  bonus).

The rest:
- A2: catching missed time up is built in the game's own code, not added to the engine.
- A3: the workshops a game starts with come into being on its first tick.
- A4: when the stock cannot feed every workshop, the earliest ones start.
- A5: a sale is paid at one price, and the price falls once the sale is done.
- A6: a sale names the good by its number in the loaded content.
- A7: a workshop's price stops climbing at a ceiling instead of overflowing.
- A9: the three upgrades the base pack ships, their costs and what they do.
- A10: starting over is allowed on what this run has earned, not on a lifetime total.
- A12: the restart the base pack ships, and that its bonus is laid once per time taken.
- A13: nothing is produced on the tick a run is started over.
- A14: the game counts what each run made, used and spent, so the end can be checked.
- A15: the bots ship with the game and reach it only through a player's commands.
- A16: a bot's run is replayed from the commands the world queued, in this process.
- A17: the hundred-thousand-workshop measurement runs with the slow tests.
- A18: a recipe that names one good twice is refused, not read as one bigger input.
- A19: a broken recipe is named by its own id, not by the kind that runs it.

### Decision records (progress.md)

- T1: the shape of the output, cost and price curves, and the headroom they leave in `long` - the curves are
  data with a growth factor per step, leaving the greedy bot far inside `long` over 100,000 ticks.
- T2: how a tick's workshops are split and their stock changes combined - a chunked job whose per-chunk slices
  are combined in chunk order, the only option both parallel and exactly the single-threaded result.
- T3: how a price moves between ticks - a mean-reverting step with the band clamped, so the limits are an
  invariant and every number stays in the def.
- T3: where the drift's randomness comes from - the chunk job's own RNG, keyed by chunk and tick, the engine's
  answer to the same result at any thread count.
- T6: how to prove the game only uses the engine's public API - a build outside the solution, referencing the
  engine by path, with a negative probe that fails on `CS0122`.
- T7: how the end of a run is proved to add up - the tallies are state, so they are hashed, saved, replayed and
  visible to `econ inspect`.
- T7: how a bot's run is proved to replay - from the commands the world queued, in process, with no new
  dependency in the game's tests.
- T8: how a catch-up reports its progress - two gauges on the game's own meter, which keeps the caught-up hash
  equal to the hash of the ticks played live.
- T9: where a game's benchmark suite lives - a suite class of its own, rather than weakening the four tests
  that pin the engine's own scenario list.

### Notes for review (from `check.ps1 -Full`)

- `.github/macos-gate.slnf`: the two new sample projects appended under T1, so the macOS gate builds them.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: `DefDatabase.AllOf<TDef>()` made public under T1/T2, with
  its own test in `DefDatabaseTests`.
- `benchmarks/baselines.jsonl`: one line added under T9, the first baseline of the new `idle:game-load`
  scenario, recorded from five quiet passes. Nothing stored was changed or re-recorded.

### Parked questions

None.

### Follow-ups (not tasks)

- `econ run <scenario> --load <save>` throws `ReplayRecordedElsewhereException` for any scenario that names a
  pack; an engine bug on the failure path, reproducible on the pre-existing `scenarios/pack-load.json`.
- The served-world stop race in `Economicon.Cli.Tests`: `ServedWorld.AnswerPatience` is 250 ms, and
  `EndTheConnections` disposes the stop caller's stream under it, so a busy PC turns `host:stop` into
  "Unable to read beyond the end of the stream". Seen on four occasions, always green on its own and in the
  next run. An engine goal of its own.
- `econ run` has no scenario setting for the world's chunk size, and no option that makes a catch-up, so a
  scenario cannot show either from the command line.
- `econ inspect` names an entity component's rows by entity ID only, and inspecting a snapshot without the
  game's pack named fails with a store-size message rather than saying a pack is missing.
- `CommittedPackTests.TheSamplesDataMods` assumes each sample data mod declares exactly one dependency; a
  clearer message is the fix when a second mod of a pack arrives.
- The cost curve's load-time refusal of a growth factor outside 1.0 to 1024 has no test, matching the untested
  refusals beside it.
- `BuyWorkshopAction.Apply` no longer uses its `SystemContext`; the parameter stays because `IAction<T>`
  declares it.
- Round 1's three surviving mutations, each a guard against a mod-supplied extreme nothing in the repo reaches:
  the `cost + 1` floor in `Grown`, the exactly-at-threshold restart boundary and the one-tick floor in
  `SettleWork`. Also: `Market.UnitsToTheFloor` could overflow for a raw-1 sale impact with a near-maximal band,
  which no content can express today, and nothing tests a mod removing the good a standing order points at.
- A system that ran the buy or restart action mid-tick through `WorldAction.Run` would leave owned ahead of
  standing until the next PreUpdate and trip `idle:workshops-stand-as-owned`. Nothing does this today and a mod
  cannot reach another module's `WorldAction`.
- The 99th percentile budget of 1 ms is five times the worst quiet pass; a later goal measuring on a reliably
  quiet machine could tighten it toward 0.5 ms.
- The CI sample-validation step names both sample pack folders itself; that is CI's own documented command.

### Performance

`econ bench idle`, scenario `idle:game-load`, owner's PC (Ryzen 9 9950X3D, 16 logical processors, Release,
quiet), three passes against a budget of 350 us median / 1 ms 99th percentile / 6.9 ms maximum:

| pass | median | 99th percentile | maximum | hitches | bytes |
|------|--------|-----------------|---------|---------|-------|
| 1 | 182.0 us | 998.3 us | 3.610 ms | 0 | 0 |
| 2 | 132.8 us | 188.5 us | 280.4 us | 0 | 0 |
| 3 | 138.2 us | 187.1 us | 214.7 us | 0 | 0 |

All three passed; every pass allocated 0 bytes, on the tick thread and the eight workers alike. A tick
allocates 0 bytes after warm-up at 1,000 and at 100,000 workshops.

### Check

The fast check is GREEN here in 222.6s and was GREEN in 154.5s in the adversary's own clean worktree, both with
only the two standing notes above.

The **full check passed on CI at this exact commit** (`20b9e108`, run 51266003423) on all three systems -
`check (ubuntu-latest)` 1h10m, `check (windows-latest)` 1h10m, `check (macos-latest)` 41m - with `native-aot`,
`full-size-acceptance`, `compare-trails` and `multi-peer` on Windows and Ubuntu green too. One job,
`multi-peer (macos-latest)`, failed with "The job was not acquired by Runner of type hosted even after multiple
attempts" beside GitHub's own capacity notice for macOS arm64 runners: a hosted-queue failure with no step log,
not a test. `gh run rerun` is outside what an agent may run, so it needs a re-run by hand or the pull request's
own CI run.

**`check.ps1 -Full` on the owner's PC went red four times, each on a different pre-existing test** and never in
anything this goal wrote: the def-file fuzz per-case watchdog (a 500-byte load took 1.135 s against a 1 s
limit), the nested gate inside `PublicApiGateTests` (red on two served-world stop races), a third served-world
stop race in `InspectContentQueryTests`, and `BaseBuildCache` passing a 2 minute limit while building an older
commit's `econ`. All four are clocks in the slow tier, in engine code this branch does not touch - its whole
change to `src/Economicon.Content` and `tests/Economicon.Content.Tests` is five lines - and the fuzz test passes
3 of 3 filtered on its own in Release. The cause is the machine: agents run pinned to half the cores at
below-normal priority with other lanes building beside them, and the fast check reported other programs using
38% of the PC. Nothing was loosened; the served-world stop race (root cause under T7 and T8, seen in seven runs
now) is the one worth an engine goal of its own. The full detail is in progress.md under *Finish*.
