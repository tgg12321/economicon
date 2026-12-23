// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Where a container puts each child across its own axis: down a row, across a column. A child that states
/// a size on that axis keeps it; only a child that states none can be stretched.
/// </summary>
public enum CrossAlignment
{
    /// <summary>
    /// A child that states no size across the axis takes the container's content box there, which is what a
    /// container does by default and what a screen-filling widget wants.
    /// </summary>
    Stretch,

    /// <summary>At the start of the content box across the axis: a row's top, a column's left.</summary>
    Start,

    /// <summary>In the middle of it, a half unit going to the start side.</summary>
    Centre,

    /// <summary>At the end of it: a row's bottom, a column's right.</summary>
    End,
}
