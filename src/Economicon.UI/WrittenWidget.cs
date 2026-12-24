// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// One widget as a pack wrote it, handed to its kind so the kind can build the state it keeps
/// (<see cref="WidgetType.StateFrom"/>): the properties the file set, where they were written, and where to
/// report a property the kind cannot use.
/// </summary>
public readonly record struct WrittenWidget
{
    /// <summary>The properties the layout file set on this widget.</summary>
    public required WidgetDef Written { get; init; }

    /// <summary>The def those properties were read from, which is where a fault about one points.</summary>
    public required BoundDef Def { get; init; }

    /// <summary>Where the kind reports a property it cannot use.</summary>
    public required ICollection<ContentError> Faults { get; init; }

    /// <summary>
    /// Reports a fault about one field of this widget, pointing at the value the file wrote where the loader
    /// kept its place and at the def itself where it did not.
    /// </summary>
    public void Report(string field, ContentErrorKind kind, string message)
    {
        ArgumentNullException.ThrowIfNull(field);
        Faults.Add(new ContentError(kind, ContentStage.Checks, Def.WhereOf(field) ?? Def.Where, message)
        {
            Ids = [Def.Id.ToString()],
        });
    }
}
