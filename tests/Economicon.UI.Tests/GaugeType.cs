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

    /// <summary>
    /// The one field of a widget def this kind reads, declared through the member the engine's own kinds
    /// declare theirs through, so a load reports a field written on a gauge that this does not name
    /// (WidgetFieldsReadTests).
    /// </summary>
    protected internal override WidgetFields FieldsItReads => WidgetFields.Text;

    /// <summary>The registry a tree is built with, holding a mod's kind beside the engine's.</summary>
    internal static WidgetTypes RegisteredBesideTheEngines()
    {
        var types = new WidgetTypes();
        types.Register(new NamespacedId("testmod:ui"), new GaugeType());
        return types;
    }

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;
}
