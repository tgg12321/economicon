# Questions for the owner

None parked. The format decision is the owner's, already made in goal.md under *Decisions already made*; T1
records it here as assumption A1, headed `Owner review:`, with examples.

## A1 (T1, 2026-12-23): Owner review: Looks and wording sit in the game's own content files

**Question:** In what format do a game and its mods write themes, styles and wording: the content files the
rest of the game's content already uses, or a markup format of the engine's own?

**Options:**
- **The existing content files** (the epic's proposal, chosen). A style, a theme and a text are each a def in
  the same JSON the engine already loads: comments and trailing commas allowed, every fault reported with its
  pack, file and line, and `add`, `replace`, `patch`, `remove` and `parent` already working over them. No new
  parser, no second error path, and `econ content` reads them the day a def type is registered. The cost is
  verbosity: one def per style and one per text and language, and a format no designer would call pretty.
- **A markup format of our own** (not chosen). A style sheet reads more like a designer's file and nests
  naturally. It would need its own reader, its own positions for faults, its own patching, and its own place
  in the content fingerprint, and a modder would learn two formats instead of one.

**Chosen:** the existing content files. The format is the only part of this goal a mod author is locked into,
and everything that makes a mod's life bearable (pack, file and line in every fault; the four operations;
one load order) already exists for defs and would have to be rebuilt for a format of our own.

One style, as a pack writes it:

```json
{
  "type": "engine:ui-style",
  "id": "testpack.themes:dark-table",
  "theme": "testpack.themes:dark",
  "widget": "engine:table",
  "background": "#1b1b1bff",
  "foreground": "#e6e6e6ff",
  "font": "testpack.fonts-base:body",
  "fontSize": { "pixels": 14 },
  "padding": { "left": 8, "top": 4, "right": 8, "bottom": 4 }
}
```

One text (the shape T3 loads, written here so the whole format is in front of the owner on day one):

```json
{
  "type": "engine:ui-text",
  "id": "testpack.themes:greeting.en",
  "text": "testpack.themes:greeting",
  "language": "en",
  "value": "Welcome back, {name}."
}
```

And a data-only mod patching one colour of that style, with no code at all:

```json
{
  "type": "engine:ui-style",
  "id": "testpack.themes:dark-table",
  "patch": { "foreground": "#ffd080ff" }
}
```

**To change it later:** the parsing stays behind the def layer on purpose (goal, *Risks and unknowns*), so a
different format would cost the two loading tasks and the def records, and leave style resolution, language
fallback, placeholder filling and switching untouched. What it would cost outside this repo is the part that
cannot be undone: every mod and every game pack written against this format would have to be rewritten, so
the time to reverse this is before mods ship.

## A2 (T2, 2026-12-23): Owner review: a look built on another changes its headings too

**Question:** When a theme built on another sets a field for a whole widget kind, and the theme under it set
that same field on one style class of that kind, which value does the class get?

**Options:**
- *The newer look wins at both levels* (what I did): a theme is a layer over the whole theme beneath it,
  style classes included. A dark look that changes a table's text colour changes its heading's text colour
  too, unless it says otherwise for the heading. Within one look, a class still wins over the widget kind
  field by field, which is what the goal's *Decisions already made* says.
- *The class always wins, whichever look set it*: the two levels rank above the inheritance, the way a style
  sheet's selectors do on the web. Then the plain look's black heading text stays black on a dark table and
  a theme author has to restate every class the look beneath it set, or the headings come out unreadable.

**Chosen:** the first. The committed test pack shows why: the plain look sets the table's text to near-black
and its heading class to pure black; the dark look sets the table's text to near-white and says nothing about
headings. The first rule gives the dark heading near-white text (readable); the second gives it pure black on
a near-black table. The cost the first rule carries is the mirror case: a look that changes a widget kind's
font size wipes a heading's larger font size from the look beneath it, and has to restate it. That is a line
a theme author can write; unreadable text is not.

**To change it later:** one method in the resolving code (`RecordTheSlot`) and its tests. Nothing in the file
format, the def types or the packs changes, and no pack has to be rewritten, so this is cheap to reverse as
long as no game's themes have been tuned around it.

## A3 (T3, 2026-12-23): A gap in a line of text shows its own name instead of going blank

**Question:** When the code that puts a line of text on screen hands it no value for one of the gaps the
wording leaves (`{name}`), what should be shown there?

**Options:**
- *Show the gap's own name in braces* (what I did): the line reads "Test text for {name}." on screen and in
  the engine's own listing of the loaded text, so whoever is building that screen sees at once which value
  was not handed over, and the frame is drawn as usual. The cost is that a line like this could reach a
  player if nobody looked.
- *Refuse and stop*: the frame would come down with a message naming the gap. It cannot reach a player, but a
  single forgotten value takes the whole game down, including in a mod's own screen.
- *Show nothing*: the line reads "Test text for ." A player sees something almost right, and nobody building
  the screen notices.

**Chosen:** the first. The load already refuses a wording of a second language that leaves a gap its fallback
has not, so the case left is the code forgetting a value for a gap its own wording leaves, which is a
mistake in the game's own code and shows up the first time that screen is looked at. Showing the name makes
it visible without ever bringing a frame down.

**To change it later:** three lines of the filling code and one test. Nothing in the file format, the def
types or the packs changes, so this is cheap to reverse.

## A4 (T4, 2026-12-23): A price shows only the digits that mean something, not ten places every time
**Question:** How many decimal places does the engine's own writing of a price, rate or ratio show?

**Options:**
- *Every place that tells two values apart, with the trailing zeros left off* (what I did): a half shows as
  "0.5", a third as "0.3333333333", a whole as "1". Nothing is lost: two different values never read alike.
- *Ten places always*: a half shows as "0.5000000000". The same information, in a form nobody reads a price
  in, and every number on screen is the same width.
- *A fixed two places*: "0.50". The form money is read in, but it is a rounding, so two prices a hundredth
  apart read alike and a rate below a hundredth reads as zero.

**Chosen:** the first. A game that wants money in two places, grouped thousands, or a currency sign registers
its own writing for its language, which is what this task built; the engine's own writing is the neutral one
that loses nothing, as the goal's "the engine ships neutral defaults only" asks.

**To change it later:** one short method and three tests. Nothing in the file format, the def types or the
packs changes, and a game that registered its own writing is unaffected.

## A5 (T4, 2026-12-23): A number handed to a line of text carries no decimal point of its own
**Question:** How does code hand a number to a line of text, given that filling a line may not allocate?

**Options:**
- *A value that carries the number's eight bytes and whether they are a whole number or an exact fraction*
  (what I did): the writing of the number happens where the line is filled, straight into its buffer, so
  nothing is built on the way and no rounding happens before the language sees it.
- *The caller turns the number into text first*: simple, but making that text allocates on every frame that
  shows a changing number, which the goal's speed rules forbid.
- *The caller hands a decimal number*: the nearest decimal number to an exact fraction is often a different
  number, so a value could show different digits on different machines, which the engine's own rules forbid.

**Chosen:** the first. It is the only one of the three that both allocates nothing per frame and shows the
same digits everywhere. Measured at 0 bytes over 10,000 fills.

**To change it later:** the value a caller hands over is part of the engine's declared surface, so a game
calling it would have to change with it. The writing itself and the registration would not.

## A6 (T5, 2026-12-23): A look can name a small picture beside its colours, sizes and font
**Question:** How does a style name the picture a widget draws as its icon, and what happens when the
picture or the font it names is not in any pack?

**Options:**
- *A style names its picture the same way it names its font, by ID, and a look-up before the first frame
  turns both into what the drawing uses* (what I did): the picture lives in the pack at the path its ID
  says, so a mod replaces it by shipping a file there, and a look that names a picture no pack holds is
  refused at loading time with the file and line that named it.
- *A style names no picture at all, and a widget holds its own*: nothing to refuse, but then a look cannot
  change an icon without programming, which is the opposite of what this goal is for.
- *The picture is asked for while a frame draws, and a missing one simply never appears*: no loading-time
  refusal, and a wrong name would show as a silently blank corner instead of a message naming the file.

**Chosen:** the first. It keeps pictures where every other piece of a look already lives, and a name that is
wrong is a message about a pack rather than something missing on screen. No widget draws an icon yet; the
looks can carry one from now on, and the widgets pick it up when they are styled.

**To change it later:** the field is part of what a pack writes, so a look that names a picture would have to
be rewritten; nothing else depends on it yet.

## A7 (T6, 2026-12-23): A look that needs more letters than fit arrives with some text a moment late
**Question:** A switch of look and language shows the old one until every letter of the new one is ready.
What should happen when the new one needs more letters than there is room for, so that moment never comes?

**Options:**
- *Go ahead after a set number of drawn moments, with the letters that are left still coming* (what I did):
  the new look always arrives; in the rare case where it needs more letters than fit, a little of its text
  appears over the next few moments instead of all at once.
- *Keep showing the old look until every letter is ready*: never a moment of missing text, but a look that
  asks for more than fits would never arrive at all, and nothing on screen would say why.
- *Change at once, every time, and let the text appear as it comes*: the simplest, and the one the goal
  weighed and did not pick, because every ordinary switch would then flicker its text.

**Chosen:** the first. Every ordinary switch still changes in one moment with nothing missing, which is what
the goal asks for; the set number of moments is only what stops a look that cannot fit from being stuck for
good, and the game writes down each time it happened so this is never silent.

**To change it later:** the number of moments is one setting the game states when it starts, so a different
number, or waiting for good, is a one-line change; nothing a pack writes depends on it.

## A8 (T7, 2026-12-23): A look sets the resting, hovered and unavailable colours as three colours of its own
**Question:** A button or a checkbox is drawn differently while the pointer rests on it and while it answers
nothing. Does a look say that with colours of its own, or with separate named looks a widget switches between?

**Options:**
- *Three more colours in the same look* (what I did): one look for a kind holds its resting fill, its hovered
  fill and the fill it takes while it answers nothing, so a pack writes one entry per kind and every state is
  there to read.
- *A separate named look per state, laid over the kind's own*: fewer colours per entry, but a pack that names
  a look of its own (a warning button, say) could not also say what that button looks like hovered, because a
  look is laid over a kind once and not twice.
- *Leave the states out and let a hovered widget fall back to the resting colour*: nothing to write, and
  nothing to see either: the pointer resting on a button would no longer show.

**Chosen:** the first. Every state is reachable from one entry, a pack that names a look of its own keeps its
hovered and unavailable colours, and a look that says nothing about a state still falls back to the engine's
own grey.

**To change it later:** the three colours are part of what a pack writes, so a pack that sets them would have
to be rewritten; the widgets read them in one place each.

## A9 (T7, 2026-12-23): Owner review: A look sets the size of its text, and the font stays one per screen
**Question:** A look can name both a font and a size. The size reaches each widget, but a different font per
widget would need the drawing itself to carry a font. Should that be built here?

**Options:**
- *The size is taken per widget now, and the font stays one per drawn screen* (what I did): every widget's
  text takes the size its look sets, and the screen is drawn in the font the look of the screen names, which
  is what the switching work already picks. A pack that names a font per kind is loaded and checked, and the
  name waits for the drawing to carry it.
- *Carry a font per piece of text through the drawing as well*: a heading in one font beside a table in
  another, at the cost of changing what every drawn frame carries and what it costs, in a goal that does not
  ask for it.
- *Drop the font from a look entirely*: less to explain, but then a game could never set its own font from a
  pack, which this goal exists to allow.

**Chosen:** the first. The sizes are what a reader notices first, a mixed-font screen is not in this goal, and
the field a pack writes stays the same either way, so the second option stays open.

**To change it later:** what a drawn frame carries would grow by a font per piece of text, and every widget
that draws text would pass it; nothing a pack writes would change.

## A10 (T7, 2026-12-23): A look's spacing fills in only where the screen's author asked for none
**Question:** A container can be given its spacing where it is built and by its look. Which wins?

**Options:**
- *What the author asked for wins, and the look fills in the rest* (what I did): a container built with no
  spacing takes the look's, and one built with spacing of its own keeps it.
- *The look always wins*: a pack could then move anything, including a screen whose spacing is part of how it
  works, and a screen's author would have no way to hold a size.
- *The author always wins*: then a pack could never space a screen at all unless every container was built
  empty, which most are not.

**Chosen:** the first. A pack reaches every container that did not insist, which is what moddability asks for,
and a screen that must hold a size can still say so.

**To change it later:** one rule in one place decides it; a screen built with spacing of its own would start
taking the look's instead.

## A11 (T8, 2026-12-23): Owner review: A placeholder in a wording names a value the screen publishes
**Question:** How does a wording's `{name}` say which value fills it: the name of a bound property, or a
mapping the screen writes between slot names and properties?
**Options:** *The slot names the property* (what I did): `{Place}` is filled from the bound property published
as `Place`, resolved once through `IBoundView.TryPropertyNamed`, which is the lookup T8's acceptance names and
the only one in the repo. A modder reading a wording sees the names a screen publishes, and a wording that
names something the screen has no property for is refused at setup. *A mapping per widget*: the screen says
`Fills("who", "Place", ...)`, so a wording may use words of its own; but every screen then carries a table of
names, and two names exist for one value, which is what the binding goal removed.
**Chosen:** the slot names the property. The view model already publishes exactly one name per value for
screens to bind by (`BoundAttribute`), so a wording naming that same name adds no second vocabulary, and the
goal's own acceptance asks for no second lookup.
**To change it later:** every wording in every pack that holds a placeholder would be reworded, and the
`Fills` methods would take a second name. That is why it is here for review: a modder-facing name is costly to
change once packs ship.

## A12 (T8, 2026-12-23): A said text is filled into 512 characters, and a longer wording is cut
**Question:** How many characters does a widget's text get filled into, given a wording's length is a
modder's to decide and the filled length also depends on the values?
**Options:** *A fixed buffer of 512 characters* (what I did): one buffer per screen, reused for every text it
says, with a wording past it cut to fit and counted in `TextLibrary.CutTexts` as any buffer too small already
is. *A buffer sized from the wording*: the library knows the literal parts, but not what a value fills a slot
with, so it could still be too small; it would also take one buffer per text. *Growing on a cut*: the first
frame a text outgrows its buffer would allocate, which is the frame path.
**Chosen:** the fixed 512. It is far longer than any line a widget's box shows whole (the widest box of the
test screens holds about 20 characters a line), it keeps the frame path free of allocation, and the cut is
counted where a game or an agent can read it.
**To change it later:** one constant in `BoundValues.SaidTexts.cs`; nothing else reads it.

## A13 (T8, 2026-12-23): A screen is told its wordings changed; its bindings do not notice by themselves
**Question:** How does a screen's said text find out the language in use or the loaded wordings changed, which
no bound value's version reports?
**Options:** *The screen calls `Reword`* (what I did): whoever changed the language fills every said text
again in that frame, which is how the switch already replaces a whole set (T6). *The bindings compare the
language every frame*: one string comparison per screen per frame, and it would still miss a reload that
reworded a text without changing the language. *A change count on the library*: new public state on
`TextLibrary` for a signal only the switch needs, and still a frame's worth of polling.
**Chosen:** `Reword`. The switch knows exactly when the set was replaced, so nothing has to be noticed, and a
frame in which no language changed costs nothing at all.
**To change it later:** the comparison would move into `Refresh`, and `Reword` would stay for a reload.

## A14 (T9, 2026-12-23): The fonts a look needs are read from the styles that name them
**Question:** How does a host know which font files to read out of the packs, when a data mod may point a
style at a font of its own that nothing else in the game names?
**Options:** *The loaded styles say so* (what I did): `PresentationContent.RegisterTheFontsTheStylesName`
walks the styles in load order and registers each font ID that is not registered yet, so a mod's own font
arrives with the style that names it. *The host lists its fonts*: a game names every font it ships, which is
what the tests did before, and a mod pointing a style at a new font would draw nothing until the game named
it too - a feature a mod cannot reach. *Register lazily when a style is first drawn*: reading a file on the
frame thread, which the engine refuses.
**Chosen:** the styles say so. It is the only one of the three that lets a data mod with no code change the
font a widget is written in, and it reads the files where the rest of the loading already happens.
**To change it later:** a host that wants another order or another set would call `RegisterFromPacks` itself,
as the font tests still do; nothing else depends on this call.

## A15 (T9, 2026-12-23): The engine's look and wording def types travel with the econ binary
**Question:** Where does the module that registers the theme, style, language and text def types live, so
every verb that reads content knows them without a game naming them?
**Options:** *In the command-line program's own catalog* (what I did): a module beside the binary, listed in
the engine catalog next to the one that brings the engine's other def types. *Beside those other def types*:
they are in a simulation assembly, and a simulation assembly never reaches presentation (design section 3),
so this would invert the dependency. *A new assembly above both*: a project whose only content is four lines
of registration.
**Chosen:** the binary's own catalog. It is where the engine's sample and idle modules already sit, it costs
no new assembly, and a game's host registers the same four types the same way with a serializer context of
its own, which is what the test module beside the interface tests does.
**To change it later:** moving it into an assembly of its own would be the module file and one line of the
catalog; nothing names the module by ID.

## A16 (T11, 2026-12-23): Owner review: The focus mark is styled by a slot of its own, not by a widget kind
**Question:** A theme styles widget kinds, and the mark round the widget holding the keyboard belongs to no
widget kind. Where does a theme set its colour and its thickness?
**Options:** *A slot named `engine:focus-mark`* (what I did): a style def names it in the same `widget` field
as a button, so a pack adds, patches or removes it exactly as it does any other style, and the resolved theme
holds it as one more style number the screen reads once per theme change. *A field of the theme def*: a theme
would carry values of its own beside its styles, which is a second shape to patch and a second thing a mod
has to learn, and the theme def was kept empty on purpose so a mod patches one style at a time (A1).
*A style class of every kind that can take the keyboard*: a theme would have to set the same mark on a
button, a list, a table and both fields, and a kind a mod adds would start with no mark at all.
**Chosen:** the slot. It is the only option in which one line of a pack changes the mark everywhere, and it
costs no new shape: the loader, the patch operations, the resolve, the source tracing and the JSON a verb
prints all treat it as a style like any other. The slot is no widget kind a tree can hold, so nothing is ever
drawn by it except the mark.
**To change it later:** the slot's ID is `WidgetTree.FocusMark` and the screen reads it in one place
(`WidgetTree.Restyle` and `WriteTheFocusMark`); a pack that styled it would have to be rewritten, which is why
this is flagged for review before any mod ships.

## A17 (T11, 2026-12-23): Four style fields are new, and the delay is also a field's double-click time
**Question:** The fields and the mark need values no style field held: the face of a refused number, the
caret, what marks a composition, and how thick a line is. Does each become a style field, and where does the
double-click time go?
**Options:** *Four new fields and the existing delay* (what I did): `refusedSurface`, `caret`, `composition`
and `thickness`, numbered after the fields that were there, so a field keeps the number it had; the
double-click time is the existing `delay`, which already means "a time in milliseconds on the pointer's
clock" and is a tooltip's wait on the kind that has one. *A fifth field for the double click*: one more field
for a value only two kinds read, where the one there already fits. *A record of field values of its own*: a
second shape to load, patch, resolve and print.
**Chosen:** four fields and the delay. Each new field is read by at least two kinds or by the mark, and
reusing the delay keeps one meaning of "a time this widget is driven by" rather than two.
**To change it later:** a fifth field would be the enum, the three records, the loader, the resolve and the
JSON writer: the same six places each of these four touched.

## A18 (T11, 2026-12-23): Core's number reader is qualified where the interface has a name of its own
**Question:** `Economicon.Core.NumberText` reads a number out of text and this goal added
`Economicon.UI.NumberText`, a delegate that writes one into text. Inside the interface assembly the name now
means the delegate, so the reader has to be reached another way.
**Options:** *Qualify the reader at the one place that calls it* (what I did): `Core.NumberText` in
`NumberRange`, with a comment saying why. *Rename the delegate*: the engine would have one `NumberText`
again, at the cost of a public name this goal shipped days ago and the helper names round it.
**Chosen:** the qualification. It is three lines in one file against a rename that touches the declared API,
and the two types live in different assemblies with opposite jobs. The owner may prefer the rename; it is
cheap while the delegate has not reached main.
**To change it later:** renaming the delegate would be the one file that declares it, the library that
registers one per language, the declared API list and the tests that register a formatter.

## A19 (T14, 2026-12-23): Owner review: A chart's colours come from its look unless the screen set them
**Question:** A chart carries a style of its own, set by the screen that built it (plot fill, grid, label ink,
line widths, gutters, tick target). A theme now styles the chart kind as well. Which of the two wins, field by
field?
**Options:** *The look fills in every colour the chart left at the engine's neutral value* (what I did): the
chart keeps a colour its screen set and takes the rest from the resolved style of its kind and class, which is
how the engine already fills in a container's spacing and alignment from a look (A10). *A nullable colour on
the chart's style*: a chart leaves a colour unset and the look fills it, which is exact, but it makes those
three the only values on a chart's style that can be nothing, and every chart test that reads one back has to
unwrap it. *The look always wins*: a screen could never pin a colour, and a chart drawn in one place for a
reason would change under every theme.
**Chosen:** the neutral value means "the look decides". Only the three colours are themed; the widths, the
gutters and the tick target stay the screen's, because a theme that moved a gutter would move the plot a
chart's own reduction was measured in. The one imprecision: a screen that sets a colour to exactly the neutral
value is themed anyway, which is the same corner the spacing already has.
**To change it later:** making the three nullable would be `ChartStyle`, the three resolved properties on
`ChartPlot`, the declared API list and roughly a dozen assertions in the charts' own tests.

## A20 (T14, 2026-12-23): Owner review: A look can name the grid a chart draws across its plot
**Question:** A chart draws three things a look should set: the plot behind it, the grid across it and the ink
of its axis labels. The plot is a style's background and the labels are its foreground, but no style field
meant a line drawn across a widget.
**Options:** *A new `grid` field* (what I did): a twenty-second style field, numbered after the rest so every
field keeps the number it had, read by the two chart kinds. *Reuse `surface`*: no new field, but "the fill of a
box drawn over the background" would mean grid lines on a chart and a face on every other kind, which a modder
reading a style file could not guess. *Reuse `accent`*: the one colour that stands out would be a chart's
faintest line.
**Chosen:** the new field. The engine already gives each line a widget draws a colour of its own (the caret,
the line under a composition, the focus mark), and a style file that says `grid` says what it does. A field is
modder-facing, which is why this is here for review.
**To change it later:** the enum, the three style records, the loader, the resolve, the JSON writer, the
declared API list and the one committed test pack that sets it.
