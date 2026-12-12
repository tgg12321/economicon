// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>A third shape, so the pack holds four types and not two written twice.</summary>
public sealed record ContentReadPart
{
    public required long Amount { get; init; }

    public required Fixed64 Part { get; init; }

    public required bool Whole { get; init; }

    public required string Key { get; init; }

    public required ContentRef Of { get; init; }

    public required ContentRef With { get; init; }

    public required IReadOnlyList<bool> Marks { get; init; }

    public required IReadOnlyList<string> Words { get; init; }

    public required ContentReadMeasure Span { get; init; }

    public string? Tag { get; init; }
}
