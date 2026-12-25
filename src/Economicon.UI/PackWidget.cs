// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// One widget a load published, checked: the screen it is on, the kind index it is built as in this run, the
/// widget that holds it, and the properties its kind reads.
/// </summary>
internal sealed record PackWidget
{
    public required NamespacedId Id { get; init; }

    public required ContentLocation Where { get; init; }

    public required NamespacedId Screen { get; init; }

    /// <summary>The dense index the kind is known by in this run, which means nothing outside it.</summary>
    public required int Kind { get; init; }

    /// <summary>The widget that holds this one, or nothing when the screen's own root holds it.</summary>
    public required NamespacedId? Holder { get; init; }

    /// <summary>The widget of the same screen this one is about, or nothing for a kind about none.</summary>
    public required NamespacedId? BelongsTo { get; init; }

    /// <summary>The text this widget says by ID, or nothing for one saying a run of its own or none.</summary>
    public required NamespacedId? Said { get; init; }

    /// <summary>The screen a press on this widget opens, or nothing for one that moves nowhere.</summary>
    public required NamespacedId? Opens { get; init; }

    public required WidgetDef Written { get; init; }
}
