// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// The kind of content the stand-in mod brings: a widget the workshop could build, with one field of every
/// kind a def file can write. A def type is an immutable record, exactly as the engine's own are: a field a
/// file must write is <c>required</c>, and one it may leave out is nullable.
/// </summary>
public sealed record WidgetDef
{
    /// <summary>How many of it a batch builds.</summary>
    public required long Batch { get; init; }

    /// <summary>What one of it sells for.</summary>
    public required Fixed64 Price { get; init; }

    /// <summary>Whether it is sold rather than kept.</summary>
    public required bool Sold { get; init; }

    /// <summary>What it is called.</summary>
    public required string Name { get; init; }

    /// <summary>The def it is made in, written as its <c>pack:name</c> and held as that def's dense ID.</summary>
    public required ContentRef MadeIn { get; init; }

    /// <summary>The batch sizes it is built in.</summary>
    public required IReadOnlyList<long> Trail { get; init; }

    /// <summary>How it is graded, written as a record of its own in the def file.</summary>
    public required GradeDef Grade { get; init; }

    /// <summary>
    /// Effects this widget writes on values a module registered: what the world sets or adds, in the order
    /// the file writes them. A widget writing none leaves this as nothing.
    /// </summary>
    public IReadOnlyList<RuleEffect>? Effects { get; init; }

    /// <summary>A note a def file may leave out, which then reads as nothing.</summary>
    public string? Note { get; init; }
}
