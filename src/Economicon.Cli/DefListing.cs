// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of defs printed in full, with how many the set holds in all.</summary>
/// <param name="Total">How many defs the list holds in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them, each with its fields.</param>
internal sealed record DefListing(int Total, int Skipped, int Limit, ImmutableArray<DefPrinted> Shown);
