// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The colours and sizes a checkbox is drawn by, handed in by whoever draws it. A checkbox invents none of
/// them: a game or a mod reads these from its own content and passes them per frame.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct CheckboxLooks
{
    /// <summary>The fill of the box itself while nothing touches it.</summary>
    public Rgba Box { get; init; }

    public Rgba HoveredBox { get; init; }

    public Rgba DisabledBox { get; init; }

    /// <summary>The fill of the mark inside the box of a checkbox that is on.</summary>
    public Rgba Tick { get; init; }

    public Rgba DisabledTick { get; init; }

    public Rgba Label { get; init; }

    public Rgba DisabledLabel { get; init; }

    /// <summary>How wide and how tall the box is, in logical units.</summary>
    public int BoxSize { get; init; }

    /// <summary>How far the label sits from the box, in logical units.</summary>
    public int Gap { get; init; }
}
