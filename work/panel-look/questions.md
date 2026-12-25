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
