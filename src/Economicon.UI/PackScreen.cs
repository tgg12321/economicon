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

    // A screen's widgets were checked against the view model its file names, so binding it to another, or to
    // none at all, would leave names nothing checked: a game wiring the wrong view model to a screen, or none to
    // a screen written against one, hears about it here rather than when a widget it never checked turns out to
    // bind nothing. A load that knew the view model only from what a pack declared (ViewDef) checked the names
    // against that, and still has no value of it to bind.
    internal void ThrowIfTheBindingsAreOfAnotherViewModel(ScreenBindings? bindings)
    {
        if (View is null ? bindings is null : View == bindings?.View)
        {
            return;
        }

        throw new ArgumentException(
            $"Screen '{Id}' is written against view model '{View?.ToString() ?? "none"}', and these bindings are "
            + $"of '{bindings?.View.ToString() ?? "none"}'.",
            nameof(bindings));
    }
}
