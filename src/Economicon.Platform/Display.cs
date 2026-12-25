// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;

namespace Economicon.Platform;

/// <summary>
/// One of the screens the system is showing: what a player picks a window's display from, and what a saved
/// choice is matched against on the next start.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Display
{
    /// <summary>Describes a display by the name the system gives it and the desktop area it covers.</summary>
    /// <param name="name">What the system calls it, which a settings screen shows a player.</param>
    /// <param name="bounds">The desktop area it covers.</param>
    public Display(string name, WindowPlace bounds)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        Name = name;
        Bounds = bounds;

        // The system's own number for a display lasts one run: SDL gives a display that is unplugged and
        // plugged back in a new one (SDL_DisplayID), so nothing saved can be matched by it. The name alone
        // does not tell two identical monitors apart. Where the display sits does, and it survives a restart
        // and a change of resolution, which is what a saved choice has to live through; a player who
        // rearranges his monitors loses the match and gets the first display, which is the fallback anyway.
        Id = string.Create(
            CultureInfo.InvariantCulture,
            $"{name} at {bounds.Left},{bounds.Top}");
    }

    /// <summary>
    /// The identity a saved choice of display is written and matched by: the same display answers to it on
    /// the next start, at whatever resolution, as long as it is still in the same place in the layout.
    /// </summary>
    public string Id { get; }

    /// <summary>What the system calls it, which a settings screen shows a player.</summary>
    public string Name { get; }

    /// <summary>The desktop area it covers, in the space every window's place is measured in.</summary>
    public WindowPlace Bounds { get; }
}
