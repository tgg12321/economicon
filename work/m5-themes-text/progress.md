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
