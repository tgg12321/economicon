// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// A view model the generator writes the by-name lookup into, one bound property of every kind and two
/// commands, so a test reads the generated members as a widget does rather than reading the source the
/// generator wrote.
/// </summary>
[ViewModel]
internal sealed partial class WarmthView
{
    [Bound]
    public partial string Place { get; set; }

    [Bound]
    public partial long Warmth { get; set; }

    [Bound("average")]
    public partial Fixed64 Mean { get; set; }

    [Bound]
    public partial bool Freezing { get; set; }

    [Bound]
    public partial RowsOf<Reading> Readings { get; }

    [Bound]
    public partial RowsOf<Station> Stations { get; }

    [Bound]
    public void Cool() => Warmth--;

    [Bound("warm")]
    public void Warm() => Warmth++;
}
