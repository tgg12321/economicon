// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>A view model whose only bound property is a list of rows that have a gap between their columns.</summary>
[ViewModel]
internal sealed partial class GaugeView
{
    [Bound]
    public partial RowsOf<Gauge> Gauges { get; }
}
