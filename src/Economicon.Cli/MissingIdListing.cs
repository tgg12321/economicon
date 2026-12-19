// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The content IDs a refused save's state needs and nothing loaded here holds, a page at a time: the total
/// counts every one of them, so the pages together are the whole refusal and no page is mistaken for it.
/// </summary>
internal sealed record MissingIdListing(int Total, int Skipped, int Limit, ImmutableArray<MissingIdListed> Shown)
{
    public static MissingIdListing Of(IReadOnlyList<MissingContentId> ids, int skipped, int limit)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var shown = ImmutableArray.CreateBuilder<MissingIdListed>();
        for (var at = skipped; at < ids.Count && shown.Count < limit; at++)
        {
            var id = ids[at];
            shown.Add(new MissingIdListed(id.Name.ToString(), id.StateReferences, id.CommandReferences));
        }

        return new MissingIdListing(ids.Count, skipped, limit, shown.DrainToImmutable());
    }
}
