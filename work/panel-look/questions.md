# Questions: panel-look

## A1 (T1, 2026-12-25): Owner review: a panel's background is set in the look, not on the panel

**Question:** How does a pack ask for a container's backdrop: a property on the widget, or a value in the
style the theme resolves for it?

**Options:**
- A widget property (`WidgetDef.Backdrop`, a truth), with the colour taken from the style's existing
  `background`. The ask sits in the screen file, where the author knows which column is a panel. Against it:
  a container has no `WidgetType` (`src/Economicon.UI/WidgetTypes.cs:27-30`), and every check of a written
  widget's properties runs through one (`WidgetType.ReportWhatItCannotUse`, `src/Economicon.UI/WidgetType.cs:274`),
  so a container-only widget property has to be special-cased in exactly the reporting T2 adds; and a pack that
  only reskins a game could not turn a panel on or off at all.
- A style field (`backdrop`, a colour), resolved per widget kind and style class as a container's `gap`,
  `padding` and alignments already are (`src/Economicon.UI/WidgetTree.Styling.cs`, `LaidOutUnderItsStyle`).
  No widget property at all, so T2's reporting is untouched; the theme switch, the presentation reload and the
  `SourceOf` trail come free (`ThemeLibrary.Resolve.cs`, `ResolvedThemeJson.cs`); no shipped theme writes it, so
  every existing picture stays as it was by construction rather than widget by widget; and the style class that
  gives a panel its margin gives it its backdrop in the same place.

**Chosen:** the style field. A row, a column or a scroll view whose resolved style names a backdrop is painted
across its whole box by the tree, before its children and under the clip above it; one whose style names none
draws nothing, as every container always did. It is reported as `backdrop` in the screen's JSON and in the
resolved theme's JSON with the pack and line it came from.

**To change it later:** the field would have to move from `StyleDef`/`PackStyle`/`ResolvedStyle` to `WidgetDef`,
the load's colour parsing with it, and every pack that writes it would have to move the value from its theme to
its screens. The drawing itself (`WidgetTree.Drawing.WriteTheBackdrop`) and the reporting would stay as they are.

## A2 (T2, 2026-12-25): Owner review: a setting a panel cannot use stops the pack loading

**Question:** Is a property written on a widget whose kind cannot read it a refusal that stops the load, or a
warning the load goes on past?

**Options:**
- A refusal, reported as `field-the-widget-kind-has-not`, which is what every load already does with a field
  it cannot use: a binding on a kind that shows no bound value (`ScreenLibrary.Bindings.cs:115`), a command on
  one that gives none (`:227`), a widget said to be about another where its kind is about none
  (`ScreenLibrary.Load.cs:239`), a range written on a text field, and a widget written with both a run of text
  and the ID of a worded one (`ScreenLibrary.Look.cs:31`). A load that reports anything publishes nothing, so
  the screens already in use stay in use.
- A warning the load goes on past. There is no such thing in the engine: `ContentError` carries a stage, a
  kind, a place and a sentence and no severity at all, and nothing in `Economicon.Content` has the word. It
  would be a new idea for every loading stage, decided here for one field.

**Chosen:** a refusal, the same kind every other field a kind cannot read is already reported under. The
moddability rule is the other half of it: mod input is untrusted external data, reported with the pack, the
file and the line, and "never silently ignored". The fault names the pack, the file, the line, the screen,
the widget, the field and the fields that kind does read, so a modder is told where the value belongs.

**To change it later:** `ContentError` would need a severity, every stage that reports would have to set one,
and the tool and the game would both have to show warnings apart from faults. That is a change to the whole
loader, not to this check: this check would only pick the lighter of the two.
