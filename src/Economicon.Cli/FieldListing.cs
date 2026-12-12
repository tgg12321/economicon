// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of the fields one def was written with.</summary>
/// <param name="Total">How many fields the def holds in all, its lists' items and nested records included.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record FieldListing(int Total, int Skipped, int Limit, ImmutableArray<FieldListed> Shown);
