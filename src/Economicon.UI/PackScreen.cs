// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>One screen a load published, by its ID and the pack, file and line it was written at.</summary>
public sealed record PackScreen
{
    /// <summary>The <c>pack:name</c> the screen is opened by.</summary>
    public required NamespacedId Id { get; init; }

    /// <summary>Where the screen was declared, which is what an error about it points at.</summary>
    public required ContentLocation Where { get; init; }

    /// <summary>The view model its widgets are bound to, or nothing for a screen that binds to nothing.</summary>
    public NamespacedId? View { get; init; }
}
