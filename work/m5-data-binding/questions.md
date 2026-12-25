# Questions for the owner

Nothing is waiting on the owner. Technical assumptions agents make as they work are added here as `A`
entries for review at the end.

## A1 (T1, 2026-12-22): A screen's data is marked with one tag on the class and one on each value

**Question:** What does a mod write on a view model, and on each value or button a screen can use?

**Options:**

- One attribute on the class, every public property and method bound automatically. Shortest to write, but a
  property the author did not mean for a screen becomes part of the surface silently, and a property of a type
  the generator has no kind for would be dropped without a word (or make the build fail for the author's own
  reason).
- One attribute on the class plus one on each bound member. A line more per value, and in exchange a view
  model may hold anything else, and a marked property of an unsupported type is a clear build error (T3) rather
  than a silent omission.

**Chosen:** `[ViewModel]` on the class and `[Bound]` on each property or method, both in `Economicon.UI` as
goal.md requires. A bound property is a value a screen reads; a bound method is a command a button raises, so
one attribute covers both and the member kind says which. Opt-in is what makes T3's refusals possible.

**To change it later:** the two attribute types, the generator's two metadata-name constants and every marked
class in the repo (one today). The generated members and everything built on them are unaffected.

## A2 (T1, 2026-12-22): An unknown name is answered, not thrown, and kinds reuse the table vocabulary

**Question:** How does the lookup answer a name nothing has, and what names the kind of a value?

**Options:**

- Answer with the repo's `Try` pattern: `TryPropertyNamed(string, out int)` returning false and -1, as
  `TryFace`, `TryFind` and `TryGet` already do. A screen that names a value wrongly reports the name it could
  not bind, with the rest of the screen still working.
- Throw on an unknown name. Loses the name the binder wanted to report and makes a mod's typo fatal; the goal
  asks for not-found instead.
- A new enum for the kinds of value a view model holds, beside `ColumnKind`, which tables already use. Two
  words for the same three kinds.

**Chosen:** the `Try` pattern with -1, and `KindOf(int)` returning the existing public `ColumnKind`, so a table
column and a bound value speak one vocabulary. A wrong *index* still throws `ArgumentOutOfRangeException`
naming the view model: an index comes from this type's own lookup, so a bad one is a bug in the binder, not
input. No public type was added beyond the two attributes.

**To change it later:** the generated member signatures and their callers. `ColumnKind` gains `Truth` in T2
either way.

## A3 (T2, 2026-12-22): A screen's values get their own five-name vocabulary, beside the one tables use

**Question:** Should the kind of a bound value reuse the table-column vocabulary, as A2 chose, or get its own?

**Options:**

- Add `Truth` and `Rows` to the existing table-column vocabulary, as A2 said T2 would. One word list, but a
  table column can never hold a truth or a nested list of rows, so every table would have to answer for two
  kinds it cannot have, and the existing checks that a cell's kind matches its reader would let them through.
- A second vocabulary for bound values, with all five names. Two lists, each closed and each honest about what
  it can hold. The two never need translating: a table bound to a list property asks the row source itself for
  its column kinds, so a bound value's kind is read by the binder and a column's kind by the table, never by
  each other.

**Chosen:** the second vocabulary. A2 assumed the two sets would stay the same size; adding lists to the goal's
kinds made that false, and widening the table vocabulary would have put two impossible cases into code tables
already rely on. The table vocabulary is unchanged, and gains no `Truth`.

**To change it later:** merging them would mean one enum with two values no table can hold and reopening the
cell-kind checks; nothing outside the generator and the binder reads either name list.

## A4 (T2, 2026-12-22): A value can be shown under a name that is not the one the code gives it

**Question:** How does a screen bind a value under a different name from the property's own?

**Options:**

- An argument on the tag that marks the value: `[Bound("average")]`. The name a screen and a mod use is right
  beside the value, and the goal's "names in code are the names in files" rule allows it.
- A separate map from names to properties, written by hand per view model. A second place to keep in step, and
  nothing checks the two agree.

**Chosen:** the argument. Giving a name hides the declared one: the lookup knows `"average"` and not `"Mean"`,
so one value never answers to two names and a screen file cannot drift onto the code's spelling by accident.

**To change it later:** the attribute's constructor and every view model that passes a name.

## A5 (T2, 2026-12-22): A list of rows reports its own changes, so its value never counts as changed

**Question:** What change version does a list property answer, when its rows already report their own changes?

**Options:**

- Always zero. A table over a list reads the rows' own change counts, which is what tells it which rows to lay
  out again; a second counter on the property would say "something in here moved" without saying what, and a
  table that trusted it would rebuild every visible row.
- Bump it whenever rows are taken. A widget that shows only "how many" could then watch one number — but no
  widget does, and the row counts already carry the news.

**Chosen:** zero, with the comparison for inequality that every reader does making it a version that never
moves. The cost is that a widget bound to a list and not reading rows sees nothing change.

**To change it later:** one arm of the generated version switch, and a counter on the list base class.

## A6 (T3, 2026-12-22): Misusing a screen's data tags stops the build, with the mistake's own message

**Question:** What does the generator do when a marked class, property, command or row field is one it cannot
write a lookup for?

**Options:** (a) leave the member out of the lookup silently, which is what T2 did: the build is green and the
screen asks for a name that is not there, so the mistake surfaces as a missing value at runtime; (b) one
diagnostic for every kind of misuse, which says little about which mistake was made; (c) one diagnostic ID per
kind of misuse, reported on the offending member's own line, each naming the type and the member.

**Chosen:** (c). Six IDs: `ECON0130` the class's declaration, `ECON0131` a bound property's declaration (not
partial, no setter, a list with a setter, a value already written by hand), `ECON0132` a bound property of a
type the lookup has no kind for, `ECON0133` a row field no table column can show, `ECON0134` one name bound
twice, `ECON0135` a view model in an assembly that holds simulation code. A refused class produces no
generated file, so the author reads the refusal rather than a wall of errors from a half-written lookup. The
kind is checked before the declaration, so `partial RowSource Rows { get; }` is reported as a type the lookup
cannot hold, which is the mistake, not as a declaration problem.

**To change it later:** the IDs are in the analyzer's release list and in the warm-up; changing one means
editing both and the tests that assert it. Turning a refusal back into a silent omission would mean deleting
its descriptor and its tests.

## A7 (T3, 2026-12-22): A value and a button may share one name; two values or two buttons may not

**Question:** Does binding one name twice always refuse, when the two members are a property and a command?

**Options:** (a) one set of names for everything, so a property and a command can never share a name; (b) a set
per kind of member, because a screen looks a value up with one call and a button with another, so the two can
never be confused.

**Chosen:** (b). The generated lookup has separate `TryPropertyNamed` and `TryCommandNamed`, so the name is
only ever resolved against one of the two sets: `Warmth` as a value and `Warmth` as a button resolve without
ambiguity. Two values or two commands under one name stay a build error, because the second would overwrite
the first in the lookup.

**To change it later:** one shared `HashSet` in `ViewModelMembers.Of` and one test to flip; it would make a
view model that compiles today stop compiling, so it is cheaper to do now than later.

## A8 (T4, 2026-12-22): Owner review: a frame that falls far behind loses the newest news, not the oldest

**Question:** When more news comes out of a running game than the picture has collected, which of it is lost,
and how much is kept before anything is lost at all?

**Options:** Keep the oldest and lose the newest, so what the picture does show is a complete, in-order run of
what happened from where it stopped, with a gap at the end. Or keep the newest and lose the oldest, so the
picture jumps forward to recent news and silently skips what came before. The engine ships one buffer per kind
of news, holding 1024 pieces by default: about 25 seconds of a game producing one piece a tick at the fastest
speed the engine runs at, and the only memory it ever uses for that kind.

**Chosen:** Keep the oldest, lose the newest, and count every loss where you can see it, both in the game's own
report and once in the log. The goal already recorded this as the owner's taken recommendation. The count is
what tells you how much was lost, so nothing disappears quietly, and a kind of news that must never be lost can
be given a bigger buffer of its own when it is opened.

**To change it later:** the loop that copies a tick's news would overwrite the oldest entry instead of refusing
the new one, and the two tests that read what a full buffer kept would flip. It is a handful of lines either
way, so this is cheap to reverse; the default size is a number given when a buffer is opened and costs nothing
to change.

## A9 (T5, 2026-12-22): A screen's list can be asked how often each of its rows changed

**Question:** How does a table widget outside the engine's own screen code tell a row whose values moved from
one that stood still?

**Options:** Keep the count of changes per row inside the engine, so only the engine's own table can read it,
and give anything else no way to ask. Or make the count readable by anyone holding the list, which is one
read-only number per row and nothing a caller can set.

**Chosen:** The count is readable. A table written by a mod has to decide what to lay out again exactly as the
engine's own table does, and a mod that cannot ask is a feature a mod cannot reach. It also let the test that
runs a real game with its simulation on its own thread check the counts from outside.

**To change it later:** Hiding it again would be a breaking change for anything that reads it, and the engine's
own table would be the only kind of table that can avoid re-laying out rows that did not move.

## A10 (T6, 2026-12-22): The load changes every tenth row, so every screenful holds the same share of them

**Question:** Which rows should the bind-load world change each tick, given that the measurement compares the
rows re-laid out against the changed rows the window shows?

**Options:**
- *A block of 1,000 rows that walks down the table.* Closest to a real list where one region churns, but the
  window shows either all of the changed rows or none of them: at two of the three scroll positions the test
  asks about, the right answer is 0 rows re-laid out, which a counter stuck at 0 would also give.
- *Every tenth row, from a start that walks within the ten.* Every window of *n* rows holds exactly *n*/10
  changed rows at every scroll position, so the test has a non-zero expected count at the top, the middle and
  the end, and the frame's work does not depend on where the view sits.
- *Rows picked by the engine's random number generator.* Spread as well, but the expected count per window is
  only an average, so the test would have to allow a range, and a run would no longer be the same on every
  machine without pinning the generator's keying too.

**Chosen:** every tenth row (`BindLoadValues.Change`), with the start walking by a prime (7,919) so the
changed rows are not the same ten every tick. The value written is the tick plus the row's global number, so a
changed row never happens to hold what it held before. The three scroll positions of the window test each
expect `VisibleRows / 10` rows re-laid out, and the GPU scene's report shows 1 of its 10-row window re-laid
out per publishing frame.

**To change it later:** `BindLoadValues.Change` and the stride guard in `BindLoadModule`'s constructor, plus
the expected counts in `BindLoadTests` and the baseline T9 records, since a different pattern changes how many
rows a frame lays out again.

## A11 (T7, 2026-12-23): Owner review: a screen reaches a value by name through one shared door

**Question:** How does a widget read a view model's value when the engine's widget code knows nothing about
that view model's class?

**Options:**

- One interface, `IBoundView`, carrying only what every view model has - its own name, its property names,
  the name-to-index lookup, the kind of each index and each property's change count - with the reader of a
  kind handed to the binding as a method of that view model (`view.Text`, `view.Truth`, `view.Rows`). No
  reflection, one interface call per bound widget per frame, and the build still refuses a widget bound to a
  kind the view model holds none of (A3's choice: the reader of a kind is written only where there is one).
- Make the generator write a reader for every kind into every view model, so the interface carries all five
  and nothing is handed in. Simpler calls, but a view model with no text would answer a text binding with a
  throw at run time where today the build refuses it, which gives up the refusal A3 was written for.
- No interface: have each screen pass the lookup's own members in, or close over them in a lambda per value.
  Nothing new in the engine's public surface, but every screen repeats the plumbing and the two refusals
  (unknown name, wrong kind) have nowhere to come from, so each screen would word its own.

**Chosen:** the interface, with the kind's reader handed in. It keeps the build-time refusal, keeps the
engine's public surface to one interface, three one-line delegate types and `BoundValues<TView>`, and both
refusals are worded once, naming the view model, the name asked for, the names it has and both kinds.
Measured: a frame's refresh allocates 0 bytes whether nothing moved or every bound value moved
(`BoundValuesAllocationTests`, 2,000 measured frames after warm-up).

**To change it later:** the generated base list and two generated members, `IBoundView`, `BoundValues<TView>`
and every `Shows` and `Rows` call in a game's or a mod's screens. The engine's binding API is what a game
writes against, so it is dearer to change once games ship than anything else this goal added.

## A12 (T7, 2026-12-23): A bound value's text is the string the view model holds, not a copy of it

**Question:** Does the generated text reader answer the characters of the value or the string behind them?

**Options:**

- Answer the `string`. A text widget holds a string, so the binding hands over the one the view model already
  has and nothing is built. The row readers of a table keep answering spans, because `RowSource` asks for
  spans and a row's text is formatted into the table's own buffer.
- Answer `ReadOnlySpan<char>`, as T2 first wrote it. A text widget would then have to be given a string built
  from the span, so every change of a bound label would allocate one on the frame path.

**Chosen:** the string, for the whole-kind reader only. The allocation test above is what says it holds: a
frame that writes a new value into both a label and a checkbox allocates 0 bytes.

**To change it later:** one line of the generator, the golden file, and any caller that took a span.

## A13 (T7, 2026-12-23): A bound table or list is pointed at its rows once and never refreshed

**Question:** Does a table bound to a list property get its rows re-read every frame, as a label does?

**Options:**

- Resolve the name once, at setup, and build the table over the `RowSource` it answers. The rows report their
  own changes to whatever reads them (A5, A9), so a table already lays out only the rows whose values moved,
  and a refresh of the binding would find nothing to do.
- Hold the list in the binding too and hand the table new rows each frame. It would duplicate the change
  reporting the rows already do and give a table two sources of truth about what moved.

**Chosen:** resolve once. `BoundValues.Rows` answers the `RowSource` a table or a list is built over, and the
per-frame refresh covers the scalar kinds alone.

**To change it later:** `BoundValues.Rows` and the few lines of each screen that build a table.

## A14 (T8, 2026-12-23): Owner review: a button and a hotkey give one and the same order

**Question:** How does a click on a bound button turn into an order the simulation runs, when the host's own
`QueueOrder` throws on a full queue and a click must never throw at the player?

**Options:**

- Give the command through the host's existing map of commands: `ActionCommands.Submit(action)` submits the
  command an action is mapped to, now, with no key pressed, through the same payload buffer and the same
  submission the host already wired. That submission counts a full queue in `HostFrameReport.RefusedOrders`
  instead of throwing, which is what the goal asks for, and a button and the key bound to the same action
  give the identical order and payload. goal.md names `ActionCommands.Add` as the pattern a command's payload
  is written to follow.
- Add a `GameHost.TryQueueOrder` that answers false and counts the refusal, and let each view model write its
  own payload. A lower seam, but every game repeats the payload writing and holds a byte buffer of its own,
  and a command would then exist twice over - once for the key, once for the button.
- Call `GameHost.QueueOrder` from the view model's command and let a full queue throw. It is the member the
  goal's wording names, but the goal also says a full queue is reported and not thrown out of the click, and
  those two cannot both hold.

**Chosen:** the first. The order a click gives crosses the host at the same ring `GameHost.QueueOrder` copies
into, through the submission the host wires when the simulation starts, so a refusal is counted in the frame's
report (`refusedOrders` in its JSON) and nothing is thrown at the screen. A mapped action no pack binds to a
key is already allowed, so a command only a button gives needs no binding.

**To change it later:** one method of `ActionCommands`, and the one line of each view model's command. The
engine's public surface gains one method; a game that maps its commands already calls `Add` beside it.

## A15 (T8, 2026-12-23): A bound button names its command, and the view model's own method runs

**Question:** What does a click on a bound button call, given the command is a method of the view model?

**Options:**

- Have the build write one `Give(int command)` into any view model that has commands, which switches over the
  index and calls the method. The binding takes it as a method of the view model, exactly as a value's reader
  is taken (A11), so a view model with no command at all has none to hand over and binding a button to it does
  not compile. One switch, no delegate held per command, nothing looked up by name after setup.
- Hold a delegate per command in the view model, built when it is constructed. Every view model would then
  allocate an array of delegates it may never use, and the build-time refusal above would become a run-time
  one.

**Chosen:** the generated `Give`. The screen says which widget gives which command by name
(`BoundValues.Gives`), the binding holds the widget as a handle, and the frame hands over whatever the pointer
report said was clicked (`BoundValues.Clicked`). A frame that clicks a bound button allocates 0 bytes
(`BoundValuesAllocationTests`, 2,000 measured frames after warm-up).

**To change it later:** the generator's giver, the golden file, `BoundValues.Gives` and `Clicked`, and the
one line of each screen that binds a button.

## A16 (T8, 2026-12-23): A screen's button can only be bound to a command a click could really give

**Question:** What happens to a `[Bound]` method that takes arguments, answers a value, is static or generic?

**Options:**

- Refuse it at the build, pointing at the method, with a message saying what a bound command looks like
  (`ECON0136`). A click has no arguments to give and nothing reads what it answered, so none of those shapes
  can be called from the generated giver.
- Leave them out of the lookup, as the generator did while nothing called a command. The author would then
  see the compiler's own error inside generated code, pointing at a line nobody wrote.

**Chosen:** refuse it, which is how every other misuse of the attribute is already handled (A6).

**To change it later:** one method of `ViewModelMembers`, its diagnostic and the four test cases over it.

## A17 (T9, 2026-12-25): The live table's half millisecond counts the engine's own work
**Decision:** Should the limit leave out the time the graphics card takes to wake up?
**Why it matters:** The card sleeps between two ticks and takes longer to wake than the engine takes to show the rows.
**Choices:**
- **Only the engine's own time** (recommended): the limit judges what the engine does and stays at half a millisecond
- **The whole frame**: the limit is missed on a card that has nothing else to do
**Recommendation:** The engine cannot shorten the card's wake-up, and in a real game the card never sleeps.
**Answer:** The owner chose the recommendation on 2026-12-25. Only `presentation:bind-load`'s frame row changes; every
other drawn row still counts the card, and the 0.5 ms is unchanged.
