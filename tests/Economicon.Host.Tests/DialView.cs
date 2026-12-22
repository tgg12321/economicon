// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Host.Tests;

/// <summary>The screen's view of the dials, filled from the publication the simulation hands over.</summary>
[ViewModel]
internal sealed partial class DialView
{
    [Bound]
    public partial RowsOf<Dial> Dials { get; }
}
