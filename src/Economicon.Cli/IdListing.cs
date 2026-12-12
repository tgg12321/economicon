// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of the content section of an ID table, in dense-ID order, with what it holds in all.</summary>
internal sealed record IdListing(int Total, int Skipped, int Limit, ImmutableArray<IdListed> Shown);
