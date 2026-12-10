// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Content.Tests;

/// <summary>
/// Records that look like def types but cannot be loaded from a def file, each wrong in one way. The registry
/// refuses them when they are registered, so the mistake reaches whoever wrote the record rather than
/// somebody's pack.
/// </summary>
internal static class Unbindable
{
    /// <summary>A field of a type no def file can write.</summary>
    internal sealed record BagDef
    {
        public required Dictionary<string, long> Bag { get; init; }
    }

    /// <summary>A count that is not the engine's whole number.</summary>
    internal sealed record WholeNumberDef
    {
        public required int Count { get; init; }
    }

    /// <summary>An optional count: a nullable number, which is not one of the field kinds a def file holds.</summary>
    internal sealed record MaybeCountDef
    {
        public long? Count { get; init; }
    }

    /// <summary>A nested record with an unloadable field of its own.</summary>
    internal sealed record HolderDef
    {
        public required WholeNumberDef Part { get; init; }
    }

    /// <summary>A record that contains itself, which no finite def file can write.</summary>
    internal sealed record SelfDef
    {
        public required SelfDef Inner { get; init; }
    }

    /// <summary>
    /// A field that is neither required nor nullable: a file that leaves it out would bind it to nothing at all,
    /// because a property initializer does not survive the generated deserializer.
    /// </summary>
    internal sealed record LooseDef
    {
        public long Count { get; init; }
    }

    /// <summary>A field under the name the loader reads a def's type from.</summary>
    internal sealed record TypeNameDef
    {
        [JsonPropertyName("type")]
        public required string Kind { get; init; }
    }

    /// <summary>A field under the name the loader reads a def's ID from.</summary>
    internal sealed record IdNameDef
    {
        [JsonPropertyName("id")]
        public required string Named { get; init; }
    }

    /// <summary>A field under the name inheritance will read.</summary>
    internal sealed record ParentNameDef
    {
        public required string Parent { get; init; }
    }

    /// <summary>A field under the name a pack will add with.</summary>
    internal sealed record AddNameDef
    {
        [JsonPropertyName("add")]
        public required string Added { get; init; }
    }

    /// <summary>A field under the name a pack will replace with.</summary>
    internal sealed record ReplaceNameDef
    {
        [JsonPropertyName("replace")]
        public required string Replaced { get; init; }
    }

    /// <summary>A field under the name a pack will patch with.</summary>
    internal sealed record PatchNameDef
    {
        [JsonPropertyName("patch")]
        public required string Patched { get; init; }
    }

    /// <summary>A field under the name a pack will remove with.</summary>
    internal sealed record RemoveNameDef
    {
        [JsonPropertyName("remove")]
        public required string Removed { get; init; }
    }

    /// <summary>
    /// A field holding the value of a modifier or an effect, which takes its type from the value it changes:
    /// on a def field there is nothing for it to take a type from.
    /// </summary>
    internal sealed record TargetValueDef
    {
        public required TargetFormula Amount { get; init; }
    }

    /// <summary>A def type whose assembly never told the compiler to write its metadata.</summary>
    internal sealed record UndeclaredDef
    {
        public required long Count { get; init; }
    }
}
