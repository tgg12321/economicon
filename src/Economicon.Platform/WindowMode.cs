// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// How a window fills the screen. The modes are what every system offers; a game chooses one at start and may
/// change it while it runs.
/// </summary>
public enum WindowMode
{
    /// <summary>An ordinary window with a bar, at a size and place of its own.</summary>
    Windowed,

    /// <summary>
    /// The whole of one display, with no bar, at the resolution the desktop is already in: switching away
    /// from it is instant and no display changes mode.
    /// </summary>
    BorderlessFullscreen,

    /// <summary>A window with a bar, filling what the display leaves free around the system's own bars.</summary>
    Maximized,
}
