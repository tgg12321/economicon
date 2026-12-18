// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace SampleBasePack;

/// <summary>
/// A def type with one field of every kind a def file can write, so that whatever loads this pack is
/// exercised on all of them. A def type is an immutable record: a field a file must write is
/// <c>required</c>, and one it may leave out is nullable.
/// </summary>
public sealed record ThingDef
{
    /// <summary>A whole number.</summary>
    public required long Count { get; init; }

    /// <summary>A fixed-point number.</summary>
    public required Fixed64 Rate { get; init; }

    /// <summary>True or false.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Text.</summary>
    public required string Label { get; init; }

    /// <summary>Another def, written as its <c>pack:name</c> and held as that def's dense ID.</summary>
    public required ContentRef Needs { get; init; }

    /// <summary>A list of whole numbers.</summary>
    public required IReadOnlyList<long> Steps { get; init; }

    /// <summary>A nested record.</summary>
    public required MeasureDef Measure { get; init; }

    /// <summary>A nested record holding a reference, which a def file may leave out.</summary>
    public SourceDef? Source { get; init; }

    /// <summary>
    /// A formula giving a fixed-point number, which the rules stage parses, checks and compiles at load. A
    /// def file may leave it out.
    /// </summary>
    public StepFormula? Output { get; init; }

    /// <summary>
    /// Modifiers this def writes on values a module registered: an add or a multiply the world combines into
    /// that value for every row, which is how a pack changes a number no def of its own holds. A def file may
    /// leave them out.
    /// </summary>
    public IReadOnlyList<RuleModifier>? Modifiers { get; init; }

    /// <summary>
    /// Effects this def writes on values a module registered: what the world sets or adds, in the order the
    /// packs were read, with a condition that decides it row by row. A def file may leave them out.
    /// </summary>
    public IReadOnlyList<RuleEffect>? Effects { get; init; }

    /// <summary>A field a def file may leave out, which then reads as nothing.</summary>
    public string? Note { get; init; }
}
