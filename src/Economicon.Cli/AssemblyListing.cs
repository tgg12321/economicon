// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>A page of the assemblies one manifest says its pack carries, in the order it names them.</summary>
/// <param name="Total">How many the manifest names in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record AssemblyListing(int Total, int Skipped, int Limit, ImmutableArray<AssemblyListed> Shown)
{
    /// <summary>
    /// One page of <paramref name="assemblies"/> in the order the manifest names them, so a pack naming a
    /// hundred of them bounds the output it sits in (.claude/rules/visibility.md).
    /// </summary>
    /// <param name="assemblies">The assemblies the manifest names, in its own order.</param>
    /// <param name="skipped">How many to pass over before the page.</param>
    /// <param name="limit">How many the page holds at most.</param>
    public static AssemblyListing Of(ImmutableArray<PackAssembly> assemblies, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<AssemblyListed>();
        for (var at = skipped; at < assemblies.Length && shown.Count < limit; at++)
        {
            shown.Add(new AssemblyListed(assemblies[at].Path, PackListing.NameOf(assemblies[at].Runs)));
        }

        return new AssemblyListing(assemblies.Length, skipped, limit, shown.DrainToImmutable());
    }
}
