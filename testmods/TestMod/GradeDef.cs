// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace TestMod;

/// <summary>A record nested inside a widget, written as a record in the def file.</summary>
public sealed record GradeDef
{
    /// <summary>What one of it weighs.</summary>
    public required Fixed64 Weight { get; init; }

    /// <summary>How many of it a workshop may hold.</summary>
    public required long Limit { get; init; }
}
