// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// A view model the generator writes the by-name lookup into, so a test reads the generated members as a
/// widget does rather than reading the source the generator wrote.
/// </summary>
[ViewModel]
internal sealed partial class WarmthView
{
    [Bound]
    public long Warmth { get; set; }

    [Bound]
    public void Cool() => Warmth--;
}
