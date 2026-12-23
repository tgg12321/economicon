# Questions for the owner

## A1 (plan, 2026-12-22): Owner review: the idle game is a three-step craft chain, a sliding market and three upgrades
**Question:** goal.md's *The game* says "just pick something simple" and asks the plan to log the picks once.
What exactly does the game do?
**Options:** (a) What goal.md's *The game* already sketches, made concrete: three goods in one chain (raw
material, part, finished item); one workshop kind per recipe, each taking its inputs from one shared stock,
working a fixed number of ticks and adding its output, waiting when an input is missing; a price per good that
falls as that good is sold, recovers towards its resting price over ticks and drifts a little from the seeded
RNG, never outside the floor and ceiling in its def; coins buy another workshop (each costs more than the last)
or one of three upgrades (faster work, more output, a better price); auto-sell per good; a restart once total
coins earned pass a threshold, clearing stock, coins and workshops and adding a permanent bonus. (b) Fewer
pieces: one good, no chain, no upgrades. It would not meet *Done when* item 2, which needs a good, a recipe, a
workshop kind, an upgrade, a price limit and a cost curve to each exist as data for the test pack to change.
(c) More: queues between workshops, worker hiring, prestige trees, offline earnings. *Scope* puts "more
mechanics than *The game* lists" out.
**Chosen:** (a), across T1 to T5. Nothing here goes beyond *The game*'s own list; the plain names and the
numbers are the agents' under *Agents decide*, and the mechanics and theme stay yours to revisit, as goal.md
says you will.
**To change it later:** Cheap while it is data. Every good, recipe, workshop kind, upgrade, price limit, cost
curve, restart threshold and bonus is a def field or a rules-layer effect in the base pack (T6 proves a pack
can change, add and remove each), so a different chain, different numbers or a different set of upgrades is a
content edit. Replacing a mechanism (a different market rule, a different restart) is C# in
`samples/IdleGame` plus its tests; no engine code depends on any of it.

## A2 (plan, 2026-12-22): Catching missed time up is built in the game's own code, not added to the engine
**Question:** *Done when* item 8 wants missed time caught up in bounded slices with progress reported. The
engine has no catch-up mechanism (a search of `src/`, `tests/` and `docs/` finds none; the host's tick driver
is internal and window-oriented). Where does it go?
**Options:** (a) In the game, over the public API: a loop that advances the world a bounded number of ticks per
slice and reports progress after each slice. It is the path a game or a mod already has, it keeps this goal
inside `samples/`, and it is what *Scope* allows ("the modules ... under `samples/`"). (b) A new engine
mechanism, public API and all: a bigger change than the goal was approved at, and it would decide for every
future game how catch-up is paced before any game has asked for a second shape of it.
**Chosen:** (a), in T8, whose first acceptance criterion is the decision record with the slice bound and the
measurements. If the public API falls short, T8 adds the smallest public member with its own test and lists it
in the summary, as goal.md's *Scope* allows.
**To change it later:** The loop and its tests are one file in the game. Moving it into the engine later would
keep the same shape and add public API; nothing written here blocks that.

## A3 (T1, 2026-12-22): The workshops a game starts with come into being on its first tick
**Question:** Should the workshops a player starts with exist before the first tick, or be founded by it?
**Options:**
- Found them in a system on the first tick. The engine applies spawns in its structural-changes phase, after
  the update phase, so a workshop asked for on tick 1 works from tick 2: output starts one tick later than a
  naive count expects, and every count in the tests is shifted by that one tick.
- Write them into the world before the first tick, outside the tick loop. It needs a build-time path that
  reaches into the stores directly, next to the one the systems use, and the counts a save or a replay sees
  depend on whether the world was built or loaded.
**Chosen:** the first. One path creates workshops, the same one the shop will use when the player buys the
second digsite, so a founded workshop and a bought one cannot drift apart. The cost is one tick of nothing
happening at the very start of a run, which no player notices and every test documents.
**To change it later:** the founding system would move into world build; the tick counts in the game's tests
would each drop by one.

## A4 (T2, 2026-12-22): When the stock cannot feed every workshop, the earliest ones start
**Question:** Which workshops of a kind start when more of them are idle than the stock can pay for?
**Options:**
- The earliest ones in the order the world holds them. The chunks are worked in order and each chunk's starts
  are granted as its partial is folded, so the workshops that come first take the stock and the rest wait a
  tick. It costs nothing and is the same on every machine.
- A share spread over all of them, or the ones that have waited longest. Both need state per workshop (a
  queue position or a wait count) and a rule for ties, and neither changes how much the chain makes: the same
  number of runs start either way.
**Chosen:** the first. Nothing a player sees depends on which of a thousand identical workshops idles this
tick, only on how many do, and that is the same under all three rules.
**To change it later:** the grant per kind would become a grant per workshop, which pass two would read; the
chunk fold and the per-chunk slices stay as they are.

## A5 (T3, 2026-12-22): A sale is paid at one price, and the price falls once the sale is done
**Question:** When a batch is sold at once, is every unit paid at the price before the sale, or does the
price fall unit by unit as the batch goes out?
**Options:** One price for the whole batch is how the game shows the price to a player at the moment he
sells, costs one multiply and keeps the sum easy to predict. Falling unit by unit is a sum over the batch:
it needs a loop whose length is the count sold (millions of units a tick once the chain runs), or a closed
form whose rounding is hard to keep the same on every machine.
**Chosen:** One price for the whole sale, after which the price drops by the count sold times the good's
sale impact and is clamped into its band. A second sale in the same tick is paid at the lowered price, so
selling in pieces is already worth less than selling at once.
**To change it later:** The rule lives in one method of the market; a change would need a closed form with a
fixed-point rounding rule and new expectations in the selling tests.

## A6 (T3, 2026-12-22): A sale names the good by its number in the loaded content
**Question:** Does the sale command carry the good's name or the row the load gave it?
**Options:** The engine's own payloads carry numbers, not names: a name is a string in a payload that must
hash the same on every machine, and the row is what every store in the game is indexed by. A name would let
a command be written without knowing the load order, at the cost of a lookup per command.
**Chosen:** The row, with the command refused by name when the row is outside the goods the content holds.
**To change it later:** The payload, the action that reads it and the tests that submit it; the game's own
code already turns a good's name into its row at load.

## A7 (T4, 2026-12-22): A workshop's price stops climbing at a ceiling instead of overflowing
**Question:** What should happen when a pack's cost curve takes the next workshop's price past what a whole
number can hold?
**Options:** Refusing such a pack at load would reject content this repo already commits (the `many` fixture
stands 500 workshops, and `costBase * costGrowth^500` is far past `long.MaxValue` for any growth over one), so
load-time validation of the whole curve is not open. Saturating the price at a ceiling keeps every pack
loadable, keeps the price rising with each purchase until the ceiling, and makes "too expensive" the reason a
purchase is refused rather than an exception. Letting it overflow is not an option: `DMath` throws, which would
be an unhandled exception inside a command.
**Chosen:** The price saturates at `long.MaxValue / 1024` and a pack's growth factor is bounded to 1.0 to 1024
at load, with the pack and field named when it is outside that. A purchase at the ceiling is refused for too
few coins like any other unaffordable purchase.
**To change it later:** The ceiling constant and the growth bound in the workshop code, and the load-time check
with its test. Nothing in a pack's own format changes.

## A8 (T4, 2026-12-22): Owner review: An upgrade's effects are written as pack rules, driven per upgrade by the game
**Question:** How should an upgrade change the game's numbers: through the engine's rules layer, or through
game code that reads the upgrade's def?
**Options:** The engine's `ValueEffects` applies every effect a load declares on a value to every row of that
value's store, gating only by each effect's own condition over the *same* store's rows. An upgrade's ownership
lives in its own store (one row per upgrade) while its target is a different store (one row per workshop kind
or per good), so "only while owned" cannot be written as a condition, and `ValueEffects` cannot be built per
upgrade. The alternatives were: (a) a field on `UpgradeDef` per thing an upgrade may change, read by game code,
which closes the set of what an upgrade can do and takes it out of the rules layer; (b) the game walks the
compiled rules itself and applies each owned upgrade's effects through the public rules surface each tick.
**Chosen:** (b). An upgrade's effects stay data in the pack, written in the same effect and condition language
every other rule uses, against rule values bound to the game's stores; a pack can add an upgrade with no C#
(the `added-upgrade` fixture does). Each tick the game writes the base numbers, lets the owned upgrades' effects
lay over them, clamps the result and copies it to the arrays the parallel work reads.
**To change it later:** The upgrade code and the system that drives it, roughly 250 lines, plus the pack's
effect JSON if the language changed. If the engine later gates an effect by another store's row, this game code
becomes a call into the engine instead.

## A9 (T4, 2026-12-22): The three upgrades the base pack ships, their costs and what they do
**Question:** Which upgrades should the sample game ship, at what cost, and with what effect?
**Options:** The goal lets agents decide the numbers and plain names, and asks for three kinds of effect
(faster work, more output, a better price) so each path through the upgrade code is content, not code.
**Chosen:** "better tools" (500 coins) takes two ticks off any workshop whose run is longer than four ticks,
"bigger batches" (200 coins) adds one to every run's output, and "better prices" (1200 coins) pays a quarter
more for every sale. Their prices sit where a player who has sold for a while can afford the first and has to
choose; a condition on one of them shows conditions working.
**To change it later:** The pack's upgrade file alone, and the test expectations that name those numbers.

## A10 (T5, 2026-12-22): Starting over is allowed on what this run has earned, not on a lifetime total
**Question:** The restart's threshold is stated as the coins earned in total: earned by the run being started
over, or earned over every run the save has ever played?
**Options:** A lifetime total would have to survive the restart that clears everything else, and it only ever
rises, so once a threshold is met it stays met for every later run: the second restart and every one after it
would be allowed from the first tick, which is not a threshold at all. A per-run total is cleared with the rest
of the run, so each run must earn its own way to the next restart, and a pack can still raise the bar by
shipping a second restart def with a higher threshold.
**Chosen:** The run's own earnings, summed over every good it sold (the sales store's earned column). A restart
clears that tally along with the stock, the coins and the workshops.
**To change it later:** A column that the restart does not clear, plus the validation that reads it. The def
format does not change.

## A11 (T5, 2026-12-22): Owner review: What starting over clears, and what it keeps
**Question:** The goal says a restart clears stock, coins and workshops. What happens to the rest of the run:
the upgrades bought, the sales tally, the market's prices and the auto-sell switches?
**Options:** Clearing the upgrades is what makes the permanent bonus worth taking: a run that kept them would
start each time further ahead than the bonus itself gives, and the upgrades would pile up for ever. The sales
tally has to go with the coins (see A10) and because the invariant that ties sold units to earned coins reads
both. The market's prices are the world's, not the run's, and are already bounded by their own band, so there is
nothing to reset them to that the next tick would not undo. The auto-sell switches are the player's standing
instructions rather than progress: clearing them would silently stop the new run's selling, which reads as a
bug rather than a cost.
**Chosen:** A restart clears the stockroom, the coins, the sales tally, the owned upgrades and every workshop
standing, and puts each workshop kind back at the count and the cost its def starts a game at. The market's
prices and the auto-sell switches carry over untouched.
**To change it later:** One method on the restart action, and the test that names each thing cleared or kept.

## A12 (T5, 2026-12-22): The restart the base pack ships, and that its bonus is laid once per time taken
**Question:** What threshold and what bonus should the one restart the pack ships carry, and how does the bonus
add up over several restarts?
**Options:** The bonus is written as rule-value effects, exactly as an upgrade's is (A8), so a pack can add a
restart with no code. Laying an owned effect once per restart taken would cost a pass over the effects per
restart, and the count grows without bound; adding the effect's result times the number of restarts is the same
number for an add and the same write for a set, in one pass whatever the count. A threshold of 250 coins is
reached in roughly 200 ticks of the shipped scenario from an empty start, which keeps a restart in reach of a
first session without making it free.
**Chosen:** One restart, "new venture", at 250 coins earned, whose bonus is one more unit of output per run for
every workshop kind. The bonus is laid in closed form, `target += result * times taken`, before the owned
upgrades lay theirs, so the bonus is the floor a run's upgrades build on.
**To change it later:** The def's two fields are data. The closed form is one line in the effect-laying code;
it only holds for the two effect kinds the rules layer has (set and add).

## A13 (T5, 2026-12-22): Nothing is produced on the tick a run is started over
**Question:** The workshops of the ended run are only taken out of the world at the end of the tick the restart
was commanded on. Should they still deliver on that tick?
**Options:** Letting them work pours the output of a run that is over into a stockroom the restart has just
emptied, so the new run starts with goods it never made. Skipping the working system on that one tick costs the
new run nothing, because its own workshops are founded on the same tick and have their whole run ahead of them.
**Chosen:** The working system does nothing on a tick a restart ended a run on, which the restart store records.
**To change it later:** The guard in the working system and the test that reverts to a non-empty stockroom
without it.

## A14 (T7, 2026-12-22): The game counts what each run made, used and spent, so the end can be checked
**Question:** The goal asks that goods and coins be fully accounted for at the end of a long run. What records
enough for that to be checked?
**Options:** An invariant that balances the books every tick would be the strongest check, but tests that seed
coins or stock to reach a state only a bug could otherwise reach would all turn red on it. Tallies kept in the
stores are state like anything else: hashed, saved, replayed and visible from the command line, with the
balance asserted at the end of a run by the tests that ask for it.
**Chosen:** Two columns on the stockroom (made, used) and one on the purse (spent), cleared by a restart with
the rest of the run, and a test helper that balances goods and coins at the end.
**To change it later:** The three columns, the two small writers that keep them, the restart's clearing, and
the tests that read them; a mod reading those columns would see them disappear.

## A15 (T7, 2026-12-22): The bots ship with the game and reach it only through a player's commands
**Question:** Where do the bots live, and what may they touch?
**Options:** Bots in the test project would be simpler to write but could not be driven by a tool, a mod or a
host, and nothing would stop them from writing state no player can. Bots in the game's own project, sending
the five commands a player has through one small surface, are a host like any other, and a run of one is a
run of a player's commands.
**Chosen:** `PlayerControls`, `GreedyBot` and `RandomBot` ship in the game and send commands only; they read
state and content to decide, as a screen would.
**To change it later:** The three files, and whichever tests and tools drive a bot.

## A16 (T7, 2026-12-22): A bot's run is replayed from the commands the world queued, in this process
**Question:** How is it proved that a bot's commands are the whole of what it did?
**Options:** Recording to a replay file and playing it back covers the file format too, but the engine already
sweeps that format for every committed scenario, and it would add a dependency and a file per case to the
game's tests. Copying each tick's queued commands and submitting them into a fresh world of the same seed
proves the same thing about the bot in milliseconds.
**Chosen:** A test-side command log, taken after the bot plays and before the tick runs, replayed into a fresh
world and held to the hash the bot's own run ended on.
**To change it later:** One test file and its log; the on-disk path would have to be set up from scratch.

## A17 (T7, 2026-12-22): The hundred-thousand-workshop measurement runs with the slow tests
**Question:** Does the tick measurement at the goal's largest world size belong between steps or with the slow
tests?
**Options:** It takes about a second a run, which is the whole budget a single fast test has, and the owner's
PC is busy with a game while agents work. The thousand-workshop case measures the same path and stays fast.
**Chosen:** The hundred-thousand-workshop case is marked slow and runs in the full check and on every push;
the thousand-workshop case stays in the fast tier.
**To change it later:** One attribute on one test.

## A18 (T12, 2026-12-23): A recipe that names one good twice is refused, not read as one bigger input
**Question:** Should a recipe listing the same good twice among its inputs be refused at load, or should the
two counts be added up into one input?
**Options:** Adding them up accepts a pack nobody meant to write and hides the mistake: the modder asked for
two entries and gets one, and a later read of the def file does not say why the numbers differ from the run.
Refusing names the recipe and the good and sends the modder to the line, which is what every other broken
recipe in this game already gets. Nothing in the repo writes such a recipe, so no content changes either way.
**Chosen:** Refused at load, beside the other recipe checks, with a message naming the recipe and the good.
**To change it later:** The check would become a fold over the inputs before they are stored, and the test and
its two fixture packs would turn into tests of the added-up counts.

## A19 (T12, 2026-12-23): A broken recipe is named by its own id, not by the kind that runs it
**Question:** The game's other recipe refusals name the workshop kind ("the recipe of the kind 'x'"), because
a reference carries a def's slot and not its name. Should this one do the same?
**Options:** Naming the kind is one line and matches the siblings, but two kinds may run one recipe, and the
modder patched the recipe, not the kind. Naming the recipe needs the slot turned back into a name, which the
engine exposes only through the defs of a type, so the recipes are walked once on the failure path.
**Chosen:** The recipe's own id, found by walking the loaded recipes when the refusal is raised. The walk
never runs on a load that holds.
**To change it later:** One helper and the message; the other refusals would still name the kind.
