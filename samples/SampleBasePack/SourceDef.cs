// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace SampleBasePack;

/// <summary>
/// A nested record holding a reference, so that a reference reached through a record - and not only one
/// written at the top level of a def or in a list - has something in this pack to be checked on.
/// </summary>
public sealed record SourceDef
{
    /// <summary>The def it comes from, written as its <c>pack:name</c> and held as that def's dense ID.</summary>
    public required ContentRef From { get; init; }
}
