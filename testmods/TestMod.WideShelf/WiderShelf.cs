// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using TestMod.Shelf;

namespace TestMod.WideShelf;

/// <summary>A shelf that holds more than the one it was cut from, shipped in a pack of its own.</summary>
public sealed class WiderShelf : WidgetShelf
{
    /// <inheritdoc/>
    public override NamespacedId Id => new("testwideshelf:shelf");

    /// <inheritdoc/>
    public override int Room => 8;
}
