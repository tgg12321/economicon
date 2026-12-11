// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>
/// A def type whose every field holds one value: one field of each kind a def file writes a single value for,
/// a required field beside an optional one, and a name whose camel case a def file has to match. The kinds
/// that hold several values - a list and a nested record - are <see cref="ThingDef"/>'s.
/// </summary>
internal sealed record ValueDef
{
    public required long Count { get; init; }

    public required Fixed64 Rate { get; init; }

    public required bool Enabled { get; init; }

    public required string Label { get; init; }

    public required NamespacedId Needs { get; init; }

    /// <summary>A rule, which a def file writes as one text value whatever the rule says.</summary>
    public required StepFormula Output { get; init; }

    /// <summary>A field of two words, so what a def file must write for it is not what C# calls it.</summary>
    public required long MadeIn { get; init; }

    /// <summary>A field a def file may leave out: not required, so nullable (<see cref="ThingDef"/>).</summary>
    public string? Note { get; init; }
}
