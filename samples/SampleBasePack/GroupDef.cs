// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace SampleBasePack;

/// <summary>A second def type, whose fields are lists of every kind a list can hold.</summary>
public sealed record GroupDef
{
    /// <summary>A list of other defs, each held as its dense ID.</summary>
    public required IReadOnlyList<ContentRef> Members { get; init; }

    /// <summary>A list of nested records.</summary>
    public required IReadOnlyList<MeasureDef> Measures { get; init; }

    /// <summary>A list of text.</summary>
    public required IReadOnlyList<string> Labels { get; init; }

    /// <summary>A list of truth values.</summary>
    public required IReadOnlyList<bool> Flags { get; init; }

    /// <summary>A list of fixed-point numbers.</summary>
    public required IReadOnlyList<Fixed64> Rates { get; init; }
}
