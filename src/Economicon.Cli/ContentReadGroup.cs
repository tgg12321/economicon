// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>The lists the other kinds make: fixed-point numbers, truth values and nested records.</summary>
public sealed record ContentReadGroup
{
    public required long Size { get; init; }

    public required Fixed64 Share { get; init; }

    public required bool Active { get; init; }

    public required string Name { get; init; }

    public required ContentRef Head { get; init; }

    public required ContentRef Next { get; init; }

    public required IReadOnlyList<Fixed64> Rates { get; init; }

    public required IReadOnlyList<bool> Flags { get; init; }

    public required IReadOnlyList<ContentReadMeasure> Measures { get; init; }

    public string? Title { get; init; }
}
