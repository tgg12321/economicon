// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// A widget kind registered the way a mod registers one, whose content is rows of its own and which scrolls
/// them itself. It proves that a kind the engine knows nothing about reaches the wheel and the rows of a
/// copied screen through the same calls the engine's own table does.
/// </summary>
internal sealed class LedgerType() : WidgetType(Ledger)
{
    internal static NamespacedId Ledger => new("testmod:ledger");

    /// <summary>A registry holding this kind beside every kind of the engine.</summary>
    internal static WidgetTypes RegisteredBesideTheEngines()
    {
        var types = new WidgetTypes();
        types.Register(new NamespacedId("testmod:ui"), new LedgerType());
        return types;
    }

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

    protected internal override void WriteDrawList(
        WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
    {
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => true;

    protected internal override bool Scrolls(WidgetTree tree, int widget) => true;

    protected internal override bool TakeTheWheel(
        WidgetTree tree, int widget, int notches, int stepInLogicalUnits)
    {
        tree.StateOf<LedgerRows>(widget).ScrollByRows(-notches);
        return true;
    }

    protected internal override WidgetRows RowsOf(WidgetTree tree, int widget)
    {
        var ledger = tree.StateOf<LedgerRows>(widget);
        return new WidgetRows(ledger.Rows, ledger.Order, ledger.FirstRowShown, LedgerRows.RowsShown);
    }
}
