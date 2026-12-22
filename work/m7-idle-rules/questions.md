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
