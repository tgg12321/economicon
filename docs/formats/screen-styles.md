# A screen that reads plainly: what a pack writes for its look and its words

What a pack writes to make a screen readable, section by section:

| Section | What it is for |
|---------|----------------|
| [Where a container's look comes from](#where-a-containers-look-comes-from), [A panel](#a-panel) | The margin that keeps a panel's text off its edge and the backdrop that paints the world out behind it. |
| [A field the widget's kind reads none of](#a-field-the-widgets-kind-reads-none-of) | What the load says when a widget is written with a field its kind never reads. |
| [A table's columns, and a column of text](#a-tables-columns-and-a-column-of-text) | Naming a row with the words content gives it, so a mod's goods are named like the game's own, and sizing the column to hold the name. |
| [How many decimal places a price shows](#how-many-decimal-places-a-price-shows) | Reading a fixed-point number as money, in a column and in a wording. |
| [A widget on the screen only while a reading says so](#a-widget-on-the-screen-only-while-a-reading-says-so) | Putting a line, a button or a whole container on the screen only while it applies. |
| [Wording an action a key answers to](#wording-an-action-a-key-answers-to) | Showing a key's action in words rather than as an ID a player cannot read. |
| [The ink of a row a click picked](#the-ink-of-a-row-a-click-picked) | Keeping a picked row's text, and the text a field has selected, legible against the fill it is picked out with. |
| [A number field says whether its value is refused](#a-number-field-says-whether-its-value-is-refused), [A button holds its label](#a-button-holds-its-label) | The two things a widget draws about itself that an agent reads out of the tree. |

Everything here is pack content, so a mod reaches it exactly as a game's own pack does: no panel, wording or
colour is written in code.

This page is about the look and the wording of a screen, not the whole widget format. The def files it shows
are canonical def files (`docs/formats/canonical-def-files.md`); a pack's manifest and code are in
`docs/formats/pack-code.md`.

## Where a container's look comes from

A row, a column and a scroll view have no widget kind of their own to draw with. Everything about how they
look and how they place their children comes from the theme: a `engine:ui-style` def names the widget kind it
styles, and optionally a `styleClass` a widget asks for by name.

| Field of the style | What a container does with it |
|--------------------|-------------------------------|
| `gap` | The space it leaves between one child and the next, in logical pixels. |
| `padding` | **The margin**: the space between its own edges and its children. |
| `mainAlignment` | Where the children sit along the direction it lays out: `start`, `centre` or `end`. |
| `crossAlignment` | Where they sit across that direction: `stretch`, `start`, `centre` or `end`. |
| `backdrop` | **The backdrop**: the fill it paints across its whole box, `#rrggbb` or `#rrggbbaa`. |

A style with no `backdrop` paints nothing, which is what every container did before this field existed: a
container is see-through until a pack asks for a backdrop. `background` is the fill behind a widget that draws
one itself, and no container does, so setting `background` on a container's style changes no picture.

The backdrop is painted across the container's **whole** box, the margin included, before its children and
inside the clip of any scroll view above it. So the text of a panel sits on the panel rather than beside it,
and a panel scrolled half out of view is painted only as far as the scroll view shows it.

## A panel

Give the panel style a class of its own rather than styling every column: a class falls back to the plain
style of the kind field by field, so the panel style says only what a panel adds, and a column written
without the class is untouched. That is what keeps a screen's see-through containers see-through.

The look:

```json
// example: the look
// The look a screen of this pack is drawn in: the plain column, the panel class that adds a margin and a
// backdrop to it, and the text that sits in the panel.
[
  { "type": "engine:ui-theme", "id": "sample:dusk" },
  {
    "type": "engine:ui-style", "id": "sample:dusk-column",
    "theme": "sample:dusk", "widget": "engine:column",
    "foreground": "#e4e4ec",
    "gap": { "pixels": 8 }, "mainAlignment": "start", "crossAlignment": "stretch"
  },
  {
    "type": "engine:ui-style", "id": "sample:dusk-panel",
    "theme": "sample:dusk", "widget": "engine:column", "styleClass": "panel",
    "backdrop": "#14141e",
    "padding": { "left": 8, "top": 8, "right": 8, "bottom": 8 }
  },
  {
    "type": "engine:ui-style", "id": "sample:dusk-text",
    "theme": "sample:dusk", "widget": "engine:text",
    "foreground": "#e4e4ec", "height": { "pixels": 28 }
  }
]
```

The screen, whose panel asks for that class by name:

```json
// example: the screen
// One panel and one line of text inside it. The panel is a plain column apart from the class it carries.
[
  { "type": "engine:screen", "id": "sample:workshops" },
  { "type": "engine:widget", "id": "sample:workshops-panel",
    "screen": "sample:workshops", "kind": "engine:column", "styleClass": "panel",
    "width": { "pixels": 420 }, "height": { "pixels": 620 } },
  { "type": "engine:widget", "id": "sample:workshops-heading",
    "screen": "sample:workshops", "kind": "engine:text", "holder": "sample:workshops-panel",
    "text": "Workshops", "height": { "pixels": 28 } }
]
```

A mod changes either of those without touching the screen, by patching the style the game declared:

```json
[
  { "type": "engine:ui-style", "id": "sample:dusk-panel",
    "patch": { "backdrop": "#2a1e14ea", "padding": { "left": 16, "top": 16, "right": 16, "bottom": 16 } } }
]
```

A `#rrggbbaa` backdrop lets what is behind the panel show through it; `#14141e` is opaque and paints it out.

A patch cannot write a field back to nothing: `"patch": { "backdrop": null }` is refused, because a colour was
wanted and nothing at all is there. To take a panel's backdrop away, patch it to `"#00000000"`, which paints a
wholly transparent box, or `"remove"` the style and declare your own without a `backdrop`.

### Looking at it without a window

- `econ content validate <pack>` reads the styles back with the file and line each field was written on, and
  names anything wrong with them.
- A container painting a backdrop says so in the screen's own state: the widget's `state` carries
  `"backdrop": true`. A container painting none carries nothing, so a screen whose panels are missing their
  backdrop is told apart from one that never asked for one.
- The resolved theme's JSON names the style each field came from, so a field a mod patched is traced back to
  the pack that patched it.

## A field the widget's kind reads none of

A widget's own fields are read by its kind, and the kinds differ: `rowHeight` means something to a table and
nothing to a button, and **`padding` on a widget is read by a tooltip alone** — a container's margin is the
`padding` of its *style*, as above, not of the widget.

A field a widget is written with that its kind reads none of is a mistake in the pack, and the load says so
rather than ignoring it. This screen is refused:

```json
// example: a field the kind reads none of
// The margin written on the widget instead of in the look: a column's kind reads no padding of its own.
[
  { "type": "engine:screen", "id": "sample:workshops" },
  { "type": "engine:widget", "id": "sample:workshops-panel",
    "screen": "sample:workshops", "kind": "engine:column", "styleClass": "panel",
    "padding": { "left": 8, "top": 8, "right": 8, "bottom": 8 },
    "width": { "pixels": 420 }, "height": { "pixels": 620 } }
]
```

with a `field-the-widget-kind-has-not` fault naming the pack, the file, the line, the screen, the widget, the
field and the fields that kind does read:

```
checks sample/defs/screens.json:7:16: field-the-widget-kind-has-not: A widget of kind 'engine:column' reads
no 'padding', so nothing would read the one widget 'sample:workshops-panel' of screen 'sample:workshops' is
written with. That kind reads none of a widget's own fields.
```

Both a normal load and `econ content validate` report it the same way, and it holds for a kind a mod brings
as well as for the engine's own: a kind says which fields it reads, and whatever a layout writes past that is
named.

## A table's columns, and a column of text

A table widget writes one entry under `columns` per column, each with the `header` a click on sorts by and the
`width` in logical pixels. The header and the width are all the layout file says: **what kind of value a
column holds comes from the rows the table is bound to**, one column per field of the row, in the order the
fields are declared.

```json
// example: a table of two columns, named and sorted from the layout file
[
  { "type": "engine:view", "id": "sample:market",
    "shows": [ { "name": "Goods", "holds": "rows", "columns": { "count": 2 } } ] },
  { "type": "engine:widget", "id": "sample:goods-table",
    "screen": "sample:goods", "kind": "engine:table", "holder": "sample:goods-panel",
    "binding": "Goods", "rowHeight": { "pixels": 24 }, "height": { "pixels": 120 },
    "columns": [ { "header": "Good", "width": 190 }, { "header": "Stock", "width": 190 } ] }
]
```

The `columns` written on the widget must be as many as the view declares it `shows`, and as many as the bound
row has fields; a load that finds otherwise is refused.

A row is a plain struct copied as bytes, so a field of it is one of three types:

| Field of the row | The column it is |
|------------------|------------------|
| `long` | A whole number: a count, a stock, an amount of money. |
| `Fixed64` | A fixed-point number: a price, a rate, a ratio. |
| `CellWords` | **Text**: the characters the cell says, carried in the row itself. |

`CellWords` is how a name content gives reaches a column, so a pack's own goods and a mod's are named the same
way and no name is written in the game's code:

```csharp
internal struct GoodRow
{
    public CellWords Name;
    public long Stock;
}

// Where the rows are filled, from whatever the content says:
rows[at] = new GoodRow { Name = CellWords.Of(good.Label), Stock = good.Stock };
```

`CellWords.Of` cuts a name longer than `CellWords.CharactersPerCell` to that many characters, which is as many
as a cell holds. That is a bound on the characters, not on the pixels: **a cell's text is drawn from the
column's left edge and is cut off at the column's right edge** where the words are wider than the `width` the
layout gives them. Nothing of the cell is drawn over the column beside it, and nothing in the engine shrinks a
value or shortens it with an ellipsis: the player reads as much of the name as the column holds and no more.
Size the column to the longest name the content can give it, a mod's content included. Two rows
whose words differ compare as changed, so a row that was renamed between two publications shows its new name
on the next frame. A field of any other type is refused by the build (`ECON0133`), naming the row, the field,
its type and what to write instead.

### Looking at it without a window

Every row in the tree an agent reads carries `"cellsFit"` beside its `"cells"`: one truth per column, false
where that cell's value is wider than its column and is drawn cut off. A pack author sizing a column reads
that field rather than a picture, and so does a test over a whole screen. It is null for a page of rows asked
for past the ones on show (`fromRow`), because those rows were never laid out and so nothing measured their
text.

```json
// What one row of a table reads as, where the name is too wide for its column
{ "row": 2, "cells": ["bigger batches", "200", "0"], "cellsFit": [false, true, true] }
```

## How many decimal places a price shows

A `Fixed64` is written to ten decimal places by default, because ten is the fewest that gives every one of its
values its own text. A price a player reads wants two, and the pack says so where the number is shown, in two
places: a table's column and a wording's placeholder.

A column writes `places`, as a record so the field can be left out:

```json
// example: the price column of a market table, read as money
{ "type": "engine:widget", "id": "sample:goods-table",
  "screen": "sample:goods", "kind": "engine:table", "binding": "Goods",
  "rowHeight": { "pixels": 24 },
  "columns": [
    { "header": "Good", "width": 190 },
    { "header": "Sells for", "width": 120, "places": { "shown": 2 } }
  ] }
```

A wording writes the count after the placeholder's name and a colon, as a .NET format string writes a format
after a value:

```json
// example: the same price above the table
{ "type": "engine:ui-text", "id": "sample:price.en",
  "text": "sample:price", "language": "en", "value": "A unit sells for {ShownPrice:2}" }
```

What the two have in common:

- **0 to 10 places.** A column or a wording that writes anything else is refused at load, naming the pack, the
  file and the line. `0` shows the whole number with no decimal point at all.
- **Rounded, never cut.** The places below the last shown are rounded into it: `1.9041704354` to two places is
  `1.90`, and `0.9999999998` is `1.00`. A tie goes to the even last digit, the same on every machine.
- **Exactly that many.** A place that rounded to nothing is still written, so a price reads `1.90` and not
  `1.9`. Written nowhere, a value shows every place it has, with the trailing zeros left off in a wording.
- **Display only.** The value behind the cell is untouched, so a sort on a rounded column still orders by the
  exact numbers, a chart still plots them, and nothing a save, a replay or a state hash holds moves.
- **A count of places on a whole number says nothing.** A column of `long` and a placeholder filled with one
  show their digits either way.

Each language words its own placeholder, so a language that shows a price to another exactness writes its own
count; a writing of numbers a game registers for a language (`TextLibrary.FormatNumbersOf`) is handed the count
as `TextNumber.Places` and honours it the same way.

## A widget on the screen only while a reading says so

A line about something that is happening, and the button that ends it, belong on the screen while it is
happening and nowhere else. A pack writes them once and names the reading that says whether they apply, under
`shownWhile`:

```json
// example: a line and its button, on the screen only while the game is catching up
[
  { "type": "engine:view", "id": "sample:game",
    "shows": [ { "name": "CatchingUp", "holds": "truth" } ],
    "gives": [ "StopCatchingUp" ] },
  { "type": "engine:screen", "id": "sample:carrying-on", "view": "sample:game" },
  { "type": "engine:widget", "id": "sample:carrying-on-panel",
    "screen": "sample:carrying-on", "kind": "engine:column", "styleClass": "panel",
    "width": { "pixels": 420 }, "height": { "pixels": 620 } },
  { "type": "engine:widget", "id": "sample:carrying-on-line",
    "screen": "sample:carrying-on", "kind": "engine:text", "holder": "sample:carrying-on-panel",
    "text": "Carrying on from where you left off", "shownWhile": "CatchingUp",
    "height": { "pixels": 28 } },
  { "type": "engine:widget", "id": "sample:stop-carrying-on",
    "screen": "sample:carrying-on", "kind": "engine:button", "holder": "sample:carrying-on-panel",
    "text": "Stop carrying on", "command": "StopCatchingUp", "shownWhile": "CatchingUp",
    "height": { "pixels": 32 } }
]
```

What the field means:

- **A reading of the screen's own view model**, named the way a `binding` is and holding `truth`. A name no
  view model has, one that holds a number or a list, or one written on a screen that names no view model at
  all is refused at load, naming the pack, the file and the line.
- **Every kind reads it**, a row, a column and a scroll view included. Writing it on the container is how a
  line and the button beside it leave the screen together.
- **Written nowhere, a widget is on the screen whenever whatever holds it is**, which is what every widget was
  before this field existed.
- **The widget is hidden whole.** It takes no space in the container it sits in, so the widgets under it close
  up over it and no hole is left where it was; it is not drawn; it takes no click and no keyboard, and an
  input aimed at it by ID is refused as `hidden`; and it is in no Tab order. This is what WPF's `Collapsed`
  and a web page's `display: none` do, rather than the space-keeping `Hidden` and `visibility: hidden`.
- **It is read every frame**, in the same refresh that writes every other bound value, and a reading that said
  the same thing as last frame lays nothing out again and costs the frame nothing.

`shownWhile` is not `turnedOff`, which some kinds carry: a turned-off button keeps its place on the screen and
is drawn as a button nobody may press, while a widget a reading hides is not there at all. `turnedOff` is a
truth a pack sets once in the file; `shownWhile` names a reading that moves while the game plays.

### Looking at it without a window

Every widget of the screen is in the tree an agent reads, hidden or not, and each one says whether the screen
is showing it: `"shown": false` is a widget a reading hid, which is how an agent tells it from a widget no
pack declares at all. A click or a key aimed at one by ID answers `hidden` rather than doing nothing quietly.

## Wording an action a key answers to

A screen that shows which key an action answers to holds the action's ID, because which actions there are is
the packs' to say and no game's code may name one of them. A pack words an action by declaring a wording whose
`text` **is that action's own ID**:

```json
// example: a mod binding a key to an action of its own, and wording it
[
  { "type": "engine:input-binding", "id": "amod.keys:dig-on-d",
    "action": "amod.keys:dig", "device": "keyboard", "input": "D" },

  { "type": "engine:ui-text", "id": "amod.keys:dig.en",
    "text": "amod.keys:dig", "language": "en", "value": "Dig a hole" }
]
```

With that loaded, a settings screen reads `Dig a hole answers to D` where it would otherwise read
`amod.keys:dig answers to D`.

What to know about it:

- **The wording is looked up by the ID, in the language in use**, falling back to the default language. An
  action no pack words at all is read as its own ID, which a player can look up, and the miss is logged once.
- **The engine's own pack binds keys and words nothing.** A host may load it with no wording system at all - a
  run that draws a picture and answers no keyboard registers no text def types, and a pack carrying a def type
  the host has not registered is a load fault - so the game's own pack words the engine's actions it shows,
  one wording def per action, exactly as it words its own lines. A game that shows no key needs none of them.
- **A mod needs nothing from the game.** The game's screen names the reading that holds the ID, never an
  action; a mod that binds and words an action of its own is read with nothing added anywhere else.
- **Any ID-valued reading can be worded this way**, not only an action: a screen's code binds the placeholder
  with `FillsWithTheWordingOf` instead of `Fills`, and the engine's `TextLibrary.Wording` is what reads one.
- **A wording with a placeholder** is read with its braces still in it, as a widget saying a wording nothing
  fills shows it: nothing fills a wording read this way.

### Looking at it without a window

The widget's `text` in the tree an agent reads is the wording, so an action read as a bare `pack:name` there
is one no loaded pack words.

## The ink of a row a click picked

A table fills the row a click picked with its style's `accent`, in place of the fill the other rows have. The
text of that row is drawn in the ink the style keeps for a picked row:

| Field of the style | What a table does with it |
|--------------------|---------------------------|
| `accent` | The fill behind the picked row, across every column, `#rrggbb` or `#rrggbbaa`. |
| `selectedForeground` | **The ink of that row's text**, read against that fill. |

```json
// example: a table whose picked row is filled with a pale green and written in the dark behind the panel
[
  { "type": "engine:ui-style", "id": "apack.look:table",
    "theme": "apack.look:dusk", "widget": "engine:table",
    "surface": "#1b1d2b", "foreground": "#e4e4ec",
    "accent": "#7fd4a8", "selectedForeground": "#14141e" }
]
```

What to know about it:

- **A style that names no `selectedForeground` leaves the picked row's text in `foreground`**, which is what
  every theme written before this field said. That is readable on a dark accent and all but gone on a pale
  one: the game's own look had `#e4e4ec` on `#7fd4a8`, a contrast of 1.4 to 1 where text is read at 4.5 to 1.
- **The engine's own neutral look names one too**, which is the ink of its other rows: a screen no theme
  styles is drawn in a dark blue picked fill that the neutral text reads on at 6.3 to 1.
- **Pick the ink against the accent, not against the panel.** A style class laid over the table's own style
  inherits whichever of the two fields it does not name, so a class that gives a picked row a new accent
  gives it an ink as well.

### The text a field has selected

A text field and a number field fill what is selected inside them with the same `accent`, behind the
characters it covers, and draw those characters in the same `selectedForeground`. The rest of the text stays
in `foreground`, so a field with a word selected in the middle of its text is drawn as three runs:

```json
// example: a field whose selected text is written in the dark behind the panel, like a picked row's
[
  { "type": "engine:ui-style", "id": "apack.look:number-field",
    "theme": "apack.look:dusk", "widget": "engine:number-field",
    "surface": "#1b1d2b", "foreground": "#e4e4ec",
    "accent": "#7fd4a8", "selectedForeground": "#14141e" }
]
```

What to know about it:

- **A style that names no `selectedForeground` leaves the whole text in `foreground`**, the selected
  characters with it, which is what every theme written before that field said.
- **A field that opens with its text selected is read in this ink, not in `foreground`.** The settings screen
  of the idle game opens its size field with the whole size selected, so the ink a player reads that size in
  is this one.
- **A disabled field keeps it.** Its unselected text is `disabledForeground`, and what is selected is still
  drawn in `selectedForeground`, because the accent behind it is drawn whether the field answers or not.
- **The same ink serves both.** A theme names it once a widget kind: a table's rows and a field's selection
  are filled with the same `accent` of their own style, so each reads its own ink against its own fill.

## A number field says whether its value is refused

A number field reads a number out of the text a player types and holds a range it must be inside. Text the
range will not take is refused: the field keeps it so the player can go on typing, and the kind that draws
the field paints its face in the style's `refusedSurface` instead of its `surface`, which is the only mark a
refusal leaves on the screen.

| Field of the style | What a number field does with it |
|--------------------|----------------------------------|
| `surface` | The face of a field holding a number its range takes. |
| `refusedSurface` | The face of a field holding text the range will not take. |

### Looking at it without a window

The face is a colour and nothing else, so the tree an agent reads says it in words: every text field carries
`"refused"`, true where what it holds is outside the range. A field that has only ever shown a value the game
put in it reads `false`, so a screen drawn as a refusal before anyone has typed is told from one that is not.

## A button holds its label

A button is drawn exactly as wide as its widget def asks and its label is laid out in what the style's
`padding` leaves inside that: a label with no room left wraps, and a label with no room for its lines is
drawn past the button's edge. A pack that widens a button or narrows its padding is the only fix; nothing in
the engine shrinks a label to fit.

### Looking at it without a window

Every button in the tree an agent reads carries `"labelFits"`, which is false where the whole label is not
drawn inside the button. A pack author sizing a row of buttons reads that field rather than a picture: the
widest label of a row decides the width the row's buttons need, and the row's own `gap` decides how many of
them fit.
