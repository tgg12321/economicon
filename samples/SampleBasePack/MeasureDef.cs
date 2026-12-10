// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace SampleBasePack;

/// <summary>A nested record inside a def: fields of the same kinds, written as a record in the def file.</summary>
public sealed record MeasureDef
{
    /// <summary>A fixed-point number.</summary>
    public required Fixed64 Weight { get; init; }

    /// <summary>A whole number.</summary>
    public required long Limit { get; init; }
}
