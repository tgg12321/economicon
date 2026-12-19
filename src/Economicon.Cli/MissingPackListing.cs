// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// The packs a refused save's state needs and nothing loaded here holds, a page at a time: the total counts
/// every one of them, so a reader of one page still knows how many there are.
/// </summary>
internal sealed record MissingPackListing(int Total, int Skipped, int Limit, ImmutableArray<string> Shown)
{
    public static MissingPackListing Of(IReadOnlyList<string> packs, int skipped, int limit)
    {
        ArgumentNullException.ThrowIfNull(packs);
        var shown = ImmutableArray.CreateBuilder<string>();
        for (var at = skipped; at < packs.Count && shown.Count < limit; at++)
        {
            shown.Add(packs[at]);
        }

        return new MissingPackListing(packs.Count, skipped, limit, shown.DrainToImmutable());
    }
}
