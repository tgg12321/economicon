// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Rendering.Tests;

/// <summary>A view model publishing one list, which a bar chart is bound to by name.</summary>
[ViewModel]
internal sealed partial class HarvestView
{
    [Bound]
    public partial RowsOf<Harvest> Harvests { get; }
}
