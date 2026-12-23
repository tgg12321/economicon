// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Mods;
using static System.FormattableString;

namespace Economicon.Cli;

/// <summary>
/// A page of the files of one code pack whose bytes became an assembly, by path. This is the code part of the
/// fingerprint a run over these packs takes, so it holds the private libraries a pack's code turned out to
/// need as well as the assemblies its manifest names.
/// </summary>
/// <param name="Total">How many files of the pack became an assembly.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record HashedAssemblyListing(
    int Total,
    int Skipped,
    int Limit,
    ImmutableArray<HashedAssemblyListed> Shown)
{
    /// <summary>
    /// One page of <paramref name="hashed"/> in the order a fingerprint holds them, bounded and paged the way
    /// every other list this tool prints is (.claude/rules/visibility.md).
    /// </summary>
    /// <param name="hashed">The hashed files of one code pack, sorted by path.</param>
    /// <param name="skipped">How many to pass over before the page.</param>
    /// <param name="limit">How many the page holds at most.</param>
    public static HashedAssemblyListing Of(ImmutableArray<HashedAssembly> hashed, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<HashedAssemblyListed>();
        for (var at = skipped; at < hashed.Length && shown.Count < limit; at++)
        {
            shown.Add(new HashedAssemblyListed(hashed[at].Path, Invariant($"0x{hashed[at].Hash:X16}")));
        }

        return new HashedAssemblyListing(hashed.Length, skipped, limit, shown.DrainToImmutable());
    }
}
