// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of the text tables of a load, with how many it holds in all.</summary>
/// <param name="Total">How many languages the load's packs declared, which is how many tables it has.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record TextTableListing(int Total, int Skipped, int Limit, ImmutableArray<TextTableListed> Shown);
