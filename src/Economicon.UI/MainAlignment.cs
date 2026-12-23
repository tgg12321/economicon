// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Where a container puts its children along its own axis when they do not fill it: a row's is left to
/// right, a column's top to bottom. Children that grow leave nothing over, so this only shows when they
/// do not.
/// </summary>
public enum MainAlignment
{
    /// <summary>At the start of the container's content box, which is what a container does by default.</summary>
    Start,

    /// <summary>In the middle of it, a half unit going to the start side.</summary>
    Centre,

    /// <summary>At the end of it.</summary>
    End,
}
