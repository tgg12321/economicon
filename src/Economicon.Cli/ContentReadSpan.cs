// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>The fourth shape.</summary>
public sealed record ContentReadSpan
{
    public required long Length { get; init; }

    public required Fixed64 Step { get; init; }

    public required bool Open { get; init; }

    public required string Text { get; init; }

    public required ContentRef From { get; init; }

    public required ContentRef To { get; init; }

    public required IReadOnlyList<long> Points { get; init; }

    public required IReadOnlyList<Fixed64> Stops { get; init; }

    public required ContentReadMeasure Inner { get; init; }

    public string? Mark { get; init; }
}
