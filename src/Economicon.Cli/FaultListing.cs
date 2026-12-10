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
    [property: JsonConverter(typeof(ContentFaultsJson))] ImmutableArray<ContentError> Shown);
