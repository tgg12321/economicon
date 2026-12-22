// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Mods;

namespace Economicon.Cli;

/// <summary>A page of the code packs of a load, in load order.</summary>
/// <param name="Total">How many packs of the set carry code.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record CodeListing(int Total, int Skipped, int Limit, ImmutableArray<CodePackListed> Shown)
{
    /// <summary>
    /// One page of <paramref name="packs"/> in the order their code loads in, bounded and paged the way every
    /// other list this tool prints is (.claude/rules/visibility.md).
    /// </summary>
    /// <param name="packs">The code packs of a load, in load order.</param>
    /// <param name="skipped">How many to pass over before the page.</param>
    /// <param name="limit">How many the page holds at most.</param>
    public static CodeListing Of(ImmutableArray<CodePack> packs, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<CodePackListed>();
        for (var at = skipped; at < packs.Length && shown.Count < limit; at++)
        {
            var pack = packs[at];
            shown.Add(new CodePackListed(
                pack.Id,
                pack.Version.ToString(),
                [.. pack.Assemblies.Select(each => new CodeAssemblyListed(
                    each.Path, PackListing.NameOf(each.Runs), each.Tier, each.Loaded, each.Skipped))]));
        }

        return new CodeListing(packs.Length, skipped, limit, shown.DrainToImmutable());
    }
}
