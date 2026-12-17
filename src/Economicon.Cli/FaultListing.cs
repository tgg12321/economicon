// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// A page of the faults, written through the engine's own JSON form so that <c>econ</c> and a game report
/// every content fault the same way, at this stage and at every later one.
/// </summary>
/// <param name="Total">How many faults there are in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record FaultListing(
    int Total,
    int Skipped,
    int Limit,
    [property: JsonConverter(typeof(ContentFaultsJson))] ImmutableArray<ContentError> Shown)
{
    /// <summary>
    /// The page of <paramref name="faults"/> that begins after <paramref name="skipped"/> of them and holds
    /// at most <paramref name="limit"/>, which is how every verb bounds what it prints of a fault list
    /// (.claude/rules/visibility.md).
    /// </summary>
    public static FaultListing Of(ImmutableArray<ContentError> faults, int skipped, int limit)
    {
        var shown = ImmutableArray.CreateBuilder<ContentError>();
        for (var at = skipped; at < faults.Length && shown.Count < limit; at++)
        {
            shown.Add(faults[at]);
        }

        return new FaultListing(faults.Length, skipped, limit, shown.DrainToImmutable());
    }
}
