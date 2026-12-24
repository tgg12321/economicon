// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One screen as a pack writes it. The widgets it is made of are defs of their own that name it
/// (<see cref="WidgetDef.Screen"/>), because a patch replaces a list whole and a screen holding its widgets in
/// a list could not be changed one widget at a time (work/m5-layout-files/progress.md, the T1 decision).
/// </summary>
/// <remarks>
/// A value that belongs to a whole screen rather than to one of its widgets - the padding, gap or alignment of
/// its root - becomes a field here when a task needs one.
/// </remarks>
public sealed record ScreenDef
{
    /// <summary>
    /// The <c>pack:name</c> of the view model this screen's widgets are bound to, under the ID a game
    /// registered it by (<see cref="ViewModelTypes"/>), or nothing for a screen that binds to nothing. One
    /// view model a screen, named by the screen and not by each widget, so a load resolves every binding of
    /// the screen against one lookup and a mod adding a widget to the screen writes no view model of its own.
    /// </summary>
    public string? View { get; init; }
}
