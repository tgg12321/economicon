// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of the compiled rules of a loaded pack set.</summary>
/// <param name="Total">How many rules the load compiled in all, of every kind.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record RuleListing(int Total, int Skipped, int Limit, ImmutableArray<RuleListed> Shown);
