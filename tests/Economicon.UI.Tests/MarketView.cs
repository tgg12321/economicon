// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// A view model whose one bound list has a column of text, so a test reads a named row through the generated
/// lookup rather than through a row source written by hand.
/// </summary>
[ViewModel]
internal sealed partial class MarketView
{
    [Bound]
    public partial RowsOf<Offer> Offers { get; }
}
