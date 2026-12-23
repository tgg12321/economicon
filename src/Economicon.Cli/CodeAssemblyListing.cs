// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Mods;

namespace Economicon.Cli;

/// <summary>A page of the assemblies one code pack carries, in the order they load in.</summary>
/// <param name="Total">How many the pack carries in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record CodeAssemblyListing(
    int Total,
    int Skipped,
    int Limit,
    ImmutableArray<CodeAssemblyListed> Shown)
{
    /// <summary>
    /// One page of <paramref name="assemblies"/> in the order they load in, so a pack naming a hundred of
    /// them bounds the output it sits in (.claude/rules/visibility.md).
    /// </summary>
    /// <param name="assemblies">The assemblies of one code pack, in load order.</param>
    /// <param name="skipped">How many to pass over before the page.</param>
    /// <param name="limit">How many the page holds at most.</param>
    public static CodeAssemblyListing Of(ImmutableArray<CodeAssembly> assemblies, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<CodeAssemblyListed>();
        for (var at = skipped; at < assemblies.Length && shown.Count < limit; at++)
        {
            var assembly = assemblies[at];
            shown.Add(new CodeAssemblyListed(
                assembly.Path,
                PackListing.NameOf(assembly.Runs),
                assembly.Tier,
                assembly.Loaded,
                assembly.Skipped));
        }

        return new CodeAssemblyListing(assemblies.Length, skipped, limit, shown.DrainToImmutable());
    }
}
