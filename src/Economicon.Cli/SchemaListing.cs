// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>A page of the schemas written, with where they went.</summary>
/// <param name="Folder">The folder they were written into, as it was given.</param>
/// <param name="DefFile">
/// The schema of a whole def file, which points at each def type's own, or null where no def type reached
/// the run and so none was written.
/// </param>
/// <param name="Total">How many def types there are in all.</param>
/// <param name="Skipped">How many were passed over before this page.</param>
/// <param name="Limit">How many a page holds at most.</param>
/// <param name="Shown">This page of them.</param>
internal sealed record SchemaListing(
    string Folder,
    string? DefFile,
    int Total,
    int Skipped,
    int Limit,
    ImmutableArray<SchemaListed> Shown);
