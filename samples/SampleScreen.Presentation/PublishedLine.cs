// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace SampleScreen.Presentation;

/// <summary>
/// One line of the sample screen's data as a reader holds it: the entity the row is of, the line's own
/// number and the reading in the floating point a frame draws from. The row type belongs to the reader's
/// side, which is what keeps every float out of the sample's own simulation assembly.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PublishedLine
{
    /// <summary>The entity this row is of.</summary>
    public EntityId Entity;

    /// <summary>The line's own number, which is what the screen shows it by.</summary>
    public long Number;

    /// <summary>The line's reading, as the float a frame draws from.</summary>
    public float Reading;
}
