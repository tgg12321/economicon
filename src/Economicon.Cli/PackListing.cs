// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of the packs in load order.</summary>
/// <param name="Total">How many packs there are in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record PackListing(int Total, int Skipped, int Limit, ImmutableArray<PackListed> Shown);
