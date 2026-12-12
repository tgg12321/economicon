// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>Scalars of every kind, a list of whole numbers, a list of text and a nested record.</summary>
public sealed record ContentReadThing
{
    public required long Count { get; init; }

    public required Fixed64 Rate { get; init; }

    public required bool Enabled { get; init; }

    public required string Label { get; init; }

    public required ContentRef Needs { get; init; }

    public required ContentRef PartOf { get; init; }

    public required IReadOnlyList<long> Steps { get; init; }

    public required IReadOnlyList<string> Labels { get; init; }

    public required ContentReadMeasure Measure { get; init; }

    /// <summary>A field a def file may leave out, so the optional path is measured too.</summary>
    public string? Note { get; init; }
}
