// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace Economicon.Content.Tests;

/// <summary>
/// What a schema says, read the way a validator reads it, so every test about a def type's schema asks the
/// same questions of it rather than reaching into the JSON its own way.
/// </summary>
internal static class Schemas
{
    /// <summary>The schema of the field <paramref name="name"/> of the object schema.</summary>
    public static JsonObject FieldOf(JsonObject schema, string name)
        => schema["properties"]![name]!.AsObject();

    /// <summary>
    /// What kind the object schema says the field <paramref name="name"/> holds, or null when it states no
    /// such field, so a comparison against the registry reads a missing field rather than throwing.
    /// </summary>
    public static string? KindOf(JsonObject schema, string name)
        => (string?)schema["properties"]![name]?["type"];

    /// <summary>The schema one item of a list field has to fit.</summary>
    public static JsonObject ItemsOf(JsonObject list) => list["items"]!.AsObject();

    /// <summary>The fields the object schema says a def file must write.</summary>
    public static string[] RequiredOf(JsonObject schema)
        => [.. schema["required"]!.AsArray().Select(static name => ((string?)name)!)];

    /// <summary>Every field the object schema states, in the order it states them.</summary>
    public static string[] FieldNamesOf(JsonObject schema)
        => [.. schema["properties"]!.AsObject().Select(static field => field.Key)];

    /// <summary>
    /// Every field the object schema states that the loader does not read off a def itself, which is the def
    /// type's own fields.
    /// </summary>
    public static string[] OwnFieldNamesOf(JsonObject schema)
        => [.. FieldNamesOf(schema).Where(static name => !ReservedFieldNames.Includes(name))];

    /// <summary>Whether a field nobody declared is a fault here, as the loader calls one at every depth.</summary>
    public static bool RefusesUnknownFields(JsonObject schema)
        => (bool?)schema["additionalProperties"] == false;
}
