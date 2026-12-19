// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The packs a loaded save was made with, a page at a time, beside the packs the run loaded: the two lists
/// are what tells a reader of a loaded world what content the state came from.
/// </summary>
internal sealed record SavedPackListing(int Total, int Skipped, int Limit, ImmutableArray<SavedPackListed> Shown)
{
    public static SavedPackListing Of(ImmutableArray<FingerprintedPack> packs, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<SavedPackListed>();
        for (var at = skipped; at < packs.Length && shown.Count < limit; at++)
        {
            shown.Add(new SavedPackListed(packs[at].Id, packs[at].Version.ToString()));
        }

        return new SavedPackListing(packs.Length, skipped, limit, shown.DrainToImmutable());
    }
}
