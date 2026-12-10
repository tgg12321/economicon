// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>
/// A def type exactly as a game or a mod declares one: an immutable record of the supported field kinds, and
/// one source-generation declaration beside it (<see cref="ThingDefs"/>). Nothing else - what a mod writes
/// for its own def type is what these two files write (goal.md, "A mod can use it").
/// </summary>
internal sealed record ThingDef
{
    public required long Count { get; init; }

    public required Fixed64 Rate { get; init; }

    public required bool Enabled { get; init; }

    public required string Label { get; init; }

    public required NamespacedId Needs { get; init; }

    public required IReadOnlyList<long> Steps { get; init; }

    public required PartDef Part { get; init; }

    /// <summary>A list of references, which a file may leave out.</summary>
    public IReadOnlyList<NamespacedId>? Uses { get; init; }

    /// <summary>A nested record holding a reference, which a file may leave out.</summary>
    public SourceDef? Source { get; init; }

    /// <summary>A list of nested records holding references, which a file may leave out.</summary>
    public IReadOnlyList<SourceDef>? Sources { get; init; }

    /// <summary>
    /// A field a file may leave out: not <c>required</c>, so it is nullable and absent reads as null. A
    /// default written here instead would be lost - the generated deserializer builds the record through its
    /// members and never runs a property initializer (progress.md, T3).
    /// </summary>
    public string? Note { get; init; }
}
