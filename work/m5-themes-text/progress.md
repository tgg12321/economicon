# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `main` holds the layout tree, the mod loader, the mod SDK, the Direct3D 12 goal and the idle
game's rules.

**What waits.** Applying styles and text to widgets waits on `m5-widgets`, which is in its final review and close to
`main`. Filling placeholders from a view model waits on `m5-data-binding`. Plan them as late tasks and mark them
blocked with "waits on `<child>` reaching main". The style and text defs, their loading, patching, checks and language
fallback touch no widget: do those now.

**Performance.** The PC has been quiet since 22:00 on 2026-12-22, so a timing run while you develop is fine, one at a
time, noting how busy the PC was. Recording a baseline in the presentation suite waits for `m4-frame-bench` to reach
`main`: keep it as the last task, blocked with that reason, never counted as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. The local
checks carry the work until then.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Who owns what, so the lanes do not collide:**
- `m5-widgets` owns the widget registry, pointer routing and widget files; `m5-charts` owns the chart and line files.
- `m4-frame-bench` owns the presentation bench and its suite; `m6-code-fingerprint` owns the content fingerprint.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## 2026-12-23: Planned 10 tasks

Ten rather than eight, and why: the goal carries eight *Done when* items, three of which cannot be touched
until `m5-widgets` (and for one of them `m5-data-binding`) reaches `main`, so the widget work splits into
three tasks of its own; and the held measurements must stand alone as a last task that is never counted as
passed (*Performance*, "Held until the owner lifts the pause"). T4 is a small task on purpose and sits next
to T3 in the same area, so one session may take both.

**Order changed from the goal's approach, one step.** Fonts and icons by ID (approach item 4) come before
loading off the frame thread and swapping (item 3), as T5 then T6: the swap warms the glyphs of the fonts the
new theme names, so a style's font ID has to resolve to a registered face before the swap can be built.
Nothing else in the order moved.

**Checked while planning, against `origin/main` (ed12dca9):**
- `GameHost` already takes `ArtSource? art = null` and passes it to its `Renderer`
  (`src/Economicon.Host/GameHost.cs:51,75`), so the gap the goal lists under *Missing on main* is closed.
  T5 keeps the item: it proves a hosted game loads a themed icon by ID through that parameter rather than
  throwing. If that holds, no change to `GameHost` is needed and this goal touches no file it owns there.
- Widgets are not on `main` yet: `src/Economicon.UI` holds the layout tree, the table and the text stack, and
  no button, list, tab, checkbox or tooltip. T7, T8 and T9 start blocked with that reason.
- The pattern to copy is in place: `InputBindingDef` with `InputBindings.Load` reporting through
  `ContentError` at `ContentStage.Checks` with `BoundDef.WhereOf(field)`. `TableTints` is today's example of
  colours handed in as plain values, so it is what T7 moves onto the theme.
- `TestMod.Presentation` already registers a widget type of its own, `testmod:widget-banner`
  (`testmods/TestMod.Presentation/WidgetShopfront.cs:55`), which is what T7's mod-type criterion styles.
- Test packs sit in `testmods/packs` (ten of them today, `testpack-rebinding-mod` the model for a data-only
  mod); the M4 test fonts are in `testpack-base-game-fonts` and `testpack-mod-fonts`, so T6's "second test
  font" has somewhere to come from.

**Files outside src and tests this plan expects to change** (agent changes, each with a reason in the task's
progress entry): `PublicAPI.Unshipped.txt` in `Economicon.UI` and, if T5 needs it, `Economicon.Host`; new
test packs under `testmods/packs`; and, should a new project appear, `Economicon.slnx` with the solution
filters under `.github/`. No process file and no `goal.md` is touched.

## 2026-12-23: T1 — the format decision, and themes and styles loading from packs

**What changed.** Two engine def types, loaded through the def registry and checked by a stage of the theme
library's own: `engine:ui-theme` (a theme, with the theme it is built on) and `engine:ui-style` (one style,
naming the theme, the widget kind and the optional style class it styles, and setting colours, a font, sizes
and spacing). New in `src/Economicon.UI`: `ThemeDef`, `StyleDef`, `PixelsDef`, `PaddingDef` (what a pack
writes), `PackTheme`, `PackStyle` (what a load published, each value already a colour, a size or a choice),
and `ThemeLibrary` with `ThemeLibrary.Load` and `ThemeLibrary.Values`. A new committed pack,
`testmods/packs/testpack-themes-base`, holds two neutral themes, one built on the other, and styles for
`engine:table` (plain and a `header` class), `engine:column` and the dark theme's table. Resolving a widget's
style from the theme, type and class is T2's; T1 loads, checks and publishes.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 147.0s` (build ok, tests (fast) ok, guard
scan ok). 29 tests in `tests/Economicon.UI.Tests/ThemeLoadTests.cs`, among them
`Load_AFolderPacksStyles_ReadsEveryValueOfTheOneWrittenWholeAndWhereItCameFrom`,
`Load_AStyleClass_SetsTheFieldsItNamesAndLeavesTheRestUnset`,
`Load_AColourThatIsNotOpaque_PremultipliesItsChannels`,
`Load_AValueTheEngineCannotRead_ReportsThePackFileAndLineOfThatValue` (7 cases: four malformed colours, two
unknown choices, an empty class), `Load_AnIdThatIsNotNamedPackName_...` (theme, widget, font),
`Load_ASizeOutsideWhatAStyleMaySet_...`, `Load_AFieldNoStyleHas_ReportsThePackFileAndLineOfThatField`,
`Load_AStyleOfAThemeNoPackDeclares_...`, `Load_AThemeBuiltOnOneNoPackDeclares_...`,
`Load_ThemesBuiltOnEachOtherInACircle_ReportsTheCircleRatherThanWalkingIt`,
`Load_TwoValuesTheEngineCannotRead_ReportsBothInOneRun`,
`Load_ALoadThatReportedAFault_LeavesTheStylesAlreadyInUseInUse` and
`Load_AModPatchingOneColour_ChangesThatColourAndLeavesTheRestOfTheStyle`.

**What I looked at, not only the tests.** `econ content validate testmods/packs/testpack-themes-base --json`
reads the pack, its manifest and its commented JSON, and reports `unknown-def-type` six times, which is the
gap goal.md lists under *Missing on main* and leaves to `m5-layout-files`: `econ`'s own registry has no UI def
types and this goal does not add them. So I printed the published library itself from a throwaway test (since
removed): both themes with the one built on the other and each theme's file and line; all five styles with
every value, the slot each styles and the pack, file and line it came from; `#ffffff80` read back as
`Rgba { 128, 128, 128, 128 }`, premultiplied. Then I edited `background` in the committed pack from `#f0f0f0`
to `#ff0000` by hand and loaded again: the style came back as `Rgba { 255, 0, 0, 255 }`. That is the owner's
"edit a colour in the base test pack and see it change" loop working at the value level; pixels are T7's.

**Def type IDs, field names and the format.** Logged for the owner as assumption A1 in questions.md, with one
short example each of a style, a text and a patch, and what changing the format later would cost. In detail:

- Def type IDs: `engine:ui-theme` and `engine:ui-style`, beside `engine:input-binding`.
- A theme def has one field, `basedOn`, the `pack:name` of the theme it is built on. Not `parent`: the loader
  keeps that name for its own def inheritance (`ReservedFieldNames`), and def inheritance copies *fields*,
  while a theme inherits *styles*, which are defs of their own.
- A style def names its theme (`theme`), the widget kind (`widget`) and an optional `styleClass`. The styles
  name the theme rather than the theme listing them, because a patch replaces a list whole: a theme holding a
  list of styles could not be changed one style at a time (goal.md, *Decisions already made*).
- `theme`, `widget` and `font` are text, not references, and this stage checks each is named `pack:name`. A
  widget kind is registered in code and is no def at all; and a `ContentCheck` is handed `BoundDef`s, whose
  references are dense IDs with no public way back to a `pack:name`, so a fault about one could not name what
  the file wrote. Same reason as `InputBindingDef.Action`. The stage checks the named theme is one the load
  declares and reports `missing-reference` when it is not, so nothing is lost by not using a reference.
- Style fields, only the ones a widget reads today: colours `background`, `surface`, `foreground` and
  `accent`; `font`; sizes `fontSize`, `height` and `gap`; `padding`; and the choices `mainAlignment` and
  `crossAlignment`. Every one of them may be left out, so a style class sets only the fields it names.
- How theme, type and class form an ID: they do not. A style def keeps its own `pack:name`, which is what a
  mod patches it by, and the three fields say which slot it fills. Deriving the ID from the slot was not
  possible anyway: a theme ID and a widget ID each already hold a colon.

### Decision: how a colour is written in a def file (T1, 2026-12-23)
**Options:** (a) hexadecimal text, `#rrggbb` or `#rrggbbaa`: one value, the form every colour picker and
every style sheet shows, patchable as one field, and short enough that a theme full of colours still reads by
eye. (b) four whole numbers, as `MaterialDef.Colour` in `src/Economicon.Render/MaterialDef.cs:14` already
does ("Straight RGBA channels, each from 0 to 255"), checked in `PackMaterials.cs:93`: consistent with the
engine's only existing colour-in-a-def, but four numbers a modder has to convert by hand, and a list, which a
patch replaces whole.
**Sources:** the repo itself, opened in this session: `MaterialDef.cs` and `PackMaterials.cs:50-63` for the
four-number shape and its nearest-byte premultiplication; `Rgba.cs:9` for the premultiplied contract;
`DefFieldKind.cs` for the kinds a def file can write (there is no colour kind, so either shape is checked by
this stage). goal.md's *Done when* names "a malformed colour" as a fault, which only a parsed text has.
**Chosen:** (a). A theme file holds many colours and is written by hand; hex is what anyone picking a colour
copies. A colour with alpha is premultiplied as it loads, with the same `(channel * alpha + 127) / 255` the
PNG decoder and the mesh materials use, so a colour written in a style and one read from a picture agree.
Follow-up, not this goal: `MaterialDef` could take the same spelling, which would leave the engine with one.

### Decision: how an optional number is written (T1, 2026-12-23)
**Options:** (a) one record per size, `"fontSize": { "pixels": 14 }`: every style field stays independently
overridable, and the unit is written where the number is. (b) one record for all the sizes,
`"sizes": { "font": 14, "height": 22, "gap": 4 }`: terser, but a class that wants only a bigger font has to
restate the height and the gap, and those restated values then override the theme it is built on - a wrong
answer, not just a verbose one. (c) make the numbers required: then every style writes every number and a
class can override nothing.
**Sources:** the repo, opened in this session: `DefFieldType.cs` (a def field is `long`, `Fixed64`, `bool`,
text, a reference, a list, a nested record or a rule - `Nullable<long>` is none of them) and
`tests/Economicon.Content.Tests/Unbindable.cs:29`, where `long? Count` is one of the records the registry
refuses on purpose. So a def file has no optional number at all, only an optional record.
**Chosen:** (a), with `padding` as the one grouped field: an inset is one value, and a style that sets
padding means all four sides. Reversing this would be a change to `StyleDef` and to every theme pack.

**Routine choices, one line each.** Chose the enum names in lower case (`start`, `centre`, `stretch`) for a
choice over a hand-written table: the set a file may write is taken from the enum itself, so the two cannot
drift. Chose `ParentCycle` and `MissingReference` from the existing `ContentErrorKind` over new members: the
faults are what those names describe, and the enum belongs to a project this goal does not own. Chose to
publish the themes and the styles in one record field assigned once, rather than two fields, so a load off
the frame thread (T6) can never leave a frame reading new themes beside old styles. Chose to hold
`ThemeLibrary.ColourOf` and `LargestSize` internal: nothing outside `Economicon.UI` parses a colour yet.

**Left to T2, on purpose.** Two styles naming the same theme, widget kind and class are both published, in
load order, and nothing faults. Which one a widget takes is the resolving step's to decide, and load order
("the later wins", as goal.md's *Moddability* says for two patches of one field) is the answer I would take
there. T1 publishes the styles as written so T2 has the order to work from.

**Notes for review, with reasons.** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: the new theme and
style types are the engine's API, since a game's host registers the two def types and reads the published
styles. Two tests in `tests/Economicon.Quality.Tests` changed because a new committed test pack belongs in the
lists they pin: `TestPackNamesTests` (its folder and its pack ID, so no engine file may name them) and
`CommittedPackTests` (its place in the load order, an ID tie-break, as it depends on nothing).
`tests/Economicon.UI.Tests/Economicon.UI.Tests.csproj` gained a link to `TestFolder.cs` and `TestPacks.cs`
from `Economicon.Content.Tests`, rather than a second copy of them, and a reference to `Economicon.Sim`,
because a def type reaches a load only through a module (`ModuleDefTypes.Of`) and the tests register these
two the way a game's host does.

**Follow-ups noticed.** (1) The loaded set has no JSON view yet; T2's own acceptance asks for one over the
resolved theme, and whatever it writes should cover the styles as the packs wrote them too, since a modder
chasing a value wants to see where it came from before resolution flattens it. (2) `MaterialDef`'s four-number colour could become the same hex
text. (3) `Help_AdvertisesOneFormatForEveryWriterTheEngineHas` came in at 3.5s against the 3s fast limit in
one gate run and at 108 ms run alone: it spawns the binary and reads every `.cs` file under `src/`, so it is
contention in the parallel suite, not this change. It was green on the re-run and on the run before this task
began.

## 2026-12-23: T2 — a widget's style resolved from the theme, its kind and its class

**What changed.** New in `src/Economicon.UI`: `ResolvedTheme` (a theme flattened into dense arrays),
`ResolvedStyle` (what one widget is drawn with), `StyleField` (the field a resolved value is traced by),
`ThemeLibrary.Resolve` and `ResolvedThemeJson`. `ThemeLibrary.Resolve(theme)` walks the theme and every
theme it is built on, works out every widget kind and style class those themes style, and lays the styles
over each other field by field into one `ResolvedStyle` per slot. A widget asks `StyleOf(widget, class)`
once, when the theme changes, and keeps the number; a frame calls `Style(number)`, which is
`ref readonly` out of an array. `SourceOf(number, field)` answers the `PackStyle` whose value a resolved
field holds, so every value names its style def, pack, file and line. Style 0, `NothingStyled`, is the style
of a widget kind no style of the theme names: every field nothing, so a widget always has a number to read by
and the resolving step never has to grow an array at lookup time.

**Resolution order.** Themes bottom-up (the theme a host picked last), and within one theme the widget kind's
own styles first, then the style class's, each in pack load order. So a class wins over the kind field by
field inside a theme, the later of two styles of one slot wins (the open point T1 left, settled the way
goal.md's *Moddability* says for two patches of one field), and a theme built on another is a layer over the
whole theme beneath it. That last part is the trade-off; it is assumption A2, flagged for the owner.

**No value can disagree with its source.** Laying the styles over each other records only *which* style def
set each field; the resolved value is then read back out of that very def (`StyleFrom`). A resolved field and
the pack it names therefore cannot drift apart, and the value and source arrays are built in one pass.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 355.8s` (build ok, tests (fast) ok, guard
scan ok). 18 new tests. `tests/Economicon.UI.Tests/ThemeResolveTests.cs` covers the five cases the task asks
for - `Resolve_AWidgetKindWithNoClass_TakesTheStyleOfThatKind`,
`Resolve_AStyleClassOverAKind_TakesTheFieldsTheClassSets`,
`Resolve_AClassThatSetsSomeFields_TakesTheRestFromTheKindsOwnStyle`,
`Resolve_AClassNoStyleOfTheKindNames_TakesThePlainStyleOfTheKind`,
`Resolve_AThemeBuiltOnAnother_TakesTheFieldsItSetsAndTheRestFromUnderIt` - and beside them
`Resolve_AThemeSettingAFieldAClassUnderItSet_TakesTheThemeBuiltOnTop` (A2's rule),
`Resolve_AValueOfAResolvedStyle_SaysTheStyleAndThePackItCameFrom`,
`Resolve_TwoStylesOfOneSlot_TakesTheLaterOneInLoadOrder` (two packs, the mod's style last),
`Resolve_AWidgetKindNoStyleNames_IsTheStyleWithNothingSet`,
`Resolve_AThemeNoPackDeclares_SaysSoAndNamesTheThemesThereAre` and
`Resolve_EveryWidgetKindAndClassTheThemeStyles_IsOneStyleOfItsOwn`.
`ThemeResolveAllocationTests` holds `Style` and `StyleOf` at 0 bytes over 10,000 measured calls after
warm-up. `ResolvedThemeJsonTests` reads the written JSON back: the four styles of the dark theme in order,
every value with the style def, theme, pack, file and line it came from, a field no style set written as
`null` rather than left out, and a colour with alpha written as the premultiplied channels the engine draws
with.

**What I looked at, not only the tests.** `econ` still has no UI def types in its registry (goal.md, *Missing
on main*, left to `m5-layout-files`), and no UI JSON writer is wired to a verb on main either
(`FontLibraryJson`, `LaidOutTextJson` and `AtlasStatisticsJson` are all reached from a host or a test), so
`ResolvedThemeJson` sits where its neighbours do. I printed both themes of the committed pack from a
throwaway test (since removed) and read them: the plain theme resolves to four styles (nothing styled, a
column, a table, its header class); the header takes its black text and 16-pixel font from the header style
and its background, surface, accent, font, height and padding from the plain table style, each naming
`defs/themes.json` and the line of its def. The dark theme resolves to the same four slots with the table's
background, surface and text from `dark-table` and the accent, font, size and padding still from the plain
table, and the dark header comes out with near-white text and the header's 16-pixel font - the readable
answer A2 chose. The half-transparent cell fill reads back as `#80808080`.

**Routine choices, one line each.** Chose dense arrays plus a reserved style 0 over returning -1 for an
unstyled widget kind: a widget then has a number to read by in every case and no frame branches on it.
Chose to key the styles by number rather than by a dictionary of widget-and-class: the task's budget asks for
an array read per frame, and `StyleOf` runs once per theme change. Chose to sort the slots by widget ID and
then by class, so a theme's style numbers depend on what the packs wrote and not on the order a list grew in.
Chose to write a colour as the premultiplied channels the engine holds rather than undoing the
premultiplication: for an opaque colour that is exactly what the style file wrote, and for one with alpha it
is the truth about what will be drawn.

**Notes for review, with reasons.** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `ResolvedTheme`,
`ResolvedStyle`, `StyleField`, `ThemeLibrary.Resolve` and `ResolvedThemeJson` are the engine's API, since a
game's host resolves a theme and its widgets read their styles from it. `ThemeLibrary.NameOf` went from
private to internal so the JSON writes a choice with the same spelling the loader accepts.

**Follow-ups noticed.** (1) A resolved value names the line its style def starts on, not the line of the
field itself; `PackStyle` keeps one place per def, and faults already use the field's own place
(`def.WhereOf(field)`). Keeping a place per field would mean a second record beside every style; worth it
only if chasing values by hand turns out to need it. (2) `WidgetTree.Table` and its neighbours build their ID
from text on every read, which cost 72 bytes a call in the first run of the `StyleOf` allocation test; no
frame path calls them today, but T7 must read them once rather than per widget. (3) Nothing yet lists the
styles as the packs wrote them, before resolution flattens them (T1's follow-up 1): `ResolvedThemeJson`
covers the resolved side only.

## 2026-12-23: T3 — texts per language, with a fallback and placeholders filled from code

**What changed.** New in `src/Economicon.UI`: `TextDef` and `LanguageDef` (the two def types a pack writes),
`PackText` and `PackLanguage` (what the load read and checked), `TextValue` (one value code fills a
placeholder with), `TextPart` (a literal part or a slot), `TextLibrary` with `Load`, `Choose`, `NumberOf` and
`Fill`, and `LoadedTextsJson`. A pack writes one def per wording (`engine:ui-text`, with `text`, `language`
and `value`) and one per language (`engine:ui-language`, with `code` and `isDefault`), which is the shape A1
put in front of the owner on day one. A widget asks `NumberOf(text)` once and keeps the number; filling is
`Fill(number, into, values)`, which copies spans into a buffer the caller owns and reads no braces.
`testmods/packs/testpack-themes-base/defs/texts.json` carries two languages and five wordings of test text.

**The escape for braces (goal.md, *Agents decide*).** A brace of the wording's own is written doubled, `{{`
and `}}`, as in a .NET format string. Chosen over a backslash escape because a def file is JSON: `\{` would
have to be written `\\{` in the file and read as two characters, so a modder would escape twice for one
brace. A lone `{` or `}` is a load fault rather than a character shown as itself, so a mistyped placeholder
is caught at load and never reaches a player.

**Which language is the default when a pack names none (goal.md, *Agents decide*).** The default is the
language of the last language def in load order whose `isDefault` is true; when no def says true, it is the
first language declared in load order. A game's own pack loads first, so its first language is the default
and a mod adding a language never takes the default from it, while a mod that means to can say so. Every
language def states `isDefault`, because the loader refuses a truth field that is neither required nor
nullable and will not take a nullable one at all (`DefTypeRegistry.Add`), so there is no way to leave it out.

**A text with no wording.** A text ID no pack words at all gets a number of its own (a negative one, read out
of a list beside the loaded set), and one the language in use and the default language both leave unworded
reads as nothing; both show the text's ID in place of a wording and are logged once, the first through the
list of IDs asked for, the second through a flag per text in the published set. Logging sits in `NumberOf`,
which a widget calls once per language change, so `Fill` stays a pure copy on the frame path.

### Decision: how the wordings of every text and language are held (T3, 2026-12-23)
**Options:** (a) one dense array of `slot * languages + language`, built at load, with the wording in use read
as one or two array reads (the second only when the language in use leaves a text unworded). Costs one
reference per text and language, 10,000 texts in two languages being 160 KB of references, and a load
rebuilds the whole array. (b) A per-language array rebuilt whenever the language changes, which is half the
memory of (a) for two languages and one array read instead of two, but makes a change of language O(texts)
work that T6 then has to move off the frame thread and swap, and makes the fallback a decision taken at
switch time rather than a read. (c) A dictionary from text ID to wording, read per frame, which goal.md's
*Performance* rules out ("text lookups per frame are array reads, not dictionary lookups by string").
**Sources:** the experiment in `TextAllocationTests`: `NumberOf` and `Fill` both measure 0 bytes over 10,000
calls after warm-up on the committed pack, which is what either (a) or (b) has to hold; goal.md,
*Performance* and *Switching*, for the per-frame rule and for the switch T6 builds.
**Chosen:** (a). The fallback is then a property of the loaded set rather than of the moment a language was
chosen, so `Choose` is one field write and a frame can never see a half-swapped language, which is exactly
what T6's "loads off the frame thread and changes every widget in one frame" needs. The memory is a reference
per text and language and nothing more; the wordings themselves are shared, not copied per language.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 151.4s` (build ok, tests (fast) ok, guard
scan ok). 34 new tests. `TextLoadTests` covers reading a wording whole with its pack, file and line, the
default language, choosing a language the packs declare, falling back when that language leaves a text
unworded, refusing a language no pack declares, the default when no pack names one and when two do, a wording
naming a language no pack declares, and a faulted load leaving the language and the texts already in use in
use. `TextFillTests` covers a placeholder filled from code, the same placeholder elsewhere in another
language's wording, doubled braces, a placeholder no value names, a result cut to fit and counted, a cut that
would fall inside a character written as two, and the two kinds of missing text each logged once.
`TextFaultTests` covers a text worded twice in one language, four malformed placeholders, a wording using a
placeholder its fallback lacks, three language codes that are no code, and a mod patching one wording and
leaving the rest. `TextAllocationTests` holds `NumberOf` and `Fill` at 0 bytes over 10,000 measured calls
after warm-up, for a text the packs word and for one nothing words. `LoadedTextsJsonTests` reads the written
JSON back.

**What I looked at, not only the tests.** `econ` still has no UI def types in its registry (goal.md, *Missing
on main*, left to `m5-layout-files`), so I printed the loaded set through `LoadedTextsJson` from a throwaway
test (since removed) and read it: two languages sorted by code with `en` marked default and both naming
`defs/texts.json` and their line; four texts numbered 0 to 3 with their wordings, each naming its own def,
pack, file and line. Then I filled every text in both languages: `en` gives "Test text one.", "Test text for
Ada.", the default-only line, "Test text with {braces} in it." and, for an ID nothing words,
"testpack.themes:no-such-text"; `xx` gives its own two wordings with the placeholder at the front, the same
default-only line through the fallback, and the same ID for the text nothing words. Nothing was cut.

**Routine choices, one line each.** Chose `{{`/`}}` over a backslash escape (reasoned above). Chose a
negative number for a text no pack words over growing the published set: the published set then changes only
when a load publishes one, which is what T6 swaps. Chose to write a placeholder no value names back out with
its braces rather than throwing or writing nothing: a wording the code forgot to fill is then visible on
screen and in the JSON instead of silently empty, and no frame can be brought down by a missing value. Chose
to sort the published languages by code and the text numbers by text ID, so a number depends on what the
packs wrote and not on the order a list grew in. Chose to let a second language def of one code replace the
first in load order rather than making it a fault, which is how a patch of any other field already behaves.
Chose to hold a language code to lowercase letters, digits and hyphens starting with a letter, so the code a
wording names and the code a host passes can never differ by case.

**Notes for review, with reasons.** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `TextDef`,
`LanguageDef`, `PackText`, `PackLanguage`, `TextValue`, `TextLibrary` and `LoadedTextsJson` are the engine's
API, since a game's host loads texts and its widgets fill them. `src/Economicon.Content/PublicAPI.Unshipped.txt`
changed with it: three fault kinds were added (`TextWordedTwiceInOneLanguage`, `MalformedPlaceholder`,
`PlaceholderTheFallbackLacks`), because `ContentErrorKind` is where a loading stage's own kinds go and a
modder looking up why a pack was refused needs a name for each.

**Follow-ups noticed.** (1) `Fill` takes a value as a `string`, so a number has to be made into one before it
can be filled in; T4 adds the formatter and should add a way to fill a number straight into the buffer.
(2) A wording using a placeholder its fallback lacks is a fault, but a wording that leaves one of the
fallback's placeholders out is not, and nothing says so on screen either: the value is simply not shown. It
is a case a translator reaches, so T8 or a follow-up should decide whether that is worth reporting.
(3) `LoadedTextsJson` writes the wordings as the packs wrote them, not the parts they were parsed into, so a
reader sees `{name}` rather than the slots; the parts are what a frame copies and seeing them would make a
filling fault easier to chase.

## 2026-12-23 — T4: Print numbers in text the same on every machine

A number now goes into a text's buffer as a number, written there by the language in use. `TextNumber` carries
either a whole number or a `Fixed64`, as the eight bytes it is made of plus which of the two it is;
`TextValue` carries one of those instead of characters (`TextValue.Of(name, 42L)`,
`TextValue.Of(name, price)`); `NumberText` is how a language writes one, and
`TextLibrary.FormatNumbersOf(language, numbers)` puts a game's or a mod's own writing in use for a language,
before or after the load that brings it, a later registration replacing an earlier one. The engine's own
writing is culture-invariant and takes a fraction's digits from its raw count of steps through
`Fixed64.TryFormat`, with the trailing zero places left off (A4). `Fill` resolves the writing from the
published set it already read, as one array entry by the language's number, and formats into a
stack buffer of 64 characters before copying into the caller's: a writing wanting more than that leaves the
number out and counts the text as cut, as a text too long for its buffer already does.

### Decision: how code hands a number to a text, given a frame may not allocate (T4, 2026-12-23)
**Options:** (a) a value carrying the number's bits and which kind it is, written where the text is filled;
(b) the caller formats to a `string` first, which is what T3 left as a follow-up; (c) the caller hands a
`double`.
**Sources:** the experiment in `TextAllocationTests.Fill_ANumberFilledOverAndOver_AllocatesNothing`: 0 bytes
over 10,000 fills of a text with a `Fixed64` in it, after warm-up, through the `params ReadOnlySpan` path a
frame uses. (b) cannot reach that: `long.ToString()` and `Fixed64.ToString()` each allocate a string per
call, and `Fixed64.ToString` is written in terms of `TryFormat` for exactly that reason
(src/Economicon.Core/Fixed64.Display.cs:35). (c) is ruled out by .claude/rules/determinism.md, "Tier L", and
by the measurement in src/Economicon.Core/Fixed64.Display.cs:84: a double carries 53 significant bits where
`Fixed64` carries 64, so `Fixed64.FromRaw(long.MaxValue)` is 2147483647.9999999998 while the nearest double
to it is 2147483648 — a visibly different number, which
`Fill_TheLargestExactFraction_WritesEveryPlaceThatTellsItApartFromTheWholeNumberAbove` now holds.
**Chosen:** (a). It is the only option that is both allocation-free per frame and the same on every machine,
and it keeps the rounding decision with the language rather than with the caller.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 80.0s` (build ok, tests (fast) ok with the
3s limit judged, guard scan ok). 12 new tests. `TextNumberTests` covers a whole number and an exact fraction
written while the culture's decimal separator is a comma and its negative sign a `!`, the largest exact
fraction written to every place that tells it from the whole number above, a fraction with no fraction left,
a registered writing in use for the language in use, the engine's writing left in use for every other
language, a writing registered before the language's pack loaded, a second registration replacing the first,
a number whose writing does not fit the buffer being cut and counted, and a null writing refused.
`TextAllocationTests` holds a fill with a `Fixed64` in it at 0 bytes over 10,000 calls. `LoadedTextsJsonTests`
reads `ownNumberFormat` back per language. The culture test was confirmed to catch the bug it is for: with
`CultureInfo.InvariantCulture` taken off the whole-number path, it fails and the other nine pass.

**What I looked at, not only the tests.** `econ` still has no UI def types in its registry (goal.md,
*Missing on main*), so as in T3 I printed the loaded set through `LoadedTextsJson` and filled a row of
numbers in both languages from a throwaway test (since removed). The JSON now carries
`"ownNumberFormat": false` for `en` and `true` for `xx` after one registration. The engine's writing gave:
`0`, `-1234567` and `-9223372036854775808` for whole numbers; `0`, `1`, `0.5`, `0.3333333333`, `-0.125`,
`0.0000000002` (the smallest step), `2147483647.9999999998` (the largest) and `-2147483648` (the lowest) for
exact fractions — each in its wording, with the slot where that language puts it. Choosing `xx` put the
registered writing in use for all eleven and `en` put the engine's back.

**Routine choices, one line each.** Chose a bool `IsExactFraction` on `TextNumber` over reusing
`StoredValueKind`: that enum has seven members a text never carries, and a writing would have to answer for
kinds it never sees. Chose to give a number's writing 64 characters of stack over sizing it to
`Fixed64.LongestText` (22): the engine needs 22, and a language of its own adds grouping and signs, so the
room is for the registration rather than for the engine. Chose to hoist that buffer above the loop over a
wording's parts, since a `stackalloc` inside the loop would take its own room per part. Chose
`FormatsNumbersItself` as a method over a property on `PackLanguage`: the registration is the library's
state, not the pack's. Chose to let `TextValue`'s own constructor stay the characters case and the numbers
arrive through `Of`, so T3's callers are unchanged. Chose to keep the engine's writing in a readonly field
per library rather than a static: `PresentationArchitectureTests.PresentationAssembly_HasNoStaticFieldOfItsOwn`
forbids a static field in a presentation assembly, and a method group converted per fill would allocate.

**Notes for review, with reasons.** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `TextNumber`,
`NumberText`, `TextLibrary.FormatNumbersOf`, `TextLibrary.FormatsNumbersItself` and `TextValue`'s two `Of`
methods are the engine's API, since a game's code fills a text with a number and registers how its language
writes one; `TextValue.Value` became `TextValue.Text` with `Number` beside it, which is the same change.
`tests/Economicon.UI.Tests/Economicon.UI.Tests.csproj` gained `PredefinedCulturesOnly=false`:
`WhileTheCultureIs.WhereNumbersReadDifferently` makes a named culture, which `InvariantGlobalization`
forbids without it, and the four other test projects that use it already ask for the same.

**Follow-ups noticed.** (1) A registered writing cannot be taken off again, so a mod that is removed leaves
its writing in use until the host makes a new library; T6 replaces whole sets and should say which side of
that line a registration falls on. (2) `FormatsNumbersItself` takes the library's lock, which is right for
the JSON but means an agent reading it while a load runs waits for the load; harmless today, worth a look if
anything on a frame ever asks. (3) T3's follow-up (2) — a wording that leaves out one of the fallback's
placeholders is not reported — is still open and still belongs to T8 or a follow-up.

## 2026-12-23 — T5: Fonts and icons by ID, drawn through the host's art source

A style now names a picture as well as a font (`icon`, beside `font`, checked to be a `pack:name` by the same
stage), and `ThemeArt.Of(theme, fonts, files, icons, faults)` turns both IDs of every style of a resolved
theme into what a frame draws with: `FontOf(style)` is the number the font's glyphs are asked for by (-1 where
the style names none) and `IconOf(style)` the `ArtTexture` the renderer loaded by that ID (null where it names
none). New in `src/Economicon.UI`: `ThemeArt`, `IconSource` (the delegate a host satisfies with
`IRenderer.LoadTexture`), `ThemeArtJson`, `StyleField.Icon`, `Icon` on `StyleDef`, `PackStyle` and
`ResolvedStyle`, and `FontLibrary.TryNumber` (internal). `PackArt.PathOf` became public so the UI checks a
picture is in the packs at the one path the texture loader derives from an ID, rather than writing that path a
second time. The committed pack now carries the font and the picture its plain table style names
(`fonts/testpack.themes/body.ttf`, `art/testpack.themes/icon.png`).

A style naming a font nothing registered is `missing-reference`, and one naming a picture no pack holds is
the lookup's own kind (`file-not-in-pack`), each with the pack, file and line of the style def that named it
and the ID in `Ids`. A faulted style keeps no font and no icon, so the theme resolves whole and the caller
decides what to do with the faults, as `ThemeLibrary.Load` already leaves it.

### Decision: how an icon ID that no pack holds becomes an error naming pack, file and line (T5, 2026-12-23)
**Options:** (a) look the picture up in the load's packs first and ask the renderer only for one that is
there; (b) ask the renderer for every icon and report what it failed with.
**Sources:** the repo, opened in this session. `IRenderer.LoadTexture`
(src/Economicon.Render/IRenderer.cs:111) hands back a handle at once and reads the file on the renderer's own
loading thread; `ArtTexture.Failure` (src/Economicon.Render/ArtTexture.cs:37) is written by that thread, so
(b) has nothing to report at the moment of the load and nothing a content fault could carry: the file's
refusal reaches `PackArt.Refused` (PackArt.cs:45) with the pack and file, but never the line of the style
that named the ID, and `tests/Economicon.Render.Tests/TextureLoadTests.cs:220` shows what (b) comes to - a
texture left failed, the frames going on drawing and a line in the log. (a) uses the same `ContentLookup.Find`
every pack file goes through, which is how a font from a pack is already refused
(src/Economicon.UI/FontLibrary.Packs.cs:50-57).
**Chosen:** (a). It is the only one that can name the pack, the file and the line a modder has to open, and
it keeps a wrong name a fault of the load rather than a blank corner of the screen. The cost is one layered
lookup per icon at theme-change time, which is the same lookup the renderer does a moment later.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 164.2s` (build ok, tests (fast) ok with the
3s limit unjudged on a PC 36% busy, guard scan ok). 12 new tests. `ThemeArtTests` covers a style naming a
registered font (the number and the face the library read), a style naming a font nothing registered (the
kind, the ID, the pack, the file and the line, and no font left on the style), a style naming no font, a
style naming a picture no pack holds (the same five, and no texture asked for at all), a style naming no
icon, and a style number that is no style of the theme. `ThemeArtAllocationTests` holds `FontOf` and `IconOf`
at 0 bytes over 10,000 measured reads after warm-up. `ThemeArtJsonTests` reads the written JSON back for a
font that resolved, a font that did not, and a style that names neither.
`GameHostTests.ThemedIcon_InAHostGivenItsPacksAsTheArtSource_LoadsByItsIdAndReachesTheGpu` is the acceptance
item for a hosted game: a `GameHost` given `new PackArt(packs.Lookup).Open`, a view that looks the theme's art
up with `frame.Renderer.LoadTexture`, and the icon arriving on the GPU with no failure, read back through
`ThemeArtJson` as well as off the handle. `ThemeLoadTests` gained the icon of the committed pack's table and
a malformed icon ID; `ResolvedThemeJsonTests` gained the icon as a written value and as an empty one.

**What I looked at, not only the tests.** `econ` still has no UI def types in its registry (goal.md, *Missing
on main*, left to `m5-layout-files`), so I printed `ThemeArtJson` for both themes of the committed pack from a
throwaway test in a real host (since removed). The plain theme: style 0 and the column with no font and no
icon; the table with font `testpack.themes:body` as number 0 and icon `testpack.themes:icon` `"ready":true`,
`"failure":null`; the header class with the same two, which is the class taking them from the kind's own
style. The dark theme, which sets neither, came out with the same font and icon under both table styles -
the theme built on another reaching through to the picture beneath it. No faults in either.

**Routine choices, one line each.** Chose a delegate (`IconSource`) over taking `IRenderer`: it is the one
seam the lookup needs, the code-quality rule names a delegate for exactly that, and a presentation assembly
then does not take a renderer to resolve a theme. Chose two parallel arrays with `FontOf`/`IconOf` over a
`StyleArt` value per style: a struct of the two would have a default whose font is 0, which is a real font,
and the two accessors read like `ResolvedTheme`'s own. Chose to put `StyleField.Icon` last in the enum rather
than beside `Font`, so every other field keeps the number it has in the declared API and the file does not
renumber under `m5-widgets` beside it; `ResolvedTheme.FieldCount` now counts from `Icon`. Chose to let a
faulted style keep no font and no icon rather than refusing to build the art at all, which is how a faulted
load already leaves the styles. Chose `ThemeArtJson` beside `ResolvedThemeJson` rather than widening that
writer, because a caller without a renderer has no art to write and the font's own state is already in
`FontLibraryJson`.

**Notes for review, with reasons.** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `ThemeArt`,
`IconSource`, `ThemeArtJson`, `StyleField.Icon` and `Icon` on the three style records are the engine's API,
since a game's host looks a theme's art up and its widgets draw with it. `src/Economicon.Render/PublicAPI.Unshipped.txt`
changed: `PackArt.PathOf` went public so the UI can see a pack holds an icon's picture without writing the
texture loader's path a second time. `tests/Economicon.Host.Tests/Economicon.Host.Tests.csproj` gained the
committed themes pack as content and links `ThemeDefs.cs` and `ThemeModule.cs` from the UI tests, because a
hosted game needs the def types and the pack files to load a theme at all.

**Follow-ups noticed.** (1) The committed themes pack's `body.ttf` is a box font, which only the test reader
reads: a host that calls `FontLibrary.Load` on it leaves the font unreadable. T6 or T7 should add a real
TrueType file to that pack (as `testpack-base-game-fonts` holds `real.ttf` beside `body.ttf`) before anything
draws its text. (2) Two styles naming one icon each ask the icon source for it; the renderer answers with the
same handle both times, so nothing is loaded twice, but the lookup does walk the packs once per style.
(3) A fault names the line the style def starts on and not the line of the `font` or `icon` field itself,
which is T2's follow-up (1) and the same cause: `PackStyle` keeps one place per def.

## 2026-12-23 — T6: Loading a look and a wording off the frame thread, and swapping whole sets

A host now changes the look and the wording of a running game through `PresentationSwitch`: `Begin` hands a
`PresentationLoad` to a thread of its own, which resolves the theme, reads its art and checks the language;
`Advance`, once a frame on the frame thread, warms the glyphs that set will draw and, when they are all in the
atlas, puts the whole set in use with one write. Until then every frame draws the old look and the old
wording, so nothing on screen is ever half of each. New in `src/Economicon.UI`: `PresentationSwitch` (with
`PresentationSwitch.Warming.cs`), `PresentationSet`, `PresentationLoad`, `PresentationContent`, `SwitchState`
and `PresentationSwitchJson`; `GlyphSupply.FrameThread` (internal) so the switch can refuse a thread that
draws no frames.

A load that reported a fault leaves the set in use in use, keeps the faults in `Faults` and leaves the state
`refused`; a load that threw (a theme ID no pack declares, a language no pack declares) is carried to the
frame thread and thrown out of `Advance` once, so the host can try another one rather than throwing out of
every frame from then on. The frames a switch takes, the glyphs it warmed of the glyphs it wanted and the
atlas refills it caused are counted and reported, in `PresentationSwitchJson` and in one log line a switch.

### Decision: how the glyphs of a new look and wording are warmed (T6, 2026-12-23)
**Options:** (a) warm before the swap - ask the supply for every glyph the new set will draw, a bounded share
of the intake per frame, and swap only when they are all there; (b) swap at once and let the text appear over
the frames after it.
**Sources:** the repo, opened in this session. `GlyphSupply.AskedPerFrame` is 1024 and `Ask`
(src/Economicon.UI/GlyphSupply.cs:269-276) drops silently once that many are outstanding, so a warming that
filled the intake would push the glyphs on screen out of it; `RasterizeOne`
(src/Economicon.UI/GlyphSupply.Rasterizing.cs:69-77) empties the whole atlas when a glyph has nowhere to go,
and `StartFrame` (GlyphSupply.cs:138-151) then drops every place the frame thread knew, which is the blanking
the goal's *Risks* section names. `GlyphSupplyRefillTests.Rasterize_TheFramesAfterARefill_...`
(tests/Economicon.UI.Tests/GlyphSupplyRefillTests.cs:74) shows what (b) comes to: the glyphs on screen are
pending for the frames their pixels take to come back.
**Chosen:** (a), which is what goal.md recommends, with two bounds the evidence asks for: a warming frame asks
for at most 256 glyphs (a quarter of the intake, so the frame's own drawing keeps three quarters of it), and
a warming that has not finished in `mostFramesAWarmingTakes` frames goes ahead without the glyphs that are
left, because a set the atlas cannot hold would otherwise keep the old look on screen for good. The cost is
that a switch takes two frames at best rather than one, and that a host has to state the bound.

### Decision: which thread turns a character into a glyph (T6, 2026-12-23)
**Options:** (a) the load's own thread works out the glyph numbers with the list; (b) the frame thread does
it while it warms, and the list holds characters.
**Sources:** the repo, opened in this session. `IFontFace` (src/Economicon.UI/IFontFace.cs:9-14) promises
nothing about two threads on one face at the same time, and `GlyphSupply.Rasterize` is already calling
`MetricsOf` and `Rasterize` on a thread of its own while the frame thread calls `GlyphFor` from
`TextLayout` (src/Economicon.UI/TextLayout.cs:89); `GlyphMeasurements` (GlyphMeasurements.cs:9-16) documents
that it is safe for exactly those two and no more.
**Chosen:** (b). (a) would put a third thread on one face, which nothing promises; (b) uses the thread that
already asks a face for glyph numbers, and the answers are cached after the first warming frame, so a warmed
frame allocates nothing. The cost is a little work on the frame thread per warming frame, measured at 0 bytes
over 2,000 frames.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 278.6s` (build ok, tests (fast) ok with the
3s limit unjudged on a PC 46% busy, guard scan ok). 21 new tests. `PresentationSwitchTests` covers the load
running on a thread that is not the frame's, a frame while the load still runs, the swap putting theme,
art and language in use together with every frame before it still drawing the old set, a load whose theme
names a font nothing registers (refused, with the pack, file and line, and the old wording still in use), the
frames a switch took, a second `Begin` while one is under way, a load that threw reaching the frame thread,
and a switch after one that threw. `PresentationSwitchWarmingTests` covers a warming with room for it leaving
every glyph on screen where it was and causing no refill, a warming the atlas has no room for going ahead at
its bound with a line in the log, a style whose font cannot be read warming nothing and switching all the
same, a set of more than one frame's share spread over frames with the drawn line whole in each, and a switch
to a real TrueType face (Syncopate) over a language of 62 distinct characters on a page too small for them,
which refills the atlas and still leaves the table's own line drawing.
`PresentationSwitchAllocationTests` holds a warming frame and a frame with no switch under way at 0 bytes
over 2,000 measured frames. `PresentationSwitchJsonTests` reads the written report back before any switch,
after one, and after a refused load. `FontLibraryTests.Register_WhileAnotherThreadIsReadingFonts_...` is the
acceptance item for registering a font while a load runs.

**Registering a font while a load runs: safe, and the switch's own path does not do it.** `FontLibrary.Add`
(src/Economicon.UI/FontLibrary.cs:90-111) takes the library's lock and publishes the entries and the count in
one write, and the entries it copies into a longer array are the same `Font` objects
(FontLibrary.cs:337-351), so a `Load()` reading the shorter array still writes the face onto the object the
longer one holds; `Load`'s own read (FontLibrary.cs:192) reads one snapshot, so a font registered after it is simply
read by the next `Load`, and `TryNumber` (FontLibrary.cs:121-127) takes the same lock as `Add`. The new test
registers a fifth font, the one that makes the entries longer, while a held read has the library loading, and
checks all five are read, numbered and still named as they were. The switch's own loading path registers no
font at all: `PresentationContent.Switching` resolves and reads, and `ThemeArt.Of` only asks `TryNumber`.

**What I looked at, not only the tests.** `econ` still has no UI def types in its registry (goal.md, *Missing
on main*, left to `m5-layout-files`), so I printed `PresentationSwitchJson` at every step of two switches from
a throwaway test (since removed), over a scene whose second font is the real Syncopate face. Before anything:
`"state":"settled"`, `"inUse":null`. After `Begin` and before the load was joined: `"state":"loading"`. Once
loaded: `"state":"warming"`, `"glyphsToWarm":3`, the plain theme and English still null in use. After two
frames: `"state":"settled"`, `"framesTaken":2`, `"glyphsWarmed":3`, `"inUse":{"theme":"testpack.themes:plain",
"language":"en","styles":2}`. Switching to the dark theme and the 62-character language: `"glyphsToWarm":62`
while the plain set was still the one in use, then 62 of 62 warmed in two frames, no refills, the atlas at
0.199 of one page with 65 glyphs cached, and the text library reading `yy` and falling back to `en`. A load
of the broken theme left `"state":"refused"` with the dark set still in use and one fault naming the pack,
`defs/themes.json`, line 21 and the font ID. The log lines read: two fonts read, `Switched to theme
testpack.themes:plain and language en after 2 frames, 3 of 3 glyphs warmed, 0 atlas refills`, the same for the
dark theme, and `A look and wording were refused: the load reported 1 faults`.

**Routine choices, one line each.** Chose a `PresentationLoad` delegate the switch runs over giving the switch
the content libraries itself: `ContentLookup` and `IconSource` go stale when the packs change, and a switch
that held them would have to be rebuilt with them. Chose `PresentationContent` beside it so the resolve, the
art lookup and the language check are written once rather than at every host's call site. Chose to drop
`TextLibrary` from `PresentationContent` after the language check moved into the switch: the switch is where a
language that no pack declares has to be caught, because `TextLibrary.Choose` throws and a throw at the swap
would leave the switch half done with no way to start another. Chose `PresentationSet` as a sealed class over
a record: nothing compares two of them, and a record's equality would be six more lines of declared API.
Chose to count a frame while the load still runs, so `FramesTaken` is the frames a switch took from `Begin`
and not just the warming. Chose to let a wording's placeholder names be warmed with its own characters rather
than parse the wording a second time. Chose to warm the characters of the default language beside the chosen
one, since a text the new language leaves out is drawn in the default language's words. Chose to warm only a
style that names both a font and a size: a style with one of the two draws its text at a widget's own default,
which only a widget knows. Chose to throw what the load threw once and forget it, so a wrong theme ID does not
throw out of every frame from then on. Chose `Action<Action> inTheBackground` with `Task.Run` as the default,
as `ReloadPreparation` (src/Economicon.HotReload/ReloadPreparation.cs:83) already does, so a test waits on a
thread of its own.

**Notes for review, with reasons.** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `PresentationSwitch`,
`PresentationSet`, `PresentationLoad`, `PresentationContent`, `SwitchState` and `PresentationSwitchJson` are
the engine's API, since a game's host switches its look and wording and an agent reads what the switch cost.

**Follow-ups noticed.** (1) A `Begin` while a switch is under way throws; a game whose player clicks through a
theme list would rather the later choice replaced the pending one. T9 should say which it wants. (2) The scale
is taken at `Begin`; a player who changes the interface scale while a switch warms gets glyphs warmed at the
old size, which the frames after the swap fill in at the new one. (3) A switch is bounded in frames, not in
what the atlas can hold: a set larger than the atlas goes ahead at the bound every time, which the owner would
see as text that takes a moment to appear. A host wanting better would size the atlas for its largest theme
and language. (4) T5's follow-up (1), a real TrueType file in the committed themes pack, is still open; the
switching tests read Syncopate from the CLI's font folder instead, which the test project already copies.
(5) `PresentationSwitch` is not yet reachable from `econ`, for the same reason as T3 and T5: the CLI registers
no UI def types.

## 2026-12-23 — Merged `main`, and the wait on the widgets is cleared

`origin/main` now carries `m5-widgets` ("docs: finish m5-widgets"), so T7 and T9 are no longer blocked; T8
still waits on `m5-data-binding`, which is not on `main` (the only binding files there are input and def
bindings). The merge took two conflicts, both resolved as goal.md's *Shared at the same time* says: both
sides of `src/Economicon.UI/PublicAPI.Unshipped.txt` and of
`tests/Economicon.Host.Tests/Economicon.Host.Tests.csproj` were kept, and one declared line was dropped,
`WidgetTree.WriteDrawList(UiDrawList, TableTints)`, because `m5-widgets` replaced it with
`WriteDrawList(UiDrawList, WidgetLooks)` and the analyzer refuses a line with no member behind it.
`WidgetKinds.cs` is gone from `main`, with its IDs moved into `WidgetTree`, which is where this goal's tests
already read `WidgetTree.Table` from, so nothing here had to change.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` after the merge: `GREEN in 128.1s`. The "Notes for
review" list is longer from here on: the merge brought in `m5-widgets`'s own notes (the CI workflow, the
sample reference pictures and provenance, and the declared API of Content, Host, Platform, Render and
TestMod.Presentation). Those are that goal's and were green on its own pull request.

## 2026-12-23 — T7: every widget, the table and a mod's own kind drawn from the theme

**What changed.** A widget now carries a style. `WidgetTree.Add` resolves the style number of a widget's kind
and style class when the widget is added, `Restyle(ResolvedTheme)` re-resolves every widget and lays the whole
screen out again, and `StyleOf(widget)` hands a drawing a `ref readonly ResolvedStyle`, which is an array read
and nothing more (`src/Economicon.UI/WidgetTree.Styling.cs`). Every kind reads its colours, sizes and spacing
from there: text (foreground, font size), button (surface, hovered, pressed as the accent, disabled surface
and ink, padding, font size), checkbox (box, tick, label, box size, gap), list (background, row, picked row,
ink, wheel step), tabs (strip, header, chosen header, ink), tooltip (background, ink, delay), the table (rows,
cells, ink, picked row, and its header strip from the `header` style class) and containers (gap, padding,
alignments, where the screen's author asked for none). The mod's warmth bar reads its track, fill and number
the same way, by its own registered type ID.

The looks records a caller used to hand in every frame are gone: `WidgetLooks`, `ListTints`, `TabTints`,
`CheckboxLooks` and `TooltipLooks` are deleted, `WidgetType.WriteDrawList` and `WidgetTree.WriteDrawList` lost
their `looks` parameter, `ReportPointer` lost it too, and `TableTints` is now internal plumbing between
`TableType` and `TableWidget`. Where a theme styles nothing, a widget falls back to `NeutralLook`, a new
public class holding exactly the values `WidgetLooks.Neutral` held, so the committed pictures do not churn.
The style set grew by five fields a widget needs and a theme had no way to say: `hoveredSurface`,
`disabledSurface`, `disabledForeground`, `wheelStep` and `delay` (`StyleField`, numbered after `Icon`).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 125.2s`. `dotnet test
tests/Economicon.UI.Rendering.Tests`: 30 passed, including the new
`Draw_TheSameScreenInTwoNeutralThemes_WritesAPictureOfEachAndTheyDiffer`, which writes
`work/m5-themes-text/pictures/widgets-pale-theme.png` and `widgets-deep-theme.png`. `dotnet test
tests/TestMod.Presentation.Tests`: 22 passed, including
`WriteDrawList_ABarAThemeStylesByItsTypeId_PaintsItInThatStylesColours` (acceptance 2) and the ledger, which
now takes a theme through `FloorLedger.Restyle` instead of handing tints in per frame. `dotnet test
tests/Economicon.UI.Tests --filter Allocation`: 26 passed, 0 bytes over 2,000 measured frames, with the tabs,
tooltip, list, checkbox and table fixtures now running under a theme, so the measurement covers styling
(acceptance 4). New fixtures `WidgetStylingTests` (10) and `TableStylingTests` (6) cover resolution, restyling
and the table's own tints.

**Looked at it.** Opened both theme pictures and read them: every widget, the mod's own bar included, takes
the theme's colours, and nothing on the screen keeps a colour of its own. `econ compare-pictures
work/m5-themes-text/pictures/widgets-pale-theme.png work/m5-themes-text/pictures/widgets-deep-theme.png
--json` answers `"pixelsDiffering":93148` of 288,000 and `"verdict":"PixelsDiffer"`, which is the CLI check the
owner's step "edit a colour and see the picture change" rests on. A resolved theme is still not reachable from
`econ` itself: the CLI registers no UI def types (T3 and T5 noted the same; T9 wires it).

**Decisions.** Three are written up as assumptions A8, A9 and A10 in questions.md: interaction states as
fields of one style rather than style classes a widget switches between; a style's font size is taken per
widget while the font stays one per drawn screen, because a draw list's glyph run carries no font number
(A9 is flagged for owner review); and a container takes its style's spacing only where the layout it was
built with asked for none. Beside those: chose a style class for a composite's part (the table's header strip
uses `header`, which the committed test pack already had) over a field per part, so a mod can style a part
without a new engine field. Chose to keep `NeutralLook` public, because a host drawing a screen no theme
styles has to know what the engine draws it in.

**Notes for review, with reasons.** (1) Two tests renamed:
`WriteDrawList_AButtonNothingTouches_PaintsItsFaceAndItsLabelInsideThePadding` →
`...PaintsItsStylesSurfaceAndLabelInsideItsPadding` and
`WriteDrawList_TextInABox_WritesOneRunAtItsBoxInTheLooksTextColour` →
`...InItsStylesForeground`: both assert the same drawing, now against the style instead of the looks the test
passed in; neither lost an assertion. (2) `src/Economicon.UI/PublicAPI.Unshipped.txt`: the looks records and
`TableTints` are off the public API and `NeutralLook`, `MillisecondsDef`, the five new style fields,
`WidgetTree.Restyle`/`Theme`/`StyleOf`/`StyleNumberOf`/`StyleClassOf` and the two `WriteDrawList` signatures
are on it. (3) `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: `FloorLedger.Tints` is gone and
`FloorLedger.Restyle` is there in its place. (4) `src/Economicon.Content/PublicAPI.Unshipped.txt` and
`src/Economicon.Render/PublicAPI.Unshipped.txt` were changed by earlier tasks of this goal, not by T7.
(5) Two `.csproj` files, `tests/Economicon.UI.Rendering.Tests` and `tests/TestMod.Presentation.Tests`, link the
theme test helpers and reference `Economicon.Sim`, so a picture and a mod test build their themes through the
same loading path the widget tests use.

**Follow-ups noticed.** (1) A button still wraps its label at its content box rather than at a width the
style sets; nothing in the repo asks a style for a wrap width yet. (2) `TableTextAllocationTests` measures
`TableWidget.WriteDrawList` directly and still builds its own tints, which is the widget's own surface, not a
styled screen. (3) The engine ships one accent, used as the pressed fill for a button and a checkbox; a theme
that wants a pressed colour apart from its accent has no field for it. (4) The two theme pictures are written
by a test, not by a CLI verb, so the owner's "edit a colour and see it change" step runs a test command until
T9 gives `econ` a screen.

## 2026-12-23 — Orchestrator: data binding is merged in, T8 onwards is workable
`goal/m5-data-binding` passed its review and is merged into this branch. Both sides of every conflict are kept; the
bind-load scene, its host test and the bound-values allocation test no longer hand looks to the tree, as this goal's
other scenes already do not. Any wait on `m5-data-binding` is cleared. **Do not wait for online runs in a session**;
the plan's text is fixed (only `passes` and `blocked_by` change, added tasks go at the end of the list).

**Notes for review.** `TableWidget.Styling.cs` is new: the merge took `TableWidget.cs` over the 400-line limit, so what a
theme sets on a table moved to its own part unchanged.

## 2026-12-23 — T8: widgets say their texts by ID, and a view model fills the placeholders

**What changed.** A widget now names its text rather than holding it. `BoundValues.Says(widget, texts, id)`
resolves the ID to the number the library reads it by and fills the widget with the wording of the language in
use; `Fills(widget, name, reader)` has a `{name}` of that wording filled from the bound property of the same
name, through `IBoundView.TryPropertyNamed` and nothing else (acceptance 2), with the kind the property holds
checked against the reader's. `Refresh` fills a said text again only when a value it holds was published, and
`Reword` fills every one of them again, for a language or a pack that replaced the wordings. The two readers a
view model generates for numbers had no delegate yet, so `BoundWhole` and `BoundFixedPoint` join `BoundText`;
a number is written by the `NumberText` of the language in use, as T4 built it. Since the widgets of every
other kind hold a `TextWidget` as their label, a button, a check box and a tooltip say their text by ID with
no code of their own.

`TextWidget` keeps its text as characters in a buffer of its own instead of a string, and `Say(span)` copies a
filled wording in and answers whether it differed. That is what keeps the frame path free of allocation: a
filled text never becomes a string, and `Text` builds one only when something reads it back (a test, a report).
The buffer doubles when it has to grow, so text that lengthens settles at a size rather than taking a buffer
per character.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 137.5s`, with no note this change added.
`dotnet test tests/Economicon.UI.Tests --filter SaidText`: 18 passed. The new fixtures are `SaidTextTests`
(16), which covers saying a text by ID, a text no pack words showing its own ID, a slot nothing fills showing
its braces, a wording longer than the buffer being cut and counted, filling from a text, a whole-number and a
fixed-point property, both refusals, and rewording after the language changed; and `SaidTextAllocationTests`
(2), which measures 2,000 frames of a filled number changing every frame with the tree's layout inside the
measured frame: 0 bytes, 1 widget written into per frame (acceptance 4), and 0 bytes with nothing published.
Acceptance 1 is `LayOut_EveryWidgetSayingItsTextInALongLanguage_KeepsItsBoxAndWrapsInsideIt`: a label, a
button and a check box, reread in a language whose wordings are five times longer, keep the boxes the layout
gave them and wrap inside their width. Acceptance 3 is `Refresh_OneOfTwoSaidTextsWhoseFilledValueMoved_...`
for the count, with `Refresh_AValueOneOfTwoSaidTextsFills_ReadsNothingForTheOtherText` beside it: the count
alone cannot see a frame that fills every text again, because a text filled to the same characters is not
written into, so the second test counts the reads through the bound reader. Checked against a mutant: making
every text count as published fails that test alone, and the count test passes.

**Looked at it.** Ran a screen through the laid-out-text JSON (`LaidOutTextJson`) in both languages. In
English the label says `At Rimehold.` and the button `Warmth 12.`, both filled from the view model; the label
is one line, 24 pixels wide in a 40-pixel box. After `Choose("zz")` and `Reword`, 2 widgets were reworded, the
label says `The place these readings were taken at is called Rimehold, in the north` and the button
`The warmth every one of those stations reported is 12 degrees` — the same values filled into the other
language's wording — and the label's box is still 40 by 20 while its text is 5 lines and 40 pixels tall, so it
wrapped inside the box and whatever passes the box is clipped by the area it is drawn in. A said text is still
not reachable from `econ` itself, for the reason T3, T5 and T7 noted: the CLI registers no UI def types, so no
scene can load a wording yet. T9 wires it.

**Decisions.** Three are written up as assumptions A11, A12 and A13 in questions.md: a placeholder names the
value the screen publishes rather than mapping slot names to properties (flagged for owner review, since a
modder writes those names); 512 characters per said text, with a longer wording cut and counted; and a screen
being told its wordings changed by calling `Reword` rather than its bindings noticing. Beside those: chose to
put the said texts on `BoundValues` over a class of their own, because resolving a placeholder's name needs
the view model's type and that is where the lookup already is; chose a delegate per placeholder, made at
setup, over three nullable readers per slot, so filling reads a value without a switch over kinds.

**Notes for review, with reasons.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: `BoundWhole`,
`BoundFixedPoint`, `BoundValues.Says`, the three `BoundValues.Fills` overloads and `BoundValues.Reword` are
the engine's API, since a game's screen is what names a text by ID and fills it. The four other notes the
scan lists are from earlier tasks of this goal and from the merge.

**Follow-ups noticed.** (1) Nothing checks a placeholder's name against the wording: a screen that fills
`{Palce}` fills nothing and the wording shows `{Place}` on screen. A check would need the library to answer
which slots a wording has, in the default language, which is where every language's slots are declared.
(2) A tab's headers and a table's column headers hold their labels privately, so only a screen's own text,
button, check box and tooltip can name a text by ID; a screen fills those headers as strings at setup instead.
(3) `Says` twice on one widget makes two said texts of it, and the first takes the placeholders; nothing
refuses it. (4) The number of texts a frame filled again is answered by `Refresh` and `Reword` and reported
nowhere, because no scene says a text yet; T9 should report it where it reports the widgets it laid out.

## 2026-12-23 — T9: switching a running host, and a data mod that restyles and rewords

**What changed.** A hosted screen now takes a whole new look and wording between two frames, and a pack with
no code in it can change either. `PresentationContent.RegisterTheFontsTheStylesName` reads every font the
loaded styles name out of the packs and registers it, which is the piece that was missing for a data mod: a
mod that patches a style's font to a font of its own now draws in it, where before a host had to name each
font itself and a modder could change colours and never the writing. `testmods/packs/testpack-themes-mod` is
that mod: no code, one patch over the base pack's table style (its cell fill and its font) and one over the
wording of its English text, with the font file it points at shipped beside them. The engine's four look and
wording def types reach `econ` through a new `PresentationDefsModule` in the binary's own catalog, so every
verb that reads content knows a theme, a style, a language and a text without a game naming them (this is
what T3, T5, T7 and T8 each noted as left to this task).

What a game writes to switch is two calls in the frame it notices a new set: `WidgetTree.Restyle` and
`BoundValues.Reword`, both before that frame draws anything. The switch itself publishes the set with one
write between frames (T6), so a frame draws the whole old set or the whole new one.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 195.1s`, no note this change added.
`pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 1,447.4s` (build 218.9s, tests 1,197.2s, guard
31.0s). `tradegame-game` builds against this worktree unchanged: `dotnet build TradeGame.Game.slnx -c Debug
-p:EngineRoot=<this worktree>` → `Build succeeded. 0 Warning(s) 0 Error(s)` in 53.4s, with
`git status --porcelain` empty in that repo before and after.

Acceptance by test: (1) `Switch_AHostedScreenWithATable_ChangesEveryWidgetInOneFrameAndNoneBefore` in
`GameHostTests.ThemeSwitch` — a hosted screen of a label, a button and a table switches theme and language,
every frame of the switch before the last draws the old theme and the old wording, and the one after it has
the new theme, both new wordings and a different picture; `Switch_WhileTheScreenIsDrawn_WarmsEveryGlyphOf
TheNewSetWithoutRefillingTheAtlas` has every glyph warmed and no atlas refill. (2) `ThemeModPackTests` (7)
reads the mod's colour, font and wording back off the committed packs, and
`ThemeModPictureTests.Draw_TheCommittedPacksWithAndWithoutTheDataMod_WritesAPictureOfEachAndTheyDiffer`
proves the pixels: the mod's cell fill is in its own picture and in no other. (3) the same fixture's
`Load_TheBasePackAlone_...` pair is the base colour, font and wording again. (4)
`ThemeLoadTests.Load_TwoModsPatchingDifferentFieldsOfOneStyle_TakesBoth` and
`..._TakesTheOneLaterInLoadOrder`, both over a three-pack load whose order the packs' own dependencies fix.
(5) below.

**Ten thousand wordings.** `TextLoadScaleTests.Load_TenThousandGeneratedWordings_HoldsThemAllAndSaysWhatIt
Cost` (`[Category("Slow")]`) writes a pack of one language and 10,000 generated wordings, every tenth with a
placeholder, loads it through the same pack path a game uses and reads the last one and one with a slot back.
On the owner's PC, while it was in use: **Release 490 ms and 7.7 MB held, 810 bytes a wording; Debug 497 ms
and 10.9 MB, 1,147 bytes a wording.** The test asserts only that all 10,000 are there and read back; the
numbers are reported, not judged, because a timing on a PC that is also being played on judges nothing
(goal.md, *Held*).

**Looked at it.** `econ content def --id testpack.themes:plain-table <base> <mod> --json` prints the style
with `"surface":"#4b6b32"` and `"font":"testpack.themes-mod:display"`, each naming `testpack.themes-mod`,
`defs/themes.json` and the line in the mod it came from, with the fields the mod did not touch still naming
the base pack: that is a modder's whole patch, readable with no game. `econ content def --id
testpack.themes:plain-line.en` prints the wording the mod replaced. `econ content validate <base> <mod>
--json` is `"ok":true` with 14 engine defs and no error, and `econ content ids` lists all 14 by ID. Opened
the three pictures the picture test writes: `themes-base-pack.png` (white cell fills, the narrow box font),
`themes-base-pack-second-language.png` (the same look, the longer line), `themes-with-the-mod.png` (the
mod's green cell fills and its wider font). The two theme pictures T7 wrote are unchanged.

**Decisions.** Two are written up as assumptions A14 and A15 in questions.md: the fonts a look needs are
read from the styles that name them, and the engine's look and wording def types travel with the `econ`
binary rather than beside the engine's other def types, which are in a simulation assembly. Beside those:
chose to let the host switch test write its own pack rather than extend the committed one, because the
committed pack styles two widget kinds and the tests that read it count its styles; a pack a test writes is
loaded through the same path. Chose a patch over the text def's `value` for "replaces one text" over a
`replace` operation, because a patch is what leaves the language and the text ID the screen says it by alone.

**Notes for review, with reasons.** (1) `src/Economicon.UI/PublicAPI.Unshipped.txt`:
`PresentationContent.RegisterTheFontsTheStylesName` is the engine's API, because a host is what reads a
look's fonts out of its packs. (2) `tests/Economicon.Host.Tests/*.csproj` links the two pack-writing test
helpers, and `tests/Economicon.Cli.Tests/*.csproj` copies the two committed look packs beside the tests, so
a hosted switch and the content verb read packs the way every other test does. (3)
`tests/Economicon.Quality.Tests/TestPackNamesTests.cs` and `CommittedPackTests.cs` gain the new pack's folder
name, its pack ID and its place in the committed load order: both files are the list of what is committed,
and a pack added later belongs in them. The four other notes the scan lists are from earlier tasks of this
goal.

**Follow-ups noticed.** (1) A resolved theme and the loaded wordings have JSON writers
(`ResolvedThemeJson`, `LoadedTextsJson`, `ThemeArtJson`, `PresentationSwitchJson`) that no `econ` verb calls:
the CLI can read the defs a pack wrote but not what they resolve to. A verb for it belongs with the switch
scene T10 holds. (2) `RegisterTheFontsTheStylesName` registers fonts for every theme the load declares, not
only the one in use, so a game with ten themes reads ten fonts at load; nothing in the repo has enough themes
for that to matter. (3) The host switch test counts the frames a switch takes but asserts no time, which is
the held measurement T10 carries.

## Orchestrator note (2026-12-23): T11, the keyboard goal is on main
`m5-keyboard-text-entry` merged first (7b8f06f3), so this goal takes its version and adapts: its goal.md, *Shared at the
same time*, says whoever merges second "gives the fields and the focus mark their styles". A *Done when* item needs it
(every widget draws from its resolved style), so it is T11, at the end of the list.
A trial merge conflicts in 11 files. What each needs:
- `WidgetLooks.cs`: deleted here, extended there with `TextField` (`TextFieldLooks`), `FocusMark` and `FocusMarkThickness`.
  Those three are what need style fields; their neutral values belong in the neutral theme and `NeutralLook`.
- `WidgetTree.Drawing.cs`: keep `WriteTheFocusMark` before what is drawn over everything, read from the theme.
- `WidgetsLoad.cs`: main moved the panels into their own type (`_panels`); keep that and drop the looks. Check whether the
  buffer counts this branch keeps there have moved with it.
- The host tests read their points inside the focus mark now; keep main's points with this branch's colours.
- Public API lists: keep both, then remove repeated lines. Pack name and order lists: both, in ordinal order.
`m5-charts` is in final review and merges soon: if it reaches main first, its charts take their colours from the theme too
if they name any looks. **Do not wait for online runs in a session.** The plan's text is fixed.

## 2026-12-23 — T11: main merged in, and the fields and the focus mark styled

**What changed.** `origin/main` (7b8f06f3, which carries m5-keyboard-text-entry) is merged in, and the two
things that goal left holding colours of their own now take them from the theme. `WidgetLooks` and
`TextFieldLooks` are gone: nothing in `src`, `tests` or `testmods` names either, and neither
`WidgetTree.WriteDrawList` nor `WidgetType.WriteDrawList` nor `WidgetType.TakeThePointer` is handed a look any
more. A text field and a number field read the resolved style of their own kind for every colour, size and
time they are drawn and timed by, and the mark round the widget holding the keyboard reads a slot of its own.

Four style fields are new, numbered after the fields that were there so none of them moved: `refusedSurface`
(the face of a field holding a number its range refuses), `caret`, `composition` and `thickness`. The
existing `delay` is now also a field's double-click time. The mark is styled under `engine:focus-mark`, which
is no widget kind: a pack names it in a style def's `widget` field exactly as it names a button, the screen
resolves it once per theme change, and a thickness of nothing draws no mark at all. What an input method is
still composing is now drawn, as a line under exactly those characters in the theme's `composition` colour;
before this it was shown only as ordinary text in the field.

**Conflicts, and what each took.** Eleven files. `WidgetLooks.cs` deleted. `WidgetTree.Drawing.cs`: main's
`WriteTheFocusMark`, reading the theme. `WidgetsLoad.cs`: main's panels type, whose own constants already
carry the buffer counts this branch kept beside them, so that block went rather than being kept twice. The
host and picture tests: main's points, which are read inside the mark, with this branch's neutral colours.
The declared API lists and the pack name and order lists: both sides, with the lines for the five look
records this branch had deleted removed again.

Two silent mis-merges the compiler caught: `WidgetTree.Pointer.cs` auto-merged into a call passing a `looks`
that no longer existed, and `NumberRange.cs` called `NumberText`, which inside the interface assembly now
means this goal's formatting delegate rather than Core's reader (A18).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 220.0s`, with no note this change added
beyond the four below. Acceptance by test:
(1) `grep` over `src`, `tests` and `testmods` finds neither name; the merge commit is ee6ad6b7.
(2) `TextFieldWidgetTests` (13) and `NumberFieldWidgetTests` (9) now drive both kinds from a theme written as
a pack: `WriteDrawList_AFieldShowingText_PaintsItsFaceAndThenTheText`,
`..._PaintsACaretWhereTheCaretStands`, `..._PaintsTheSelectionUnderThoseCharacters` and
`WriteDrawList_AFieldAnInputMethodIsComposingIn_MarksTheComposedCharactersUnderTheText` each read a colour
the theme set and no neutral one, and `NumberFieldWidgetTests` reads the refused face back the same way.
(3) `FocusMarkTests.WriteDrawList_AThemeThatStylesTheFocusMark_DrawsItInThatColourAndThickness` and
`..._AThemeThatGivesTheMarkNoThickness_PutsNoMarkInTheList`; the mod's own patch is
`ThemeModPackTests.Load_TheDataModBesideTheBasePack_PatchesTheColourAndTheThicknessOfTheFocusMark`, with
`Load_TheBasePackAlone_IsTheBaseFocusMarkAgain` for the pack without it.
(4) `TextFieldWidgetTests.Restyle_AThemeSwitchedWhileAFieldHoldsTheKeyboard_KeepsWhatWasTypedAndDrawsItInTheNewLook`.
(5) the keyboard goal's own picture tests pass against their committed files unchanged
(`TextFieldPictureTests`, `NumberFieldPictureTests`, `FocusPictureTests`, `WidgetPictureTests`,
`ThemeModPictureTests`: 6 passed), because the neutral values this branch reads are the ones that goal's look
held; and `TextFieldAllocationTests.RunFrame_TypingAndMovingTheKeyboardUnderATheme_AllocatesNothing` types,
deletes and moves the keyboard every frame under a theme that styles both fields and the mark, and allocates
0 bytes over 1,000 measured frames after 20 warm-up frames.

The three tests written for new behaviour were each checked against a revert: with the style read in
`WriteTheFocusMark` and the composing quad in `TextFieldType` put back to the neutral value, all three fail
and the rest of the fixture passes. The merge and the styling landed in one commit because the tree cannot
compile with `WidgetLooks` half gone; the tests for what the styling added are the commit after it.

**Looked at it.** `econ content def --id testpack.themes:plain-focus-mark <base> <mod> --json` prints
`"accent":"#e08a2b"` and `"thickness.pixels":"4"`, each naming `testpack.themes-mod`, `defs/themes.json` and
the line in the mod, with the theme and the widget still naming the base pack: a modder's whole patch of the
mark, readable with no game. The same verb over the base pack alone prints `#3b6ea5` and 2.
`econ content validate <base> <mod> --json` is `"ok":true` with 15 engine defs and no error. Opened
`text-field-with-a-selection.png` and `refused-number.png`, which the keyboard goal's picture tests write:
the selection behind the two words, the caret, the dark red face of the refused number and the pale blue mark
round the field are all drawn from the neutral theme and are the same pixels as before the merge.

**Decisions.** Three are written up as assumptions A16, A17 and A18 in questions.md: the focus mark is styled
by a slot of its own rather than by a theme field or a class on every kind (flagged for owner review, since a
pack that styles it would have to be rewritten if this changed); four new style fields with the double-click
time on the existing delay; and Core's number reader qualified where this assembly has a `NumberText` of its
own. Beside those: chose one `thickness` for a field's caret and its composition line over a field each,
because both are the same line weight of the same widget and a theme that wants a thicker caret wants a
thicker mark under the composition too. Chose the composition's own colour over drawing its characters in
another ink, because an underline is one quad where a second ink would split the glyph run in three.

**Notes for review, with reasons.** (1) `src/Economicon.UI/PublicAPI.Unshipped.txt`: the four style fields on
`StyleField`, `StyleDef`, `PackStyle` and `ResolvedStyle`, the seven new `NeutralLook` values,
`WidgetTree.FocusMark`, `EditableText.ComposingFrom` and `WidgetType.TakeThePointer` without its look, against
the whole of `WidgetLooks` and `TextFieldLooks` removed: a theme is what styles a field, so the values a
style sets and the slot the mark is read by are the engine's API. (2) `test removed or renamed:
FocusMark_TheLooksTheEngineDrawsBy_IsAMarkOfSomeThickness` is that test renamed to
`FocusMark_TheNeutralLookTheEngineDrawsBy_...`, because the look it reads is now `NeutralLook` and not a
record a caller passes. (3) `src/Economicon.Content/PublicAPI.Unshipped.txt` and
`src/Economicon.Render/PublicAPI.Unshipped.txt` changed: both are main's, taken by the merge.
(4) `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` gains main's order slip beside this branch's
`FloorLedger.Restyle`. The two other renamed-test notes are from earlier tasks of this goal.
`WidgetTree.cs` came out of the merge at 402 lines against a 400-line limit, so the three pointer-state
readers moved to `WidgetTree.Pointer.cs`, whose subject they are, and `FocusMark` went to
`WidgetTree.Styling.cs` beside the style it is resolved into.

**Follow-ups noticed.** (1) A style naming a widget kind nothing registers is not an error: the loader only
parses the ID, so `engine:focus-marc` styles nothing and says nothing. The same was already true of every
widget kind, and a load can legitimately run without the code that registers one, but a verb that listed the
styles no kind of this run reads would catch a modder's typo. (2) `engine:focus-mark` is a slot the engine
reads and no tree holds, so `econ` has no way to say which slots a theme is expected to style; that list
belongs with the resolved-theme verb follow-up T9 left. (3) The composition line and the caret share one
thickness, so a theme cannot make one thicker than the other; nothing has asked to.
(4) `DrawnTableLoadTests.RunTick_FrameAfterFrameOverSortsAndScrolls_AllocatesNothing` failed once at the end
of this task with 24 bytes on the upload and glyph threads, and passed in the two whole checks round it and in
six runs of its own fixture since. Nothing this task changed reaches those threads: the scene and the load
behind it are untouched by the merge, nothing in them takes the keyboard, so the mark is never drawn there,
and the bytes were counted on threads the frame does not run on. The fixture warms up for 2 frames and
measures 8, which is thin for a glyph thread that may still be rasterizing, and this PC was 27% busy; a
scene whose warm-up is counted in frames rather than in quiet frames (as `WidgetsLoad` fills its atlas) would
not depend on that. Left as a follow-up rather than a task: the budget is not loosened and the test is not
touched.

## Orchestrator note (2026-12-23): final review next, without waiting online
T10 stays open as goal.md allows: list it in the summary with its command and budget. In the finish: the local full gate,
the adversary, `summary.md`, push and stop. **Do not wait for an online run**; the orchestrator opens the pull request,
reads its result and merges. The Mac runs only at night (owner, 2026-12-23), so its absence is no gap.

## Adversary round 1 (2026-12-23), on 80937ab0: FIX FIRST
Two blocking findings, both in `src/Economicon.UI/PresentationSwitch.cs`, both with a probe the adversary
ran on this head. They become T12 and T13. Its own full gate was green (1,216.3s) and it checked every
"Notes for review" line: the three renamed tests have replacements that assert strictly more, and the four
`PublicAPI.Unshipped.txt` changes are the `WidgetLooks`/`*Tints`/`*Looks` removals plus the new theme, text
and switch API, each with a reason recorded here. No note hides a failure.

**F1 → T12 (bug).** `Advance` counts the frames drawn *while the off-thread load is still running* against
`_mostFramesAWarmingTakes`, so a load slower than that bound reaches the first `Warming` frame with the
budget already spent and calls `PutTheNewSetInUse(ready: false)`: the new look is published with none of
its glyphs warmed and its text missing for the frames after. That is *Done when* 6 ("shows old values until
everything is ready, and then changes every widget in one frame with no mixed picture") and the owner's
"without a stutter", and it contradicts A7, which promises the bound only bites for a look needing more
letters than fit. Reachable: the adversary measured `ThemeLibrary.Resolve` at 440 ms for 6,400 styles
(63 frames at 144 fps, past the 60-frame bound the hosted switch test itself uses) before any file reading.
No test drives frames during the load, so nothing caught it.

**F2 → T13 (bug).** `Begin` resets `_faults`, `_loaded`, `_toWarm` and the counters but not `_failure`, so a
load that threw (a theme or language ID no pack declares) is re-thrown out of the *first frame of the next
switch*. The ordinary host loop reaches it: frame N begins the bad switch, the background thread stores the
failure, frame N+1 sees `Refused`, begins a good switch, and that frame's `Advance` throws naming the theme
the game is no longer switching to. Nothing catches it, so it leaves the frame callback. The existing
`Begin_AfterALoadThatThrew_StartsOverAndSwitches` only covers the case where a frame consumed the throw
first.

**Nothing disagreed with.** Both findings reproduce as described.

**Follow-ups from round 1, not tasks** (none is reached by a *Done when* item or by the goal's own use):
(1) `ThemeLibrary.Resolve` is quadratic in the number of loaded styles (`SlotsOf`'s `slots.Contains` plus
`RecordTheSlot` walking every style per slot): 1.4 ms at 400 styles, 22.9 ms at 1,600, 440 ms at 6,400. It
runs off the frame thread, so no budget breaks; it is what makes F1 reachable, and T12 fixes the bound
rather than the cost. (2) Raising `GlyphsAskedPerWarmingFrame` from 256 to 1<<20 keeps all 1,210 UI tests
green: the per-frame glyph share is not pinned by a test, because the supply's own pixel budget covers the
frame cost. (3) `Premultiplied` truncating instead of rounding to nearest keeps everything green, so the
claim that it premultiplies as the PNG decoder does is untested for a channel where the two differ.
(4) Dropping `chosen == NoLanguage ? theDefault : chosen` in `TextLibrary.Publish` keeps everything green:
"a language a host chose before this load stays chosen" is unprotected, and nothing in the repo reloads
content mid-run yet. (5) `LoadedTextsJson.WriteTexts` is O(n^2) over wordings with no output limit, which at
the 10,000 texts measured here would be slow and large; it belongs with the resolved-theme verb follow-up
T9 left. (6) `ThemeLibrary._loaded` is read and written without `Volatile`, unlike the text library's
equivalent; reference writes are atomic, so the only effect is a possibly stale read on a weak memory model.
(7) Text numbers are rebuilt per content load (`NumberOf` sorts the IDs), so a number a game cached itself
across two loads would read another text; `BoundValues.Reword` re-asks, which covers every path in the repo.

**Noted, not this goal's doing.** `econ bench engine --only engine:table-load` fails its own budget and its
recorded baseline on this PC on *both* this head and the merge base (median ~12-13 us against a 6.5 us
baseline), while the paired comparison of the two is 0.91 (0.81-1.03) with 0 allocated bytes. Something
before this goal, or this machine's state under the agent job's core mask, has drifted from the recorded
baseline. No baseline is re-recorded here (that is the owner's call); it goes to him in the summary.

**CI.** `ci.yml` runs on a pull request, a push to `main`, the nightly schedule or `workflow_dispatch`, and
`gh workflow run` is outside the set agents may use, so no run exists on the branch head. The pull request
the finish opens is what starts it.

## Orchestrator note (2026-12-23): T12, T13, then T14
`m5-charts` passed its review and reaches `main` first, so by goal.md this goal adapts: T14. If `origin/main` does not
hold it yet when you get there, merge `goal/m5-charts` instead (the same commits). A trial merge conflicts in five files:
- `BoundWhole.cs` and `BoundFixedPoint.cs` were added on both sides, and `BoundValues.cs` changed on both: one delegate of
  each name must serve texts and chart series alike.
- The public API list and the presentation test project: keep both, then remove repeated lines.
- Beyond the conflicts: `LineChartType`, `BarChartType` and `WarmthSparkType` still take looks, and six test files build
  a `TooltipLooks`. `ChartStyle` is the charts' own style record: its colours are what the theme should set.
The second review round then covers T12 and T13, and reads T14's diff. **Do not wait for online runs in a session.**

## 2026-12-24, T12: the bound a warming is given counts only the frames that warm
`Advance` counted every frame since `Begin` against `_mostFramesAWarmingTakes`, so a load slower than the
bound reached its first warming frame with the budget already spent and published the new set with none of
its glyphs warmed (adversary F1). A second count, `_warmingFramesTaken`, starts at the first frame that warms
and is what the bound is compared against; `FramesTaken` still counts the whole switch and is reported as
before. The field is the frame thread's alone (written in `Begin` and `Advance`, read nowhere else), so it
needs no `Volatile` unlike the counters the JSON report reads.

New test `Advance_FramesDrawnWhileTheLoadStillRuns_DoNotCountAgainstTheFramesAWarmingIsAllowed`: a bound of
5, the load held on a gate while 5 frames are drawn, then released. Red before the fix with
`GlyphsWarmed` 0 of 6, green after, and it also pins that `FramesTaken` is still 5 + the warming's frames.
Reverting the three-line fix turns it red again. The 21 other switch tests, including
`Advance_AWarmingTheAtlasHasNoRoomFor_GoesAheadAfterTheFramesItIsAllowed` (still 6 frames, still logs
"after 6") and the hosted switch test, stayed green.

**Looked at it, not only the tests.** Drove the scene by hand with the load held and wrote
`PresentationSwitchJson` out at both points: during the held load
`{"state":"loading","framesTaken":5,"glyphsToWarm":0,...}`, and after the release
`{"state":"settled","framesTaken":7,"glyphsToWarm":6,"glyphsWarmed":6,"refills":0,"inUse":{"theme":"testpack.themes:dark",...}}`,
with the log line "Switched to theme testpack.themes:dark and language xx after 7 frames, 6 of 6 glyphs
warmed" and no "Warming ran out of frames" line. Before the fix that switch published 0 of 6 warmed.

Check: `GREEN in 128.6s` (build 42.5s, fast tests 79.6s, guard scan 6.4s). No new "Notes for review" line.

## 2026-12-24, T13: a switch starts with no failure left over from the one before it
`Begin` reset `_faults`, `_loaded`, `_toWarm` and the counters but not `_failure`, so a load that threw was
re-thrown out of the *first frame of the next switch*, naming a theme the game was no longer switching to
(adversary F2). `Begin` now writes `_failure` back to null with the rest. One line.

New test `Begin_AfterALoadThatThrewWithNoFrameInBetween_ThrowsNothingOutOfTheNewSwitch`: begins a switch to a
theme no pack declares, waits for that load, begins a good switch with no frame in between, and drives
frames. Red before the fix with the `ArgumentException` naming `no-such-theme` coming out of
`FramesUntilItSwitches`; green after. The two existing tests it must not break,
`Advance_AfterALoadThatThrew_ThrowsItOnTheFrameThread` and
`Begin_AfterALoadThatThrew_StartsOverAndSwitches`, both stayed green.

No race in the clearing: the background thread writes `_failure` *before* it moves the state to `Refused`, and
`Begin` refuses outright while the state is `Loading` or `Warming`, so a `Begin` that gets through has
already seen the write it is clearing.

**Looked at it, not only the tests.** Drove a bad load and then a good switch by hand with no frame between
them and wrote the JSON at both points: after the bad load
`{"state":"refused","framesTaken":0,...,"inUse":null}`, and after the good switch
`{"state":"settled","framesTaken":2,"glyphsToWarm":3,"glyphsWarmed":3,"inUse":{"theme":"testpack.themes:plain",...}}`,
with the ordinary "Switched to theme testpack.themes:plain" line and nothing thrown. Before the fix the good
switch's first frame threw.

Check: `GREEN in 131.0s` (build 58.8s, fast tests 62.2s, guard scan 10.0s). No new "Notes for review" line.

Next: T14 (merge the charts in and style them), the last open task besides the held T10.

## 2026-12-24, T14: the charts are merged in and styled by the theme
**The merge.** `origin/main` (80718b81, which holds `m5-charts`) merged into the branch, both sides of every
conflict kept. Five conflicts: `BoundWhole.cs` and `BoundFixedPoint.cs` were added on both sides with the same
delegate and different wording (took main's); `BoundValues.Refresh` became `Refresh(long tick)` on main and
gained `RefilledTexts()` here, so the merged one is `RefreshedTexts() + RefreshedTruths() + RefilledTexts() +
AppendedPoints(tick) + ShownBarCharts()`; the presentation test project keeps both project references
(`Economicon.Sim` for theme content, `Economicon.Testing` for the allocation measurement); the public API list
is the union of both sides with main's `WidgetLooks`/`CheckboxLooks`/`ListTints`/`TabTints`/`TextFieldLooks`/
`TooltipLooks` lines removed, which the analyzer named one by one. Beyond the conflicts, the two chart kinds
and the mod's spark kind dropped the `WidgetLooks` parameter from `WriteDrawList`, and the chart tooltip and
picture tests that built a `TooltipLooks` now style `engine:tooltip` through a theme with the same colours and
delay. Nothing in `src`, `tests` or `testmods` names `WidgetLooks` or `TooltipLooks`.

The merge was committed before its check was green on the guard scan alone: the scan diffs against
`merge-base HEAD origin/main`, which while the merge was uncommitted was still the old base, so main's own
edits to `.claude/` and `docs/agents/` read as a goal branch changing owner files. Committing the merge makes
the base `origin/main` itself and the scan is green, with the same files. Build and tests were green first.

**The styling.** `ChartPlot` resolves each of the three colours as *the chart's own style if it was set,
otherwise the theme's, otherwise the engine's neutral*: `PlotBackground` over `ResolvedStyle.Background`,
`Grid` over the new `ResolvedStyle.Grid`, `Labels` over `Foreground`. "Was set" means "differs from the
neutral value", which is how the tree already fills a container's gap, padding and alignment in from a look
(A10). `LineChartType` and `BarChartType` hand the resolved style down once a frame rather than at a restyle,
so a theme change reaches a chart in the same frame it reaches every other widget. The widths, the gutters and
the tick target stay the screen's: a theme that moved a gutter would move the plot a chart's own reduction was
measured in. Recorded as A19 and A20 (both `Owner review:`: the composition rule and the new modder-facing
`grid` field).

`NeutralLook` gained `PlotBackground`, `PlotGrid` and `PlotLabels`, and `ChartStyle.Neutral` now reads them, so
the engine's neutral chart look sits with the rest of the neutral look rather than in two places.

**A latent bug found on the way.** `ResolvedTheme.FieldCount` was `(int)StyleField.Thickness + 1`, and its
comment claimed the arrays and the enum could not drift. Appending `Grid` to the enum made the resolve read
one past the end of its span (`IndexOutOfRangeException`), with nothing in the compiler to catch it. The
constant now names `Grid`, and `ThemeResolveTests.FieldCount_TheFieldsAStyleHas_CountsEveryMemberOfTheEnum`
fails if the next field is appended without it.

**Tests.** New `ChartStylingTests` (6): a line chart and a bar chart each take their three colours from their
kind's style; a style class over the kind; a colour the screen set stands over the theme's; a screen with no
theme is the neutral look; and a theme changed while the chart's note is open draws both in the new theme in
one frame and keeps every point the series held. Commenting out the two `chart.ThemedBy(...)` lines turns 4 of
the 6 red and leaves the other 2 (code wins, neutral look) green, which is what those two are for.
`ThemeModPackTests` gained the mod patching a chart's grid and the base pack's grid without the mod.
`ChartFrameAllocationTests.WriteDrawList_AChartOfAThemeThatStylesIt_AllocatesNothing` measures a themed frame
at 0 bytes over 500 frames.

**Looked at it, not only the tests.** The committed test pack now styles `engine:line-chart` and the data mod
patches its grid, so `ThemeModPictureTests` draws a chart under the screen it already drew. Opened the three
pictures: `themes-base-pack.png` has the chart's plot and grid in the base pack's slate, and
`themes-with-the-mod.png` has the same chart with its grid in the mod's orange while its plot, its labels and
the series' own red are unchanged - a pack with no code in it restyling a chart. The charts' own committed
pictures in `work/m5-charts/pictures/` are byte-identical after the merge, the tooltip one included, because
the theme the note test now uses sets the colours and delay the looks did.

Check: `GREEN in 124.6s` (build 14.4s, fast tests 103.5s, guard scan 6.7s). No new "Notes for review" line:
the four API-list entries were already noted, and this task's additions (`grid`, the three neutral colours)
are part of that same note.

**Follow-ups, not tasks.** (1) `TestMod.Presentation`'s own spark kind still paints its backing and its line
from constants in the mod rather than from its style; the goal's *Done when* for a mod's widget type is met by
`WarmthBarType`, which is styled by its type ID. (2) The `econ` chart scene (`ChartLoad`) draws with no theme,
so its charts are the neutral look; nothing reads a theme in the CLI scenes yet. (3) `ChartStyle.Neutral` is a
property that builds the whole record on each read; the three colour reads now go to `NeutralLook` directly,
but anything else reading `Neutral` field by field builds it once per field.

## Adversary round 2 (2026-12-24), on ddf9161f: SHIP
Round 2 confirms round 1's two fixes and reads T14's diff; by the workflow doc it sweeps nothing new. No
blocking findings. Its own fast check was green in 351.2s on a loaded PC, and the three suites the fixes
touch all passed (UI 1447/1447, UI rendering 40/40, TestMod.Presentation 42/42).

**F1 (T12) confirmed.** Reverting the whole three-line fix turns
`Advance_FramesDrawnWhileTheLoadStillRuns_DoNotCountAgainstTheFramesAWarmingIsAllowed` red with
`GlyphsWarmed` 0 of 6; restored, 22 of 22 pass. The fix cannot be half-reverted: dropping only the comparison
leaves `_warmingFramesTaken` unread and the analyzer refuses to build. The adversary read every writer and
reader of the field and found no second path by which a slow load reaches its first warming frame with the
budget spent; `PutTheNewSetInUse(ready: false)` is now reachable only for a set the atlas genuinely cannot
hold in the frames it is allowed, which is what the parameter is for.

**F2 (T13) confirmed.** Removing the one `Volatile.Write(ref _failure, null)` turns
`Begin_AfterALoadThatThrewWithNoFrameInBetween_ThrowsNothingOutOfTheNewSwitch` red with the stale
`ArgumentException`; restored, 22 of 22 pass. The claimed absence of a race holds: the catch writes `_failure`
before it writes `Refused`, and `Begin` refuses outright while the state is `Loading` or `Warming`, so a
`Begin` that gets through has already observed that publication.

**T14 reviewed, nothing found.** The adversary separated the merge from the styling by intersecting both
parent diffs. The `FieldCount` guard tracks the enum itself (`Enum.GetValues<StyleField>().Length ==
FieldCount`), not a restatement of the constant, and the enum has no gaps. The composition rule is
`Over(own, neutral, themed) => own == neutral ? themed ?? neutral : own` in three properties, read per frame.
The merge kept both sides (`Refresh(long tick)` carries main's tick and this goal's text refill; nothing in
`src`, `tests` or `testmods` still names `WidgetLooks` or `TooltipLooks`); the process files in the merge stat
differ from the first parent only, so they came in from `main` and the branch edited none. `grid` reaches the
JSON with its source slot and a data pack patches it, so an agent can see it and a mod can reach it. Three
mutations of the styling: dropping `BarChartType`'s `ThemedBy` turns 1 red, inverting `Over`'s comparison
turns 11 red, and making the theme always win does not compile.

**Notes from round 2, not tasks** (neither is reached by a *Done when* item):
(8) `ThemedBy` is `internal`, so a mod hosting an engine `LineChartWidget` inside its *own* widget kind cannot
hand it the theme; a mod that puts `engine:line-chart` in the tree is styled for free, and a mod's own kind
reads `tree.StyleOf(widget)` as `WarmthBarType` does, so nothing is out of reach today.
(9) Clearing `_failure` in `Begin` means a host that starts a new switch before drawing a frame never learns
*why* the one before it was refused: `State` reads `Refused` and `Faults` is empty on the throw path. That is
what round 1 asked for and the log line is still written, but the reason could be surfaced another way.

**Risks it raised.** `tests/Economicon.Cli.Tests` crashed its test host three times in a row in the
adversary's worktree, at a different test each time, on a PC running roughly 80 `dotnet` processes; the same
suite then passed inside its clean fast gate. The goal touches no bench, session or sim file, so it is not
attributed here, but it is the same area round 1 flagged as drifting from its recorded baseline on this PC.
Separately: a `TestResults` folder left in a worktree (from `--blame-crash`) turns the gate red through the
sample-pack-name scan, which cost it one red run.

**Local full gate.** The first run of `scripts/check.ps1 -Full` in this session was stopped at the 90-minute
background limit without finishing, while the adversary's own gate and test runs had the machine; it was
started again on a quiet PC. Its result is in the summary.

## 2026-12-24: the local full gate at finish
`pwsh -NoProfile -File scripts/check.ps1 -Full` on `ddf9161f`: **GREEN in 637.3s** (build 37.7s, tests (all)
591.3s, guard scan 8.3s). Seven "Notes for review" lines, all of them the ones rounds 1 and 2 already read:
three renamed tests and the four declared-API files. Run here as well as on CI because the goal changed what
the graphics card draws (workflow doc, *Review once per goal*).

**The run before it was red, on a test this goal does not touch.** The first complete run failed only
`InfoCommandTests.InfoJson_ExitsZero_WithTheOneJsonLineOnStandardOutput_AndNothingOnStandardError`:
`"jobThreads":23` expected, `15` reported. The expected value is `JobThreads.Default` read in the *test host*
and the reported one is read in the child `econ` the test runs, so the two are taken in two processes at two
moments. `JobThreads.Default` is `Environment.ProcessorCount - 1`, and the agent job's affinity mask narrowed
between them (24 logical processors to 16) during the 20 minutes the tier took, so the two disagreed. The test
passes on its own, and `econ info --json` and the shell agree (23 against 24) when asked together. The goal's
diff against the merge base contains no job, thread, scheduler or info-verb file. Not attributed to this goal
and not a task: **follow-up (16)** — that test is fragile to the mask moving mid-run on this PC and should
read the count the same way in both processes, or read it once.

An earlier attempt at the same gate was stopped at the 90-minute background limit without finishing, while
the adversary's own gate and test runs had the machine; it produced no verdict and is not counted either way.

## 2026-12-25: after the goal, two faults of a switch to another font
**Text named the old font's glyphs.** Every widget kept the `IFontFace` it was built with, while the host drew
the new theme's font number, so a real font of another file drew other letters. `WidgetTree.Restyle(theme,
face)` now carries the face of the look in use (`WidgetTree.Face`), and every kind that draws text lays out in
it; `Restyle(theme)` goes back to the widgets' own faces. One face per screen, as A9 decided. Chosen over a face
per style, which A9 left open, because a drawn frame still carries one font.

**Cells were not warmed.** The warming knew the wordings alone. `PresentationSwitch.Begin` now takes the
screens the look will be drawn on and reads what their widgets show (`ShownText`,
`WidgetType.WriteShownText`) on the frame thread, in the frame that starts the switch; the load turns it into
glyphs once the new sizes are known. A run holding a digit warms every character of a number, since the value
may move meanwhile.

**Notes for review:** the declared API of `Economicon.UI` grew by those members, and `Begin` took a `params`
argument, so a caller that names no screen still compiles and warms the wordings alone.

**Follow-ups.** (1) The style sizes are warmed at `scale.PixelsOf(size)`, but a widget draws at the unscaled
size, so off a scale of 1 the wordings of a screen not given to `Begin` are warmed at a size nothing draws.
(2) Rows a table shows only after the switch (a new row height, a scroll meanwhile) and the separators a
language's own number formatter writes are not known when a switch begins, so they arrive a few frames late.
(3) A theme that sets sizes and names no font warms nothing, since the switch cannot tell which font the host
draws in; `Begin` now says so.
(4) Shown text is warmed in every font a theme names at every size shown, which could overflow the atlas for a
theme of many fonts; not measured.
(5) `Begin`'s changed signature needs a mod that calls it to be rebuilt, though not rewritten.
(6) `Restyle(theme)` on a screen then drawn in another font still draws wrong letters, with no warning at run
time.

**Review, one crash fixed.** `Begin` threw over a table or list restyled since its last layout (one in a tab
the player left, or any table before the next layout): staleness was marked by a text length of -1, which
reading the text then sliced with. It is marked in the slot's width instead, so the old text stays readable
and is warmed. Three tests in `SwitchedScreenGlyphTests`, each seen red with that exception first.

## 2026-12-25: the switch scene is in the presentation bench (T10 stays open)
`presentation:theme-switch` was added on branch `goal/held-scenes`: the drawn table at 2560x1440 with ten
switches of theme and language started inside the measured frames, from the data pack
`src/Economicon.Cli/packs/economicon.switch-load`. The row fails itself when a switch does not reach the
screen or leaves the look or the language as it was, when a load runs on the frame thread, when a frame draws
with glyphs missing, and when a frame that neither starts nor applies a switch allocates a byte.

**The measurement, on a quiet PC** (`--record` only to store the first baseline):
`dotnet run -c Release --project src/Economicon.Cli -- bench presentation --only presentation:theme-switch`

**T10 stays open** until the team lead has measured it on the owner's PC: no quiet-PC number and no baseline
exists yet, and the row exits 1 while its baseline is missing.

**Both looks shared one font file** when the scene was added, Syncopate at 8 and at 14 pixels, because a widget
kept the face it was made with. Since the fix on `goal/theme-font` each has its own (last entry below).

## 2026-12-25 - T10: measured on the quiet PC, still open

Taken 2026-12-25, 03:15 to 03:32, on the owner's PC (Ryzen 9 9950X3D, Direct3D 12) in Release at `86876e76`, on processors 16 to 31,
with the owner away for 13 hours, every agent paused and the processor 0 to 1% busy before the first pass.

`presentation:theme-switch`, ten switches a pass: slowest frame 0.906, 0.925, 0.914 ms against 13.9; median 0.22; 99th 0.29 to 0.30. No baseline yet: the second look gets a font file of its own once the two-font fix is on `main`, which changes the scene.

## 2026-12-25: the switch scene changes its font file (T10 stays open)
The second look of `presentation:theme-switch` draws in Ultra at 14 pixels, the first still in Syncopate at 8.
Ultra is the Apache-2.0 file the font tests already hold, committed a second time (52 KB) under
`src/Economicon.Cli/fonts/ultra` with its licence: no file under `src` may name a test pack, so it cannot be
linked from there. It has every character the scene shows, and no printable ASCII character has the same
glyph number in both files. The scene hands `Begin` the screen it draws and `Restyle` the look's face.

**One check more:** a pass faults when a frame draws text laid out in a face other than the font it is drawn in.
It holds the glyph numbers in the draw list against that font's own for the same characters: one row of cells
every frame, and the line of text in the frame that puts a look in use. With the old `Restyle(theme)` it was
red: "12 frames drew text laid out in a face other than the font drawn", every frame of the second look. The
other checks are as they were, and none needed a change in the engine.

**The numbers taken at `86876e76` are of the scene before this change**, so they are no baseline for it. One
Release run on a PC in use, for information only: slowest frame 2.12 ms against 13.9, median 0.23, 99th 0.55,
69 glyphs warmed, at most 3 frames a switch, 0 bytes on the frames between switches. The quiet-PC numbers and
the baseline are still to be taken. Pictures of both looks after a switch were looked at: every letter right.

**A look that changes between building a screen and binding it** (`ScreenLibrary.Build`, then
`Restyle(theme, face)`, then `BuiltScreen.Bind`) needed no fix: a widget takes its screen's face when it is laid
out, whichever face its state was made with. `ScreenBuildFaceTests` holds text, button, checkbox, list, table and
both charts to it, against the same screen bound first and against one built in the new face; all 8 cases were
red with the face dropped at the bind.

**Follow-up.** A screen given to `PresentationSwitch.Begin` after it is built but before it is bound has no cells or bound text to
read yet, so their glyphs may arrive a few frames late. Bind before `Begin`.

## 2026-12-26 - T10: measured on the quiet PC, first record stored (branch `goal/quiet-measurements`)
Owner's PC (Ryzen 9 9950X3D, RTX graphics card on Direct3D 12), Release, 2560x1440, the agents paused and the processor
2% busy; `econ bench presentation --only presentation:<scene> --record` five times, then once more against the record.
- `theme-switch`: 10 of 10 switches of look and language drawn, each within two frames; median 0.186 to 0.189 ms, 99th 0.268
  to 0.385, maximum 1.554 to 1.661 against the 13.9 ms no frame may pass; 0 bytes on frames that switch nothing.
