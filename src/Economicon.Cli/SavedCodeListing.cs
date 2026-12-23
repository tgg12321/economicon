// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Sim;
using static System.FormattableString;

namespace Economicon.Cli;

/// <summary>
/// The code a loaded save was made with, a page at a time, beside the packs it was made with: which build of
/// which mod the state came from, so a tool reads the hashes without parsing the line a person reads
/// (.claude/rules/visibility.md). Flat rather than grouped by pack, as <see cref="SavedPackListing"/> is, so
/// one page bounds the whole answer however many files one pack brought.
/// </summary>
/// <param name="Total">How many files the save recorded the code of.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record SavedCodeListing(
    int Total, int Skipped, int Limit, ImmutableArray<SavedCodeListed> Shown)
{
    /// <summary>One page of <paramref name="code"/> in the order the fingerprint holds it: by pack, then by file.</summary>
    /// <param name="code">The code part of the save's content fingerprint.</param>
    /// <param name="skipped">How many to pass over before the page.</param>
    /// <param name="limit">How many the page holds at most.</param>
    public static SavedCodeListing Of(ImmutableArray<FingerprintedCode> code, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<SavedCodeListed>();
        for (var at = skipped; at < code.Length && shown.Count < limit; at++)
        {
            shown.Add(new SavedCodeListed(
                code[at].PackId, code[at].Path, Invariant($"0x{code[at].Hash:X16}")));
        }

        return new SavedCodeListing(code.Length, skipped, limit, shown.DrainToImmutable());
    }
}
