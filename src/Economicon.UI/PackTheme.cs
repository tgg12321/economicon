// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>One theme a load's packs declared, checked: its ID, where it was written, and what it builds on.</summary>
public sealed record PackTheme
{
    /// <summary>The theme's own <c>pack:name</c>, which a style names to belong to it and a host picks by.</summary>
    public required NamespacedId Id { get; init; }

    /// <summary>The pack, file and line the theme was written on, for a message about it.</summary>
    public required ContentLocation Where { get; init; }

    /// <summary>
    /// The theme this one is built on, or nothing when it stands alone. The load has a theme of this ID:
    /// one naming a theme no pack declares is a fault of the load (<see cref="ThemeLibrary.Load"/>).
    /// </summary>
    public NamespacedId? BasedOn { get; init; }
}
