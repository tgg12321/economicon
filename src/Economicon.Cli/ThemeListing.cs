// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of the themes of a load, with how many it holds in all.</summary>
/// <param name="Total">How many themes the load declared.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record ThemeListing(int Total, int Skipped, int Limit, ImmutableArray<ThemeListed> Shown);
