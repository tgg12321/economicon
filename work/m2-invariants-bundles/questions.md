# Questions for the owner

## A1 (plan, 2026-12-09): The waiting tasks say what must be true, not which code they will call
**Question:** Five *Done when* items wait on children that are not on `main` yet
(`m1-table-stores-hashing`, `m1-jobs`, `m1-acceptance`, `m2-run-reports`, `m2-replays` with `m2-snapshots` and
`m2-binary-format`). Their tasks have to be planned now, before those children's public shapes exist. How
should their acceptance criteria be written?
**Options:** (a) name the types and members those children are expected to ship, which reads precisely but
would be wrong wherever a sibling lane chooses differently, and a wrong criterion is an owner question to fix
(`plan-goal`: implementing agents never edit a criterion); (b) write each criterion as the behavior that must
be observable (the switch M1's access check uses, the run's report says fail, the bundle's reader refuses a
truncated file) and let the shipped shapes decide the code, which goal.md already requires: "For children not
yet on `main`, use the names and shapes they ship, not the ones guessed here".
**Chosen:** (b). T5 to T9's criteria name behavior, files that already exist, and the children they wait on,
and each of those tasks starts by merging `origin/main`. Each carries `blocked_by` "waits on `<child>` reaching
main" from planning, since none of that work is on `main` today (`main` is at the M2-M4 goal drafts, with
`m1-world-schedule` the newest engine child on it).
**To change it later:** nothing to redo in code. If a child ships a shape that makes one of those criteria
unobservable, that criterion becomes a question for you rather than something an agent rewrites.

## A2 (T1, 2026-12-09): An invariant that crashes gets its own error, kept apart from a broken rule
**Question:** goal.md says an invariant that throws anything other than an overflow "escapes `Advance` as an
engine error, not an invariant failure, with a message naming the invariant and its module". Naming the
invariant means the engine has to wrap the exception, so something has to be thrown. Which type?
**Options:** (a) wrap it in a general runtime type such as `InvalidOperationException`, which adds no public
API but tells a caller nothing and reads as if the engine itself were misused; (b) let it escape unwrapped,
which names neither the invariant nor its module and so does not meet the item; (c) a second public exception
type of this goal's own, `InvariantThrewException`, carrying the invariant's ID, its module and the original
exception as the inner one.
**Chosen:** (c). It keeps `catch (InvariantFailedException)` meaning exactly "a rule the world was given was
broken", which is what `econ run` has to exit 1 on, while a bug inside an invariant stays an engine error
(exit 3) and still says which invariant and which module to go and look at. The cost is one more public type
in `Economicon.Sim`, declared in `PublicAPI.Unshipped.txt` in T3.
**To change it later:** the type is only thrown and never caught by engine code, so dropping it would mean
deleting the type, changing the one throw site in the tick and the test that reads it. `m2-run-reports`'
exit-code mapping would not change: anything that is not `InvariantFailedException` is an engine error either
way.

## A3 (T5, 2026-12-10): A world checks its rules wherever it checks what its systems touch
**Question:** goal.md asks for one switch: "Invariant checks and overflow reporting use the switch that M1's
access check uses. There is no second switch." That switch shipped as `WorldBuilder.ChecksStoreAccess`, a
`bool` that is on unless the host says otherwise, and this goal's `CheckInterval` is a number. How do the two
meet without becoming two switches?
**Options:** (a) rename or replace `ChecksStoreAccess` with a debug-run switch of a new name and read the
interval off it, which touches every host and test that names it today and is churn in three lanes merging
into `main` at once; (b) read a build symbol or an environment variable, which the design rules out (no static
or ambient state, and a bench run in Release must be able to turn checks on); (c) make `CheckInterval`
optional (`int?`) and let the one switch decide what a world built without one gets: every tick while the
world checks store access, never while it does not. An interval the host passes in always wins, which is how
a bench scenario turns checks on in a measured run.
**Chosen:** (c). The engine has exactly one thing a host switches for a debug run, and both the rule checks
and the overflow reporting hang off the interval it decides. A world the host says nothing about checks its
rules in Debug and in Release alike, exactly as it checks its systems' store access in both; `econ bench`
turns the switch off for the runs a budget is measured on and its worlds then check neither.
**To change it later:** `WorldBuilder.CheckInterval` and the one line that resolves it
(`src/Economicon.Sim/WorldBuilder.cs:162`). Nothing else reads the default; every test and scenario that wants
a particular interval already passes one.

## A4 (T5, 2026-12-10): A rule that reaches for a store it did not declare is an engine error
**Question:** The access check refuses an invariant that reads an undeclared store or writes any store by
throwing `StoreAccessException` from inside the invariant's own check. The check loop already wraps anything
an invariant throws in `InvariantThrewException` (A2). Should the refusal be let through unwrapped instead?
**Options:** (a) let it escape as it is, which names the store but leaves the invariant to be guessed from a
stack trace; (b) special-case the refusal in the check loop and report it as a broken rule, which would make
`econ run` exit 1 for what is a bug in a module, not a rule the world broke; (c) leave the loop as it is, so
the refusal arrives wrapped: the outer message names the invariant, its module and the tick, and the inner
`StoreAccessException` names the invariant and the store and says what it did.
**Chosen:** (c). No special case, and both names are in the message either way: a rule that reaches too far
is a bug in the module that wrote it, so it stays an engine error like any other throw out of a check, and
`InvariantFailedException` goes on meaning only "a rule this world was given is broken".
**To change it later:** one `catch` in `Invariants.Check` and the two tests that read the wrapped refusal.

## A5 (T6, 2026-12-10): The speed limit on checking rules stays where you set it, at a tenth of a tick
**Question:** The epic's row for this child says the ten rules may add at most 10 % to the median tick. On a
quiet pass they add 6.7 % to 7.7 %, but on a pass taken while the owner's game and a VM run beside it they
add 15 % to 47 % and the allowance fails. Does the allowance stand as the owner set it?
**Options:** (a) leave it at 10 % and judge a miss the way goal.md's *Performance* section says - a pass
stands, a miss is re-measured once the PC is quieter before it counts - which is how `core-load`'s own budget
was already judged (its progress.md, T2: three runs whose worst tick reached 14.0 to 19.6 ms while the
owner's games ran); (b) raise it, which only the owner may do and which this task's measurements do not
support, since the quiet figure leaves a quarter of the allowance unused; (c) change the scenario's shape so
the rules read fewer rows, which would stop measuring what the goal asked to measure.
**Chosen:** (a). Seven consecutive quiet passes came in at 6.7 % to 7.7 % of the median the rules are read
against, so the budget is met with about a quarter to spare and no agent may loosen it. Worth knowing: the
check is the tick's one serial piece - the tick's ten visit passes are split over eight worker threads while
the check walks the field store on the tick thread alone - and the allowance is a difference of two ~2 ms
medians, so it carries both medians' noise. In the loaded passes that missed it, 12 to 15 of the suite's 23
scenarios failed and `core-load` itself was among them, so `econ bench` was already saying the machine was
busy rather than that this scenario was slow.
**To change it later:** one number, `InvariantsMayAddPercent` in `src/Economicon.Cli/EngineSuite.Budgets.cs`,
and the test that reads it. The three baselines in `benchmarks/baselines.jsonl` would not need re-recording:
they record times, not the allowance.

## A6 (T7, 2026-12-11): A run that checks rules names the two settings, and the file may say nothing about either
**Question:** goal.md asks the scenario file to set "the check interval and the number of log lines a bundle
keeps, each with a default". The bundle's line count has a plain default (100, named under *Agents decide*),
but the check interval's default is not a number: A3 made a world's interval optional so that the one debug-run
switch decides what a world built without one gets. What does the file's default have to be, and what are the
two settings called?
**Options:** (a) give `checkInterval` a number of its own in the scenario format, say 1, which would make
every scenario check its rules every tick even in a measured bench run and so take the decision away from the
one switch A3 settled on; (b) make `checkInterval` optional in the file as it is on `WorldBuilder` - absent
means "the engine's switch decides", which is every tick in a run that checks what its systems touch and never
in one that does not - and let a scenario name a number only to turn the checks on in a measured run or off in
a run that otherwise would check. `workerThreads` is already read this way (`ScenarioSettings`), so the format
has the shape already.
**Chosen:** (b), with the settings named `settings.checkInterval` (least 0, where 0 is a world that never
checks) and `settings.bundleLogLines` (least 0, default 100). `report.json` says both: the settings block
carries what the file asked for, null included, and the report's own `invariants` section carries the interval
the world really checked at and how many checks ran, so the two are never confused.
**To change it later:** one line of `ScenarioFile.SettingsOf`, `ScenarioSettings.DefaultCheckInterval`, and
the format table in `docs/formats/scenario-file.md`. No report field would move.

## A7 (T7, 2026-12-11): The run's lists of rules are a page with a total, and the file holds them all
**Question:** goal.md asks that "every list this task adds has a default limit, a total and a way to page".
`econ run` has no `--skip` of its own, unlike `econ sweep`. What is the way to page the two lists this task
adds - the world's rules and the rules it broke?
**Options:** (a) add a `--skip` option to `econ run` for these lists, which would be the only paging option
the verb has and would have to say which of its four lists it pages; (b) follow what `econ run`'s own lists
already do (`RunClaims`, `RunErrors`): the printed and `--json` summaries carry a page with the total and the
limit beside it, the limit is the scenario's `pageSize`, which is what a reader turns up or down to see more
or fewer, and `report.json` in the folder the summary names holds every entry in full.
**Chosen:** (b). The claims and the engine errors have been bounded this way since `m2-run-reports`, so the
two new lists read like the two that were already there, and nothing in the repo asks for a second page of a
run's rules. The report file is the complete record either way, as its format already says of `systems` and
`metrics`.
**To change it later:** `RunInvariants` and `RunBrokenRules` would take a skip count, and `RunOptions` an
option to carry it. No report field would move.

## A8 (T8, 2026-12-14): A bundle names its failure in four plain strings and a tick, not a closed kind
**Question:** goal.md asks that a bundle hold "the failure" without saying what a failure is in the file.
Invariants, claims and engine errors each carry different fields (`InvariantFailure` has a rule, a source and
a module; a claim has a selector, an expected and an actual value; an error has a system and a message).
What does the bundle's head hold?
**Options:** (a) a chunk kind per sort of failure, each with its own fields, which is exact but needs a new
chunk kind and a new reader branch for every later sort; (b) one shape for all three - a kind string, the
tick, a name, a source, a module and a message (`BundledFailure`) - with the names empty where a sort has
none, which costs a claim's expected and actual values their own fields (they go in the message, as the
report already prints them) and makes the kind open.
**Chosen:** (b). The kind is a string and not an enum, so a later sort of failure needs no format change and
no reader change, which is the same rule the moddability guidance puts on content; the head is also fixed in
shape, so a reader that refuses a bundle reads only its opening bytes. The run's `report.json` remains the
complete record of every failure with every field, and the bundle's head is the one failure it was made for.
**To change it later:** a new chunk kind holding the extra fields, written beside the head and ignored by an
older reader. No existing field would move.

## A9 (T8, 2026-12-14): Playing a run back checks its rules unless the bundler turns them off
**Question:** the world re-simulated at bundle time plays the very ticks whose rule broke. Checking the rules
again would break them again, and the exception would escape the bundler. Should playback check rules?
**Options:** (a) make `ReplayWorldHost` never check rules, which would make `econ replay` unable to prove a
replayed run breaks the same rules the recorded one did - the thing a replay is for; (b) keep checking by
default and let the bundler alone turn it off (`ReplayWorldHost.ChecksRules`, default true, with the check
interval forced to never where it is false), so the re-simulation reaches the tick before the failure and
takes the world's hashes from the same arithmetic the run used.
**Chosen:** (b). The hashes a bundle compares are the state hashes, not the checks, so turning the checks off
changes nothing a bundle reads, and a test shows the re-simulated hashes equal the run's at every checkpoint
up to the failure.
**To change it later:** one init property on `ReplayWorldHost` and the line in `ScenarioRun.Bundle.cs` that
sets it. No file format would move.

## A10 (T9, 2026-12-14): A bundle carries the run's check interval, and playback checks on those ticks alone
**Question:** playing a bundle back has to check the same rules on the same ticks the run checked them on, or
the failure it reports is not the run's. A replay file records neither the check interval nor the tick count,
and A9 left playback with a yes-or-no switch (`ReplayWorldHost.ChecksRules`). Where does the interval come
from?
**Options:** (a) have the verb take `--check-interval` and `--ticks` on the command line, which puts the run's
own settings in the hands of whoever reports the bug and lets a wrong pair say the failure did not come back;
(b) write the run's check interval and its tick count into the bundle head, beside the fields already there,
and have `ReplayWorldHost` take `CheckInterval` (null for the engine's own switch, 0 for a world that never
checks, n for every nth tick) in place of A9's boolean, so the playback passes the run's own interval and the
bundler's photograph host passes 0.
**Chosen:** (b). The bundle is the bug report, so everything the playback needs in order to be the run again
belongs in it, and the verb needs no option a reporter could get wrong. The head gained two fields (an `i32`
check interval and an `i64` tick count) while the format version stayed 1, because no bundle written by an
earlier build of this branch exists outside it. This amends A9: the switch it chose is now an interval, which
is what the bundle carries, and 0 is what turns the checks off.
**To change it later:** two fields in the bundle head and the one property on `ReplayWorldHost`. Bundles
already written would not read in a build that dropped them, so dropping them means a new format version.

## A11 (T10, 2026-12-15): What a bundle's head may say about its run, since its planned rule was wrong
**Question:** T10's acceptance asked the reader to refuse a head unless the failure tick is `ticksRun - 1`
for a kind other than `claim`, and unless `ticksRun` is no larger than the ticks the carried replay recorded.
Measuring what `econ run` actually writes showed both are false: a run stopped by a failing tick reports
`TicksRun = _world.Tick`, which is the failing tick itself, not one past it (a bundle of a rule breaking at
tick 3 reads back `tick=3 ticksRun=3`); and with the default checkpoint interval of 100, a run that stopped at
tick 3 recorded only the checkpoint at tick 0, so a replay holds far fewer ticks than the run ran. Enforcing
either as written refuses bundles the writer itself produces. What are the rules, then?
**Options:** (a) the acceptance as written, which fails on the first valid bundle and whose test would have to
be written against a fiction; (b) the relation the writer really guarantees: neither number negative,
`failure tick <= ticks run`, and equality forced for every kind but `claim` (a broken rule or an engine error
stops the tick it is in; a failed claim does not stop the run at all), with the replay's own bound enforced
where the replay is actually read, inside `ReplayedRun`.
**Chosen:** (b). It refuses every forged head the adversary's probe used, including the exact attack
(`failure tick` alone rewritten), while every bundle `econ run` writes still reads back - which (a) does not.
The replay bound the acceptance wanted at read time lives in `ReplayedRun.PlayUpTo` instead, bounded by the
last checkpoint plus the check interval, because a bundle replay must be able to re-simulate the failing tick,
which was never hashed.
**To change it later:** one method in the bundle reader (`RefuseAHeadAtOddsWithItself`) and its five tests. A
stricter rule would refuse bundles written by this build, so tightening it means a new format version.
