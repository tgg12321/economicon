// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>A page of the packs in load order.</summary>
/// <param name="Total">How many packs there are in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record PackListing(int Total, int Skipped, int Limit, ImmutableArray<PackListed> Shown)
{
    /// <summary>
    /// One page of <paramref name="packs"/> in the order they loaded in, so every verb that says which packs
    /// it read - econ content validate, a run's summary - says it the same way and bounded the same way
    /// (.claude/rules/visibility.md).
    /// </summary>
    /// <param name="packs">The packs in load order.</param>
    /// <param name="skipped">How many to pass over before the page.</param>
    /// <param name="limit">How many the page holds at most.</param>
    public static PackListing Of(ImmutableArray<OrderedPack> packs, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<PackListed>();
        for (var at = skipped; at < packs.Length && shown.Count < limit; at++)
        {
            var pack = packs[at];
            shown.Add(new PackListed(
                pack.Manifest.Id,
                pack.Manifest.Version.ToString(),
                [.. pack.Manifest.Dependencies.Select(
                    each => new DependencyListed(each.Id, each.Versions?.ToString()))],
                NameOf(pack.Reason),
                pack.Reason == PackOrderReason.FollowsDependency ? pack.Follows : null,
                pack.Manifest.CarriesCode,
                [.. pack.Manifest.Assemblies.Select(
                    each => new AssemblyListed(each.Path, NameOf(each.Runs)))]));
        }

        return new PackListing(packs.Length, skipped, limit, shown.DrainToImmutable());
    }

    /// <summary>The word a manifest writes for a half of the engine, which this output writes back.</summary>
    internal static string NameOf(PackAssemblyRuns runs) => runs switch
    {
        PackAssemblyRuns.Presentation => "presentation",
        _ => "simulation",
    };

    /// <summary>The name a pack's place is reported under, which a tool reading this output matches on.</summary>
    private static string NameOf(PackOrderReason reason) => reason switch
    {
        PackOrderReason.FollowsDependency => "follows-dependency",
        PackOrderReason.IdTieBreak => "id-tie-break",
        PackOrderReason.PlayerOrder => "player-order",
        _ => "none",
    };
}
