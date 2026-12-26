# Progress: idle-game-polish

## 2026-12-25 - Orchestrator: how to work here
- This branch starts from `goal/panel-look`, finished and on its way to `main`.
- The game can be driven hidden with `--control <folder> --player-folder <folder> --saves <folder>`; `econ call` reaches
  `ui:tree`, `ui:click`, `world:screenshot`. `.github/idle-control.ps1` drives it in CI by widget ID.
- Read *What was seen* in goal.md first; every line of it came from the running game.
- Pass `-m:8` to every build and test you start; up to five other agents share this PC. Commit before running tests that
  copy the repository. Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and
  delete only what you made.

## 2026-12-25 - Planned 8 tasks
Read goal.md, the idle game's packs (`samples/IdleGameScreens/defs`, `samples/SettingsScreenPack`), its
presentation (`samples/IdleGame.Presentation`), and the engine pieces each fault touches: `UiScale`,
`WidgetTree.Layout`, `RowSource`/`RowsOf`/`CellText`, `ColumnKind`, `TableTints`, `WidgetDef` and the view
model generator (`src/Economicon.Analyzers/ViewModelMembers.cs`, `ViewModelSource.Rows.cs`).

What the plan is shaped by, found while reading:

- **The cut-off is first (T1), because every other task's screenshots are taken at a scale.** The reading
  points at a double conversion: `GameScreens.Draw` hands `WidgetTree.LayOut` logical units
  (`scale.LogicalAt(width)`) where that method takes pixels and converts again (`WidgetTree.Layout.cs:114`),
  which at 200 per cent gives a quarter of the window and at 100 per cent gives exactly the right answer, so
  nothing caught it. T1 confirms or disproves that with the tree's own pixel bounds before it fixes anything,
  and checks the engine side of the call rather than only the sample's.
- **A row cannot carry text today**, so the name column is engine work before it is content work (T2 before
  T3). `RowsOf<TRow>` takes an unmanaged struct and `ViewModelMembers.ColumnsOf` refuses any field that is
  not `long` or `Fixed64`, while `ColumnKind.Text`, `RowSource.Text` and `CellText` already read, lay out and
  sort a text column: the gap is only how a view model's rows publish one. Each def already carries a
  `Label`, so the wording is there to read. The mechanism has a real trade-off (text in the row against an
  identity the source words), so T2's first criterion is the decision record.
- **Three faults need the same kind of new field in a layout file**: places for a number (T4), a reading that
  says whether a widget is shown (T5), and the selected row's two colours (T7). `turnedOff` is the nearest
  thing that exists and is a value a file sets once, not a reading, so T5 is a new field rather than a reuse.
  Each of those tasks updates `docs/formats/screen-styles.md` with its own field; T8 reads the result through
  once, which is what the goal's documentation item asks for.
- **The yard is content, not code**: the sample code mod already adds its own button to another pack's screen
  (`idle.code:workshops-to-salvage`), so moving the yard screen and its four buttons into a sample mod needs
  no engine change. Recorded as an assumption for the owner, since it leaves a game with no mod loaded
  showing four screens, which is what the goal's own picture item counts.
- Eight tasks, inside the six-to-eight range. T5 carries the carrying-on line and the yard together because
  the yard is content-only and short; T8 is the goal's own "looked at, not only tested" item, which is real
  work in four states rather than a doc record.

## 2026-12-25 - Split WidgetType so the branch builds green
The gate was red at hand-over, on two things this branch inherited rather than wrote (`git diff main...HEAD`
shows both arrived with the merge of `goal/panel-look`, before the planning commit):

- `src/Economicon.UI/WidgetType.cs` stood at 407 lines, over the 400-line guard limit. Neither branch that
  fed the merge was over it; the merge added both sides' members to the one file, so no branch's own gate saw
  it. Split along the convention the repo already uses for a long kind (`TextFieldType.Written.cs`,
  `WidgetTree.Pointer.cs`): the pointer, keyboard and wheel members moved to `WidgetType.Input.cs`, leaving
  the laying out, the drawing and what a layout file may write in `WidgetType.cs` (294 and 125 lines). No
  member changed, so no test changed; `using Economicon.Platform` moved with the one member that used it.
- `work/panel-look/goal.md` is flagged as an owner-controlled file changed, and no agent can clear it: the
  guard exempts only the branch's own goal statement, and panel-look's reaches this branch by the merge while
  `main` does not have it yet. Parked for the owner as Q1; the gate stays red on that one line until
  panel-look is merged.

The gate's one note, `src/Economicon.UI/PublicAPI.Unshipped.txt` changed, is panel-look's too and came with
the same merge: its reason is in that goal's own progress.md, and nothing in this goal has declared public
API yet.

Health is `stuck` rather than `slowed`: the workflow doc gives `stuck` for a repo that cannot be made green,
which is this branch until panel-look reaches `main` (Q1). Every task is otherwise ready to start; nothing in
the plan waits on the answer. The guard's pattern for the file is `(^|/)work/[^/]+/goal\.md$`
(quality/protected-paths.txt:15), and the only two ways to clear it, merging the pull request and adding a
line to `quality/approved-exceptions.txt`, are both the owner's.

## 2026-12-26 - The cut-off proved before T1 starts
Ran the game twice from the built sample, same window, two scales, and read the tree it reports
(`--ticks 2 --size 840x1240 --screen idle.screens:workshops`, with `economicon:interface-scale` in a scratch
player folder):

| Scale | Root, logical | Root, pixels | Panel, logical |
|-------|---------------|--------------|----------------|
| 100   | 840 x 1240    | 840 x 1240   | 420 x 620      |
| 200   | 210 x 310     | 420 x 620    | 420 x 620      |

So the hypothesis holds and T1 starts from a known cause rather than a search. `GameScreens.Draw`
(samples/IdleGame.Presentation/GameScreens.cs:616) turns the frame's pixels into logical units with
`scale.LogicalAt(width)` and hands them to `WidgetTree.LayOut`, whose parameters are pixels and which divides
by the scale again (src/Economicon.UI/WidgetTree.Layout.cs:114). At 200 per cent the root comes out at half
the window in logical units, while the panel keeps the 420 x 620 the layout file writes, so the panel is four
times its own root: the draw list is started on the root's rectangle
(`_list.StartFrame(_tree.RectangleOf(WidgetTree.Root))`), which is why everything past 420 x 620 pixels is
neither drawn nor hit. At 100 per cent the two conversions cancel and the root is the whole window, which is
why nothing caught it.

The one-line fix is to hand `LayOut` the pixels it asks for. Whether the engine should also refuse or stop
needing that conversion is T1's to decide and record; `src/Economicon.Cli/LayoutLoad.cs:231` is the only other
call that passes a scale, and it passes pixels, so no second screen is cut off the same way.

## 2026-12-26 - T1: the enlarged interface is whole
**Decision record.** The fault was the sample's, not the engine's. `GameScreens.Draw` turned the frame's
pixels into logical units and handed them to `WidgetTree.LayOut`, whose two size parameters are pixels and
which converts again, so the screen was laid out for the window divided by the scale twice. Measured on the
running game, window 840 x 1240, workshops screen:

| | Root, logical | Root, pixels | Panel, pixels | Every widget inside the window |
|---|---|---|---|---|
| At 200 per cent, before | 210 x 310 | 420 x 620 | 840 x 1240 | no |
| At 200 per cent, after | 420 x 620 | 840 x 1240 | 840 x 1240 | yes |

The draw list is started on the root's own rectangle, so everything past the root was neither drawn nor hit:
that is the corner the recording showed. At 100 per cent the two conversions cancel exactly, which is why the
game looked right and no test caught it.

**The fix.** One line: `_tree.LayOut(width, height, scale)`, the pixels the frame reports. Considered and
rejected: changing `LayOut` to take logical units, which would move the same conversion into every caller and
break `src/Economicon.Cli/LayoutLoad.cs:231`, the only other caller that passes a scale and which passes
pixels correctly; and adding a refusal to `LayOut` for sizes that look like logical units, which cannot be
told apart from a small window. `UiScale.LogicalOf` already documents that it takes pixels, and the parameters
are named `widthInPixels` and `heightInPixels`; the sample ignored both.

**Tests** (`tests/IdleGame.Rendering.Tests/TheInterfaceAtEverySizeTests.cs`): the screen is laid out over the
whole window at 50, 100, 200 and 300 per cent, started at each; the lowest button but one answers a click at
each; and a size typed into the settings field of a running game lays the next frame out over the whole
window, read back from the tree that game serves a client. Six of the nine fail when the fix is reverted and
all nine pass with it. Each window is the panel's own 420 x 620 times the percentage, so every widget fits it:
the goal asks for every widget *that fits the window*, and a panel written at a fixed size genuinely does not
fit a smaller window at three times the size.

**Looked at.** The tree of the running game at 200 per cent in a window of 840 x 1240: root 840 x 1240 pixels,
the panel filling it, the heading 808 wide at 16 pixels in, and the lowest button at y 728 inside the window.

**A second fault the same merge left, fixed here because the goal cannot be finished without it.** The sample
code mod's screen (`samples/IdleGameCodeMod.Screens/screens/defs/screens.json`) wrote a `padding` on a plain
`engine:column`, which panel-look's new check refuses, so the whole pack failed to load: every test that loads
that mod was red, and the goal needs it for the yard (T5) and for its pictures (T8). The mod's panel now names
the `panel` style class the game's own screens use, which carries the padding and the backdrop; its padding
goes from 12 to the 8 that class sets, which T8 looks at. Those tests are `[Category("Slow")]`, so the fast
check was green and only the full check would have caught it.

Follow-up for whoever touches the engine's layout: nothing stops a caller handing `LayOut` logical units, and
at 100 per cent the mistake is invisible. A second kind of test - the engine's own, over a tree laid out at a
scale - would catch it in the engine rather than in one game.

## 2026-12-26 - Green
`main` moved while T1 was being built (origin/main at 9d6901d8) and now carries the panel work, so the guard
scan's base holds `work/panel-look/goal.md` and the one violation this branch could not clear is gone. The
fast check is green: build, fast tests and guard scan. Q1 needed no answer in the end. The notes the scan
lists (the declared public API of several projects, one golden file, the build settings) all came with the
same merge and have their reasons in panel-look's own progress.md; nothing in this goal has touched them.

## 2026-12-26 - T2: a bound row carries a cell of text

### Decision: how a text cell reaches a table's bound rows (T2, 2026-12-26)
**Context.** `ColumnKind.Text` already existed in the engine's `RowSource`, in the cell formatter and in the
sort, and hand-written sources already serve it (`src/Economicon.Cli/TableLoadRows.cs:54`). What refused text
was the *bound* path: `RowsOf<TRow>` constrains `TRow : unmanaged`
(`src/Economicon.UI/RowsOf.cs:11`), so a row cannot hold a `string`, and the generator accepted only `long`
and `Fixed64` row fields (`src/Economicon.Analyzers/ViewModelMembers.cs:218`).

**Options:**
- *The text in the row itself.* A row field of a fixed-size struct that carries the characters inline, as many
  as a cell of a table shows. Keeps the row unmanaged with no new seam; the row grows by the buffer and each
  take copies and compares it. C# has first-class support for exactly this shape: an inline array is "a safe-code
  equivalent of the fixed buffer declaration available only in unsafe code", declared as a struct that "contains
  a single field" whose type "can be any reference type, or any value type" but "can't be a pointer type"
  (https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/struct#inline-arrays). The
  same shape is what Unity's DOTS ecosystem ships for the same reason: a `FixedString` is "an unmanaged,
  non-allocated struct with no pointers" and "Unlike managed string types, these strings can be put in any
  unmanaged ECS components, FixedList, or any other unmanaged structs"
  (https://docs.unity3d.com/Packages/com.unity.collections@2.6/api/Unity.Collections.FixedString32Bytes.html).
  Unity's throws on text past its capacity ("Thrown if the string to copy's length exceeds the capacity");
  the engine's cell formatter already cuts instead (`CellText.CharactersPerCell`), so cutting is what matches.
- *The row carries an identity something else words.* A row field of a dense content handle (`ContentRef`),
  with the cell's characters looked up at read time. The row stays 4 bytes wider rather than 64, the
  comparison stays one integer, and a wording could change language without a new publication. Against it:
  the generated row source has no text source to ask, so this needs a new seam on every view model (a resolver
  per list) with one consumer; the engine's `TextLibrary` words `pack:name` texts, not a def's label, and its
  `NumberOf` takes a dictionary lookup and a lock on first miss (`src/Economicon.UI/TextLibrary.cs:155,205`);
  and a mod that wants a name no def carries would have to write a def first.

**Measured** (this PC, Release, `Take` of 10,000 rows, mean of 2,000 runs after 200 warm-up):

| Row | Size | Cost of one take |
|-----|------|------------------|
| Two numbers (`Reading`) | 16 bytes | 13.8 us |
| Words and a number (`Offer`) | 80 bytes | 56.2 us |

So carrying the characters costs 42 us more a frame at 10,000 rows, 0.6 per cent of a 6.9 ms frame, and about
0.2 us at the size the idle game's tables are (tens of rows). The identity option's take is the numbers-only
figure, since it is one more integer column.

**Chosen:** the text in the row itself, as `CellWords` (`src/Economicon.UI/CellWords.cs`): an inline array of
`CellText.CharactersPerCell` characters and a length, with `Of(ReadOnlySpan<char>)` cutting at that length and
`==` comparing the characters said, so the generated `MarkRowsThatMoved` needs no special case. At the sizes
this engine's tables are the copy is nothing against a frame, and it needs no seam, no resolver and no def for
a name. It is also cheap to reverse: the engine's own `ColumnKind.Text` contract does not change, so an
identity column could be added later beside it.

**What changed.** `CellWords` is new and public. The generator maps a row field of it to a text column
(`KindOfRowField`), and writes `Rows[row].Field.Characters` for a text cell; `ECON0133` and `ECON0137` now
name `CellWords` and say what to write instead. `Characters` is marked `[UnscopedRef]` so a readonly struct may
hand back a span over its own room: without it the member is CS8170, "Struct members cannot return 'this' or
other instance members by reference"
(https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-messages/cs8170). The span points
into the rows' own array, which is what `RowSource.TextOf` already promises.

**Tests.** `CellWordsTests` (7) over the characters said, the cut and the comparison;
`BoundTextColumnTests` (5): a bound table shows the name each row carries, sorts by the text column, shows a
name that changed when no number did (and reports exactly one row changed), cuts a name longer than a cell,
and carries every name into a copy of the screen. `RowsOfAllocationTests` gained two: a take of 10,000 rows
with a text column, and a whole frame of take, refresh and layout over them, both 0 bytes.
`ViewModelRefusalTests` gained a `CellWords` row that is written and asserts the refusal names what to write.

**Looked at.** The rows of a copied screen, which is the form the CLI and the control API serve to an agent:
a table bound to two offers reads back as `0:Grain,12 1:Iron,4`, the name in the cell and not a blank.

**Notes for review.** `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` changed by
one line: the doc comment the generator writes above a rows class no longer says a row holds no text. The
generated code itself is unchanged for that view model. `src/Economicon.UI/PublicAPI.Unshipped.txt` gained
`CellWords` and its members, which is the new engine API this task adds.

**Follow-up.** A row field of `CellWords` makes the row 64 bytes wider than the names in it usually need. If a
game ever binds a table of many thousands of named rows, the identity column above is the thing to add, and
nothing in `ColumnKind` has to change for it.

## 2026-12-26 - T3: every table row names what it is

**What changed.** The three rows a screen of the idle game binds (`GoodRow`, `KindRow`, `UpgradeRow`) each
gained a `CellWords Name` as their first field, so each table gained a first column of text. The readers that
turn a publication's columns into those rows are handed what content calls each thing at the start of a run
and write it into every row: `GoodsReader` and `KindsReader` take the labels as a list of names,
`UpgradesReader` takes `ShownUpgrade` (a new public record struct of a name and a cost) in place of the bare
cost list it took before, and `GameReadings`' constructor takes the three lists instead of two counts and the
costs. `IdleGameRun.TheReadings` reads them straight off the defs
(`defs.AllOf<GoodDef>().Select(good => good.Def.Label)` and so on), so a pack that brings a good, a kind of
workshop or an upgrade of its own is named like any other with nothing in the game's code naming it. The
pack's layout file (`samples/IdleGameScreens/defs/screens.json`) declares the header and the width of each
new column (`Good`, `Workshop`, `Upgrade`, 150 pixels) and the three bound views now say three columns; the
two number columns were narrowed from 190 to 110 and 120 so a row still comes to the 380 pixels the 420-pixel
panel holds, and the market's `A unit sells for` header became `Sells for` to fit the narrower column.

Chose the def's own label over a wording in the pack's text file: recorded as assumption A2 in questions.md.

Chose to write the name beside each column a publication carries rather than once per publication: the writer
contract has no call that runs exactly once per publication (`IPublicationWriter<T>`), and a struct copy per
row per column is nothing at the tens of rows these tables hold, while it guarantees a row is named whichever
of its columns arrive. The characters are cut to a cell once at the start of the run (`NamesOfTheRows`), not
on every publication.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1 -Whole`: `GREEN in 122.1s` (build, fast tests, guard
scan over every project). New tests:

- `ScreensFromThePackTests.Run_OfATableOfThePack_NamesEveryRowAsTheContentLabelsIt` (3 cases): a real run of
  the game shows `digsite, pressworks, toolworks`, `ore, plate, tool` and the three upgrade labels as the
  first cell of each row of the three tables. Red before the change on all three.
- `ScreensFromThePackTests.Run_OfATableWhoseContentNamesARowPastTheCell_CutsThatNameAtTheColumn` (3 cases):
  over a new committed pack (`tests/IdleGame.Rendering.Tests/packs/long-names`) that patches one good, one
  kind and one upgrade to a label longer than a cell holds, each cell shows the first 32 characters and never
  the whole label, so nothing can be drawn over the cell beside it.
- `IdleGameModScreensTests.Frame_WithTheDataMod_NamesTheRowTheModAddedAsItsOwnFileLabelsIt` (3 cases): with
  the committed data mod loaded, `gem`, `cutter` and `sharper saws` are named on the game's own screens.
- `GameReadingsTests.Show_OfAPublishedTick_NamesEveryRowAsTheContentDid` and
  `Show_OfAPublishedTick_ReadsTheNameAsTextAndTheRestAsNumbers`: the name reads back as column 0 of each of
  the three lists and as a column of text, the numbers beside it as whole and fixed-point.
- `TheInterfaceAtEverySizeTests.Start_AtAnInterfaceSize_LaysTheScreenOutOverTheWholeWindow` gained the market
  and upgrades screens beside the workshops screen, so all three are laid out inside the window at 50, 100,
  200 and 300 per cent: 12 cases, all green.
- `GameReadingsTests.Show_OfAWarmedViewAtAThousandWorkshops_AllocatesNoBytes` still reports 0 bytes with the
  name in every row, which is the per-frame budget this change had to keep.

**Looked at.** Ran the game through its own program for each of the three screens
(`dotnet run --project samples/IdleGame.Run -- --ticks 2 --size 480x700 --screen <screen>`) and read the
table out of the widget tree the report carries. The market's goods came back as
`['ore', '0', '2.0003513477'] ['plate', '0', '11.8715728063'] ['tool', '0', '39.4145026128']`, the workshops'
kinds as `['digsite', '1', '17'] ['pressworks', '1', '172'] ['toolworks', '1', '1725']`, and the upgrades as
`['better prices', '1200', '0'] ['better tools', '500', '0'] ['bigger batches', '200', '0']`: every row named,
each name against the numbers its own def gives. The table's row width came back as 380 pixels inside a
404-pixel table, so the three columns still sit inside the panel. (The ten decimals on a price are what T4
fixes.)

**Notes for review.** `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt` changed: the three rows' `Name`
field, the new `ShownUpgrade` record struct, and the `GameReadings` constructor this task reshaped, which is
the drawing side's declared API. `tests/Economicon.Quality.Tests/CommittedPackTests.cs` gained one line in the
list of committed packs and their load order, because this task commits the `idlegame.long-names` test pack;
no other pack's place changed. The three existing tests that read a number out of column 0 of one of these
rows now read it out of the column after it (`PlayingByHandTests`, `ScreensFromThePackTests`,
`IdleGameScreenTests`), and the shared fixture content moved into
`tests/IdleGame.Presentation.Tests/AGameOfThreeOfEach.cs` so the three presentation fixtures name the goods,
kinds and upgrades once.

**Follow-up.** Running `dotnet format` on a whole project strips the `this.` qualifiers this repo writes
everywhere, so it rewrote eleven files of `samples/IdleGame.Presentation` that this task never touched; they
were reverted. Either the repo's `.editorconfig` should say it prefers `this.` or the command in CLAUDE.md
should be used only on the files just written.

## 2026-12-26 - T4: prices read as money, rounded for display only

**What changed.** A `Fixed64` can be written to a count of decimal places
(`TryFormat(destination, out written, decimalPlaces)`, `src/Economicon.Core/Fixed64.Display.cs`), rounded to
the nearest and never cut, with `Fixed64.EveryPlace` meaning the ten places it wrote before and
`Fixed64.MostPlaces` the limit a loader checks a pack's count against. Two places a pack can write that count
reach it: a table column's `places` in a layout file (`ColumnDef.Places`, a `PlacesDef` record so the field
can be left out, carried through `TableWidget` into `CellText` and out again through `WidgetRows.PlacesOf` so
a copy of the screen reads the same characters the cell draws), and a count after a placeholder's name in a
wording (`{ShownPrice:2}`, parsed once at load into `TextPart.Places` and handed to the language's number
writing as `TextNumber.Places`). The idle game's own pack writes two places in both
(`samples/IdleGameScreens/defs/screens.json`, `defs/texts.json`), so the market screen reads as money.

### Decision: where the count of places is written, and to how many (T4, 2026-12-26)
**Options:**
- *The pack writes it, per column and per wording.* Every place a number is shown says how exact it reads.
  This is how ICU's `MessageFormat` does it: a precision skeleton is written inside the message's own braces -
  `{0, number, :: +! K currency/GBP}` is the user guide's example, and `.00` is "Exactly 2 fraction digits",
  `.##` "At most 2" (https://unicode-org.github.io/icu/userguide/format_parse/numbers/skeletons.html). It is
  also what .NET's composite formatting does with `{0:F2}`. For moddability it is the only one of the two that
  works: a mod that adds a screen or patches a wording sets its own exactness with no code, and a mod that
  wants the exact value still has the column with no `places` written. It costs one `int` per column held
  beside the widths and one per wording part, both read at load, so a frame reads an array entry.
- *The engine rounds every fixed-point value to one count.* One setting, nothing per column or per wording.
  Against it: the engine's own `Fixed64` text is also what `econ`'s JSON, a save's text and a log line carry
  (`Fixed64.ToString`), and ten places is the fewest that gives each of the 2⁶⁴ values its own text, so a
  global rounding would either make two values print alike where an agent reads them or need a presentation-only
  switch that a pack still could not vary per screen. A rate of 0.0001 and a price of 1.90 want different
  counts on one screen, and no pack could say so.

**Sources:** the ICU user guide page above, read this session; the repo's own
`work/m1-fixed-math/questions.md` A30, which is why ten places is the default.

**Chosen:** the pack writes it. It is what the goal asks for in plain words, it is what the two established
message formats do, it reaches a mod with no code, and the per-frame cost is one array read per cell. The
engine's default is unchanged: a column or a wording that writes nothing shows every place, so nothing an
agent or a save reads moves.

**Rounding rule.** Nearest, an exact half to the even last digit of the number as shown, which is what every
other rounded `Fixed64` result already does (`TenPlacesOf`, the two float conversions). Worked out in one step
from the raw count of 2⁻³² steps rather than by rounding the ten-place text again, because rounding twice
sends 0.0449 to 0.05 by way of 0.045, the wrong neighbour. All integer arithmetic, no float and no
`System.Math`, so the text is the same on every machine by construction; the tie at no places at all reads
the whole number's own last digit, since there is no fraction digit to be even.

Chose to suppress the sign of a value that rounds to zero over writing it as .NET does (`-0.00`): a price read
as money reads `0.00`. The value itself is untouched. Recorded as assumption A3.

Chose to let a count of places written on a column of whole numbers or of text be ignored rather than refused:
the loader knows how many columns the bound rows have but not each column's kind
(`ViewModelType.ColumnsOf` answers a count), so refusing it would need a new seam for one message. The
documentation says it shows nothing, and `TableTextAllocationTests` writes two places on all eight columns of
the `table-load` shape and asserts the whole-number column is unchanged.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 259.7s` (build, fast tests over 38 of 40
test projects, guard scan). New tests:

- `Fixed64DisplayTests.TryFormat_AValueAtFewerPlaces_RoundsToThatManyRatherThanCuttingThem` (19 cases over
  the edges): a market price to two, four, zero and ten places; zero places of a whole value and of a value
  under a half; the carry out of the fraction at `0.9999999998` and at the largest value of all; a negative
  that rounds to zero; and every representable tie (an eighth, a quarter, a half) in both signs, each to the
  even digit.
- `Fixed64DisplayTests.TryFormat_AValueAtEveryPlace_WritesTheSameTextAsTheOverloadWithoutPlaces` (15 cases),
  `TryFormat_AtMorePlacesThanTheTypeHolds_Throws`, `TryFormat_AtFewerPlacesIntoABufferOneShortOfThem_...`.
- `Fixed64AllocationTests.TryFormat_AtFewerPlacesAfterWarmUp_AllocatesNothing`: 0 bytes, which is why the
  powers of five are worked out rather than read from a static array and the places are written digit by
  digit rather than through a `"D2"` format string.
- `RoundedColumnTests` (4): a column given two places shows every cell rounded to two, a column given none
  shows every place, a copy of the screen reads the same rounded text an agent sees, and a sort on a rounded
  column orders by the exact values behind the cells.
- `ScreenWidgetKindTests.Build_APackOfATableWhoseColumnWritesPlaces_ShowsThatColumnRoundedToThatMany` and
  `Load_ATableColumnOfMorePlacesThanAValueHas_ReportsThePackTheFileAndTheLine`.
- `TextNumberTests.Fill_APlaceholderWrittenWithAPlaceCount_WritesTheFractionToThatManyPlaces` (3 cases),
  `Fill_APlaceholderWithNoPlaceCount_WritesEveryPlaceTheFractionHas`,
  `Fill_AWholeNumberInAPlaceholderWrittenWithPlaces_WritesTheDigitsAndNoPoint`,
  `Load_APlaceholderOfMorePlacesThanAValueHas_ReportsThePackTheFileAndTheLine`.
- `TableTextAllocationTests.LayOut_AWarmedFrameWhoseColumnsRoundToTwoPlaces_AllocatesNothing`: a frame of the
  `table-load` shape (ten thousand rows, eight columns, 2560x1440, scrolled a row a frame, 500 measured
  frames) with every column written to two places reports 0 bytes, which is the per-frame budget.
- `ScreensFromThePackTests.Run_OfTheMarketScreen_ShowsEveryPriceToTwoPlaces`: the real game's market screen
  shows `A unit sells for 2.00` and prices of two places in every row, while the reading the game published
  behind those cells still carries every place the simulation worked out.

**The simulation is untouched.** `tests/IdleGame.Tests` is green with the rounding in place, all 125 tests,
which includes `IdleDeterminismTests` (the same seed twice, and over several thread counts),
`IdleSaveContinuationTests` (a save taken mid-run, loaded and played on, reaching the hash of a run that never
stopped, and the same caught up in slices) and `BotDeterminismTests`. Nothing outside presentation was
touched: `Fixed64.TryFormat` is a new overload and no existing caller passes a count.

**Looked at.** Ran the game's own program at the market screen
(`dotnet run --project samples/IdleGame.Run -- --ticks 2 --size 480x700 --screen idle.screens:market`) and
read the widget tree and the readings out of the report. The price text came back as `A unit sells for 2.00`
and the goods table as `['ore', '0', '2.00'] ['plate', '0', '11.87'] ['tool', '0', '39.41']`, where before it
was `2.0003513477`, `11.8715728063` and `39.4145026128`. The same report's `readings.shownPrice` still reads
`2.000351347727701`, which is the proof an agent has that the rounding never reached the number.

**Notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt` gained `Fixed64.TryFormat` with a count of
places and the two constants `EveryPlace` and `MostPlaces`; `src/Economicon.UI/PublicAPI.Unshipped.txt` gained
`PlacesDef`, `ColumnDef.Places`, `WidgetRows.PlacesOf`, `TextNumber.Places` and the two reshaped constructors
(`TableWidget` and `WidgetRows` each took one more optional parameter). Both are the engine API this task
adds, which a pack and a mod reach. The other two notes
(`samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`, the generator's golden file) are T2's and T3's and
already have their reasons above.

**Follow-ups.**
- The two examples this task added to `docs/formats/screen-styles.md` are not loaded by
  `DocumentedPanelTests`, as the page's existing table example is not either: a table example needs a view
  model the test project registers. A test over them would catch the page drifting from the format.
- `TextLibrary.Placeholders` now reads a colon inside a placeholder as the start of a count of places, so a
  wording whose placeholder name held a colon would be refused. No pack in the repo has one, and a bound
  value's name is a C# property name, so none can.

## 2026-12-26 - T5: a widget on the screen only while a reading says so

A layout file can now say a widget belongs on the screen only while one of its screen's readings is true, and
the idle game uses it for the carrying-on line and its stop button. The yard screen and every button that
opens it moved out of the game's own pack into the sample code mod, so the base game is four screens with no
way to a fifth and the mod is what brings the yard and the buttons that reach it.

### Decision: how a layout says a widget is on the screen only sometimes (T5, 2026-12-26)
**Options:**
- *A field on the widget naming a truth reading* (`shownWhile`), read by the tree for every kind the way
  `width` and `styleClass` are. One layout, one screen, one place the state lives; a container carries the
  field too, so a pack hides a line and its button together by hiding what holds them. Established UI
  toolkits all have exactly this, and they agree on what it should mean: WPF's `Visibility.Collapsed` ("Do not
  display the element, and do not reserve space for it in layout"), whose elements "do not participate in input
  events (or commands), do not influence either the Measure or Arrange passes of layout, are not in a tab
  sequence, and will not be reported in hit testing"; Unity UI Toolkit's `display: none` ("remove the element
  from the UI"). Both keep a second, weaker state that holds the space (`Visibility.Hidden`,
  `visibility: hidden`), which nothing in this goal needs.
- *A pack opening a different screen while the game catches up*: a `workshops-catching-up` screen beside
  `workshops`, and the run choosing between them. Every widget of the workshops screen exists twice, so a mod
  adding a button has to add it twice and a wording change has to be made twice; which screen is on becomes
  code in the run rather than a field in the pack; and the swap throws away the scroll position, the focused
  widget and any per-widget state the player built up, because it is a different tree.
**Sources:**
- WPF `System.Windows.Visibility` <https://learn.microsoft.com/en-us/dotnet/api/system.windows.visibility> and
  `UIElement.Visibility` <https://learn.microsoft.com/en-us/dotnet/api/system.windows.uielement.visibility>
  (both opened this session; the quotes above are theirs).
- Unity UI Toolkit, supported USS properties
  <https://docs.unity.com/en-us/engine/current/manual/uitoolkits/uielements/uie-uss/properties/supported-properties>
  (opened this session, Unity 6.7).
**Chosen:** the field, with the collapsed meaning: a widget its reading hides takes no space and no gap in the
container it sits in, is not laid out, is not drawn, takes no click, takes no keyboard and is not in the Tab
order, and reads back as `shown: false` in the tree. It is data, so a mod reaches it; it is one tree, so no
state is lost; and it costs nothing when the reading stands still (proved below). The weaker space-keeping
state was left out: nothing asks for it, and adding it later is another value of the same field.

### Decision: whether the tree or each kind reads the field (T5, 2026-12-26)
Routine, recorded as one line because the repo already answers it. Chose *the tree reads it for every kind*
over *each widget kind reads it for itself*: `width`, `styleClass` and `turnedOff` are already read by the
tree and the layout, and reading it per kind would mean a container could not hide what it holds, which is the
case the game needs. It also keeps the whole hiding behaviour (layout, draw, hit test, focus) in the one
descent funnel, `WithTheChildrenOf`, instead of in every kind.

**What changed.**
- `WidgetDef.ShownWhile` (`shownWhile` in a layout file), resolved against the same lookup `binding` is, so a
  name no view model has or one that does not hold truth is a pack fault with the file and the line
  (`ScreenLibrary.Bindings.cs`).
- `Widget.HiddenByItsReading`, set through the new `WidgetTree.ShowOrHide`, which marks the widget and the
  container that holds it as changed so the container places its children again. `WithTheChildrenOf` skips a
  hidden child, which is what makes layout, drawing and hit testing skip it at once; `IsShown` is false for it,
  which is what makes the pointer and the keyboard refuse it as `hidden`; the Tab order steps over it;
  `FlexibleLayout` gives it no size, no gap and no box; a hidden widget drawn over everything is not drawn.
- `BoundValues<TView>.ShowsWhile` binds one widget to one truth reading and refreshes it once a frame, only
  when that property's version moved. `BuiltScreen` collects the field for every widget, containers included,
  and binds them all before the screen's first frame.
- The game publishes `CatchingUp` once a frame beside the two second counts it already published
  (`IdleGameRun.ShowHowFarTheCatchUpHasGot`), and `idle.screens:carrying-on` and
  `idle.screens:stop-carrying-on` carry `"shownWhile": "CatchingUp"`.
- The yard moved: `samples/IdleGameScreens` declares four screens and no button to a fifth;
  `samples/IdleGameCodeMod.Screens` declares `idle.code:yard` and the three buttons that open it, written
  under the game's own panels the way any mod adds a widget to a screen it did not write.
- `docs/formats/screen-styles.md` gained a section on the field: what it names, that every kind reads it
  including containers, what a hidden widget does and does not do, how it differs from `turnedOff`, and how to
  see it without a window.

**Evidence.** `GREEN in 131.6s` (build 4.7s, tests (fast) 115.3s, guard scan 11.5s).
- `WidgetShownWhileTests`, 14 tests: built with the reading false and true; a refresh flipping it each way and
  writing only the one widget; `LayOut_AColumnWhoseMiddleLineIsHidden_LeavesItNeitherSpaceNorGap`;
  `WidgetUnder_ThePointAHiddenWidgetWasLaidOutAt_FindsWhatIsBehindItInstead`;
  `Click_...IsRefusedAsHidden` and `Focus_...IsRefusedAsHidden` (acceptance 3);
  `FocusTheNext_OnAScreenWhoseOnlyButtonIsHidden_GivesTheKeyboardToNothing`; a container hiding what it holds;
  three load-fault tests; and `Copy_AScreenWhoseWidgetTheReadingHides_ReadsThatWidgetAsNotShown`, which is
  what an agent reads.
- `WidgetShownWhileAllocationTests`, 2 tests: a warmed frame whose reading takes a widget on and off the
  screen every frame allocates **0 bytes**, and a warmed frame whose reading stands still allocates **0 bytes**
  and lays out nothing (`WidgetsLaidOutAgain == 0`). That is the per-frame budget met both when the field does
  work and when it does not.
- `CarryingOnFromASaveTests`, 14 tests, over the real game's widget tree (acceptance 2):
  `Screen_OfANewGame_ShowsNeitherTheCarryingOnLineNorItsStopButton`,
  `Screen_OfAGameStillCatchingUp_ShowsTheCarryingOnLineAndItsStopButton`,
  `Screen_AfterTheWholeTimeAwayWasCarriedOn_TakesTheCarryingOnLineAndItsStopButtonOffAgain`.
- `ScreensFromThePackTests`, acceptance 4:
  `Run_OfAGameWithNoModLoaded_DeclaresNoYardAndPutsNoYardButtonOnItsScreens` (the run refuses
  `idle.code:yard` and the screens it declares hold no yard) and
  `Run_OfAScreenWithNoModLoaded_HoldsNoButtonOpeningAYard` over all four screens.
  `BothModsOnTheGamesScreensTests.Screen_OfTheYardTheModBrings_IsReachedFromTheGamesOwnScreenAndLeadsBackToIt`
  drives the real program with the mod loaded: the mod's own button on the game's workshops screen opens the
  mod's yard, and the yard's way back returns to workshops.
- `tests/Economicon.UI.Tests` whole project: 1903 passed. `tests/IdleGame.Rendering.Tests`: 126 passed.

**Looked at.** Ran the game's own program with no mod
(`dotnet run --project samples/IdleGame.Run -- --ticks 2 --size 480x700`): the workshops screen came back with
13 widgets, `idle.screens:carrying-on` and `idle.screens:stop-carrying-on` both `shown=false`, no widget whose
id ends in `-to-yard`, and the way buttons reaching market, upgrades and settings only. The modded yard was
looked at through the test that drives the real program rather than the CLI: loading the code mod from the
command line needs its assembly built into the local feed, which only the test fixture builds.

**Notes for review.**
- Four tests renamed or removed, each because this task changed the behaviour it asserted:
  `Click_OfTheStopButtonOnANewGame_DoesNothingAndThePlayPlaysOn` and
  `Click_OfTheStopButtonAfterTheWholeTimeAwayWasCarriedOn_LeavesTheReportSayingNothingWasStopped` became the
  two `Screen_...` tests above, because the button is no longer on the screen to be clicked (the click is
  still asserted, now as refused `hidden`);
  `Click_OnTheWayButtonsOfEachScreen_MovesBetweenTheScreensAndTheYard` became
  `Click_OnTheWayButtonsOfEachScreen_MovesBetweenTheScreens`, walking the four screens the game now has; and
  `Run_AskedForTheYard_ShowsTheDrawnWorldWithOnlyTheWayBackOverIt` was replaced by the two acceptance-4 tests,
  because the game no longer declares that screen and the mod's yard is covered by the test above.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` gained `WidgetDef.ShownWhile` and `BoundValues.ShowsWhile`: the
  engine API this task adds, which a pack and a mod reach.
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt` gained `GameReadings.CatchingUp` and the generated
  `GameReadings.Truth`, which is the reading the game's own pack names, and lost `GameScreens.Yard`, which is
  the screen that moved to the mod.
- The other two notes (`src/Economicon.Core/PublicAPI.Unshipped.txt`, the generator's golden file) are T4's
  and T2's and have their reasons in those entries.

**Follow-ups.**
- The example this task added to `docs/formats/screen-styles.md` is not loaded by `DocumentedPanelTests`, as
  the page's other examples are not either (T4 recorded the same gap). A test over them would catch the page
  drifting from the format.
- `samples/IdleGameMod/screens/defs/look.json` lost its style-class patch of the market's yard button, because
  a widget another mod adds is that mod's to style and a patch of a def no loaded pack declares is a fault.
  Nothing replaces it; the data mod still patches the game's own widgets. If a later task wants to show one
  mod styling another's widget, that is a new case to design, not a regression.
- A test that throws inside `IdleGameRun.Open` makes every later rendering fixture fail with
  `SDL is already running in this process`. Pre-existing, and it turns one red test into twenty, which costs
  time to read. Worth a teardown that shuts SDL down after a failed open.

## 2026-12-26 - T6: the settings screen reads plainly

### Decision: how a screen shows the wording of an ID a reading holds (T6, 2026-12-26)
**Context.** The settings screen's key line is one wording, `{ActionInForce} answers to {KeyInForce}`, whose
first placeholder is filled from a reading holding the action's ID. Which actions there are is the packs' to
say, so the game's code may not name one; nothing in the engine turned an ID into words.

**Options:**
- *A placeholder filled with the wording of the ID the reading holds* (`FillsWithTheWordingOf` beside the
  three `Fills` methods): the reading stays the identity, the screen shows the words, and every game and mod
  on this engine gets it. The lookup is `TextLibrary.Wording`, which answers the string the load already holds
  for a plain wording, so a screen whose reading moves takes nothing from the heap for it.
- *The game's view model words it itself*: `GameReadings` takes a `TextLibrary` and writes the worded string
  into `ActionInForce`. No engine API, but the reading stops being the identity (a test and an agent can no
  longer tell which action is on view), every other game writes the same code again, and the engine's own
  example settings screen gets nothing.
**Sources:** the engine's own behaviour, read this session: `BoundValues.Says` already shows a placeholder
nothing fills with its braces (`src/Economicon.UI/BoundValues.SaidTexts.cs:36`), and `TextLibrary.NumberOf`
already answers a text no pack words with that text's own ID and logs it once
(`src/Economicon.UI/TextLibrary.cs:155`). Both behaviours are what the new reader had to match, so a wording
read by ID is read exactly as a widget saying it would be.
**Chosen:** the engine seam. The reading keeps holding the ID - which is what the tests and the control API
read - and one line of the game's pack-binding code says the placeholder is worded. Where the wording lives is
A4 in questions.md.

**What changed.**
- `TextLibrary.Wording(NamespacedId)` answers the characters a pack worded that ID with in the language in
  use: the string the load holds for a plain wording (no allocation), the ID itself where no pack words it in
  the language or the one it falls back to, and the wording with its placeholders in braces where it has any.
  `CharactersPerWording` is now the one place the 512-character room of a whole wording is written;
  `BoundValues.CharactersPerSaidText` reads it.
- `BoundValues<TView>.FillsWithTheWordingOf(widget, name, from)` fills a placeholder with the wording of the
  `pack:name` that text property holds. A value that is no ID at all - which is what a reading holds before a
  run has read anything into it - is written as it stands rather than refused on the frame thread.
- `samples/IdleGameScreens/defs/texts.json` words the 26 actions the engine's interface pack binds, and the
  two the engine has for when a setting's change acts. `GameScreens` fills `ActionInForce` and
  `WhenTheChangeActs` with `FillsWithTheWordingOf`.
- `GameReadings.InterfaceScaleInForce` is a whole number rather than characters (the view def says `whole`),
  which is what the field is opened at and removes the per-change `ToString`. On the screen's first frame
  `GameScreens.TakeWhatWasTypedIn` shows that number in `idle.screens:interface-scale-field` and selects all
  of it, so the field opens holding the size in force, is not refused before anyone types, and the first digit
  a player types replaces the size rather than landing on the end of it. Only on the first frame: a field the
  player is in must never be written over by the frame after him.
- `GameReadings.AChangeWasMade` is new, and `idle.screens:when-the-change-acts` carries
  `"shownWhile": "AChangeWasMade"`, so the line is off a screen nobody has changed anything on.
- A text field reports `refused` in the tree an agent reads, which is the one thing about a field that is
  drawn and never said (`TextFieldType.WriteState`).
- `docs/formats/screen-styles.md` gained *Wording an action a key answers to*: the wording def whose `text` is
  the action's own ID, what an unworded action reads as, why the engine's pack words nothing, and how it looks
  without a window.

Chose to fix the change-acts line in this task rather than leave it as a follow-up: *The settings read
plainly* is not met while the screen says `That change takes effect at-once`, which is the same raw machine
name as the action ID the goal complains of, on the next line of the same screen, and the code's own comment
said a pack was meant to word it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 87.7s` (build 40.5s, fast tests 40.3s,
guard scan 6.8s), after a `GREEN in 133.7s` over the 28 projects the earlier steps touched. New tests:

- `TextWordingTests`, 5: a plain wording, the wording of the language in use, an ID no pack words answering
  itself, a placeholder shown with its braces, and the same string handed back twice (the no-allocation
  claim).
- `SaidTextTests`, 4 new: a placeholder filled with the wording of the ID its property holds; an ID no pack
  words filled as that ID; a property holding no ID filled as it stands; and a refresh after the property
  named another text saying the new wording.
- `SettingsScreenFromThePackTests`, 5 new over the real program's widget tree:
  `Run_OnTheSettingsScreen_ReadsTheActionsWordingAndNotItsId` (red before the change, reading
  `economicon.ui:activate answers to Return`), `Run_OnAFreshlyOpenedSettingsScreen_StartsTheScaleFieldAtThe
  SizeInForceAndRefusesNothing` (red before: the field was empty and `refused`),
  `Run_OnAFreshlyOpenedSettingsScreen_LeavesOutTheLineAboutWhenAChangeActs`,
  `Run_WithAModThatBindsAKeyToAnActionOfItsOwn_ReadsThatActionInTheModsOwnWords` and
  `Run_WithAModWhoseActionNoPackWords_ReadsThatActionAsItsIdRatherThanAsNothing`, both over a new committed
  pack (`tests/IdleGame.Rendering.Tests/packs/own-key`) that binds two actions of its own and words one.
- `Frame_ShowingTheSettingsScreen_AllocatesNoBytesOnTheFrameThread` still reports 0 bytes with the two worded
  placeholders and the truth reading on the screen.

**Looked at.** The game's own program on the settings screen
(`--ticks 2 --size 480x700 --screen idle.screens:settings`): `Act on what is chosen answers to Return`, the
scale field holding `100` with `selectionFrom 0, selectionTo 3, refused false`, and
`idle.screens:when-the-change-acts` at `shown=false`. Then the same run served
(`--control <folder>`) and driven over the control API with `econ call`: after
`ui:click --widget idle.screens:next-window-size` the tree read
`That change takes effect when the game next starts` and `Window size: 1280x720`; after
`ui:click --widget idle.screens:next-action` and `--widget idle.screens:next-key`,
`Leave what is open answers to A` and `That change takes effect straight away`.

**Notes for review.**
- `Take_ATextFieldWithASelection_ReportsItsCaretAndBothEndsOfTheSelection` was renamed to
  `...ReportsItsCaretBothEndsOfTheSelectionAndThatNothingIsRefused`: this task adds the `refused` field it
  asserts, which is the behaviour that test covers.
- `tests/Economicon.UI.Tests/ScreenCopyJson.verified.txt` changed by one line: the text field of the copied
  screen now reports `"refused": false`. Intended, and the only change to the shape an agent reads.
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt` gained `GameReadings.AChangeWasMade` and
  `InterfaceScaleInForce` changed from characters to a whole number; `src/Economicon.UI/PublicAPI.Unshipped.txt`
  gained `TextLibrary.Wording` and `BoundValues.FillsWithTheWordingOf`. The other notes are earlier tasks' and
  have their reasons in those entries.
- `tests/Economicon.Quality.Tests/CommittedPackTests.cs` gained one line for the new `idlegame.own-key` test
  pack; no other pack's place changed.

**Follow-ups.**
- `WindowSizeInForce` and `WindowModeInForce` are still the settings' own option names (`windowed`,
  `2560x1440`). They read plainly enough for a player, but they are not worded, so a second language cannot
  say them. A pack-worded option name would need the engine to hand a setting's option out as an ID.
- The engine's own example settings screen (`samples/SampleScene.Presentation/SettingsScreen.cs`) still shows
  its scale as characters and never opens its field at the size in force. Nothing in this goal reaches it.

## 2026-12-26 - T7: a picked row and every button label read clearly

### Decision: how a screen says that a button cannot hold its label (T7, 2026-12-26)
**Context.** The goal asks that every label fit its button at four interface sizes, with a test over the
tree. Nothing in the tree an agent reads said how wide a label is or how much room a button gives it, and
nothing outside the engine can work it out: the width of a run of text is the font's answer, and the font is
loaded from the pack the theme names.

**Options:**
- *The button reports whether its whole label is drawn inside it* (`"labelFits"`, beside `"pressed"`): one
  field per button, computed from the layout the frame already did, and a reader needs nothing but the tree.
  It is the engine's judgement, not the reader's, which is what `"refused"` already is for a number field
  (`TextFieldType.WriteState`).
- *The button reports the label's width and the room it has*, two numbers, and every reader compares them
  itself. More for a developer sizing a def to read, but every reader repeats the comparison, and the
  comparison has a case that two numbers do not show: a label that wrapped is no wider than its room and
  still too tall for it.
**Sources:** the engine's own reported state, read this session: a text field already reports `refused`,
which is the same shape of answer (`src/Economicon.UI/TextFieldType.cs`), and `ScreenCopy` allows 16 fields a
kind (`ScreenCopy.MostFieldsAKindReports`), so a field per button costs nothing.
**Chosen:** the one field. The wrap case is the one that bit this goal - the three key buttons of the
settings screen wrap and overflow downwards, not sideways - and a reader that compared two numbers would
have called them fitting.

### Decision: what gives way where a label is wider than its button (T7, 2026-12-26)
Recorded for the owner as A5 in questions.md, with the measurements: the widest label a way button says is
116 logical units, the widest of the three key buttons 129, and the C# mod's two back buttons 243 and 147,
against a panel row of 404 units. Chose wider buttons at the engine's own 6-unit side padding over a smaller
button font or shorter words.

**What changed.**
- *The engine.* `ButtonType` lays its label out in the room it is drawn in rather than in the whole content
  box. The label was wrapped at the content width and drawn inside the style's padding, so a label up to the
  padding wider than its room stayed on one line and was drawn over the button's own edge - which is exactly
  what the goal saw of "Workshops". A button also reports `labelFits` in the tree an agent reads.
- *The engine.* A style carries `selectedForeground`, the ink the text of a picked row is drawn in, through
  the def, the pack style, the resolved style, the resolved theme's JSON and `StyleField`; `NeutralLook`
  names the ink it falls back to (`SelectedRowText`, which is the ink of every other row); a table draws the
  cells of the picked row in it. A theme that names none leaves that row's text in `foreground`, which is
  what every theme written before this field said.
- *The game's look.* `idle.screens:dusk-table` keeps `#14141e`, the dark the panel is filled with, for the
  picked row, and the data mod's market class keeps its own `#1a1208`. The button style's side padding is 6
  rather than 10.
- *The game's screens.* The twelve buttons that lead between screens are 129 units wide, one width between
  them; the three that move a key are 142, 120 and 124. In the C# sample mod the four yard buttons and the
  three ways in are 129, and the two long back buttons of its own screen take a line each at the panel's full
  width instead of sharing a row.
- *The documentation.* `docs/formats/screen-styles.md` gained *The ink of a row a click picked* (the two
  fields, what a theme that names no ink gets, the contrast the game's own look had and has) and *A button
  holds its label* (how a label is laid out, and `labelFits` in the tree).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 126.8s` (build 5.1s, fast tests 111.8s,
guard scan 9.9s). New tests:

- `ButtonWidgetTests.LayOut_AButtonWhoseLabelIsWiderThanTheRoomInsideItsPadding_WrapsItInThatRoom`: red
  before the change (one line 14 units wide in a room of 8).
- `ReportedStateTests.Take_AButtonTooSmallForItsLabel_ReportsThatItDoesNotHoldIt`, and
  `Take_AButton_...AndThatItHoldsItsWholeLabel`.
- `TableStylingTests.WriteDrawList_ThePickedRowOfAStyledTable_DrawsItsTextInTheInkThatStyleKeepsForIt` (red
  before the change) and `...WhoseStyleKeepsNoInkForIt_DrawsItsTextInThePlainInk`.
- `PickedRowReadsTests` (2 cases, `tests/IdleGame.Run.Tests`): resolves each look the game ships - its own
  and the data mod's market class - through the same call the frame thread's switch resolves it by, and holds
  the contrast of a picked row's text against its fill to the 4.5 to 1 WCAG 2.2 asks of text at a reading
  size. Put the ink back as it was and the game's own look reads 1.40 to 1 (checked by reverting the line:
  the case fails naming both colours). The engine's own neutral look is 6.28 to 1 and needed no change.
- `ButtonsHoldTheirLabelsTests` (18 cases): every button of each of the four screens at 50, 100, 200 and 300
  per cent, and the market screen with the data mod at 100 and 300. With the padding put back as it was the
  case fails naming `idle.screens:market-to-workshops: 'Workshops'`, which is the button the goal names.
- `BothModsOnTheGamesScreensTests.Screens_OfBothModsAtAnInterfaceSize_...` (4 cases, slow): the same over the
  two screens only the C# mod brings and the game's screens with that mod's buttons on them, laid out at the
  four sizes with no graphics at all.

Whether a label fits turned out not to depend on the interface size at all: a screen is laid out in logical
units and its text at the style's own pixel size, so the four sizes are four equal checks. They are kept
because the goal asks for them and because a change that made text scale with the window would be caught.

**Looked at.** The game served (`--control`) and driven with `econ call`: after
`ui:click --widget idle.screens:goods` the tree read `selectedRow 1` over rows `ore/plate/tool`, and every
button of the market screen read `labelFits true` at 129 units wide. Then the drawn pixels, read back off the
GPU with the game open on the market screen and row 1 picked: the row's band is 8,620 pixels of `#7fd4a8`
with its glyphs in blends of that green towards `#14141e` (`#334c46`, `#365149`), so the text on the picked
row is drawn dark on green rather than pale on green; the only other pixels of the accent are the focus mark
round the table and the price chart's own line. No picture file: the game's own program has no option that
writes one, which is T8's to look at.

**Notes for review.**
- `Take_AButton_ReportsWhetherItIsBeingPressed` was renamed to
  `..._ReportsWhetherItIsBeingPressedAndThatItHoldsItsWholeLabel`: this task adds the `labelFits` field that
  test asserts. The other renames in the list are earlier tasks' and have their reasons in those entries.
- `tests/Economicon.UI.Tests/ScreenCopyJson.verified.txt` changed by one field: every button of the copied
  screen now reports `"labelFits": true`. Intended, and the only change to the shape an agent reads.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` gained `SelectedForeground` on the three style records and on
  `StyleField`, and `NeutralLook.SelectedRowText`.
- `tests/IdleGame.Run.Tests/IdleGame.Run.Tests.csproj` links `Worktree.cs`, as the other sample test projects
  do, so the contrast test resolves the data mod's look out of its committed packs.

**Follow-ups.**
- A list draws its picked row in the accent with its text still in the plain foreground (`ListType`), exactly
  as the table did. Nothing in this game uses a list, so the field reaches only the table for now.
- A checkbox lays its label out in the whole content box too, so a long checkbox label runs past its box the
  way a button's did. Nothing in this game has one that long.
- A pressed button's label is drawn in `foreground` over the accent its face takes while the pointer holds it
  down, which is the same unreadable pair this task fixed for rows, for as long as a press lasts.

## 2026-12-26 - T8: all four screens looked at in every state, and the pack author's page read whole

**How the pictures were taken.** The game serves control (`IdleGame.Run --control runs/<id> --size 480x700`),
and `econ call --run runs/<id> world:screenshot` writes the window as it stands into the run folder, drawing
no frame for it. `world:pause` first, so a hidden-window run that ticks as fast as it can is pictured at a
tick the entry can name; `ui:click` walks the screens by widget ID; `ui:tree` says what each screen holds.
The C# mod was built the way its readme tells a modder to build it: `dotnet pack Economicon.slnx` into a feed
of its own, the two halves copied out and restored from that feed alone, and the pack the build laid out
handed to the run with `--mod`. Everything the session wrote lives under `tmp/t8`, which is not committed.

**The sixteen pictures, and the two the C# mod brings.** All at 480x700, the size the packs' own 420x620
panels fit in.

*A new game (tick 20, no mods).*
- *Workshops.* `digsite 1 17`, `pressworks 1 172`, `toolworks 1 1725` - every row named by the content, none
  by game code. `Coins: 0`. The carrying-on line and its stop button are `shown: false`: a new game is
  catching nothing up. Every button reads `labelFits: true`, the three way buttons 129 units wide in one row.
- *Market.* `ore 1 1.96`, `plate 1 12.09`, `tool 0 39.76` and `A unit sells for 1.96`: two decimal places in
  the column and in the wording, rounded for display. The price chart is drawn with its one point.
- *Upgrades.* `better prices 1200 0`, `better tools 500 0`, `bigger batches 200 0`.
- *Settings.* `Interface size: 100 per cent`, the field holding `100`, `Window size: 2560x1440`,
  `Window: windowed`, and `Act on what is chosen answers to Return` - the action read as the pack's wording
  and not as `economicon.ui:activate`. The line saying when a change acts is `shown: false` until one is made.

*Mid-game (tick 200000 to 300000, selling on its own, a workshop and an upgrade bought, a row picked).*
- *Market.* `Coins: 99998`, the chart full of 1.8 to 2.1 prices, and row 1 picked: `plate 0 11.98` drawn dark
  on the pale green, which is T7's ink in a picture rather than in a test.
- *Workshops.* `Coins: 159979`, `digsite 2 20` after the buy - the next price moved with the standing.
- *Upgrades.* `Coins: 199479`, `better tools 500 1` picked and dark on green after the buy.
- *Settings.* Unchanged by how long the game has run, which is what it should be.

*The data mod (tick 60000, `samples/IdleGameMod/pack` and `.../screens`).*
- *Workshops.* `pressworks 1 120`, `cutter 1 480`, `digsite 1 75`: the mod's own workshop named beside the
  game's, in the mod's order, with nothing in the game's code naming it.
- *Market.* `plate 3 11.73`, `gem 2 59.67`, `ore 2 4.98`, brown throughout - the mod's own style class over
  the whole screen, its picked-row ink among it.
- *Upgrades.* `sharper saws 100 0` beside the game's own two, at the mod's prices.
- *Settings.* The game's own, untouched: the mod restyles one screen and no other.

*The C# mod (tick 40000, the pack its build laid out and its screens pack).*
- *Workshops, market, upgrades.* The mod's `The yard` button on each, and `The salvage yard` on the
  workshops; `scrap 0 1.01` is a fourth row of the market table. Every one of them `labelFits: true`.
- *The mod's own salvage screen.* `The salvage yard`, the heap at `120000 0` after 40000 ticks at three a
  tick, and its two long back buttons on a line each.
- *The mod's yard.* Four way buttons over the drawn world and nothing else, as its goal said.

**What the pictures showed that the trees did not.** Three things, none of which a tree says:

1. *A table cell is drawn past its column.* On the upgrades screen `bigger batches` runs into the `Costs`
   column: the name column is 150 units and the words are wider. The cells are clipped by nothing - a table
   draws a cell's text from the column's left edge and the glyphs run on (`TableWidget.Drawing.cs` has no
   clip). This is what T3 put there, so it is the goal's own content overflowing the goal's own layout: it is
   T9 below.
2. *The settings' size field opens with its value unreadable.* T6 has the field open holding the size in
   force with all of it selected, so the first digit typed replaces it (`GameScreens.TakeWhatWasTypedIn`).
   The selection is filled with the style's accent and the characters stay in `foreground`: pale on pale
   green, the same 1.4-to-1 pair T7 fixed for a picked row and did not reach inside a field. It is T10 below.
3. *The data mod's market panel lets the drawn world through.* Three bright squares sit under the `Market`
   heading: they are the game's three workshops, drawn as sprites behind the screen. The mod patches
   `idle.screens:market-panel` from the game's `panel` class to its own `market` class, and its market column
   style names no `backdrop`, so the panel paints nothing and what the renderer draws behind shows. Nothing
   of this goal put it there (the mod's styling is `work/m7-idle-mods`), so it is a follow-up, not a task.

**The page for pack authors, read as a whole.** `docs/formats/screen-styles.md` had grown from one subject to
seven, a section a task, under a title and an opening that still named only panels. Read end to end:

- The title and the opening are now the page's own: *A screen that reads plainly: what a pack writes for its
  look and its words*, with a table of what each section is for, so an author finds the one he wants.
- *A number field says whether its value is refused* is new. The `refused` field T6 added to the tree an
  agent reads was in no section, and nor was `refusedSurface`, the one mark a refusal leaves on the screen.
- The claim under *A table's columns* that cutting a name to `CellWords.CharactersPerCell` means "a long name
  can never be drawn over the cell beside it" is false, as the upgrades screen shows: 32 characters is a
  bound on characters, not on pixels. It now says what a cell wider than its column does and tells an author
  to size the column to the longest name his content can give it. T9 will make the clip true and say so.
- Everything else the goal added is covered and reads right: the text column and `CellWords`, `places` on a
  column and `{Name:2}` in a wording, `shownWhile`, wording an action by its own ID, `selectedForeground`
  with the contrast numbers, and `labelFits`.

**The recorded references this goal changed.** Two, both text, and no picture reference at all - the four
committed `.verified.png` goldens are `Economicon.Core.Tests` field images and none of them moved.

- `tests/Economicon.UI.Tests/ScreenCopyJson.verified.txt`: one line for T6's `"refused": false` on a text
  field, one field for T7's `"labelFits": true` on every button.
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt`: one line, from T2's change
  to what the view model generator writes for a row carrying text.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: see the commit. The looking itself is the evidence
for this task: the eighteen pictures above, each read, and the trees quoted beside them.

**Decisions.**
- Chose `world:screenshot` of the window over a picture of one named view: the window is what a player sees,
  the screen's own panel and the world behind it together, and a view picture would have drawn the panel
  without the world and hidden finding 3. One line, no trade-off worth a record.
- Chose to picture the mid-game by driving the served run (pause, run to a tick, click, buy) over loading a
  committed save: a save would have to be committed and would go stale with every balance change, and the
  drive says in the entry exactly what state the picture is of.

**Follow-ups.**
- The data mod's market panel paints no backdrop, so the game's workshop sprites show through its heading
  (finding 3). The mod is the example a modder copies, so its market class should name a backdrop of its own.
- The price chart's own axis labels run into each other at large tick numbers: the mid-game market picture
  reads `16000070000` and `19000200000` where two labels meet. The chart, not this goal's screens.
- Five of the page's examples (the text column, the price column and its wording, the `shownWhile` pair, the
  picked-row style) are not loaded by `DocumentedPanelTests`, which loads only the three panel examples. A
  field renamed in the engine would leave the page telling an author to write something the load refuses.
- The engine's own example settings screen (`samples/SampleScene.Presentation/SettingsScreen.cs`) still shows
  its scale as characters and never opens its field at the size in force. Carried from T6.

## 2026-12-26 - T9: a cell's text is cut at its own column's edge, and the tree says which cells are cut

**What changed.**
- `TableWidget` keeps the clip its layout was given and writes its cells' glyph runs column by column, each
  column under that clip cut down to the column's own width. A value wider than its column is therefore cut
  at the column's right edge instead of being drawn over the column beside it. The table puts the clip back
  as it found it when it is done, so a caller that writes two widgets itself is not left cut down to the last
  column.
- `WidgetRows` now carries the cells the last layout laid out, and answers `CellsWereLaidOutAt` and
  `CellHoldsItsWholeText` from them: a cell holds its whole text where its text came out no wider than its
  rectangle. A list answers through the same path, because a list is a table of one column.
- A copy of the screen carries that per cell. `ScreenCopy.RowsAreTheOnesDrawn` says whether the rows it holds
  are the ones the last layout drew, and `CellHoldsItsWholeText` answers for each of their cells; the JSON
  tree carries `"cellsFit": [...]` beside each row's `"cells"`, or null for a page of rows asked for past the
  ones on show, which nothing laid out and so nothing measured.
- The game's upgrade table gives its name column 174 units instead of 150, the other two columns unchanged,
  which is the whole 404 the panel's margin leaves. `bigger batches` needed between 151 and 160, measured by
  running the test at both; the column takes the rest so a longer name, a mod's included, has the room the
  panel can spare.
- `docs/formats/screen-styles.md` says a cell is cut at its column's edge, that nothing shrinks or shortens a
  value, and has a new *Looking at it without a window* under the table section for `cellsFit`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 93.0s (and at each commit before it).

- `TableCellClipTests` (new, 4 tests): a cell wider than its column is drawn under a clip of that column
  alone; each column's cells carry that column's own clip; a table of three columns moves the clip three
  times and not once per cell; a table in a container narrower than itself has its column cut to what the
  container shows. Every one of them fails without the clip.
- `RowsInTheTreeTests.Take_ATableWhoseCellIsWiderThanItsColumn_SaysThatCellDoesNotHoldItsWholeText` and
  `Take_APageOfRowsPastTheVisibleOnes_SaysNothingOfWhetherTheirCellsFit`.
- `TablesHoldTheirCellsTests` (new, 15 cases): the workshops, market and upgrades tables at 50, 100, 200 and
  300 per cent, and all three screens with the data mod's own goods, workshops and upgrades in them. Before
  the column was widened the five upgrades cases failed with
  `idle.screens:upgrades-table row 2 column 0: 'bigger batches'`, which is what the task asked for.

**What I looked at.** The upgrades screen through the CLI, not only the tests.

- `IdleGame.Run --ticks 2 --screen idle.screens:upgrades`: the table reads 404 units wide and every row
  reports `[true, true, true]`.
- A served run (`--control`), paused and pictured: `bigger batches` sits wholly inside its column, clear of
  the `200` under *Costs*, where T8's picture had it running into them.
- A throwaway mod in `tmp/t9` patching the name column to 60 units, run the same way: the picture shows
  `better prices` cut to `Bette` at the column's edge with `1200` drawn whole beside it, and `ui:tree` reports
  `[false, true, true]` for all three rows. That is the clip and the report seen together, through the patch
  path a mod uses. Nothing under `tmp/` is committed.

**Decision: how a table clips its cells (T9, 2026-12-26).**
**Options:** *A clip per cell, written in the row-then-column order the table already used*: one clip change
per cell, and a renderer starts a batch wherever the clip moves (`UiDrawer.DrawGlyphRuns`, `SpriteQueue`), so
a table of 50 rows by 4 columns would cost 200 batches a frame. *A clip per column, with the runs grouped by
column*: one clip change per column whatever the rows, at the cost of reordering the runs. *Cutting the text
at layout time instead of clipping*: no clip at all, but a value would lose a whole glyph where the column
cuts through one, and `LaidOutCell.TextWidth` is already documented as the value's whole width for whoever
draws it to clip.
**Sources:** the repo's own code read this session - `UiDrawer.DrawGlyphRuns` starts a renderer clip whenever
an entry's clip index differs from the last one, and `UiDrawList.ClipTo` keeps one entry per distinct
rectangle; `CellText.NeverWraps` and `LaidOutCell.TextWidth` already say the table leaves a value whole and
expects the drawer to clip. No measurement was run: the count of clip changes is exact from the code.
**Chosen:** a clip per column with the runs grouped by column. It is bounded by the columns a layout file
writes rather than by the rows a source holds, which is what the frame budget needs, and it keeps the value
whole so the renderer cuts at the pixel rather than the character.

**Notes for review this task added.**
- `WriteDrawList_ATableAtTheTopOfItsRows_WritesOneGlyphRunPerCellInRowThenColumnOrder` was renamed to
  `...InColumnThenRowOrder`: the task changes that order, and the test holds the new one.
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `WidgetRows` takes the laid-out cells and answers
  `CellsWereLaidOutAt` and `CellHoldsItsWholeText`; `ScreenCopy` answers `RowsAreTheOnesDrawn` and
  `CellHoldsItsWholeText`. A reader of the screen cannot measure text itself, so this has to be engine API.
- `tests/Economicon.UI.Tests/ScreenCopyRowsJson.verified.txt`: the golden gained `"cellsFit"` on each row,
  which is the intended change.

**Follow-ups.**
- A header wider than its column wraps and the extra lines are drawn below the header strip, over the first
  row (seen in the narrowed picture above: `Upgrade` became `Upgra` over `de`). The game's own headers fit,
  so nothing this goal reaches shows it; a header strip that clipped its own height would fix it.
- `ListWidget` answers `CellHoldsItsWholeText` through the table it wraps, but nothing in this game uses a
  list, so only the table's path is exercised by a screen.
- A cell is cut mid-glyph with no mark that anything was cut; a pack author sees it in `cellsFit` but a
  player sees only a short word. An ellipsis would be a game-design choice, not this goal's.

## 2026-12-26 - T10: a field draws its selected text in the ink kept for picked text

**What changed.**
- `TextFieldType` splits the field's glyphs into up to three runs where the style keeps a
  `selectedForeground` and the field has something selected: what is before the selection and what is after
  it in the field's plain ink, and the characters the selection covers in that ink. A style naming none
  leaves the whole text as one run in the plain ink, exactly as before. Every run is placed from the start of
  the text, because a glyph's x is measured from there.
- `TextLayout.GlyphsBefore` (internal) counts the glyphs `TextLayout.Of` writes for a prefix, which is how a
  character index becomes a glyph index: a space writes no glyph and nor does a character the face draws
  nothing for, so the two indices part company and the glyph buffer cannot be read back by character.
- The game's look names `selectedForeground` on its number-field style, the same dark the panel is filled
  with that the table already uses, so the settings screen's size field is read on the green it opens
  selected with.
- `docs/formats/screen-styles.md` gains *The text a field has selected* under the picked-row section: which
  ink the characters are drawn in, what a style naming none does, and that a field opening with its text
  selected is read in this ink.
- `src/Economicon.UI/TextFieldType.cs` passed the guard's 400-line limit once the split was in it, so what the
  field puts in a draw list moved to `TextFieldType.Drawing.cs`, beside the `TextFieldType.Written.cs` that
  already held its loading. Nothing else moved and nothing changed on the way; the file also lost a byte-order
  mark `.editorconfig` does not ask for, and a comment about the field's face went back to the method it
  describes.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 212.9s, with no note of its own added.

- `TextFieldWidgetTests` (3 new): the selection's characters in the picked ink and what is before them in the
  plain one; a word selected in the middle drawn as three runs, each placed from the start of the text; a
  style naming no picked ink drawing the whole text as one run. The first two fail without the change.
- `TextPenTests` (2 new, 7 cases): `GlyphsBefore` counts what `Of` writes for the same prefix, over a run
  holding a space, a character of two units and a character the face draws nothing for; and text broken over
  two lines counts neither break as a glyph, which fails if the break is counted as the missing glyph.
- `PickedRowReadsTests.Resolve_TheSelectedTextOfTheSizeField_IsReadAgainstWhatItsSelectionIsFilledWith`:
  the shipped look's number field, held to the same 4.5 to 1 the picked-row cases are. Before the look named
  the ink it read 1.40 to 1, the number the goal's recording showed.
- `SettingsScreenFromThePackTests.Run_OnAFreshlyOpenedSettingsScreen_StartsTheScaleFieldAtTheSizeInForceAndRefusesNothing`
  gained two assertions: the field opens with the whole size selected, which is what makes that ink the one a
  player reads the size in.
- `TextFieldAllocationTests`: its theme now keeps an ink for picked text, so the measured frames walk the
  split and still allocate zero bytes over 1,000 frames.

**What I looked at.** The settings screen through the CLI and in two pictures, not only the tests. The game
served control (`IdleGame.Run --control tmp/t10/run --player-folder tmp/t10/player --saves tmp/t10/saves
--size 480x700`), paused at tick 173 and walked to the settings screen by widget ID.

- `ui:tree` reads the field as `text: "100"`, `selectionFrom: 0`, `selectionTo: 3`: it opens with the whole
  size selected.
- `tmp/t10/run/screenshot-1-tick173.png`: `100` drawn dark on the pale green selection, clearly readable,
  where the same picture in T8 had it pale on pale.
- `ui:type` of `250` into the field, then `tmp/t10/run/screenshot-3-tick173.png`: the size took effect at 250
  per cent and the typed number, with nothing selected, is back in the field's plain pale ink. Nothing under
  `tmp/` is committed.

**Decision: how a field draws part of its text in another ink (T10, 2026-12-26).**
**Options:** *A tint a glyph*: each glyph its own entry, which is exact but would make a draw list entry a
glyph instead of a run and cost a renderer batch a glyph. *Three runs, split by glyph index*: one more run
entry than before at most, with the split counted by walking the characters before each end of the selection.
*Three runs, split by the pen's x*: no walk at all, the glyph span cut where its x passes the selection's
edges, but a glyph whose kerning against the one before it is negative stands slightly left of the pen and
would fall on the wrong side of the cut.
**Sources:** the repo's own code read this session - `UiDrawList.AddGlyphRun` writes one entry a run and
`UiDrawer.DrawGlyphRuns` starts a renderer batch wherever the clip or the tint changes, so the cost is counted
in runs; `TextPen.Place` puts a glyph at `pen + kerning` and writes none at all for a space or a glyph without
coverage, which is what rules the x split out and what `GlyphsBefore` had to mirror; `TextLayout.PenAfter`
already says in as many words that the glyph buffer cannot be read back by character index.
**Chosen:** three runs split by glyph index. It holds the frame cost to one extra entry a field whatever the
text is, it is exact for every face whether it kerns or not, and `GlyphsBefore` is the same kind of walk as the
`PenAfter` beside it, which the field already does twice a frame to place the selection's own quad.

**Choices that needed no research.** Chose to apply the picked ink to a disabled field as well as an enabled
one: the accent behind the selection is drawn whether the field answers or not, so its text has to be read
against that accent either way. Chose to write no run for a part of the split that holds no glyph, over
writing three runs always: a selection at either end of the text would otherwise leave an empty entry for a
renderer to walk over.

**Follow-ups.**
- A theme that names `selectedForeground` but no `accent` gets the engine's own selection fill under the
  picked ink it chose, which may read badly. Nothing shipped does it, and a style naming one of the pair and
  not the other is already called out in the pack author's page.
- The ink is the same field a table reads, so a theme cannot give a picked row one ink and a field's selection
  another without a style class. Nothing in this game wants to.

## 2026-12-26 - Adversary round 1: SHIP, and a red full check the fast check could not see

**Adversary round 1.** Verdict **SHIP** at `cb5a5d33`. No blocking findings: it read every *Done when* item as
met, killed five mutations with the suite (the T1 scale fix, `ReportChanged` in `WidgetTree.ShowOrHide`, the
per-column clip, the tie direction at zero places, the whole-content-box label), checked the rounding against
a BigInteger reference over 220,000 cases, drove every button of all four screens at 50/100/200/300 per cent,
patched places, wordings, `shownWhile`, `selectedForeground` and column widths from content packs alone, and
measured zero bytes a frame on both table benches. Its ten findings are all NOTES.

**But the full check is RED, and that is this goal's own fault.** `scripts/check.ps1 -Full` on this branch:
build ok, guard scan ok, `tests (all)` **FAIL** in 3,275.3s, one case -
`IdleControl_DrivenAsCiDrivesIt_PlaysTheGameSavesItAndCarriesItOn` timed out after 45 minutes. Run by hand with
the same arguments the test passes, `.github/idle-control.ps1` dies at once with
`Cannot convert value "digsite" to type "System.Int64"`.

The cause is T3. `KindRow` and `UpgradeRow` gained `Name` as their **first** field, so every number in those
two tables moved one column along, and the CI drive script still reads the old indices as whole numbers
(`.github/idle-control.ps1:485` kinds column 1, `:493`, `:497`, `:586`, `:588` kinds column 0, `:525` upgrades
column 0, `:531` upgrades column 1). T3's entry says the three test fixtures that read column 0 were moved to
the column after it; the CI script reads the same cells and was missed, because no fast test runs it and the
whole of this goal was built against the fast check.

Two further facts worth recording:
- The script sets `$ErrorActionPreference = 'Stop'`, so this terminating error exits `pwsh` **without stopping
  the game run it started**. The orphaned run keeps the inherited stdout handle open, so the test's
  `Task.WhenAll(WaitForExitAsync, stdout, stderr)` never completes and the gate spends its whole 45-minute
  patience on a failure the script knew in its first seconds. Seen directly: PID 179236
  (`IdleGame.Run.dll --control .../runs/played`) alive with 2,018 seconds of CPU and no parent, while no
  `idle-control.ps1` process existed.
- The guard scan is green and no note hides this: it is a plain red test, and only `-Full` runs it.

**New task T11** carries the fix. Nothing else in the plan is reopened.

**Notes the adversary raised that are answered here.**
- `tests/Economicon.UI.Tests/DrawListEntryTests.cs` was loosened from "the list holds exactly one clip and
  every entry is under it" to "the first clip is the frame and no clip reaches outside it", because T9 draws a
  clip per column by design and the old assertion contradicts the new rule; `TableCellClipTests` holds the new
  rule, cell by cell. T9's entry gave every other test change a reason and missed this one.
- `work/idle-game-polish/questions.md` Q1 still carried `**Answer:** _(owner)_` though it stopped blocking on
  2026-12-26; the line now says so, so the board does not show it as something to answer.

**Follow-ups this round adds.**
- `samples/IdleGame.Presentation/GameReadings.Settings.cs` never clears `AChangeWasMade`, so a settings screen
  opened again later in the same run shows "That change takes effect ..." for a change made on an earlier
  visit. Not a *Done when* item (that line names the carrying-on line and the yard button), so it stays a
  follow-up rather than growing the goal.
- A terminating error in `.github/idle-control.ps1` costs the gate 45 minutes instead of seconds, because the
  run it started outlives it and holds the output pipe. A `try/finally` that stops every run it opened would
  turn any later failure of that script into a fast one. Pre-existing; T11 only makes the script read the
  right columns.
- `tests/IdleGame.Rendering.Tests/TheInterfaceAtEverySizeTests.cs:103` clicks one button on one screen under a
  name that says every button of the screen, and its layout case leaves the settings screen out; the
  adversary's own probe over all four screens at all four sizes passed, so the behaviour holds and only the
  test under-covers its name.
- `TextLibrary.Wording` allocates a string per call for a wording with placeholders, and
  `BoundValues.SaidTexts.TheWordingOf` two substrings per refill; per reading-change, not per frame, and the
  shipped settings screen's zero-byte frame test covers the shipped case.
- Five files gained a UTF-8 byte-order mark on this branch (`GameScreens.cs`, `TextLibrary.cs`,
  `BoundValues.SaidTexts.cs`, `ReportedStateTests.cs`, `CommittedPackTests.cs`) while T10 removed one from
  `TextFieldType.cs` as a mark `.editorconfig` does not ask for.
- T9's clip decision record reasons from "a renderer starts a batch wherever the clip moves", but
  `src/Economicon.Render/IRenderer.cs:152` says a clip never splits a batch; the chosen option is still the
  cheaper one, so nothing follows from the slip.

## 2026-12-26 - T11: the CI drive reads each number in the column its row holds it in

**What changed.** `.github/idle-control.ps1` named the four columns it reads and reads them by those names:
`$standingColumn = 1`, `$nextCostColumn = 2`, `$upgradeCostColumn = 1`, `$upgradeBoughtColumn = 2`, used at all
seven reads (the next workshop's cost, the standing count before and after a build, an upgrade's cost, whether
it is bought, and the standing count twice in the carried-on run). That is the order `KindRow` and `UpgradeRow`
declare their fields in since T3 put the row's name first, so no cell the script reads as a whole number is a
name any more.

**The test that catches it.** `tests/Economicon.Quality.Tests/IdleControlColumnsTests.cs`, fast and five cases:
four hold each named column against the index the row struct declares that field at (read with `GetFields` over
the sequential layout, the way `Economicon.Sim/ComponentLayout.cs:56` reads a component's own), and
`IdleControl_NamesEveryColumnItReads_RatherThanCountingThemByHand` holds the set of columns every `Get-Cell`
call is given to exactly those four names, so a read left counting by hand, or a fifth column read without a
name, is red here. Reverted to the old indices, all five fail; this is a fast test precisely because the
driven run that would otherwise catch it is three quarters of an hour of CI.

**The stand-in the driven tests use had to follow.** `IdleControlTests`' stand-in client published
`cells = @($state.owned, 17)` and `cells = @(500, $state.bought)` - the two-column rows of before T3 - so the
fixed script read a cost where a count was and the three stand-in tests went red. Its two tables now carry a
name first (`'a kind of workshop'`, `'an upgrade'`), which is what the real game publishes; a name that cannot
be read as a whole number is also what makes those tests prove the script reads past it. A legitimate test
change: T11 changes which column each number sits in, and that stand-in stands in for the game's own tree.

**Chose naming the columns over moving the numbers back:** the row order is the screens' and the pack author's
(the name first is what T3 was for), and a named column is changed in one place when a column moves again.

**Evidence.**
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~IdleControlColumnsTests"`: 5 passed,
  40 ms. Red before the script change (5 failed), green after.
- `dotnet test tests/Economicon.Quality.Tests -c Release --filter "FullyQualifiedName~IdleControlTests.IdleControl_When"`:
  4 passed, 2 m 20 s - the three stand-in driven tests among them.
- The script run by hand with the arguments the test passes (Debug `IdleGame.Run.dll` and `econ.dll`):
  exit 0, report written, "played, saved, carried on and hashed alike", the carried-on and live runs hashing
  `a4d0a00e9ca86832` alike. It no longer dies on `Cannot convert value "digsite" to type "System.Int64"`.
- **Looked at what it reads**, not only at the tests: the replies the by-hand run kept hold the kinds table as
  `['digsite', '1', '17']` and `['pressworks', '1', '172']`, and the upgrades table as
  `['better prices', '1200', '0']`, `['better tools', '500', '0']`; over the run the standing count the script
  reads goes 1 to 2 and the picked upgrade's bought cell 0 to 1, which is the name first and the numbers after.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 1,315.4s** (build 240.2s, tests (all) 1,060.2s,
  guard scan 15.0s). The run before it was RED in 2,982.9s with `tests (all)` 2,894.5s: the 45-minute timeout
  of `IdleControl_DrivenAsCiDrivesIt_PlaysTheGameSavesItAndCarriesItOn` is gone, and the test phase is now a
  third of what it was.

**The two other failures of that first full run were load, not this goal.** `Inspector_AskedWhichMetricsTheWorldHolds_NamesEveryRegisteredSeries`
("the run answered nothing in a thousand frames") and, inside the nested gate of
`Check_AfterEveryPublicApiChangeIsReverted_IsGreen`, `Screenshot_OfARegisteredView_WritesThatViewsPictureIntoTheRunFolder_AtTheSizeAsked`
("more pixels than that many frames carry to the GPU") each passed alone in Release and did not recur in the
green run. The nested gate runs the fast suite inside the full suite, so its GPU tests compete with the outer
run's.

**No second driver is left reading a name as a number.** `.github/idle-control.ps1:308` is the only place
outside the test projects that reads a cell of either table by index: `grep -rn "Get-Cell"` over `.github/` and
`scripts/` finds only this script, `grep -rn "\.cells"` over every `.ps1`, `.md`, `.yml` and `.json` of the repo
finds only its own line, and `cells\[` over the source finds nothing else that indexes a row of these tables.
The test projects that do (`PlayingByHandTests`, `ScreensFromThePackTests`) hold the columns as named constants
T3 already moved.

**Notes for review this change adds.** `.github/idle-control.ps1 : changed (CI)` - the CI drive had to read the
columns T3 moved; it is the change this task is.

**Follow-up noticed.** The pre-existing one the adversary raised still stands and this task does not touch it:
a terminating error in the script exits `pwsh` without stopping the runs it started, so the orphan holds the
output pipe and the gate spends its whole patience. With the columns right the script no longer fails there,
but a `try/finally` stopping every run it opened would make any later failure of it a fast one.

## 2026-12-26 - The marks ten files gained, taken off before round 2

`.editorconfig:5` asks for `charset = utf-8`, not `utf-8-bom`, and ten files this branch touched had gained a
byte-order mark along the way (`docs/formats/screen-styles.md`, `samples/IdleGame.Presentation/GameScreens.cs`,
`src/Economicon.UI/BoundValues.SaidTexts.cs`, `src/Economicon.UI/TextLibrary.cs`,
`tests/Economicon.Quality.Tests/CommittedPackTests.cs`, `tests/Economicon.UI.Tests/ReportedStateTests.cs`,
`RoundedColumnTests.cs`, `SaidTextTests.cs`, `Wordings.cs`,
`tests/IdleGame.Rendering.Tests/SettingsScreenFromThePackTests.cs`). The adversary raised five of them as a
follow-up in round 1; the mark is off all ten now, which is the minute-long kind of note the finish skill fixes
in the session rather than carrying to the owner. Nothing else in those files changed.

The fourteen files that still carry a mark carry one on `main` as well, so they are not this branch's doing and
are left alone. `.github/idle-control.ps1` is among them: T11's edit took its mark off and the entry after it put
it back, so the script's encoding now matches `main` again.

`pwsh -NoProfile -File scripts/check.ps1` after the change: **GREEN in 184.6s** (build 87.8s, 28 of 40 test
projects, tests (fast) 90.6s, guard scan 6.2s).

## 2026-12-26 - Adversary round 2: SHIP, every round 1 fix confirmed by reverting it

**Adversary round 2.** Verdict **SHIP** at `b619117f`, no findings. Round 2 confirmed round 1's fixes only, as
the finish skill asks, and did not sweep again. Its own fast check in a detached worktree at that commit was
GREEN in 324.6s, with the same notes round 1 read plus the reasoned `.github/idle-control.ps1 : changed (CI)`.

What it confirmed, each by reverting the fix and watching a test go red:
- **T11's columns.** `KindRow` declares `Name`(0), `Standing`(1), `NextCost`(2) and `UpgradeRow` `Name`(0),
  `Cost`(1), `Bought`(2); the script's four named columns match, and both tables in
  `samples/IdleGameScreens/defs/screens.json` declare three columns with the name first. All seven `-Column`
  call sites pass a named variable, and no non-test file outside `tests/` indexes a cell of those tables.
- **The probe test, three reverts.** Reverting the whole script to `cb5a5d33`: 5 of 5 red. Reverting only the
  four index values and keeping the names: the four column cases red, the naming case green - the right split.
  Adding a fifth read with no name: the naming case alone goes red, so an unnamed read is caught.
- **The stand-in client.** With only the indices reverted, the stand-in driven test fails with exactly CI's
  error, `Cannot convert value "a kind of workshop" to type "System.Int64"`: the stand-in reproduces the real
  failure rather than being bent to fit. All five `IdleControlTests` cases pass at HEAD in 1m52s, including
  `IdleControl_DrivenAsCiDrivesIt_PlaysTheGameSavesItAndCarriesItOn`, the case that timed out in the red run.
- **The two text fixes** say what they should, and **the ten byte-order marks** are mark-only: every one of the
  ten files is byte-for-byte the old content less three bytes, and all fourteen files still carrying a mark
  carry one on `main` too.

**Its three non-blocking notes, recorded here.**
- `IdleControl_NamesEveryColumnItReads_RatherThanCountingThemByHand` pins the set of names used, not which name
  is used at which call site. Today `$standingColumn` and `$upgradeCostColumn` are both 1 and `$nextCostColumn`
  and `$upgradeBoughtColumn` both 2, so a name used on the wrong table would still read the right cell. A
  follow-up: if the two row structs ever diverge, that cross-check is worth adding.
- The full check was not re-run in round 2 (22 minutes, and the owner games on this PC). Its green at
  `12362503` plus a delta of nothing but byte-order marks since is the evidence; CI on the pull request is the
  real proof.
- The probe reads the script as text, so it guards the columns only while every read goes through
  `Get-Cell -Column <name>`; a read written as direct `.cells[...]` indexing would slip past it. Follow-up.

**No findings to answer, no tasks added, no disagreements.** Round 1's two follow-ups stand as follow-ups.
