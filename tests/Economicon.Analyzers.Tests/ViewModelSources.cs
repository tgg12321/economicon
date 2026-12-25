// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Analyzers.Tests;

/// <summary>
/// View models the generator tests run over. The all-kinds one is shared so that the golden, the
/// determinism tests and the caching tests all read the same view model: a member the golden freezes is a
/// member an edit elsewhere must not regenerate.
/// </summary>
internal static class ViewModelSources
{
    /// <summary>One bound member of every kind, with a renamed property and a renamed command.</summary>
    internal const string OfEveryKind = """
        using Economicon.Core;
        using Economicon.UI;

        namespace Workshop;

        internal struct Reading
        {
            public long Entity;
            public Fixed64 Degrees;
        }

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
            public void Cool() => Warmth--;

            [Bound("warm")]
            public void Warm() => Warmth++;
        }
        """;
}
