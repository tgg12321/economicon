// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// A widget kind the tree tests register the way a mod would: a leaf that measures nothing, draws nothing and
/// takes no pointer. It stands in for a kind the engine does not know anything about.
/// </summary>
internal sealed class GaugeType() : WidgetType(Gauge)
{
    internal static NamespacedId Gauge => new("testmod:gauge");

    /// <summary>The registry a tree is built with, holding a mod's kind beside the engine's.</summary>
    internal static WidgetTypes RegisteredBesideTheEngines()
    {
        var types = new WidgetTypes();
        types.Register(new NamespacedId("testmod:ui"), new GaugeType());
        return types;
    }

    protected internal override void LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
    {
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;
}
