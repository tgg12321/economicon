// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The colours a tooltip draws in and how long it waits before it opens, handed in by whoever draws it. A
/// tooltip invents none of them: a game or a mod reads these from its own content and passes them per frame.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TooltipLooks
{
    /// <summary>The fill behind the tooltip's text.</summary>
    public Rgba Background { get; init; }

    public Rgba Text { get; init; }

    /// <summary>
    /// How long the pointer rests on the widget a tooltip belongs to before it opens, in milliseconds of the
    /// clock the pointer's own frames are timed by.
    /// </summary>
    public int DelayInMilliseconds { get; init; }
}
