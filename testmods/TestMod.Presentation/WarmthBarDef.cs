// SPDX-License-Identifier: AGPL-3.0-only

namespace TestMod.Presentation;

/// <summary>
/// One warmth bar as the mod's own pack writes it (design principle 3): every property a layout file sets on
/// any widget, which <see cref="Economicon.UI.WidgetDef"/> carries, and the one property this kind has that
/// the engine has no name for. The mod declares this record and registers it as a def type of its own beside
/// the kind (<see cref="WarmthBarType.WidgetDefType"/>), so no file the engine ships names the bar or what
/// it reads.
/// </summary>
// The engine's own widget def, named in full: this mod's simulation side declares a WidgetDef of its own
// (TestMod.WidgetDef, a widget in the shop's sense), which the enclosing namespace would otherwise find.
public sealed record WarmthBarDef : Economicon.UI.WidgetDef
{
    /// <summary>
    /// The warmth a bar of this widget is full at, in whole degrees. Required, because a bar with no hottest
    /// has no share of itself to fill and a def file writes no optional whole number
    /// (<c>DefTypeRegistry.ReasonItCannotBind</c>).
    /// </summary>
    public required long Warmest { get; init; }
}
