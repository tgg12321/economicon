# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

Lanes run in parallel. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- Put a new bench scenario in its own partial file.
- `m6-mod-loader` owns the pack manifest, `ModuleCatalog` and how `econ` finds modules; `m4-sample` owns its own
  sample folder. Put the game in a folder of its own under `samples/`, and register its modules with the smallest
  change to `ModuleCatalog`.

## Orchestrator note (2026-12-22, later): five lanes now share this PC
Also running: `m4-sample` (finishing), `m5-layout-tree` (finishing), `m5-data-binding` (`src/Economicon.Analyzers`,
`src/Economicon.UI`, the event hand-over in `src/Economicon.Host`). Two full gates at once have caused a false red:
before `check.ps1 -Full`, look for another one running and wait for it; if a timing limit fails while the PC is
busy, re-run alone before treating it as a fault. Never loosen the limit. Push at green steps, but group small
commits into one push where you can: the hosted Mac machines are scarce.

## Planned 9 tasks (2026-12-22)
The goal splits into nine tasks: T1 the game's own project, pack and first producing workshop; T2 the goods
chain worked in parallel jobs; T3 the market; T4 the spending commands; T5 restart and the shipped scenario
`econ run` plays; T6 the test pack and the public-API-only check; T7 the two bots under invariants; T8
continuing from a save and catching missed time up; T9 the large world's timing on the owner's PC.

**Why nine and not eight.** Two of them are fixed by the goal itself rather than by how the work splits: T9 is
the owner-PC timing run that goal.md's *Performance* requires to be "a separate, last task" the goal can merge
without, and the orchestrator note above makes it blocked; and T8's save-continuation and catch-up could not be
folded into T7 without putting seven acceptance criteria in one session. T1 to T7 are the seven slices of the
game, each playable and green on its own.

**Risk first.** goal.md's *Risks and unknowns* is that idle numbers grow fast. T1's first acceptance criterion
is the decision record for the output, cost and price curves with the headroom they leave inside `long` over a
100,000-tick greedy run, T2 makes negative and overflowing counts an invariant failure, and T7 checks the
greedy bot's largest figures against the headroom T1 promised. Nothing in the plan waits on a spike.

**Files outside `samples/` a task may change,** each with the smallest change and a reason here when it happens:
`Economicon.slnx` and `src/Economicon.Cli/ModuleCatalog.cs` (T1, registering the game's module), the
repository's `scenarios/` folder (T5 and T6, appended), `PublicAPI.Unshipped.txt` of whichever engine assembly
falls short (T6, appended), and a benchmark scenario in its own partial file (T9). No task needs a process file.

**Routine choices, one line each.** The game lives in `samples/IdleGame` with its test pack beside it and tests
in `tests/IdleGame.Tests`, following `samples/SampleBasePack` and `samples/SampleDataMod` rather than extending
them (goal.md's *Approach* rejects extending the sample pack, and the lane note puts the game in a folder of its
own). *Done when* item 4's threads, systems, JIT-versus-native, replay and peer checks are earned by putting the
shipped scenario in the repository's `scenarios/` folder, which the peer, replay and native sweeps already walk,
plus an in-process thread sweep at 1, 2, 8 and 32 in T2; no new CI job. Coins, stock and workshops reach the
report as registered metric series, since a scenario has no watch list.

**Assumptions logged:** A1 (the game's mechanics and numbers, for your review) and A2 (catch-up is built in the
game's code over the public API). No question is parked; every task but T9 can start.

## T1 (2026-12-22): the game's own project and pack, with one workshop that produces

### Decision: the shape of the output, cost and price curves, and the headroom they leave in `long` (T1, 2026-12-22)
**Options:**
- **(a) Geometric cost growth with hard caps in data (chosen).** Each workshop kind costs
  `base * growth^owned` with `growth = 1.15`, and every kind carries `mostOwned`, so the most a run can ever
  spend and the most it can ever produce are both finite and known before it starts. The genre's own numbers
  work this way: Cookie Clicker prices a building at `base * 1.15^(owned)` rounded up, "roughly a doubling of
  the price every 5 buildings, and a thousandfold increase for every 50", against linear production per
  building, and the maths write-up below gives the reason - "costs (at exponential levels) will still outpace
  production (with derivative-based growth) as we want". Neither has to bound its numbers, because both run on
  doubles (Cookie Clicker's ceiling is 2^1024); a tier L game has `long`, so the bound has to come from the
  data.
- **(b) Polynomial cost growth** (`base * owned^k`). Costs grow slowly enough that the player buys forever,
  which is the failure mode the write-up warns about: production overtakes cost, income runs away and nothing
  but a cap stops it. It needs the same caps as (a) and gives a worse curve.
- **(c) Unbounded geometric growth with saturating arithmetic.** No caps; overflow clamps instead of failing.
  It contradicts goal.md's decision that overflow is an invariant failure and hides the bug it would be.
**Sources:**
- https://cookieclicker.wiki.gg/wiki/Buildings (opened 2026-12-22): the `base * 1.15^owned` price, the
  doubling every 5 and thousandfold every 50, and the cumulative price `base * (1.15^(N+1) - 1) / 0.15`.
- https://www.gamedeveloper.com/game-platforms/the-math-of-idle-games-part-ii (Anthony Pecorella,
  14 Dec 2016, opened 2026-12-22): exponential cost against derivative-based production, chained generators
  approaching e^x, and "the cost of a generator is calculated based on the purchased number, not the owned
  number".
- The arithmetic below, run in this session over the exact numbers the pack and T4's upgrades carry.
**Chosen:** (a). The numbers (goal.md puts them under *Agents decide*; A1 carries them for the owner):
| Good | floor / resting / ceiling | Recipe | ticks | input | output |
|------|---------------------------|--------|-------|-------|--------|
| `idle:ore` | 1 / 2 / 4 | `idle:dig` | 4 | - | 1 ore |
| `idle:plate` | 6 / 12 / 24 | `idle:press` | 8 | 3 ore | 1 plate |
| `idle:tool` | 40 / 80 / 160 | `idle:assemble` | 16 | 3 plates | 1 tool |

Workshop kinds cost `base * 1.15^owned` and stop at 120 owned: `idle:digsite` 15 (one owned at the start),
`idle:pressworks` 150, `idle:assembly` 1500. T4's three upgrades cost `base * 4^level` to level 10: 500, 1000
and 2000. A restart adds 10% output, to 20 restarts.

**The headroom, measured** (`long` holds 9,223,372,036,854,775,807):
- The last digsite of 120 costs 2.51e8, and the whole 120 cost 1.92e9 cumulatively. All three kinds at their
  cap cost 2.13e11 together, and every upgrade to level 10 another 1.22e9: 4.3e7 times inside `long`.
- A fully built run makes 3,960 units per kind per tick, which at ceiling prices is 1.12e6 coins a tick. Over
  100,000 ticks that is 1.12e11 coins (8.3e7 times inside `long`), and even over 1,000,000 ticks 1.12e12
  (8.3e6 times inside). Stock never sold is 3.96e9 units after 1,000,000 ticks, 2.3e9 times inside `long`.
- The greedy bot cannot reach the caps inside the 100,000 ticks T7 runs: paying 2.13e11 coins at the maximum
  income of 1.12e6 a tick takes over 190,000 ticks of a run that is already fully built.
- `15 * 1.15^n` only passes `long` at n = 294, so the 120 cap leaves the cost curve 174 doublings-and-then-some
  of slack; `Fixed64` carries 1.15 as 1.1499999999, slightly under, so every computed cost is at or below these
  figures.
- **A constraint this found, for T3 and T4:** a sale must not be worked out as `units * price.Raw` - 3.96e9
  units at a raw ceiling price of 240 is 4.08e21, which overflows. Split the price into its whole and
  fractional parts and add the two products.
**To change it later:** cheap. Every figure above is a def field in `samples/IdleGame/pack`, so a different
curve is a content edit; only the sale-value split is code, and it is T3's to write.

**What changed.** `samples/IdleGame` is the game's own tier L project (Core, Content and Sim only), listed in
`Economicon.slnx`, its module registered in `ModuleCatalog.OfTheEngine` beside the sample's. Its pack ships one
`idle:good`, one `idle:recipe` and one `idle:workshop-kind`, copied beside the binaries under the path it has
in the repository, and the module reads every workshop kind once at world build into flat arrays. A workshop
takes its recipe's inputs from the shared stock all-or-nothing, counts its recipe's ticks and adds its output;
short of an input it waits and changes nothing.

**Evidence.** `scripts/check.ps1` GREEN in 166.4s (build ok, fast tests ok, guard scan ok).
`tests/IdleGame.Tests` 10 tests, all passing: the recipe-length, part-way and several-runs counts, the
short-of-an-input and inputs-in-stock pair over a test pack that presses ore into plates, the same-hash-twice
and same-hash-at-8-threads pair, the pack's own counts and cost numbers, and a zero-bytes-per-tick allocation
test in its own `[NonParallelizable]` fixture.

**Looked at it through `econ`.** A scratch scenario in `tmp/` (not `scenarios/`, which T5 and T6 own) built a
world from the pack alone and ran 41 ticks: `econ run` passed its assertion that `idle:stock/0/0` is 10 ore,
`econ inspect` on the snapshot shows the four stores with their hashes, `idle:stock` row 0 holding 10, and the
one workshop entity `0#1` with kind 0 and progress 0, and `econ content def --id idle:digsite` prints all six
fields with their file and line (`costGrowth step 1.1499999999`, the fixed-point 1.15 the headroom used).

**Routine choices.** The one shipped recipe digs with no input, because one good cannot be both the input and
the output of one recipe and the goal's own chain starts at a dug good; the taking-inputs and waiting-for-them
behaviours are proven over a test pack that adds a second good. Workshops are one entity each with a kind and
a progress component, queried in one pass, which is the layout T2's parallel jobs need. The founding of the
workshops a kind starts with is its own system in `PreUpdate`, so what spawns them is separate from what works
them.

**Reasons for the "Notes for review" lines and the changes outside `samples/`:**
- `.github/macos-gate.slnf`: the two new projects appended, as the gate test holds that every solution project
  but the GPU tests is listed.
- `src/Economicon.Content/PublicAPI.Unshipped.txt` and `DefDatabase.AllOf<TDef>()` made public (one line
  appended): a game has to build one stock row per good in the content it was loaded with, and `AllOf` is the
  only ordered "every def of this type" accessor. Hardcoding the rows would stop a mod adding a good, which
  the moddability rule forbids. `tests/Economicon.Content.Tests/DefDatabaseTests.cs` names the new member in
  the list of what the database offers (it reads the database and changes nothing, like every other member).
- `src/Economicon.Cli/PackRulesTrail.cs`: the trail's "mods over the base pack" now means the sample packs that
  declare the base pack as a dependency, not every pack beside the binary. Another game's base pack ships
  beside the binary too and loading it over the sample base pack only fails on its unregistered def types. The
  set it finds today is unchanged, so the trail's own lines are unchanged.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` and `CommittedPackTests.cs`: the new
  project and the two new packs appended to the lists those tests hold, as a new simulation assembly and a new
  committed pack have to be.

**Deviation from this file's own note:** the test pack lives at `tests/IdleGame.Tests/packs/chain`, not beside
the game under `samples/`. A data pack under `samples/` is swept up by `SamplePackNamesTests`, which then
forbids every test file whose path does not carry the pack's name from mentioning it, and by the committed-pack
order list; keeping the fixture pack with the tests that use it avoids both.

**Follow-ups (not tasks).** `econ inspect` names an entity component's rows by entity ID only, so reading a
workshop needs its ID rather than its row; fine for one workshop, worth a thought when T2 has thousands.
Also: one fast-check run after this task's commits failed in the engine's served-world tests, where stopping
the serve answered "Unable to read beyond the end of the stream" instead of stopping it, on a PC 19% busy with
other work. Those tests pass on their own (14 of 14) and the next full fast check was green in 67.5s, and this
task touches neither serving nor the host, so it reads as a race between a call and the file a serve writes to
say where it is listening. Worth an engine goal of its own; nothing here can fix it.

## 2026-12-22 — T2: the goods chain, worked in chunks

**What changed.** The base pack now holds the three goods of the chain (`idle:ore`, `idle:plate`, `idle:tool`),
the three recipes that join them (dig: 4 ticks, nothing in, 1 ore; press: 8 ticks, 3 ore, 1 plate; assemble:
12 ticks, 2 plates, 1 tool) and the three workshop kinds that run them, each starting with one workshop. The
working system no longer walks the workshops one by one: it cuts them into chunks of the world's chunk size,
works each chunk on the scheduler's threads without touching the stock, folds each chunk's output and its
starts into the stock in chunk order, and then writes the progress back in a second chunked pass. Two metric
series, `idle:workshops.worked` and `idle:workshops.chunks`, say how many workshops a tick worked and into how
many chunks. The game keeps a one-row coin store, and a new world rule, `idle:nothing-owed`, fails the world
when any good's count or the coin count falls below nothing; every count now moves through `DMath`, so a count
that would not fit fails the tick instead of wrapping.

**Evidence.** Fast check GREEN in 241.2s (`[ok] build 139.9s`, `[ok] tests (fast) 97.7s`, `[ok] guard scan
3.5s`), with only the two "Notes for review" lines T1 already explained. 20 tests in `IdleGame.Tests`, the ones
that carry this task being `Chain_OfThreeWorkshopKinds_TurnsRawMaterialIntoTheFinishedItem`,
`Workshop_WhoseRecipeTakesOneTick_AddsItsOutputEveryTick`,
`Tick_OverAThousandWorkshops_SplitsThemIntoChunksOfTheWorldsChunkSize`,
`Tick_OverEightThreads_SplitsTheWorkTheSameWayAsOverOne`, `Run_OverSeveralThreads_EndsOnTheHashOfOne` (2, 8 and
32 threads over the 1,000-workshop pack), `Tick_OverAThousandWorkshops_AllocatesNothing`,
`World_HoldingLessThanNothingOfAGood_FailsItsInvariant`, `World_HoldingLessThanNothingInCoins_FailsItsInvariant`
and `Workshop_WhoseOutputWouldNotFitTheCount_FailsTheWorldRatherThanWrapping`.

**What I looked at, not only the tests.** Two scratch scenarios under `tmp/` (not committed), run through
`econ run` and read with `econ inspect`:
- The pack alone, 64 ticks, 4 threads: pass, no broken rule. `econ inspect world.snapshot` lists the five
  stores with their hashes, and `idle:stock` reads `[[0], [0], [1]]` — the ore and the plates are gone into one
  finished tool, which is the chain end to end. `idle:coins` reads `[[0]]`.
- The pack with the 1,000-workshop mod pack over it, 64 ticks: pass, no broken rule, `idle:stock` reads
  `[[702], [200], [750]]`, and the run report carries `idle:workshops.worked` (last 1,000) and
  `idle:workshops.chunks`, so both series reach the CLI as the visibility rule asks. Run again at 1 and at 32
  threads, the last checkpoint hash was `f4fc04e20b37439e` all three times.
- `econ run` cannot set a world's chunk size (the scenario settings have no such field), so the CLI runs saw
  one chunk of 1,000; the chunk split itself is covered by the tests, which build worlds of chunk size 16.

### Decision: how a tick's workshops are split and their stock changes combined (T2, 2026-12-22)
**Options:**
- *Two chunked passes with a per-chunk partial, folded in chunk order* (chosen). Pass one works the chunks
  with no sight of the stock, writing what each chunk made and how many of its idle workshops want to start
  into slices keyed by `Chunk.Index`; the fold applies one chunk's slice at a time on the calling thread, in
  chunk order, taking the inputs it can pay for; pass two writes the progress back. `ChunkReduction<TPartial>`
  (`src/Economicon.Core/Jobs/ChunkReduction.cs`, read this session) guarantees `Combine` runs once per chunk,
  in chunk order, on the calling thread, which is what makes the result the single-threaded one.
- *One pass with a stock snapshot per chunk.* Each chunk takes inputs from its own copy of the stock and the
  fold adds the differences. Cheaper to write, but two chunks can each spend the same unit and the combined
  stock then goes below nothing — the very thing `idle:nothing-owed` now fails the world for.
- *Advance progress unconditionally and take the inputs when a run finishes.* No contention at all, but
  goal.md says a workshop without its inputs waits, and this makes it work and pay later.
- *Do the per-workshop loop inside the fold.* Deterministic and simple, but the fold runs on the calling
  thread, so nothing is parallel and the chunked job is a job in name only.
**Sources:** `src/Economicon.Core/Jobs/ChunkReduction.cs` and the `JobScheduler` remarks beside it (chunking
follows the element count and the chunk size, never the worker count; what a job computes may depend on the
chunk size); the hash runs above (`f4fc04e20b37439e` at 1, 4 and 32 threads over 1,000 workshops) and
`Tick_OverAThousandWorkshops_AllocatesNothing` (0 bytes a tick after warm-up) as the measurements.
**Chosen:** the first. It is the only one of the four that is both parallel and exactly the single-threaded
result, and the per-chunk slices are reused between ticks, so the tick allocates nothing once the chunk count
has settled.

**Routine choices.** A recipe of one tick is finished in the tick it starts, so its output lands in the fold
rather than in pass one, and its workshops are never left part way through a run; the alternative, letting
progress reach the tick count and be cleared by pass two, makes such a recipe produce every second tick.
Workshops that finish a run go idle in pass two and start again on the next tick, as they did before the
split. A recipe input must ask for at least one unit, which the load now refuses, because the grant divides
the stock by that count.

**Reasons for the changes outside `samples/`:**
- `tests/Economicon.Quality.Tests/CommittedPackTests.cs`: the fixture packs `idlegame.many` and `idlegame.quick`
  appended to the load-order list that test holds, as a new committed pack has to be; the `chain` fixture pack
  of T1, which the base pack's own goods replace, removed from it.
- `tests/IdleGame.Tests/WorkshopTests.cs`: `Workshop_OverSeveralRuns_AddsItsOutputOnceARun` now advances 9
  ticks for 2 ore instead of 13 for 3. The ore is no longer idle stock: the pressworks of the shipped chain
  takes three of it at tick 12, so the old expectation measured the chain, not the digsite.
- `tests/IdleGame.Tests/IdleWorld.cs`: the harness takes `guardsItsStores`, and the three rule tests build a
  world with the store guard off. A test that puts the game in a state only a bug could reach (a negative
  count, a count at `long.MaxValue`) has to write a store with no system running, which a guarded world
  refuses, and the engine offers a module no way to reach another module's store, so a fixture module cannot
  write the coins either.

**Follow-ups (not tasks).** `econ run` has no scenario setting for the world's chunk size, so a scenario cannot
show the work split over more than one chunk; an engine goal, and the tests cover the split meanwhile. The
1,000-workshop allocation test stands in for the 100,000-workshop *Done when* item, which T9 measures on the
owner's PC.

**The served-world flake again (T2, 2026-12-22).** The check the stop gate ran at the end of this task failed
the same way T1 saw: `Call_OfAMethodItLists_IsAnsweredByAServedWorld("host:stop")` answered "Unable to read
beyond the end of the stream" on a PC 56% busy with other work. The 30 tests of that file pass on their own
and the check that followed was GREEN in 197.8s. Second sighting, same engine code, nothing to do with this
goal; it belongs to the engine goal the T1 entry already asks for.

## 2026-12-22 — T3: the market, selling, and what a run reports

**What changed.** Every good now carries a price that moves. `samples/IdleGame/Market.cs` holds the market: the
prices live in the `idle:prices` store, one row per good in load order, and a `Trading` system in `PostUpdate`
runs a chunk job over them each tick. A price is drawn towards its good's resting price by its recovery rate
and then pushed off it again by a drift of up to the good's drift size either way, and is clamped into the
good's band. Selling is a command (`idle:sell`, payload `Sale(int Good, long Count)`): it is refused by name
for an unknown good, a count under one, or more than the stock on hand, and otherwise pays coins at the price
of the moment, takes exactly the stock sold, sinks the price by the count sold times the good's sale impact,
and tallies the sale in the new `idle:sales` store. Three rules check a tick: `idle:prices-in-band`,
`idle:sales-add-up` and `idle:nothing-owed`. `samples/IdleGame/Reporting.cs` registers a gauge for the coins
the game holds, one for the stock of every good the content holds and one for the workshops standing, recorded
by a `Reports` system in `Publish`. Floor, resting price, ceiling, recovery rate, drift size and sale impact
are all def fields on `GoodDef`, read and range-checked at load with the failing good named; no number of the
market is in C#.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 264.0s` (build 133.0s, fast tests 107.6s,
guard scan 23.2s). 40 tests in `tests/IdleGame.Tests`, all passing in about 1s. The criteria, test by test:
prices move and stay in band (`Market_WhenTheGameOpens_PricesAGoodAtRest`,
`Market_OverTheTicksAfterAPriceFalls_RecoversTowardsRest`, `Market_OverALongRun_HoldsEveryPriceInsideItsBand`);
the drift is the engine's RNG keyed by chunk and tick (`Market_WhateverThreadsItsChunksRanOn_DriftsThePriceTheSameWay`
at 8 versus 1 thread with a chunk size of 1, and `Market_UnderAnotherSeed_DriftsThePriceAnotherWay`); selling
accounts for both sides (`Sell_OfStockTheGameHolds_PaysTheCurrentPriceAndTakesTheStock`,
`Sell_OfFarMoreThanTheMarketCanBear_SinksThePriceToTheFloorAndNoFurther`, and the four refusal cases); the numbers are content
(`Market_OfAPackWhoseGoodCannotRestInItsBand_RefusesToBuildTheWorld` plus the `odd-market` fixture pack, which
patches ore's resting price); and the series are registered (`Run_OfAGameThatSoldSomething_ReportsTheCoinsItHolds`,
`Run_OfAGame_ReportsTheStockOfEveryGood`, `Run_OfAGame_ReportsHowManyWorkshopsStand`). No new allocation test:
`WorkshopAllocationTests.Tick_OverAWorldOfWorkshops_AllocatesNothing` already measures a whole tick, and it now
covers the drift job and the reporting system too — checked by inserting an allocation into `Reporting.Report`,
which made it fail, and then restoring the line.

**What I looked at.** `econ run tmp/m7-t3/idle-market.json --json --snapshot` over 64 ticks: `"pass": true`,
5 systems, no broken rule, the three new rules listed. Its `report.json` carries `idle:coins`,
`idle:stock.idle.ore`, `idle:stock.idle.plate`, `idle:stock.idle.tool` and `idle:workshops.standing`, each with
least, last and greatest. `econ inspect <snapshot> idle:prices --pack samples/IdleGame/pack --json` showed the
three prices at 1.987, 11.959 and 40.642 — ore rests at 2.0, so the drift is visibly working and every price
sits inside its band.

### Decision: how a price moves between ticks (T3, 2026-12-22)
**Options:** A mean-reverting step with a bounded random shock (`price += recovery * (rest - price)`, then a
drift of up to the good's drift size either way, then a clamp) is what the idle and trading genre uses for a
price that wanders but comes home; it is three fixed-point operations per good per tick, every number of it a
def field, and it cannot run away because the clamp and the pull both hold it. A random walk with no pull
needs no resting price but drifts to a band edge and stays there, which makes the band do the work the
recovery should. A scripted price curve per good would be exactly repeatable but is content no mod could
vary beyond the curve the engine understands.
**Sources:** `src/Economicon.Core/Fixed64.cs` and `DMath` for what fixed-point arithmetic costs here; the
engine's own `ChunkStream` contract in `src/Economicon.Sim` for how a per-chunk draw is keyed; the measurement
in this session: 64 ticks of the three-good scenario stay in band with prices off rest, and the allocation
test reports zero bytes per tick.
**Chosen:** The mean-reverting step. It satisfies "falls as sold, recovers and drifts" with one rule, keeps
every number in the def, and the clamp makes the band an invariant rather than a hope.

### Decision: where the drift's randomness comes from (T3, 2026-12-22)
**Options:** A chunk job over the price rows drawing `Context.ChunkStream(chunk).NextFraction()` per row in
row order is keyed by chunk and tick, so the series is the same whatever thread runs it, and it is the path
the rest of the game's systems already take. One stream for the whole tick, drawn in a single-threaded
system, would also be repeatable but gives up the chunking the engine's job system is built around and would
have to be undone when the goal's world grows. A per-good stream keyed by the good's row would survive a
reordering of the goods, but the engine offers no entity stream for a store row that is not an entity.
**Sources:** `src/Economicon.Sim/SystemContext.cs` (`ChunkStream`), `src/Economicon.Core/RandomSource.cs`
(`NextFraction`), and the determinism rule in `.claude/rules/determinism.md`; the measurement:
`Market_WhateverThreadsItsChunksRanOn_DriftsThePriceTheSameWay` compares a run at 8 threads with a chunk size of 1
against a run at 1 thread and the price series match to the raw fixed-point value.
**Chosen:** The chunk job. It is the engine's own answer to "the same result on every machine at any thread
count", and the test proves it at the chunk size that splits the work the most.

**Routine choices.** The sales tally went into a new `idle:sales` store rather than two more columns on
`idle:prices`, because a store named for prices that also holds sales is a store nobody can name. T3 registers
the `idle:sell` command type as well as the action, since nothing else could reach the action from a test and
T4 reuses it unchanged. The `idle:sales-add-up` rule bounds what a sale may earn (`Earned <= Scale(Sold,
ceiling) + Sold`) rather than comparing coins with earnings: T4 and T5 give the game coins from other sources,
and an exact lower bound is false under the half-to-even rounding `DMath.Scale` does. The reporting series are
gauges, not counters, so least, last and greatest read as what the game was worth rather than as a sum of a
tick's doings, and the per-good series writes the good's own pack and name (`idle:stock.idle.ore`) so a mod's
good gets a series nobody can confuse with another's. `Workshops.StandingCount()` became `internal` rather
than growing a second copy of that query in the reporting code. Deep sales are handled by a per-good
"units to the floor" count worked out at load, so a sale of a trillion units lands on the floor instead of
overflowing the drop.

**A bug this task found and fixed.** The market used to open at every good's resting price on tick 0, inside
its own system. Commands are applied earlier in that same tick, so a sale submitted for tick 0 was paid from
an all-zero price store: it took the stock and paid nothing, and no rule caught it, because the prices were
in band again by the time the rules ran. The market now opens when the content is loaded, before any tick,
and the tick system only drifts. `Sell_OnTheVeryFirstTickOfARun_PaysTheRestingPrice` fails on the old code.

**Reasons for the changes outside `samples/`:**
- `tests/Economicon.Quality.Tests/CommittedPackTests.cs`: the `idlegame.odd-market` fixture pack this task
  commits appended to the load-order list that test holds, as a new committed pack has to be.
- `tests/IdleGame.Tests/MarketTests.cs`: `Market_WhenTheGameOpens_PricesAGoodAtRest` no longer advances a tick
  before it asserts. The task changed when the market opens, and after the first tick the price has drifted.
- The two notes the check still lists (`.github/macos-gate.slnf`, `src/Economicon.Content/PublicAPI.Unshipped.txt`)
  are from earlier tasks and are explained in their entries; this task changed neither.

**Follow-ups (not tasks).** A sale is paid at one price for the whole batch and the price falls afterwards
(assumption A5); a per-unit sum would be a different feel and is cheap to revisit while the rule lives in one
method. The sale payload names the good by its load row (A6), which the game's own code resolves from the
good's name at load; nothing outside the game can write a sale by name yet.

## 2026-12-22 — T4: the player's spending commands

**What changed.** The game now takes four orders from the player, each an action with declared reads and
writes and an instance payload reader: `idle:buy-workshop` and `idle:buy-upgrade` (both carrying `Purchase`,
whose field was renamed `Kind` to `Row` so one payload serves both), `idle:sell` (from T3) and
`idle:switch-auto-sell` (carrying `StandingOrder`). Each workshop costs `costBase * costGrowth^standing`,
saturating at a ceiling (A7). Upgrades are a new def type whose effects are pack-written rules over three
registered rule values bound to the game's stores — `idle.work.ticks` and `idle.run.output` on the workshop
kinds, `idle.sale.bonus` on the goods — applied per owned upgrade by an `idle:upgrading` system in PreUpdate
(A8). Auto-selling is a standing order per good, sold each tick by `idle:auto-selling`. The base pack ships
three upgrades (A9) and the `added-upgrade` fixture pack adds a fourth with no C# at all.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 141.9s (build 51.3s, fast tests 79.9s, guard
scan 10.7s). The whole idle suite is 62 tests. Criterion by criterion: the four commands and their refusals
(`BuyingTests`, six tests, including `Buy_WithTooFewCoins_IsRefusedAndChangesNothing` and
`Buy_OfAWorkshopNoPackHolds_IsRefused`; `UpgradeTests.Buy_OfAnUpgradeAlreadyOwned_IsRefusedAndChangesNothing`,
`Buy_OfAnUpgradeNoPackHolds_IsRefused`, `Buy_OfAnUpgradeWithTooFewCoins_IsRefusedAndChangesNothing`; T3's
selling tests cover nothing in stock); the rising cost and a pack that changes the curve
(`Buy_OfASecondWorkshop_CostsMoreThanTheFirst` and the `odd-workshops` fixture, which sets a different base
and growth); the three kinds of upgrade effect as rules
(`Upgrade_ThatQuickensWork_FinishesARunInFewerTicks`, `Upgrade_ThatRaisesOutput_AddsMorePerRun`,
`Upgrade_ThatSweetensPrices_EarnsMoreForTheSameSale`, plus
`Upgrade_WithACondition_ChangesOnlyTheKindsItHoldsFor` and
`Upgrade_APackAddedWithNoCode_ChangesTheNumbersItsEffectsName`); and auto-sell on and off
(`AutoSellTests`, five tests). The hot path is still allocation-free with every upgrade owned:
`WorkshopAllocationTests.Tick_WithEveryUpgradeOwned_AllocatesNothing` measures zero bytes over 64 ticks (the
existing allocation test owns no upgrade, so it skipped the effect loop entirely).

**What I looked at.** `econ run tmp/m7-t4/idle-upgrades.json --json --snapshot`: 200 ticks over the sample
pack plus the `many` fixture, six orders submitted — three auto-sell switches and three upgrade purchases —
all six applied, no broken rule, `"pass": true`. `econ inspect <snapshot> idle:upgrades --json` shows the new
store with its three rows all 1; `idle:kinds` shows work ticks 4, 6 and 10 (the base 4, 8 and 12 with "better
tools" taking two off everything over four ticks, which leaves the shortest run alone) and run output 2 for
every kind; `idle:prices` shows the sale bonus column at 1.25 for all three goods. An earlier run of the same
scenario over the sample pack alone ended with 198 coins and all three purchases refused, which is the
too-few-coins path seen from the CLI.

**Decisions.** The three real ones are written up as assumptions A7 (the cost ceiling), A8 (upgrades as pack
rules, driven per owned upgrade by the game — marked for owner review) and A9 (the upgrades the pack ships).
Routine choices: rule value names are dotted, not dashed, because the rules scanner's names take letters,
digits and underscores only; the sale bonus multiplies with `Fixed64.TryMultiply` and then takes the lesser of
the result and the price ceiling, rather than dividing to test for overflow first, because the truncating
division would let a price just above the quotient overpay; the upgrade store's id field is called `Owned`
because a static `Upgrades` would shadow the `Upgrades` class inside the module, which is how `Kinds` already
stands beside `Workshops`; the test host hands the world its compiled rules through a small `GameContent`
record, the same wiring the CLI's inspect command does, because a world built without them refuses the
module's rule value bindings.

**Notes for review.** The two standing notes are unchanged and both predate this task: `.github/macos-gate.slnf`
(T1 added the sample game's projects to the macOS gate's filter) and
`src/Economicon.Content/PublicAPI.Unshipped.txt` (T2 declared the content API the game needs). This task added
none. `tests/Economicon.Quality.Tests/CommittedPackTests.cs` changed twice for a reason its own comment now
records: a committed fixture pack belongs in the recorded load order, and `idlegame.added-upgrade` sorts ahead
of `idlegame.many` and depends on `idle` too, so it takes the "follows its dependency" place and `many` becomes
an ID tie-break.

**Follow-ups (not tasks).** The cost curve's load-time refusal of a growth factor outside 1.0 to 1024 has no
test, matching the untested refusals beside it; the throw for an upgrade whose effect names a value the game
does not bind cannot be reached from any pack the repo loads, since the only values a pack may name are the
ones the module registers.

## 2026-12-22 — T5: starting the run over, and the scenario `econ run` plays

**What changed.** The player can start a run over for a bonus that lasts, and the repository ships the scenario
that plays a whole game through one. `idle:restart` is a command like the others: it is refused with
`idle:no-such-restart` for a row no restart def holds and with `idle:too-little-earned` until the run has earned
the coins its def asks for, and changes nothing either time. When it is accepted it clears the stockroom, the
coins, the sales tally and the owned upgrades, takes every standing workshop out of the world, puts each
workshop kind back at its def's starting count and base cost, stands the starting workshops again, and counts
itself in a new `idle:restarts` store (times taken, and the tick the run it ended ended on). A restart's bonus is
rule-value effects on its def, laid over the base numbers each tick before the owned upgrades lay theirs; the
effect-laying machinery T4 wrote for upgrades moved into `LaidEffects`, which both now share, and gained the
"times taken" multiplier the closed form needs (A12). The working system does nothing on the tick a run ended
(A13), because the ended run's workshops only leave the world at that tick's structural-change phase. The pack
ships one restart, `idle:new-venture`, at 250 coins for one more unit of output per run (A12), and
`scenarios/idle-restart.json` plays 320 ticks from an empty start: auto-sell on, a second dig site, an upgrade,
auto-sell off, a sale by hand, auto-sell on again, and the restart on tick 271.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 173.7s (build 56.4s, fast tests 106.7s, guard
scan 10.5s), the two standing notes and no new one. `tests/IdleGame.Tests`: 68 passed, including six
`RestartTests` — refused below the threshold and for a row no restart holds, the run cleared and counted, the
bonus on every later run, the bonus once per restart taken, and nothing in the cleared stockroom on a delivery
tick. That last one was vacuous at first: with the guard reverted it still passed, because tick 5 is not a
delivery tick; a throwaway probe printed the ore per tick (deliveries land on 4, 8, 12), and at tick 4 the test
fails without the guard ("Expected: 0, But was: 2"). Two new `IdleRestartScenarioTests` cover the shipped file:
one reads it and holds it to the game's module, its pack and all five player commands, the other runs it through
`Program.Run` and holds the run to exit 0, no rejected command, every claim passed, and metrics that carry coins
(peak past the threshold, then down), every good's stock (each held at some point) and the workshops (founded
and then cleared away) over time — 162 ms, fast tier. Dropping the restart command from the file fails both.
The sweeps that walk `scenarios/` cover the new file with no new code: 51 tests green in 2m45s, including
`Run_WithAScenarioTheRepoShips_AsPeers_AgreesAtEveryCheckpoint(idle-restart, 2 peers)` and `(idle-restart,
4 peers)` and `Replay_…MatchesEveryCheckpointAndTheFinalHash(idle-restart, recorded on 1, played on 8)` and
`(recorded on 8, played on 1)`.

**What I looked at.** `econ run scenarios/idle-restart.json --snapshot`: 320 of 320 ticks of 7 systems, 7
commands submitted and 7 applied, no broken rule, pass. `econ inspect <snapshot>` on the world it ends with:
`idle:restarts/0/0` is 1 and `/0/1` is 271 (taken once, on tick 271); `idle:kinds/0/0` is 1 and `/0/1` is 17
(the dig sites are back at the starting count and the base cost) while `/0/3` is 2 (the bonus survived, so every
dig site makes one more than the content's base); `idle:upgrades/2/0` is 0 (the run's upgrade is gone);
`idle:coins/0/0` and `idle:sales/2/1` are both 158 (everything the new run holds, it earned itself); and
`idle:auto-sell/2/0` is 1 (the standing instruction carried over, A11). Those nine are the file's own claims.
An earlier draft bought upgrade row 1 and was refused for too few coins with 377 coins in hand: def rows are
ordered by ID, not by the order the file lists them, so row 1 is "better prices" at 500 and "bigger batches" is
row 2 — the reason a payload is written by row and the goods' rows happen to match their file order.

**Decisions.** A10 (the threshold reads the run's own earnings), A11 (what a restart clears and what it keeps,
marked for owner review), A12 (the restart the pack ships, and the closed-form bonus) and A13 (no output on the
tick a run is started over). Routine choices: the restart reuses the `Purchase` payload, because its input is a
row and nothing else; the restart store is written at build time like the market's prices and the workshops'
costs, with the "ended on" column filled with −1, because commands are applied before any system runs and a
restart on the first tick would otherwise read a row saying the run it ends already ended on tick nought; the
laying machinery was extracted rather than copied, now that there are two callers; the bonus is laid before the
upgrades because it is the floor a run builds on; the scenario's commands are timed by what the economy can
actually afford, found by running it.

**Notes for review.** The two standing notes are unchanged and both predate this task
(`.github/macos-gate.slnf` from T1, `src/Economicon.Content/PublicAPI.Unshipped.txt` from T2). This task added
none. `tests/Economicon.Cli.Tests/CommittedScenarioTests.cs` gained one line, the new file's name in the list of
shipped scenarios, which is what that test is for.

**Follow-ups (not tasks).** `econ run` crashes with `ReplayRecordedElsewhereException` instead of reporting the
failure when a claim fails on a scenario that names packs: `ScenarioRun.BundleTheFirstFailure` rebuilds the
world to bundle the failure without the packs the run was recorded over, and the replay then refuses itself.
Reproduced while pinning this scenario's claims, by running it with a deliberately wrong claim; worked around by
reading the report instead. It is an engine bug on the failure path only, so no shipped scenario hits it.

## 2026-12-22 — T6: a modder's pack adds, changes and removes the game's content

**What changed.** `samples/IdleGameMod/pack` is a pack beside the game that does all four operations to every
kind of content the game defines. It adds a good, a recipe, a workshop kind and an upgrade; replaces a good, a
recipe, a workshop kind and an upgrade whole; patches one field apiece on a good's price ceiling, a recipe's
ticks, a workshop kind's cost curve and an upgrade's cost; and removes a good, its recipe, its workshop kind and
its upgrade. `scenarios/idle-mod.json` plays 400 ticks of the game with that pack over it and claims the changes
in the run. Three test files prove it: `tests/IdleGame.Tests/IdleGameModTests.cs` (the load and the sim),
`tests/Economicon.Cli.Tests/IdleGameModScenarioTests.cs` (the shipped scenario) and
`tests/Economicon.Quality.Tests/GamePublicApiTests.cs` (the game builds outside the solution against the engine's
assemblies, and fails when it reaches past the public API).

**Evidence.** `GREEN in 259.1s` (build 89.4s, fast tests 146.6s, guard scan 22.9s; the 3s fast-test limit was
not judged because other programs used 49% of this PC). The slow tier for the new file was run on its own:
`dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~GamePublicApiTests"` → Passed! 4/4 in
11s. Key tests: `Load_...HoldsEveryDefTheModAdds`, `...HoldsNoDefTheModRemoves`,
`...TakesAReplacedDefWholeFromTheMod`, `...PatchesOnlyTheFieldsThePatchNames`,
`Buy_OfTheKindWhoseCostCurveTheModPatched_ChargesWhatThePatchSays`,
`Advance_WithTheWorkshopTheModAdds_MakesTheGoodItAdds_AndSellingItEarns`,
`Fingerprint_OfTheGameAndTheModTogether_DiffersFromTheGameAlone`,
`TheShippedIdleModScenario_NamesTheGamesPackAndTheModOverIt_AndNoModuleOfItsOwn`,
`Run_OnTheShippedIdleModScenario_PlaysTheGoodTheModAdds_WithoutTheOneItRemoves`,
`Build_OfAGameOutsideTheSolution_AgainstTheEnginesAssemblies_Compiles`,
`Build_OfAGameOutsideTheSolution_ReachingPastThePublicApi_Fails`.

**What I looked at.** `econ run scenarios/idle-mod.json --runs tmp/t6 --snapshot` → "Ran 'idle:play-the-mod':
400 of 400 ticks of 7 systems, seed 7. Pass.", 13 of 13 claims passing, 0 rejected commands, and
"World built from 2 packs: idle 1.0.0, idle.mod 1.0.0". `econ inspect` of that snapshot, with both packs named,
shows the mod in the state: prices `plate 9.91, gem 54.72, ore 4.96` (the added good trades, the replaced ore
sits at its new band); sales `plate 348/3736, gem 136/7825`; workshops `pressworks 3 owned / next 480 / 4 ticks`
(the patched cost curve and the patched recipe), `cutter 2 / 576 / 6 ticks` (the added kind), `digsite 1 / 75 /
2 ticks / 4 output` (the replaced kind and recipe); coins 10421. The run's metric list is `idle:coins`,
`idle:stock.idle.mod.gem`, `idle:stock.idle.ore`, `idle:stock.idle.plate` and the workshop counts — no
`idle:stock.idle.tool`, which is how the removal shows in a run, and what the scenario test asserts on.

**Criterion 5: no public member was needed.** `git diff main --stat -- '*PublicAPI*'` shows one appended engine
line on this branch, `Economicon.Content.DefDatabase.AllOf<TDef>()` from T2, already covered by
`DefDatabaseTests.AllOf_TheDefTypeTheLoadHolds_GivesEveryDefWithItsNameInSlotOrder` and
`AllOf_ADefTypeNoPackDeclared_GivesNothing` and already recorded above. T6 added none: the mod is data, and the
fingerprint test reaches `PackSet.Open`, `ContentLoad.Of`, `ModuleDefTypes.Of`, `ModuleRuleValues.Of` and
`ContentFingerprint.Of`, all public already. The out-of-solution build is what proves there is nothing else.

### Decision: how to prove the game only uses the engine's public API (T6, 2026-12-22)
**Options:** (a) an in-solution project reference from a test project — proves nothing, because the engine
names `*.Tests` in `InternalsVisibleTo`, so internals are visible to exactly the assembly doing the proving;
(b) a copy of the repo built out of tree (the `RepoCopy` approach `GameOutsideTheSolutionTests` uses for a
whole-repo build) — correct but slow, and it still carries the engine's own `InternalsVisibleTo` entries, so
an assembly named `*.Tests` in the copy would still see internals; (c) assembly references: write a project in
scratch, under a name no `InternalsVisibleTo` entry lists, compiling the game's sources against the built
engine DLLs by path.
**Sources:** the engine's `InternalsVisibleTo` entries, read in this session, list only `*.Tests` projects plus
`Economicon.Sim` (into Core and Content) and `Economicon.Render` (into Platform) — no game and no scratch name;
the existing `tests/Economicon.Quality.Tests/FixtureProject.cs` and `ScratchFolder.cs` already build scratch
projects this way, and `GameOutsideTheSolutionTests` shows what the slower copy costs. Measurement: the four
new cases build in 11s total; the `RepoCopy` tests take minutes.
**Chosen:** (c). The compiler applies `InternalsVisibleTo` by assembly name, so a reference from an assembly
nothing names cannot see an internal: the negative case proves it, failing with `CS0122` on a probe that
touches `Economicon.Sim.ArchetypeTable`. Both sample source folders are found on disk by their project files,
so a game committed later is covered without naming it.

**Routine choices.** The mod lives at `samples/IdleGameMod/pack` with ID `idle.mod`, because only
`samples/*/pack/**` travels into the CLI's build output, which a shipped scenario needs, and the engine's
sample-pack tests find a data mod by that shape (a sample folder with a pack and no project). The mod's numbers
were picked so each operation shows in a run rather than only in a load: the patched press cost and ticks, the
replaced ore band and the added gem all move money. The scenario's commands are timed by what the economy can
afford, found by running it, as T5's were.

**Notes for review.** The two standing notes are unchanged and both predate this task
(`.github/macos-gate.slnf` from T1, `src/Economicon.Content/PublicAPI.Unshipped.txt` from T2). This task added
none. Two existing files changed for a reason: `tests/Economicon.Quality.Tests/CommittedPackTests.cs`, whose
load-order list is a fact about the committed packs — a new pack that depends on `idle` and sorts ahead of
`idlegame.added-upgrade` moves that pack's place from "follows its dependency" to an ID tie-break, and the
list now inserts each sample data mod after the pack its own manifest depends on, read off disk, because no
test but the mod's own may name one; and `tests/Economicon.Cli.Tests/CommittedScenarioTests.cs`, which gained
the new scenario's file name, which is what that list is for. `tests/IdleGame.Tests/IdleGame.Tests.csproj` gained
a content glob that copies the packs committed beside the game, matched by shape and not by name, for the same
naming rule.

**Follow-ups (not tasks).** `CommittedPackTests.TheSamplesDataMods` assumes each sample data mod declares
exactly one dependency, and would throw an unclear error if one declared none or two; nothing committed does,
and the fix is a clearer message when a second mod of a pack arrives.

## 2026-12-22 — T7: two bots play the game under its invariants

**What changed.** The game ships a player-command surface and two bots that reach it: `PlayerControls`
(sell, standing order, buy a workshop, buy an upgrade, start over — the five commands a player has),
`GreedyBot` (sells every good no recipe uses, buys the cheapest thing it can afford, starts the run over the
moment it has earned what a restart asks) and `RandomBot` (draws one of the five commands a tick from the
world's own random source, with rows one past either end so refusals happen). So the books can be checked at
the end of a long run, the stockroom and the purse gained tallies of what each run made, used and spent
(`Ledger`, `Purse`, two new columns on `idle:stock` and one on `idle:coins`); a restart clears them with the
rest of the run. The tests: `BooksTests` and `Books.AssertTheRunAddsUp` (stock equals made minus used minus
sold, coins plus spent equals earned), `BotTests` (what each bot does in a few hundred ticks),
`BotSoakTests` (100,000 ticks of each bot on four seeds, invariants checked every tick, with `Peaks`
watching the largest coin and stock figures), `BotDeterminismTests` with `CommandLog` (the same hash at 1 and
8 threads, and replayed from the commands the world queued), and a third case in
`WorkshopAllocationTests` over a new `packs/crowd` fixture of 100,000 workshops.

**Evidence.** `GREEN in 126.1s` (build 83.5s, fast tests 39.1s, guard scan 3.4s; the 3s fast-test limit was
not judged because other programs used 17% of this PC). The slow tier of the game was run on its own:
`dotnet test tests/IdleGame.Tests --filter "TestCategory=Slow"` → Passed! 9/9. The soaks, printed per seed:
the greedy bot starts over 4,338 times on every one of the four seeds, peaking at 151,604 to 155,779 coins and
21,681 units of one good, with no command refused; the random bot peaks at 5.05 to 7.37 million coins and
289,386 to 574,896 units, with about 68,300 of its commands refused. T1 promised headroom for 112 billion
coins over 100,000 ticks, so the largest figure either bot reached is under a ten-thousandth of it, and the
books add up at the end of every run. A tick over 100,000 workshops allocates 0 bytes after warm-up (64
measured ticks, 16 of warm-up), as it does over the 1,000 of the `many` pack. Key tests:
`GreedyBot_PlayingLongEnough_StartsTheRunOver`, `GreedyBot_Playing_SellsOnlyTheGoodsNoRecipeUses`,
`RandomBot_AskingForRowsNoContentHolds_IsRefused`,
`GreedyBot_PlayingAHundredThousandTicks_StartsOverAndStaysInsideThePromisedHeadroom`,
`RandomBot_AskingForAnythingForAHundredThousandTicks_LeavesTheBooksAddingUp`,
`GreedyBot_PlayingOverEightThreads_EndsOnTheHashOfOne`,
`GreedyBot_ReplayedFromItsCommandLog_EndsOnTheHashOfThePlay`,
`RandomBot_ReplayedFromItsCommandLog_EndsOnTheHashOfThePlay`,
`Tick_OverAHundredThousandWorkshops_AllocatesNothing`.

**What I looked at.** `econ run scenarios/idle-restart.json --snapshot` → pass, 320 of 320 ticks, 9 of 9
claims, 7 commands applied and 0 rejected, all three invariants checked on every tick. `econ inspect` of that
snapshot with the game's pack named shows the new tallies in the state: `idle:stock` reads
`ore 6 held / 24 made / 18 used`, `plate 4 / 10 / 6`, `tool 0 / 4 / 0`, and `idle:coins` reads
`158 held / 0 spent` — the books add up in what an agent can see from the CLI, with no query of its own.

### Decision: how the end of a run is proved to add up (T7, 2026-12-22)
**Options:** (a) an always-on invariant that balances the books every tick — the strongest check, but tests
legitimately seed coins and stock to reach a state only a bug could otherwise reach, and an always-on balance
would make every one of them red; (b) tallies of what was made, used and spent in the stores themselves, with
the balance asserted at the end of a run by a test helper; (c) a per-tick metric the tests read — metrics are
sampled, not exact, and `idle:stock.*` names are already asserted by a CLI test.
**Sources:** the goal's own wording ("goods and coins are fully accounted for at the end"), the seeding the
existing tests do (`IdleWorld.SetCoins`, `SetStock`, which need `guardsItsStores: false`), and
`tests/Economicon.Cli.Tests/IdleGameModScenarioTests.cs:114`, which asserts the exact list of metric names.
**Chosen:** (b). The tallies are state, so they are hashed, saved, replayed and visible to `econ inspect` like
everything else, and the balance is asserted where the goal asks for it. A test that seeds a store is honest
about it: it changes the tally too, or asserts no balance.

### Decision: how a bot's run is proved to replay (T7, 2026-12-22)
**Options:** (a) record the run to a replay file and play it back with `econ replay`, which needs a reference
to `Economicon.Persistence` from the game's test project and a file per case; (b) take the commands the world
has queued each tick, copy their payload bytes, and submit them into a fresh world of the same seed in
process.
**Sources:** `src/Economicon.Sim/CommandStep.cs:114-150` (a tick drains the queue of exactly the commands whose
target tick it is, so one read after the bot has played holds that tick's commands and no other),
`src/Economicon.Sim/World.Commands.cs:97-135` (`QueuedCommandCount`, `GetQueuedCommand`, `Submit(in Command)`),
and `tests/Economicon.Cli.Tests/EveryScenarioRecordedAndReplayedTests.cs`, which already sweeps the on-disk
replay format for every committed scenario.
**Chosen:** (b). The file format is covered by the engine's own sweep; what this goal has to prove is that a
bot's commands are the whole of what it did, which the in-process log shows in 2,000 ticks and milliseconds,
with no new dependency in the game's tests.

**Routine choices.** The bots ship in the game's project rather than in its tests, because a bot is a host
driving the game through the same public commands a mod or a tool would, and a test project could not be
reached from either. `PlayerControls` numbers its commands itself, so a bot never has to track a sequence.
The 100,000-workshop measurement is `[Category("Slow")]`: it takes about a second a run, which is the fast
tier's whole budget for one test, and the 1,000-workshop case covers the same path between steps.

**Notes for review.** The two standing notes are unchanged and both predate this task
(`.github/macos-gate.slnf` from T1, `src/Economicon.Content/PublicAPI.Unshipped.txt` from T2); this task added
none. One existing test changed for a reason: `tests/Economicon.Quality.Tests/CommittedPackTests.cs` names the
new `idlegame.crowd` fixture pack in the committed packs' load order, which is what that list is for.

**Follow-ups (not tasks).** `Economicon.Cli.Tests.DecimalQueryTests.Inspect_OfASnapshotOfDecimalState_PrintsWhatTheLiveQueryPrinted`
failed once under load ("Unable to read beyond the end of the stream" while stopping a served world) and
passed on its own and in the next full fast run; it looks like a race in how a serve is stopped, in the CLI
and not in this goal. `econ inspect` of a snapshot without the game's pack named fails with a store-size
message rather than saying a pack is missing.

## 2026-12-22 — T8: continue from a save, and catch missed time up in bounded slices

`samples/IdleGame/CatchUp.cs` and `CatchUpProgress.cs` are the whole mechanism: a host that has just loaded a
save hands the world, the number of ticks the game missed and the ticks a slice may hold to `CatchUp`, then
calls `RunOneSlice` until it answers false. It lives in the game's own code over the public API, as A2 says,
and touches nothing in the engine. `Progress` gives the ticks done of the ticks missed and the slices taken;
the same three numbers go to `World.Metrics` as `idle:catch-up.ticks-done` and `idle:catch-up.slices-done` on
the game's own `idle` meter, which is the channel the CLI already prints as JSON (see the decision record
below). The test project gained a reference to `Economicon.Persistence`, because writing and reading a save is
what the save-continuation test does.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 433.1s (build 219.5s, fast tests 185.5s,
guard scan 27.5s) with the two standing notes and no new one; the PC was 53% busy, so the 3s fast-test limit
was not judged. `tests/IdleGame.Tests`: ten `IdleCatchUpTests` and three `IdleSaveContinuationTests`, green in
under a second each run. The catch-up tests cover the bound (10 ticks missed in slices of 4 is three slices and
exactly 10 ticks), a catch-up of nothing, a call past the end, the hash of catching up against the hash of
playing the ticks live, the same hash whatever a slice holds (1 against 7 over 21 ticks), the two series the
CLI reads, and the two refusals (a slice of no ticks, fewer missed ticks than none). The save tests play 48
ticks with the greedy bot, write the save, read it into a world built the same way, and then play 40 more:
loaded and straight-through agree on the tick and the hash both the moment the save is read and after the 40
ticks, whether those are played straight or caught up in slices of 9. Each hash test fails if the gauges are
moved into a store: that is the experiment behind the decision record.

**What I looked at.** Three throwaway scenarios off `scenarios/idle-restart.json`, all orders inside the first
150 ticks: `econ run first.json --json --save mid.save` (160 ticks), `econ run whole.json --json` (320 ticks,
never stopped) and `econ run after.json --json --load mid.save` (160 more ticks on top of the save, no orders
of its own). All three pass with no broken rule. The loaded run's hash trail is identical to the never-stopped
run's at every checkpoint it reaches — tick 200 `9216ee96f9d55bd8`, tick 250 `1eafebeeec5ab05d`, tick 300
`f7d538e3a3c6493f` — and both end on 654 coins, 32 ore and 4 workshops standing. That is the save-continuation
item shown from the CLI, not only from a test. Their `report.json` carries every `idle:` series with its least,
last and greatest value, which is the array the catch-up's two gauges join.

**Follow-ups (not tasks).** `econ run` has no option that makes a catch-up: a host does, so the two catch-up
series appear in a `report.json` only for a run whose host ran one. An `econ` option that catches a loaded save
up in slices would show it end to end from the command line, but it belongs to the engine's CLI rather than to
this goal's `samples/` scope. The served-world stop race recorded under T7 is sharper now:
`AnswerPatience` is 250 ms (`src/Economicon.Cli/ServedWorld.cs:26`), and when `host:stop` is served,
`EndTheConnections` (lines 149–168) gives the stop caller's own client thread only that long to finish writing
its answer before disposing the stream under it, which is why a busy PC turns it into "Unable to read beyond
the end of the stream". Three `Economicon.Cli.Tests` failed that way on this task's first check run and passed
on their own (24 of 24) and in every run since.

**Notes for review.** The two standing notes are unchanged and both predate this task
(`.github/macos-gate.slnf` from T1, `src/Economicon.Content/PublicAPI.Unshipped.txt` from T2); this task added
none. No existing test changed.

### Decision: how a catch-up reports its progress (T8, 2026-12-22)
**Options:** (a) write the ticks done and the slices taken into a store of the game's own, or submit them as a
command, so they ride the world's state; (b) write them as JSON lines through `World.Log`; (c) record them as
two gauges on the game's own `idle` meter through `World.Metrics`; (d) teach the CLI to run the catch-up and
report it from there.
**Sources:** `src/Economicon.Sim/World.StateHash.cs` and the hash tests the goal already relies on — store and
command state is hashed, so (a) would make a caught-up run's hash differ from the same ticks played live,
which is exactly the equality T8 has to prove (`CatchUp_OfTheTicksMissed_GivesTheSameHashAsPlayingThemLive`,
and the experiment behind it: the two hashes agree with the gauges in place and the gauges are not in the
hash). `src/Economicon.Core/JsonLinesLog.cs:192-300` and `JsonLinesLogger.cs`: a template's holes are
interpolated into the line's `message` string, so a log line cannot carry `ticksDone` as a typed JSON number —
an agent would have to parse prose. `src/Economicon.Core/MetricSampler.cs:64` (`CreateMeter` works after
`World.Build()`), `samples/IdleGame/Reporting.cs` (`idle:coins`, `idle:workshops.standing`,
`idle:stock.<pack>.<name>` are already registered this way), and `src/Economicon.Cli/EngineSuite.*.cs` with the
`report.json` of earlier tasks, which carries every registered series with its least, last and greatest value.
questions.md A2 settles (d): the loop lives in the game's own code over the public API, not in the engine.
**Chosen:** (c). The two gauges `idle:catch-up.ticks-done` and `idle:catch-up.slices-done` go to the same
channel and the same reader as every other number this game publishes, so an agent sees a catch-up in the JSON
it already reads, and the metric sampler is not part of the state hash, so catching up still lands on the state
playing the ticks live lands on. A gauge is sampled as its tick closes, so each one is recorded with the count
that will be true after the `Advance` it precedes; otherwise the last slice's finished count would never be
seen. `CatchUpProgress` carries the same three numbers in process for a host that wants them between slices
without reading metrics.

**Routine choices.** A slice is bounded by a tick count given at construction (`ticksPerSlice`), and the last
slice is shortened to what is left rather than overrunning, because T8's rule is that a catch-up never runs a
tick more than was missed. The smaller of the two is taken with a comparison, not `Math.Min`: `System.Math` is
banned in the simulation tier. The catch-up refuses a negative number of missed ticks and a slice of no ticks
at construction, where a host's mistake is cheapest to see.

## Adversary round 1 (2026-12-23)
**Verdict: FIX FIRST.** Three findings, all accepted; the fast check was green in the adversary's own clean
worktree at b315a704, and its probes held on determinism (1 vs 32 threads over 400,000 workshops), zero
allocation per tick at 1,000 / 100,000 / 400,000 workshops, the shipped scenario's report, the mod pack's adds,
replaces, patches and removals, and save-then-continue and save-then-catch-up both landing on the hash of the
run that never stopped.

**Also red before the review: the full gate, on one test this goal broke.**
`tests/Economicon.Quality.Tests/SampleValidationTests.cs:183` finds the sample data mod on disk with
`.Single(...)` over the `samples/*` folders that carry no project, and T6's `samples/IdleGameMod` is now a
second one, so the type initializer throws and all 13 of that class's tests fail. CI on the branch head
(run 51223983922) is red on macOS and Windows for this and nothing else; the macOS `multi-peer` job failed with
"The job was not acquired by Runner of type hosted", a queue-capacity failure, not a real one. The local
`check.ps1 -Full` on this branch is red on the same test, plus two `Economicon.Cli.Tests` served-world stop-race
flakes (`EndOfStreamException`), the race already recorded as a follow-up under T7 and T8 and not this goal's.
Added as T10.

**Findings taken as tasks.**
- *Finding 1 (bug, `samples/IdleGame/Workshops.cs:151`).* A workshop bought and a restart taken on the same
  tick: `context.Spawn` settles in the tick's structural phase, so `Restart` cannot see the workshop the buy
  queued and does not remove it, while `Open()` puts the owned count back to the starting one. The world is
  left standing 4 workshops believing it owns 3, the extra one produces for ever and the cost curve stays a
  step cheap. No invariant catches it. Reached by the game's own commands: `PlayerControls` will submit a buy
  and a restart in one tick; neither bot does, so the soaks cannot see it. T11.
- *Finding 2 (bug, `samples/IdleGame/Workshops.cs:136`).* A restart on tick 0 founds the starting workshops
  twice: `RestartAction.Apply` stands them in the command phase and `idle:founding` stands them again in
  PreUpdate, because `Found` guards only on `context.Tick != 0` and never asks
  `restarts.EndedARunOn(context.Tick)` the way `WorkingSystem` does. Six standing against three owned.
  Reachable through content a mod is meant to change: the threshold is a def field, and a pack patching it to
  0 makes the first restart legal on tick 0. T11.
- *Finding 3 (moddability, `samples/IdleGame/Workshops.cs:87` and `:380`).* A recipe naming the same good twice
  among its inputs is not refused at load: `Start` works out the allowance per input independently and then
  calls `stock.Use` once per input, so the shared good is spent twice, the stockroom goes negative and
  `idle:nothing-owed` throws twelve ticks in. Every other broken recipe a pack can write is caught at load with
  a message naming the def, the field and the pack, so this is the one hole in that boundary, and *Done when* 2
  is about a mod changing recipes. T12.

**Follow-ups (not tasks).** Three mutations survived the fast suite, each a guard against a mod-supplied
extreme that nothing in the repo reaches: the `cost + 1` floor in `Grown` (`Workshops.cs:298`), the
exactly-at-threshold restart boundary (`>=` against `>`, `RestartAction.cs:31`) and the one-tick floor in
`SettleWork` (`Workshops.cs:200`). `Market.UnitsToTheFloor` could overflow for a raw-1 sale impact with a
near-maximal band; no content can express a raw-1 impact today. Nothing tests what happens when a mod removes
the good a standing auto-sell order points at (assumption A11 leaves orders alive across a restart).
`econ run <scenario> --load <save>` throws an unhandled `ReplayRecordedElsewhereException` for any scenario that
names a pack; it reproduces on the pre-existing `scenarios/pack-load.json`, so it is not this goal's, but
`scenarios/idle-restart.json` is now a second scenario that hits it. At 400,000 workshops on 4 threads the
adversary saw a 30 ms maximum tick against a 4.3 ms median while another full gate ran on the same PC; T9's
timing run is where that gets separated from scheduler contention.

**Notes for review.** Unchanged and both with reasons above: `.github/macos-gate.slnf` (the two new projects
appended under T1), `src/Economicon.Content/PublicAPI.Unshipped.txt` (`DefDatabase.AllOf<TDef>()` made public
under T1/T2, with its own test in `DefDatabaseTests`).

## T10 (2026-12-23): the sample content check finds its data mod again
The check of the shipped packs (`tests/Economicon.Quality.Tests/SampleValidationTests.cs`) found the sample
data mod by the one thing that used to tell it apart - a sample folder with a manifest and no project - and
T6's `samples/IdleGameMod` is a second folder of that shape, so `.Single(...)` threw in the static
initializer and all 13 tests of the class failed with a `TypeInitializationException`. The finder now asks
which pack a sample changes: the code-free samples whose manifest names the base pack above as a dependency,
read with the engine's own `PackManifest.Read`. That is still a find on disk and names no sample data pack,
so `SamplePackNamesTests` stays green.

**Evidence.** Red first: with the old criterion widened to an array and `.Single()` kept, a filtered run of
`SampleValidationTests` failed 14 of 14 on the same type-initializer throw. Green after the dependency
filter: 14 of 14 passed (9 s). The new guard test
`TheSamplesThatChangeTheBasePackWithoutCode_AreOnePack` was proved against a probe: a scratch
`samples/ZzProbeMod/pack` declaring the base pack as its dependency and carrying no code made that one test
fail and left the other 13 passing, which is the point of it - a third pack folder is a named failure, not a
class that cannot initialize. The probe folder was deleted again. `check.ps1`: GREEN in 122.0s, with the two
standing notes and no new one.

**Looked at it, not only the tests.** Ran the CI step itself, `.github/sample-validation.ps1` over the built
econ: both loads hold, the second over `samples/SampleBasePack/pack samples/SampleDataMod/pack` - the pack
folder the finder now picks - with `pack sample.mod/1.0.0  follows-dependency after sample`, defs checked, 0
content errors and a whole fingerprint.

**Routine choices.** The data mod is the first match rather than the only one (`[0]`, not `.Single()`): a
second mod of the base pack committed later is a real data mod to validate, so the class keeps working and
the guard test is what says a choice has appeared. The base pack's ID is read off its manifest rather than
spelled out, because the pack folder is already named in the class and its ID is not.

**Follow-up (not a task).** The CI step still names both pack folders itself; that is CI's own documented
command, and the scans `SamplePackNamesTests` runs do not reach `.github`.

## T11 (2026-12-23): a restart clears every workshop, whatever the tick it lands on

Both standing bugs the first adversary round found came from the same place: workshops were stood from two
places at once. `Buy` stood one in the command phase, and `Restart` stood the starting ones in the command
phase too, while `Found` stood them again in PreUpdate of tick 0. A spawn recorded in the command phase is
only in the world at the end of the tick, so the restart that followed a purchase on the same tick could not
take that purchase out again (four standing against three owned), and on tick 0 a restart and the founding
each stood the starting three (six against three).

Standing is now recorded in one place. A kind's row carries a fifth number, how many workshops of it the game
**owes** the world (`idle:kinds` column 4): `Buy` owes one more, `Open` owes the count a new game or a
restart starts with, and `idle:founding` is the only code that spawns a workshop, standing what is owed and
clearing the debt. A restart overwrites the debt rather than adding to it, which is what drops a purchase the
same tick made. Nothing moved in time: a purchase recorded in the command phase and a purchase stood in
PreUpdate both land at the same `ApplyStructuralChanges`, so a workshop bought on a tick still first works on
the next one, and every existing test of the game's numbers passed unchanged.

The debt lives in the store rather than in a field of `Workshops` so a saved game restores it: C# fields of a
module are rebuilt from the defs when a world is made and a restore would not touch them, which would have
stood the starting workshops a second time on the first tick after a load.

`idle:workshops-stand-as-owned` is the new rule that ties the two counts: the workshops standing must add up
to what the kinds say they own. It compares two numbers and sums one short array, so it costs nothing at any
world size (no per-workshop read).

**Evidence.** Red first: `Restart_OnTheSameTickAWorkshopIsBought_LeavesStandingOnlyTheWorkshopsItOwns` gave 4
against 3, `Restart_OnTheFirstTickOfTheGame_StandsTheStartingWorkshopsOnce` gave 6 against 3 - exactly the two
findings. Green after: 113 of 113 in `IdleGame.Tests` (16 s). Each fix proved by reverting it behind a probe:
making `Restart` add the debt instead of overwriting it failed the purchase test through the new rule; making
`Restart` stand the starting workshops itself again failed the tick-0 test with "The game stands 6 workshops
and says it owns 3." on tick 0. `World_SayingItOwnsMoreWorkshopsThanStand_FailsItsInvariant` puts the owned
count at 99 behind the game's back and the next tick fails, so the rule is wired and fires.
`check.ps1`: GREEN in 98.8s, with the two standing notes and no new one.

**Looked at it, not only the tests.** Ran `scenarios/idle-restart.json` through `econ run --json`: pass, 320
ticks, 10 of 10 assertions, 0 broken rules, and `idle:workshops-stand-as-owned` listed among the four rules
checked on all 320 ticks. The scenario gained one assertion, `idle:kinds/0/4` is 0 at the end, which is the
new column read through the same select path `econ inspect` uses - a debt still owed at the end of a run
would mean founding had stopped standing what was bought.

**Decided, not parked.** The adversary's suggested fix was to have `idle:founding` ask
`restarts.EndedARunOn(context.Tick)` and work the count out from what stands. That needs a count of standing
workshops per kind, which is a read per workshop every tick (400,000 of them at the size T9 benchmarks),
where the debt column is a short array. The one-place-stands-them shape also makes the two counts equal by
construction rather than by a check, which is what the third acceptance item asks for. Same behaviour, nothing
per tick, so this is the fix taken.

**Notes for review.** One new test-side change with its reason: `CommittedPackTests` gained the line for the
new fixture pack `idlegame.free-restart` (the pack that patches the restart threshold to 0, so a test can
start over on tick 0); that list is documented as the place a pack committed later belongs.

**Follow-up (not a task).** `BuyWorkshopAction.Apply` no longer uses its `SystemContext`; the parameter stays
because `IAction<T>` declares it.

## T12 (2026-12-23): a recipe that names the same good twice is refused at load

Every other broken recipe a pack can write is caught while the world is built, with a message naming the def
and the field. One was not: a recipe listing one good twice among its inputs. `Start` works the allowance of
each input out against the whole stock on its own and then takes each one, so the shared good was spent twice,
the stockroom went below nothing and `idle:nothing-owed` stopped the world a dozen ticks into the run.

The check sits beside the others, in the read of a kind: as each input is read, the inputs of that recipe read
so far are searched for the same stock row, and a second sighting is refused. The search starts at the
recipe's own first input (`inputRows.IndexOf(stockRow, _inputFirst[row])`), not at the start of the shared
list, or a good another kind's recipe already takes would mask the duplicate in a later one. `Workshops` now
also holds the goods in stock row order, which is what lets the message name the good; the recipe's own name
comes from walking the loaded recipes, on the failure path only (assumption A19).

**Evidence.** Red first, both cases: with the check out, a pack patching `idle:press` to take ore twice built
a world and ran. Green after: 114 of 114 in `IdleGame.Tests` (15 s), and the second case proved the slice
search is what catches it - with the search starting at the list's head, `doubled-late-input` (the same good
twice in `idle:assemble`, which is read after `idle:press` already took ore) passed the world build; with the
slice search, both fixture packs are refused. The base pack, the test pack `samples/IdleGameMod` and the six
older fixture packs all still load, which is what the other 112 tests say.

**Looked at it, not only the tests.** Ran a scenario over the base pack plus `doubled-input` through
`econ run --json` and read the refusal an agent or a modder would see: "Module 'idle:game' failed while it
registered: The recipe 'idle:press' names the good 'idle:ore' twice among its inputs, and a recipe names each
input once: how much of a good a run may take is worked out against the whole stock, so a good named twice
would be spent twice over." The scratch scenario was deleted again.

**Decided, not parked.** Two assumptions, A18 (refuse rather than add the two counts up) and A19 (name the
recipe rather than the kind that runs it).

**Notes for review.** `CommittedPackTests` gained the lines for the two new fixture packs
(`idlegame.doubled-input`, `idlegame.doubled-late-input`), which is the list's documented place for a pack
committed later.

## Orchestrator note (2026-12-22, 23:30): T9 is unblocked, the PC is quiet
The owner's PC has been free since about 22:00, so T9 may run its timing. Register the scenario first, then time it on
its own (`--only`), three runs, and note how busy the PC was: other lanes still build on it. A limit missed while
another build runs is timed again before it is treated as a fault; never loosen it. Then finish the goal.
From now on GitHub runs the full check on the finished goal's pull request, not on each push.

## T9 (2026-12-23): the large world is a benchmark scenario, and it was timed on the owner's PC

`econ bench idle` is the game's own benchmark suite and `idle:game-load` its one scenario: a tick of the whole
game - founding, working, auto-selling, trading, reporting - over 100,000 workshops, 1,001 measured ticks after
100 warm-up ones, on eight threads in chunks of 1,024 (98 chunks a tick). The crowd comes from a pack the load
writes beside the game's own and patches `startingCount` and `mostOwned` with, so the size the budget is a
promise about is reached through the path a mod uses and not through a switch in code.

**The timing run.** Owner's PC, AMD Ryzen 9 9950X3D, 16 logical processors the run may use (16-31), Release,
quiet machine (4 % busy before the first pass), three passes:

| pass | median | 99th percentile | maximum | hitches | bytes |
|------|--------|-----------------|---------|---------|-------|
| 1 | 182.0 us | 998.3 us | 3.610 ms | 0 | 0 |
| 2 | 132.8 us | 188.5 us | 280.4 us | 0 | 0 |
| 3 | 138.2 us | 187.1 us | 214.7 us | 0 | 0 |

All three passed against the budget of 350 us / 1 ms / 6.9 ms, and every pass of the task allocated 0 bytes,
on the tick thread and on the eight workers alike. The first pass caught the machine ramping up (34 % busy by
the time the three were done), which is what its tail shows. Nine earlier quiet passes read medians of 121.3 to
138.2 us, 99th percentiles of 154.7 to 195.8 us and worst ticks of 177.8 to 317.0 us; the slowest system by
median is `idle:working` at 62.6 to 101.6 us, two thirds of the tick, which is where the workshops are worked.

**Twelve passes with other lanes building beside them** (about half the machine) read medians of 171.3 to
222.6 us and 99th percentiles of 181.6 to 1438.0 us - both still inside the budget - and worst ticks of 410 us
to 31 ms with 2 to 8 hitches, failing the maximum in half of them. The eight worker threads a tick splits over
wait on the OS scheduler when ten dotnet builds want the same cores; the quiet re-measure above is inside the
budget by twenty times, so the misses are the load of the moment and not the game (goal.md, *Performance*; a
limit missed beside another build is timed again before it is treated as a fault, and never loosened).

**Looked at it, not only the tests.** Read the whole report through `econ bench idle --json`: 100,000 under
`counts.workshopsStanding`, `19646666 units of goods made` under `produced`, zero `allocatedBytes`,
`parallelWork` of 8 threads x 1,024 x 98 chunks, the seven systems each with their own three times, and the
final state hash `0x379A8D3B06323868` over 11 stores - the same hash on every pass, which is what says the
measured ticks did the same work each time.

**Evidence.** Red first: with the suite declared and no branch in the verb's dispatch, `econ bench idle` is an
unknown suite, which `BenchSuitesTests` catches for every suite the declared scenarios name. Green after: the
fast check is green (build 101.0 s, fast tests 108.6 s, guard scan 10.2 s), and
`IdleGameBenchTests.Bench_TheIdleGamesSuite_RunsEveryTickOfTheGame_OverEveryWorkshopWithNoByteAllocated` runs a
whole pass in-process against a standing clock and holds it to zero bytes and to the 100,000 standing.

### Decision: where a game's benchmark suite lives (T9, 2026-12-23)
**Options:** (a) a partial file of `EngineSuite` with a scenario named `idle:...`, which the plan's acceptance
item suggested and which the rendering suite is precedent for - one list of scenarios, two suite names;
(b) a suite class of its own beside `PresentationSuite`, with its own branch in the verb's dispatch.
**Sources:** the repository itself, read in this session: `EngineSuite.SpritesLoad.cs` and `BenchSuites.cs` for
(a), `PresentationSuite.cs` for (b), and the four tests that pin the engine's own list -
`EngineSuiteTests.Scenarios_TheEngineBrings_AreTwoSuites_AndOnlyTheRenderingOneDraws`,
`Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget`, `Scenarios_TheOthers_CountNothing` and
`Scenarios_OfTheEnginesSuiteThatTickAWorld_AllReportTheirSystemsAndTheirStateHashes`. Tried (a) first: all four
failed, each because a game's scenario had appeared in the engine's own list.
**Chosen:** (b). Those four tests are the engine saying which scenarios are its own, and a game is not the
engine; changing all four to let a sample game in would weaken what they check. The game's suite is a class of
its own, which is also what a game in its own repository would write, and the only lines it adds to shared
files are the verb's dispatch branch and the name in the message listing the suites.

**Notes for review.** `benchmarks/baselines.jsonl` gained one line, the first baseline of the new scenario,
recorded from five quiet passes (median 123.3 us, 99th percentile 156.1 us, maximum 186.6 us): a scenario
without one is reported as having nothing to compare against. Nothing stored was changed or re-recorded. The
guard scan raised no note of its own for this change; the two notes it lists are the branch's earlier ones.

**Follow-up (not a task).** The 99th percentile budget of 1 ms is five times the worst quiet pass, chosen so
the scenario does not fail on the load the owner's PC actually carries; a later goal measuring on a reliably
quiet machine could tighten it toward 0.5 ms. The game's own slow allocation test keeps its own copy of the
crowd's numbers (`tests/IdleGame.Tests/packs/crowd`); if the shares ever change, both move together.

## Adversary round 2 (2026-12-23)
**Verdict: SHIP.** No findings. Round 2 confirmed only round 1's four items, at head `20b9e108`, each proved by
reverting the fix behind an existing test in the adversary's own worktree; the fast check was green there in
154.5s with the two standing notes and no new one.

- *Round 1's red full gate (T10).* Holds. 14 of 14 of `SampleValidationTests` pass; widening the dependency
  filter back to every code-free sample folder failed all 14, the new guard test among them, so the filter is
  load-bearing and a third such pack is now a named failure rather than a class that cannot initialize.
- *Finding 1, a buy and a restart on one tick (T11).* Holds. Making a restart add the starting debt instead of
  overwriting it failed `Restart_OnTheSameTickAWorkshopIsBought_LeavesStandingOnlyTheWorkshopsItOwns` with the
  round-1 symptom exactly: 4 standing against 3 owned, through the new invariant.
- *Finding 2, a restart on tick 0 (T11).* Holds. The same mutation failed
  `Restart_OnTheFirstTickOfTheGame_StandsTheStartingWorkshopsOnce` with 6 standing against 3 owned, reached
  through the committed `free-restart` pack that patches the threshold to 0. Three further checks the round was
  asked for all held: moving the debt out of the store into a module field failed both save tests on tick 48
  (8 standing against 5), so the store column is guarded; a workshop bought on a tick still first works on the
  next one, proved tick by tick against pre-fix `b315a704` with identical standing and output series; neutering
  the rule's comparison failed exactly `World_SayingItOwnsMoreWorkshopsThanStand_FailsItsInvariant`; and the
  rule reads no workshop, with the Release allocation tests at 100,000 workshops still at 0 bytes.
- *Finding 3, a recipe naming one good twice (T12).* Holds. Making the duplicate search look at nothing failed
  both cases of `Workshops_OfAPackWhoseRecipeNamesAGoodTwice_RefuseToBuildTheWorld`, and searching the whole
  list instead of the recipe's own slice failed two tests as well, so a pack whose two kinds share an input
  good cannot be refused by accident.

**Diff sweep since round 1.** No test removed, skipped or loosened, no suppression added, no budget raised, no
baseline re-recorded; `benchmarks/baselines.jsonl` gained one line, the first baseline of the new
`idle:game-load` scenario (T9), and nothing stored was changed.

**Round 2 notes, taken as follow-ups, not tasks.** `Buy` no longer uses its `SystemContext` (the parameter
stays because `IAction<T>` declares it), already logged under T11. A system that ran the buy or restart action
mid-tick through `WorldAction.Run` would leave owned ahead of standing until the next PreUpdate and trip
`idle:workshops-stand-as-owned`; nothing in the game or the engine does this and a mod cannot reach another
module's `WorldAction`, so it is latent, worth a line if a later goal has a system buy on the game's behalf.
Round 2 did not re-time `econ bench idle`, so T9's numbers rest on its own five quiet passes and CI.

## Finish (2026-12-23): the full gate on this PC against the full check on CI

All twelve tasks pass and adversary round 2 says SHIP, but `check.ps1 -Full` on the owner's PC went red four
times running, each time on a **different** pre-existing test and never once in anything this goal wrote. The
same full check at the same commit (`20b9e108`) passed on CI on all three systems.

| run | failure | shape |
|-----|---------|-------|
| 1 | `Economicon.Content.Tests.DefSetFuzzTests.Of_ADefFilePastALimit_ReportsThatLimitAndNamesIt` | the per-case watchdog: one 500-byte def load took 1.135 s against a 1 s limit |
| 2 | `Economicon.Quality.Tests.PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted` | its nested gate went red on two `Economicon.Cli.Tests` served-world stop races |
| 3 | `Economicon.Cli.Tests.InspectContentQueryTests.Inspect_OfADefOfTheWorldsPacks_PrintsEveryFieldOfItWithItsSlot` | the same served-world stop race |
| 4 | `Economicon.Cli.Tests.BaseBuildCache` path, `Of_TwoCommitsOfThisRepo_BuildsAnEconOfEachUnderItsOwnSha` | building an older commit's `econ` passed a 2 minute limit |

Every one of the four is a time limit or the stop race, in engine code this branch does not touch:
`git diff --stat main...HEAD` over `src/Economicon.Content` and `tests/Economicon.Content.Tests` is three files
and five lines (`DefDatabase.AllOf<TDef>()` made public, its `PublicAPI.Unshipped.txt` line and its test), and
`DefSetFuzzTests.cs`, the CLI and the quality gate tests are unchanged. `DefSetFuzzTests` filtered on its own in
Release: 3 of 3 pass in 1m17s. The served-world race already has its root cause written down under T7 and T8
(`ServedWorld.AnswerPatience` is 250 ms and `EndTheConnections` disposes the stop caller's stream under it), it
was seen four times before this goal's tasks were finished, and round 1 saw it twice.

**Why here and not on CI.** These are the slow tier, and they are all clocks. The owner's PC runs every agent
inside a job pinned to half its cores at below-normal priority (`scripts/agent-job.ps1`), with other lanes
building beside it: the fast check at the end of this session reported "other programs used 38% of this PC
during the tests". A 250 ms answer patience and a 2 minute build limit are not reliable under that. CI runs each
check on a machine of its own.

**The evidence the branch is green.** CI run 51266003423 at head `20b9e108`: `check (ubuntu-latest)` green in
1h10m, `check (windows-latest)` green in 1h10m, `check (macos-latest)` green in 41m - the full check, slow tests
and all, on all three systems - plus `native-aot`, `full-size-acceptance`, `compare-trails` and `multi-peer` on
Windows and Ubuntu. One job, `multi-peer (macos-latest)`, failed with "The job was not acquired by Runner of
type hosted even after multiple attempts" beside a capacity notice for macOS arm64 runners: a hosted-queue
failure with no step log, not a test. `gh run rerun` is outside what an agent may run, so that one job needs the
owner's re-run or the pull request's own run. Locally: the fast check is GREEN in 222.6s here and was GREEN in
154.5s in the adversary's own clean worktree, both with only the two standing notes.

**Not taken as tasks.** None of the four is this goal's code or reached by the goal's own use, so by *Keep the
goal the size it was approved at* they stay follow-ups. Loosening any of those four limits would be a budget
change, which is the owner's alone. The served-world stop race is the one worth an engine goal of its own: it
has now been seen in seven separate runs and it is the only one of the four that can fail a gate twice over
(once on its own test, once inside the nested gate `PublicApiGateTests` runs).

## 2026-12-23 (orchestrator): merged with main
- `CommittedPackTests`: the idle game's and the sample scene's branches each taught it their own packs; one rule now
  places every files-only pack where its ID puts it.
- `GamePublicApiTests`: `main` gained the sample scene's two drawing projects, which are built from another sample and
  name no tier, so the build-it-as-a-stranger cases are the simulation projects. A new test holds that no engine
  project lets any sample see its internals, which is what the cases prove for the others.
- `.github/gate-*.slnf`: the idle game and its tests join the lists the online machines share.
